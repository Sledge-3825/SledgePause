using System.Diagnostics;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using EFT;
using EFT.InventoryLogic.Operations;
using UnityEngine.EventSystems;
using EFT.HealthSystem;
using EFT.Interactive;
using HarmonyLib;
using EFT.UI.BattleTimer;
using UnityEngine;
using NativeDate = Il2CppSystem.DateTime;
using NativeNullableDate = Il2CppSystem.Nullable<Il2CppSystem.DateTime>;

namespace SledgePause;

public enum PauseBannerPosition { TopCenter, Center, BottomCenter, Custom }

// The airdrop scheduler uses Timer.Time (realtimeSinceStartup), independently
// of Unity timeScale. Use that timer's native pause/resume API so its existing
// random/flare deadlines retain their remaining duration, not a fresh schedule.
internal static class AirdropPause
{
    internal static EFT.Airdrop.ServerAirdropManager? GetLocalScheduler(EFT.SynchronizableObjects.SynchronizableObjectLogicProcessor? processor) =>
        processor?.TryCast<EFT.SynchronizableObjects.ClientSynchronizableObjectLogicProcessor>()?.ServerAirdropManager
        ?? processor?.AirdropManager?.TryCast<EFT.Airdrop.ServerAirdropManager>();

    private sealed record HeldTimer(EFT.Airdrop.AirdropManager Manager, global::Timer Clock, float Elapsed);
    private static readonly Dictionary<IntPtr, HeldTimer> held = new();
    private static long schedulerUpdates;
    private static long planeUpdates;
    private static long crateUpdates;

    internal static void Capture()
    {
        held.Clear();
        schedulerUpdates = planeUpdates = crateUpdates = 0;
        try
        {
            var processor = UnityEngine.Object.FindObjectOfType<GameWorld>()?.SynchronizableObjectLogicProcessor;
            var manager = processor?.AirdropManager;
            if (manager != null) HoldTimer(manager);
            var scheduler = GetLocalScheduler(processor);
            if (scheduler != null) HoldTimer(scheduler);
            Plugin.Diagnostics.LogInfo($"[AirdropPause] Captured {held.Count} running scheduler timer(s).");
        }
        catch
        {
            // Capture runs before IsPaused is set; roll back any timer already
            // paused if a later capture step fails.
            Release();
            throw;
        }
    }

    internal static void HoldTimer(EFT.Airdrop.AirdropManager manager)
    {
        var clock = manager._spawnAirdropTimer;
        // Do not resume a timer that was stopped or paused by someone else.
        if (clock == null || held.ContainsKey(clock.Pointer) || !clock.IsStarted || clock.IsPaused) return;
        var elapsed = clock.Time;
        held.Add(clock.Pointer, new HeldTimer(manager, clock, elapsed));
        clock.SetPause(true);
    }

    internal static bool Scheduler(EFT.Airdrop.AirdropManager manager)
    {
        if (!RaidProbe.IsPaused) return true;
        // Also catch a manager/timer initialized after the pause began.
        HoldTimer(manager);
        schedulerUpdates++;
        return false;
    }

    internal static bool Plane()
    {
        if (!RaidProbe.IsPaused) return true;
        planeUpdates++;
        return false;
    }

    internal static bool Crate()
    {
        if (!RaidProbe.IsPaused) return true;
        crateUpdates++;
        return false;
    }

    internal static void Release()
    {
        foreach (var saved in held.Values)
        {
            try
            {
                // The timer belongs to this manager. Avoid restarting a timer
                // that was stopped/replaced while leaving the raid.
                var current = saved.Manager._spawnAirdropTimer;
                if (current == null || current.Pointer != saved.Clock.Pointer || !current.IsStarted || !current.IsPaused) continue;
                var frozen = current.Time;
                current.SetPause(false);
                Plugin.Diagnostics.LogInfo($"[AirdropPause] Scheduler resumed: captured={saved.Elapsed:F3}s, held={frozen:F3}s, resumed={current.Time:F3}s.");
            }
            catch (Exception ex) { Plugin.Diagnostics.LogError($"[AirdropPause] Timer restore failed: {ex}"); }
        }
        held.Clear();
        Plugin.Diagnostics.LogInfo($"[AirdropPause] Blocked updates: scheduler={schedulerUpdates}, plane={planeUpdates}, crate={crateUpdates}.");
    }
}

[HarmonyPatch(typeof(EFT.Airdrop.ServerAirdropManager), nameof(EFT.Airdrop.ServerAirdropManager.ManualUpdate))]
internal static class AirdropServerSchedulerPausePatch
{
    [HarmonyPrefix]
    private static bool Prefix(EFT.Airdrop.ServerAirdropManager __instance) => AirdropPause.Scheduler(__instance);
}

[HarmonyPatch(typeof(EFT.Airdrop.ClientAirdropManager), nameof(EFT.Airdrop.ClientAirdropManager.ManualUpdate))]
internal static class AirdropClientSchedulerPausePatch
{
    [HarmonyPrefix]
    private static bool Prefix(EFT.Airdrop.ClientAirdropManager __instance) => AirdropPause.Scheduler(__instance);
}

// Offline client update methods contain native copies of server motion logic;
// both paths are guarded so inlining cannot bypass a server-only motion guard.
[HarmonyPatch]
internal static class AirdropPlanePausePatch
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        yield return AccessTools.DeclaredMethod(typeof(EFT.Airdrop.ServerPlane), "ManualUpdate");
        yield return AccessTools.DeclaredMethod(typeof(EFT.Airdrop.ClientAirPlane), "ManualUpdate");
    }
    [HarmonyPrefix]
    private static bool Prefix() => AirdropPause.Plane();
}

[HarmonyPatch]
internal static class AirdropCratePausePatch
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        yield return AccessTools.DeclaredMethod(typeof(EFT.Airdrop.ServerAirDrop), "ManualUpdate");
        yield return AccessTools.DeclaredMethod(typeof(EFT.Airdrop.ClientAirDrop), "ManualUpdate");
    }
    [HarmonyPrefix]
    private static bool Prefix() => AirdropPause.Crate();
}

// GameDateTime.Calculate uses realtimeSinceStartup, not Unity's scaled time.
// Shift its original anchor, rather than changing the time factor or rebuilding
// the date, so resume preserves the existing calendar and clock configuration.
internal static class WorldTimePause
{
    private sealed record Clock(GameDateTime Source, float Anchor, float CapturedAt, NativeDate Date);
    private static readonly Dictionary<IntPtr, Clock> clocks = new();

    internal static bool Capture()
    {
        clocks.Clear();
        var worldClock = UnityEngine.Object.FindObjectOfType<GameWorld>()?.GameDateTime;
        if (worldClock == null)
        {
            Plugin.Diagnostics.LogWarning("[WorldTime] Pause refused: raid world clock unavailable.");
            return false;
        }
        Add(worldClock);
        foreach (var skyTime in UnityEngine.Object.FindObjectsOfType<TOD_Time>(true))
            if (skyTime.GameDateTime != null) Add(skyTime.GameDateTime);
        Plugin.Diagnostics.LogInfo($"[WorldTime] Captured {clocks.Count} raid/sky clock(s); date={worldClock.Calculate().ToString("O")}.");
        return true;
    }

    private static void Add(GameDateTime source)
    {
        if (clocks.ContainsKey(source.Pointer)) return;
        var capturedAt = Time.realtimeSinceStartup;
        var date = source.Calculate();
        clocks.Add(source.Pointer, new Clock(source, source._realtimeSinceStartup, capturedAt, date));
    }

    internal static void Hold()
    {
        var now = Time.realtimeSinceStartup;
        foreach (var saved in clocks.Values)
            saved.Source._realtimeSinceStartup = saved.Anchor + (now - saved.CapturedAt);
    }

    internal static bool TryGetDate(GameDateTime source, out NativeDate date)
    {
        if (RaidProbe.IsPaused && clocks.TryGetValue(source.Pointer, out var saved))
        {
            date = saved.Date;
            return true;
        }
        date = default;
        return false;
    }

    internal static void Release()
    {
        try
        {
            // Do this before IsPaused is cleared or any native simulation resumes.
            Hold();
            if (clocks.Count > 0) Plugin.Diagnostics.LogInfo($"[WorldTime] Rebased {clocks.Count} clock(s); paused wall time excluded.");
        }
        catch (Exception ex) { Plugin.Diagnostics.LogError($"[WorldTime] Restore failed: {ex}"); }
        finally
        {
            var captured = clocks.Values.ToArray();
            clocks.Clear();
            foreach (var saved in captured)
            {
                try
                {
                    var resumed = saved.Source.Calculate();
                    var drift = (resumed.Ticks - saved.Date.Ticks) / 10000000d;
                    Plugin.Diagnostics.LogInfo($"[WorldTime] Resume date={resumed.ToString("O")}; drift={drift:F3} game seconds.");
                }
                catch (Exception ex) { Plugin.Diagnostics.LogWarning($"[WorldTime] Resume date unavailable: {ex.Message}"); }
            }
        }
    }
}

[HarmonyPatch(typeof(GameDateTime), nameof(GameDateTime.Calculate))]
internal static class WorldTimeCalculatePausePatch
{
    [HarmonyPrefix]
    private static bool Prefix(GameDateTime __instance, ref NativeDate __result)
    {
        if (!WorldTimePause.TryGetDate(__instance, out var date)) return true;
        __result = date;
        return false;
    }
}

[BepInPlugin("com.sledge.pause", "Sledge Pause", "0.9.18")]
[BepInDependency("com.sptushonka.core")]
public sealed class Plugin : BasePlugin
{
    internal static ManualLogSource Diagnostics = null!;
    internal static ConfigEntry<KeyCode> PauseKey = null!;
    internal static ConfigEntry<bool> EnableDiagnostics = null!;
    internal static ConfigEntry<bool> EnableTestShortcuts = null!;
    internal static ConfigEntry<bool> EnableAirdropTest = null!;
    internal static ConfigEntry<PauseBannerPosition> BannerPosition = null!;
    internal static ConfigEntry<float> BannerHorizontal = null!;
    internal static ConfigEntry<float> BannerVertical = null!;
    internal static ConfigEntry<bool> MuteWhilePaused = null!;
    public override void Load()
    {
        Diagnostics = Log;
        PauseKey = Config.Bind("Controls", "Pause key", KeyCode.F9, "Toggle pause during a local solo raid.");
        BannerPosition = Config.Bind("Display", "Pause banner position", PauseBannerPosition.TopCenter, "Position of PAUSED and PAUSE PENDING banners. Custom uses the horizontal/vertical percentage settings. Changes apply immediately.");
        BannerHorizontal = Config.Bind("Display", "Custom horizontal percent", 50f, new ConfigDescription("Custom banner center: 0 = left, 50 = center, 100 = right. Kept within screen edges.", new AcceptableValueRange<float>(0f, 100f)));
        BannerVertical = Config.Bind("Display", "Custom vertical percent", 50f, new ConfigDescription("Custom banner center: 0 = top, 50 = center, 100 = bottom. Kept within screen edges.", new AcceptableValueRange<float>(0f, 100f)));
        MuteWhilePaused = Config.Bind("Audio", "Mute audio while paused", false, "Mute this game's Unity listener only while PAUSED, restoring its captured volume on resume. Does not mute during PAUSE PENDING or change Windows/other-app volume. Can be toggled during pause.");
        EnableDiagnostics = Config.Bind("Development", "Enable diagnostics", false, "Enable F10 snapshots and detailed health/effect logs.");
        EnableTestShortcuts = Config.Bind("Development", "Enable test shortcuts", false, "TEST PROFILES ONLY: Left Ctrl+Left Alt+F6 healing, F7 bleeding, F8 shorten raid. Disabled by default.");
        EnableAirdropTest = Config.Bind("Development", "Enable airdrop test shortcut", false, "TEST PROFILES ONLY: Left Ctrl+Left Alt+F5 requests one airdrop via the native flare handler, without consuming a flare. One request per raid. Disabled by default.");
        new Harmony("com.sledge.pause").PatchAll();
        RaidProbe.Active = AddComponent<RaidProbe>();
        Log.LogInfo($"Sledge Pause 0.9.18 preview loaded. Pause key: {PauseKey.Value}. Test shortcuts enabled: {EnableTestShortcuts.Value}.");
    }
}

public sealed class RaidProbe : MonoBehaviour
{
    internal static RaidProbe? Active;
    private sealed record FrozenThrowable(Throwable Source, Rigidbody Body, Vector3 Position, Quaternion Rotation,
        Vector3 LinearVelocity, Vector3 AngularVelocity, bool WasKinematic, bool WasSleeping, RigidbodyConstraints Constraints);
    private readonly Dictionary<IntPtr, FrozenThrowable> frozenThrowables = new();
    private readonly List<FrozenThrowable> pendingMotionRestore = new();
    private AbstractGame? game;
    private GameTimer? timer;
    private NativeDate? start;
    private NativeDate? escape;
    private readonly Stopwatch pauseWatch = new();
    private float previousScale;
    private float previousSimulationAverage;
    private bool paused;
    private bool pausePending;
    private readonly HashSet<IntPtr> bleedTestWorlds = new();
    private readonly HashSet<IntPtr> healTestWorlds = new();
    private readonly HashSet<IntPtr> airdropTestWorlds = new();
    private string airdropTestNotice = "";
    private float airdropTestNoticeUntil;
    private bool ownsAudioMute;
    private bool audioFailed;
    private float previousListenerVolume;
    internal static bool IsPaused { get; private set; }
    private readonly List<(TimerPanel panel, NativeDate deadline)> displays = new();
    public RaidProbe(IntPtr pointer) : base(pointer) { }

    public void Update()
    {
        try
        {
            if (!paused && Time.timeScale > 0 && Time.deltaTime > 0) ApplyPendingMotion();
            if (pausePending && !ExaminationTracker.Busy)
            {
                pausePending = false;
                Pause();
            }
            if (paused)
            {
                if (game == null || !game.InRaid || game.Status.ToString() != "Started")
                    Resume("Raid ended");
                else
                    ShiftClock();
            }
            SyncPauseAudio();
            if (Plugin.EnableAirdropTest.Value && Input.GetKey(KeyCode.LeftControl) && Input.GetKey(KeyCode.LeftAlt) && Input.GetKeyDown(KeyCode.F5)) RequestTestAirdrop();
            if (Plugin.EnableTestShortcuts.Value && Input.GetKey(KeyCode.LeftControl) && Input.GetKey(KeyCode.LeftAlt) && Input.GetKeyDown(KeyCode.F8)) ShortenTestRaid();
            if (Plugin.EnableTestShortcuts.Value && Input.GetKey(KeyCode.LeftControl) && Input.GetKey(KeyCode.LeftAlt) && Input.GetKeyDown(KeyCode.F7)) ApplyTestBleed();
            if (Plugin.EnableTestShortcuts.Value && Input.GetKey(KeyCode.LeftControl) && Input.GetKey(KeyCode.LeftAlt) && Input.GetKeyDown(KeyCode.F6)) ApplyTestHealing();
            if (Plugin.EnableDiagnostics.Value && Input.GetKeyDown(KeyCode.F10)) Probe();
            if (!Input.GetKeyDown(Plugin.PauseKey.Value)) return;
            if (paused) Resume("Pause key");
            else if (pausePending) pausePending = false;
            else Pause();
        }
        catch (Exception ex)
        {
            // Restore simulation even if reading or shifting the native clock fails.
            RestorePauseAudio();
            if (paused) { AirdropPause.Release(); WorldTimePause.Release(); RestoreThrowables(); RestoreSimulationAverage(); Time.timeScale = previousScale; paused = false; IsPaused = false; pauseWatch.Stop(); }
            Plugin.Diagnostics.LogError($"[Pause] Failed; simulation restored: {ex}");
        }
    }

    private void Pause()
    {
        game = UnityEngine.Object.FindObjectOfType<AbstractGame>();
        if (game == null || !game.InRaid || game.Status.ToString() != "Started" || game.TryCast<LocalGame>() == null)
        {
            Plugin.Diagnostics.LogWarning("[Pause] Refused: requires a running local solo raid.");
            return;
        }
        foreach (var point in UnityEngine.Object.FindObjectsOfType<TransitPoint>(true))
        {
            if (point._groupTimers != null && point._groupTimers.Count > 0)
            {
                Plugin.Diagnostics.LogWarning("[Pause] Refused: an active transit group timer exists. Leave transit before testing.");
                return;
            }
        }
        if (ExaminationTracker.Busy)
        {
            pausePending = true;
            if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo("[ExaminePause] Waiting for active examination before pausing; gameplay continues until PAUSED appears.");
            return;
        }
        timer = game.GameTimer;
        if (timer == null) return;
        var nativeStart = timer._start;
        var nativeEscape = timer._escape;
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[Pause] startPresent={nativeStart?.HasValue}, endPresent={nativeEscape?.HasValue}");
        if (nativeStart == null || !nativeStart.HasValue || nativeEscape == null || !nativeEscape.HasValue)
        {
            Plugin.Diagnostics.LogWarning("[Pause] Refused: clock fields are not populated. No state changed.");
            Probe();
            return;
        }
        start = nativeStart.Value;
        escape = nativeEscape.Value;
        if (start == null || escape == null || start.Value.Ticks <= 0 || escape.Value.Ticks <= start.Value.Ticks)
        {
            Plugin.Diagnostics.LogWarning("[Pause] Refused: clock validation failed. No state changed.");
            return;
        }
                displays.Clear();
        foreach (var panel in UnityEngine.Object.FindObjectsOfType<TimerPanel>(true))
        {
            if ((panel.TryCast<MainTimerPanel>() != null || panel.TryCast<TransitTimerPanel>() != null) && panel._dateTime.Ticks > 0)
                displays.Add((panel, panel._dateTime));
        }
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[Pause] Captured {displays.Count} main/transit countdown display(s).");
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[PhysicsClock] BEFORE scale={Time.timeScale}, fixedDelta={Time.fixedDeltaTime:F8}, fixedUnscaledDelta={Time.fixedUnscaledDeltaTime:F8}, smoothDelta={Time.smoothDeltaTime:F8}, gameFixedDelta={game.FixedDeltaTime:F8}");
        previousSimulationAverage = (float)PhysicsExtensions.Simulation.SimulationAVGDeltaTime;
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[PhysicsAverage] CAPTURE average={previousSimulationAverage:F9}");
        previousScale = Time.timeScale;
        if (previousScale <= 0) return;
        if (!StopActiveSearches()) return;
        var inventory = UnityEngine.Object.FindObjectOfType<GameWorld>()?.MainPlayer?.InventoryController;
        if (inventory == null)
        {
            Plugin.Diagnostics.LogWarning("[AmmoPause] Pause refused: local inventory controller unavailable.");
            return;
        }
        inventory.StopProcesses();
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo("[AmmoPause] Requested cancellation of local inventory processes before pause; restart packing/unpacking after resume.");
        Probe();
        if (!WorldTimePause.Capture()) return;
        AirdropPause.Capture();
        pauseWatch.Restart();
        paused = true; IsPaused = true;
        Time.timeScale = 0;
        SyncPauseAudio();
        foreach (var throwable in UnityEngine.Object.FindObjectsOfType<Throwable>(true))
            FreezeThrowable(throwable);
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[GrenadePause] Captured {frozenThrowables.Count} active throwable rigidbodies.");
        Plugin.Diagnostics.LogInfo("[Pause] PAUSED (preview).");
    }

    private bool StopActiveSearches()
    {
        var world = UnityEngine.Object.FindObjectOfType<GameWorld>();
        var controller = world?.MainPlayer?.SearchController?.TryCast<PlayerSearchController>();
        if (controller == null)
        {
            Plugin.Diagnostics.LogWarning("[SearchPause] Pause refused: local search controller unavailable.");
            return false;
        }
        var operations = controller._searchOperationsList;
        if (operations == null || operations.Count == 0) return true;
        var snapshot = new List<SearchContentOperation>();
        for (var i = 0; i < operations.Count; i++) snapshot.Add(operations[i]);
        foreach (var operation in snapshot)
        {
            if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[SearchPause] Stopping active search: {operation.Item.Id}");
            controller.StopSearchOperation(operation);
        }
        var remaining = controller._searchOperationsList?.Count ?? 0;
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[SearchPause] Requested cancellation of {snapshot.Count} searches; remaining={remaining}. Restart search after resume.");
        if (remaining > 0)
        {
            Plugin.Diagnostics.LogWarning("[SearchPause] Pause refused: search cancellation has not completed. Try pause again.");
            return false;
        }
        return true;
    }

    internal static void FreezeThrowable(Throwable throwable)
    {
        var owner = Active;
        if (!IsPaused || owner == null || throwable == null || !throwable.gameObject.activeInHierarchy) return;
        var body = throwable.Rigidbody;
        if (body == null || owner.frozenThrowables.ContainsKey(body.Pointer)) return;
        // Register the original state before mutation so exception cleanup can restore it.
        owner.frozenThrowables.Add(body.Pointer, new FrozenThrowable(throwable, body, body.position, body.rotation,
            body.linearVelocity, body.angularVelocity, body.isKinematic, body.IsSleeping(), body.constraints));
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[GrenadeMotion] CAPTURE id={throwable.Id}, speed={body.linearVelocity.magnitude:F4}, storedSpeed={throwable.Velocity.magnitude:F4}, kinematic={body.isKinematic}, scale={Time.timeScale}, netData={throwable.HasNetData}, interpolation={throwable._interpolatorInitialized}");
        body.constraints = RigidbodyConstraints.FreezeAll;
    }

    public void LateUpdate()
    {
        if (!paused) return;
        try
        {
            foreach (var saved in frozenThrowables.Values)
            {
                if (saved.Body == null) continue;
                saved.Body.position = saved.Position;
                saved.Body.rotation = saved.Rotation;
            }
        }
        catch (Exception ex)
        {
            Plugin.Diagnostics.LogError($"[GrenadePause] Could not hold throwable pose; resuming: {ex}");
            try { Resume("Throwable hold error"); }
            catch (Exception resumeError) { Plugin.Diagnostics.LogError(resumeError); }
        }
    }

    private void RestoreThrowables()
    {
        var count = frozenThrowables.Count;
        foreach (var saved in frozenThrowables.Values)
        {
            try
            {
                if (saved.Body == null) continue;
                saved.Body.position = saved.Position;
                saved.Body.rotation = saved.Rotation;
                saved.Body.constraints = saved.Constraints;
                GrenadeMotionTrace.Reset(saved.Source);
                if (!saved.WasKinematic)
                {
                    pendingMotionRestore.Add(saved);
                }
            }
            catch (Exception ex) { Plugin.Diagnostics.LogError($"[GrenadePause] Throwable restore failed: {ex}"); }
        }
        frozenThrowables.Clear();
        if (count > 0) Plugin.Diagnostics.LogInfo($"[GrenadePause] Restored {count} throwable rigidbodies.");
    }

    private void RestoreSimulationAverage()
    {
        var current = PhysicsExtensions.Simulation.SimulationAVGDeltaTime;
        if (float.IsFinite(previousSimulationAverage) && previousSimulationAverage > 0)
            PhysicsExtensions.Simulation.SetAVGSimulationDeltaTime(previousSimulationAverage);
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[PhysicsAverage] RESTORE before={current:F9}, after={PhysicsExtensions.Simulation.SimulationAVGDeltaTime:F9}, blockedUpdates={PhysicsSimulationPausePatch.Blocked}");
    }

    private void ApplyPendingMotion()
    {
        foreach (var saved in pendingMotionRestore)
        {
            try
            {
                if (saved.Body == null || saved.Body.isKinematic) continue;
                saved.Body.linearVelocity = saved.LinearVelocity;
                saved.Body.angularVelocity = saved.AngularVelocity;
                if (saved.WasSleeping) saved.Body.Sleep(); else saved.Body.WakeUp();
                GrenadeMotionTrace.Reset(saved.Source);
                if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[GrenadeMotion] RUNNING-FRAME RESTORE expectedSpeed={saved.LinearVelocity.magnitude:F4}, actualSpeed={saved.Body.linearVelocity.magnitude:F4}, delta={Time.deltaTime:F6}, scale={Time.timeScale}, constraints={saved.Body.constraints}");
            }
            catch (Exception ex) { Plugin.Diagnostics.LogError($"[GrenadePause] Deferred restore failed: {ex}"); }
        }
        pendingMotionRestore.Clear();
    }

    private void ShiftClock()
    {
        WorldTimePause.Hold();
        if (timer == null || start == null || escape == null) throw new InvalidOperationException("Pause clock unavailable");
        var ticks = pauseWatch.Elapsed.Ticks;
        timer._start = new NativeNullableDate(start.Value.AddTicks(ticks));
                timer._escape = new NativeNullableDate(escape.Value.AddTicks(ticks));
        foreach (var display in displays)
            if (display.panel != null)
                display.panel._dateTime = display.deadline.AddTicks(ticks);
    }

    private void Resume(string reason)
    {
        if (!paused) return;
        try { if (game != null && game.InRaid) ShiftClock(); }
        finally
        {
            RestorePauseAudio();
            AirdropPause.Release(); WorldTimePause.Release();
            RestoreThrowables();
            RestoreSimulationAverage();
            Time.timeScale = previousScale;
            paused = false; IsPaused = false;
            pauseWatch.Stop();
        }
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[InventoryPause] UI updates blocked: {InventoryInputPausePatch.Blocked}");
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[Pause] Door coroutine advances skipped: {DoorAnimationPausePatch.Blocked}");
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[GrenadePause] Grenade late updates skipped: {GrenadeLateUpdatePausePatch.Blocked}");
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[PhysicsClock] RESUME scale={Time.timeScale}, fixedDelta={Time.fixedDeltaTime:F8}, fixedUnscaledDelta={Time.fixedUnscaledDeltaTime:F8}, smoothDelta={Time.smoothDeltaTime:F8}, gameFixedDelta={(game == null ? -1f : game.FixedDeltaTime):F8}");
        Plugin.Diagnostics.LogInfo($"[Pause] RESUMED ({reason}); excluded {pauseWatch.Elapsed.TotalSeconds:F2}s from raid clock.");
        Probe();
    }

    private void ApplyTestBleed()
    {
        if (paused) { Plugin.Diagnostics.LogWarning("[BleedTest] Unpause before applying test effect."); return; }
        var current = UnityEngine.Object.FindObjectOfType<AbstractGame>();
        var world = UnityEngine.Object.FindObjectOfType<GameWorld>();
        if (current == null || !current.InRaid || current.Status.ToString() != "Started" || current.TryCast<LocalGame>() == null || world?.MainPlayer == null)
        {
            Plugin.Diagnostics.LogWarning("[BleedTest] Refused: requires a running local solo raid.");
            return;
        }
        if (bleedTestWorlds.Contains(world.Pointer))
        {
            Plugin.Diagnostics.LogWarning("[BleedTest] Already used in this raid; will not stack.");
            return;
        }
        var health = world.MainPlayer.HealthController?.TryCast<ActiveHealthController>();
        if (health == null || health.GetBodyPartHealth(EBodyPart.LeftArm, false).Current < 20f)
        {
            Plugin.Diagnostics.LogWarning("[BleedTest] Refused: health controller unavailable or left arm too injured.");
            return;
        }
        foreach (var part in new[] { EBodyPart.Head, EBodyPart.Chest, EBodyPart.Stomach, EBodyPart.LeftArm, EBodyPart.RightArm, EBodyPart.LeftLeg, EBodyPart.RightLeg })
        {
            foreach (var effect in health.GetAllEffects(part))
                if (effect.Type.Name.Contains("Bleed"))
                {
                    Plugin.Diagnostics.LogWarning("[BleedTest] Refused: an existing bleed or bleed suppression effect is present.");
                    return;
                }
        }
        // Mark before native invocation so a partial failure cannot stack effects.
        bleedTestWorlds.Add(world.Pointer);
        var empty = new Il2CppSystem.Nullable<float>();
        var added = health.AddEffect<ActiveHealthController.LightBleeding>(EBodyPart.LeftArm,
            new Il2CppSystem.Nullable<float>(0f), empty, empty, empty, null!);
        Plugin.Diagnostics.LogWarning($"[BleedTest] Light bleed requested on left arm; effectReturned={added != null}. Verify bleed icon and HP drain.");
        Probe();
    }

    private void ApplyTestHealing()
    {
        if (paused) return;
        var current = UnityEngine.Object.FindObjectOfType<AbstractGame>();
        var world = UnityEngine.Object.FindObjectOfType<GameWorld>();
        if (current == null || !current.InRaid || current.Status.ToString() != "Started" || current.TryCast<LocalGame>() == null || world?.MainPlayer == null) return;
        if (!healTestWorlds.Add(world.Pointer))
        {
            Plugin.Diagnostics.LogWarning("[HealTest] Already attempted in this raid; will not stack.");
            return;
        }
        var health = world.MainPlayer.HealthController?.TryCast<ActiveHealthController>();
        if (health == null) return;
        var hp = health.GetBodyPartHealth(EBodyPart.Common, false);
        if (hp.Current >= hp.Maximum)
        {
            healTestWorlds.Remove(world.Pointer);
            Plugin.Diagnostics.LogWarning("[HealTest] Refused: already at full HP. Use an injured test character.");
            return;
        }
        foreach (var part in new[] { EBodyPart.Head, EBodyPart.Chest, EBodyPart.Stomach, EBodyPart.LeftArm, EBodyPart.RightArm, EBodyPart.LeftLeg, EBodyPart.RightLeg })
            foreach (var effect in health.GetAllEffects(part))
                if (effect.Active && (effect.Type.Name.Contains("Bleed") || effect.Type.Name.Contains("Regen") || effect.Type.Name.Contains("Stimulator")))
                {
                    healTestWorlds.Remove(world.Pointer);
                    Plugin.Diagnostics.LogWarning("[HealTest] Refused: treat bleeding or wait for existing regeneration/stim effects to finish.");
                    return;
                }
        var applied = health.ApplyPerkTimedRates<ActiveHealthController.PerkHealthRegenerationEffect>(1f, 0f, 0f, 60f);
        Plugin.Diagnostics.LogWarning($"[HealTest] Requested 60s timed regeneration, 1 health/s; accepted={applied}. Verify HP rises before pausing.");
        Probe();
    }

    private void AirdropNotice(string message)
    {
        airdropTestNotice = message;
        airdropTestNoticeUntil = Time.realtimeSinceStartup + 8f;
        Plugin.Diagnostics.LogInfo($"[AirdropTest] {message}");
    }

    private void RequestTestAirdrop()
    {
        var current = UnityEngine.Object.FindObjectOfType<AbstractGame>();
        var world = UnityEngine.Object.FindObjectOfType<GameWorld>();
        if (paused || pausePending || current == null || !current.InRaid || current.Status.ToString() != "Started" || current.TryCast<LocalGame>() == null || world?.MainPlayer == null)
        {
            AirdropNotice("Requires a running, unpaused local solo raid.");
            return;
        }
        var processor = world.SynchronizableObjectLogicProcessor;
        var baseManager = processor?.AirdropManager;
        var manager = AirdropPause.GetLocalScheduler(processor);
        Plugin.Diagnostics.LogInfo($"[AirdropTest] Readiness: world={world.GetIl2CppType().FullName}, processor={(processor == null ? "null" : processor.GetIl2CppType().FullName)}, manager={(baseManager == null ? "null" : baseManager.GetIl2CppType().FullName)}, clientInitialized={baseManager?.IsInited}, localServerPresent={manager != null}, serverInitialized={manager?.IsInited}, enabled={manager?._airdropsEnabled}, serverTimerPresent={manager?._spawnAirdropTimer != null}, serverTimerStarted={manager?._spawnAirdropTimer?.IsStarted}, serverTimerPaused={manager?._spawnAirdropTimer?.IsPaused}.");
        if (processor == null) { AirdropNotice("Sync processor unavailable. Diagnostic logged; this does not prove the map is unsupported."); return; }
        if (baseManager == null) { AirdropNotice("Airdrop manager unavailable. Diagnostic logged; no request sent."); return; }
        if (manager == null) { AirdropNotice("Local server airdrop scheduler unavailable. Type logged; no request sent."); return; }
        if (!manager.IsInited) { AirdropNotice("Airdrop manager exists but is not initialized. No request sent."); return; }
        if (!manager._airdropsEnabled) { AirdropNotice("Native manager reports airdrops disabled for this raid. No request sent."); return; }
        if (manager._spawnAirdropTimer == null || !manager._spawnAirdropTimer.IsStarted) { AirdropNotice("Airdrop scheduler timer is missing or stopped. No request sent."); return; }
        if (airdropTestWorlds.Contains(world.Pointer))
        {
            AirdropNotice("Test request already used this raid; start another raid to repeat.");
            return;
        }
        if (manager._projectileSuccessPositions == null || manager._projectileSuccessPositions.Count > 0)
        {
            AirdropNotice("A flare request is already queued, or the request list is unavailable.");
            return;
        }
        // Use the same queued request path as an accepted flare. Do not spawn
        // the plane directly: the scheduler under test must service the request.
        airdropTestWorlds.Add(world.Pointer);
        manager.FlareSuccessEventHandler(world.MainPlayer.Profile.Id, world.MainPlayer.Position, null);
        var queued = manager._projectileSuccessPositions.Count;
        Plugin.Diagnostics.LogInfo($"[AirdropTest] Native request returned; queued={queued}, clock={manager._spawnAirdropTimer.Time:F3}s, nextSpawn={manager._nextSpawnAirdropTime:F3}s, flareDeadline={manager._nextAirdropTimeByFlare:F3}s.");
        AirdropNotice(queued > 0 ? "Airdrop request queued. Press F9 to test the pending drop." : "Handler returned without a queued request. Check LogOutput.log.");
    }

    private void ShortenTestRaid()
    {
        if (paused) return;
        var current = UnityEngine.Object.FindObjectOfType<AbstractGame>();
        if (current == null || !current.InRaid || current.TryCast<LocalGame>() == null || current.Status.ToString() != "Started") return;
        var clock = current.GameTimer;
        if (clock == null) return;
        clock.ChangeSessionTime(clock.PastTime.Add(Il2CppSystem.TimeSpan.FromSeconds(90)));
        var deadline = clock._escape;
        if (deadline != null && deadline.HasValue)
        {
            foreach (var panel in UnityEngine.Object.FindObjectsOfType<MainTimerPanel>(true))
            {
                if (panel._dateTime.Ticks > 0)
                {
                    panel._dateTime = deadline.Value;
                    panel.UpdateTimer();
                }
            }
        }
        Plugin.Diagnostics.LogWarning("[TimeoutTest] Raid shortened to approximately 90 seconds remaining. Disposable test raids only.");
        Probe();
    }

    private void Probe()
    {
        if (!Plugin.EnableDiagnostics.Value) return;
        var current = UnityEngine.Object.FindObjectOfType<AbstractGame>();
        if (current == null) { Plugin.Diagnostics.LogInfo("[Probe] No active game"); return; }
                foreach (var panel in UnityEngine.Object.FindObjectsOfType<TimerPanel>(true))
            if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[Probe] Display type={panel.GetIl2CppType().FullName}, deadlineTicks={panel._dateTime.Ticks}, remainingTicks={panel._dateTime.Ticks - NativeDate.UtcNow.Ticks}");
        var activeClock = current.GameTimer;
        foreach (var scenario in UnityEngine.Object.FindObjectsOfType<EndByTimerScenario>(true))
        {
            var expiryClock = scenario._timer;
            if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[Probe] expiryClockShared={expiryClock != null && activeClock != null && expiryClock.Pointer == activeClock.Pointer}, expiryElapsed={expiryClock?.PastTime}, expiryChecksBlocked={ExpiryPausePatch.Blocked}");
        }
        var world = UnityEngine.Object.FindObjectOfType<GameWorld>();
        var health = world?.MainPlayer?.HealthController;
        if (health != null)
            if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[Probe] health={health.GetBodyPartHealth(EBodyPart.Common, false).Current:F4}, energy={health.Energy.Current:F4}, hydration={health.Hydration.Current:F4}, blockedHealthUpdates={HealthPausePatch.Blocked}");
        if (health != null)
        {
            var seen = new HashSet<IntPtr>();
            foreach (var part in new[] { EBodyPart.Common, EBodyPart.Head, EBodyPart.Chest, EBodyPart.Stomach, EBodyPart.LeftArm, EBodyPart.RightArm, EBodyPart.LeftLeg, EBodyPart.RightLeg })
            {
                var effects = health.GetAllEffects(part);
                if (effects == null) continue;
                foreach (var effect in effects)
                    if (effect != null && seen.Add(effect.Pointer))
                        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[EffectProbe] type={effect.Type.FullName}, part={effect.BodyPart}, state={effect.State}, stateSecondsLeft={effect.CurStateTimeLeft:F4}, secondsLeft={effect.TimeLeft:F4}, strength={effect.CurrentStrength:F4}");
            }
            if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[EffectProbe] uniqueEffects={seen.Count}");
        }
        var clock = current.GameTimer;
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[Probe] inRaid={current.InRaid}, status={current.Status}, local={current.TryCast<LocalGame>() != null}, scale={Time.timeScale}, paused={paused}, elapsed={clock?.PastTime}");
        if (clock != null)
            if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[Probe] startPresent={clock._start?.HasValue}, endPresent={clock._escape?.HasValue}, startTicks={clock._start?.Value.Ticks}, endTicks={clock._escape?.Value.Ticks}");
    }

    private void SyncPauseAudio()
    {
        if (!paused || !Plugin.MuteWhilePaused.Value)
        {
            RestorePauseAudio();
            return;
        }
        if (audioFailed) return;
        try
        {
            if (!ownsAudioMute)
            {
                previousListenerVolume = AudioListener.volume;
                // Record ownership before the write so cleanup can recover
                // even if a native property setter throws after applying it.
                ownsAudioMute = true;
                Plugin.Diagnostics.LogInfo($"[PauseAudio] Muting game listener; saved volume={previousListenerVolume:F3}.");
            }
            AudioListener.volume = 0f;
        }
        catch (Exception ex)
        {
            audioFailed = true;
            RestorePauseAudio();
            Plugin.Diagnostics.LogError($"[PauseAudio] Optional muting disabled after error: {ex}");
        }
    }

    private void RestorePauseAudio()
    {
        if (!ownsAudioMute) return;
        try
        {
            AudioListener.volume = previousListenerVolume;
            ownsAudioMute = false;
            Plugin.Diagnostics.LogInfo($"[PauseAudio] Restored game listener volume={previousListenerVolume:F3}.");
        }
        catch (Exception ex)
        {
            // Leave ownership set so the next update/cleanup retries. Never
            // allow an optional audio failure to interrupt simulation cleanup.
            audioFailed = true;
            Plugin.Diagnostics.LogError($"[PauseAudio] Volume restore failed: {ex}");
        }
    }

    private static Rect BannerRect(float requestedWidth, float requestedHeight)
    {
        var screenWidth = Math.Max(1f, Screen.width);
        var screenHeight = Math.Max(1f, Screen.height);
        var width = Math.Min(requestedWidth, screenWidth);
        var height = Math.Min(requestedHeight, screenHeight);
        var x = (screenWidth - width) / 2f;
        var y = Plugin.BannerPosition.Value switch
        {
            PauseBannerPosition.Center => (screenHeight - height) / 2f,
            PauseBannerPosition.BottomCenter => screenHeight - height - 35f,
            PauseBannerPosition.Custom => screenHeight * SafePercent(Plugin.BannerVertical.Value) - height / 2f,
            _ => 35f
        };
        if (Plugin.BannerPosition.Value == PauseBannerPosition.Custom)
            x = screenWidth * SafePercent(Plugin.BannerHorizontal.Value) - width / 2f;
        return new Rect(Math.Clamp(x, 0f, screenWidth - width), Math.Clamp(y, 0f, screenHeight - height), width, height);
    }

    private static float SafePercent(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 100f) / 100f : 0.5f;

    private bool overlayFailed;
    public void OnGUI()
    {
        if (overlayFailed) return;
        try
        {
            if (Time.realtimeSinceStartup < airdropTestNoticeUntil)
                GUI.Box(new Rect((Screen.width - 650) / 2f, 125, 650, 55), airdropTestNotice);
            if (pausePending)
                GUI.Box(BannerRect(420, 80), $"PAUSE PENDING - finishing examination\nGameplay is still running\n{Plugin.PauseKey.Value} to cancel");
            else if (paused)
                GUI.Box(BannerRect(300, 65), $"PAUSED\n{Plugin.PauseKey.Value} to resume | Preview build");
        }
        catch (Exception ex)
        {
            overlayFailed = true;
            Plugin.Diagnostics.LogError($"[Overlay] Disabled after drawing error; Pause hotkey still works: {ex}");
        }
    }

    public void OnDestroy()
    {
        try
        {
            if (paused) Resume("Component destroyed");
            ApplyPendingMotion();
        }
        finally { RestorePauseAudio(); }
    }
}



// Block the transit point's frame update only while this plugin owns a pause.
// Active group transit is explicitly rejected before entering pause.
[HarmonyPatch(typeof(TransitPoint), nameof(TransitPoint.Update))]
internal static class TransitUpdatePatch
{
    [HarmonyPrefix]
    private static bool Prefix() => !RaidProbe.IsPaused;
}

// Skip time-driven survival updates for all active health controllers during
// this local pause. Do not change damage amounts or replenish survival values.
[HarmonyPatch(typeof(ActiveHealthController), nameof(ActiveHealthController.ManualUpdate))]
internal static class HealthPausePatch
{
    internal static long Blocked;
    [HarmonyPrefix]
    private static bool Prefix()
    {
        if (!RaidProbe.IsPaused) return true;
        Blocked++;
        return false;
    }
}

[HarmonyPatch(typeof(ActiveHealthController), nameof(ActiveHealthController.ManualEffectUpdate))]
internal static class EffectPausePatch
{
    [HarmonyPrefix]
    private static bool Prefix() => !RaidProbe.IsPaused;
}

[HarmonyPatch(typeof(PlayerHealthController), nameof(PlayerHealthController.ManualEffectUpdate))]
internal static class PlayerEffectPausePatch
{
    [HarmonyPrefix]
    private static bool Prefix() => !RaidProbe.IsPaused;
}

[HarmonyPatch(typeof(EndByTimerScenario), nameof(EndByTimerScenario.Update))]
internal static class ExpiryPausePatch
{
    internal static long Blocked;
    [HarmonyPrefix]
    private static bool Prefix()
    {
        if (!RaidProbe.IsPaused) return true;
        Blocked++;
        return false;
    }
}






// The door coroutine keeps being advanced while Unity deltaTime is zero.
// Yield another frame without executing its animation/step-limit logic.
// Do not finish, cancel or recreate the enumerator; resume its saved state.
[HarmonyPatch(typeof(WorldInteractiveObject._SmoothDoorOpenCoroutine_d__168), nameof(WorldInteractiveObject._SmoothDoorOpenCoroutine_d__168.MoveNext))]
internal static class DoorAnimationPausePatch
{
    internal static long Blocked;
    [HarmonyPrefix]
    private static bool Prefix(WorldInteractiveObject._SmoothDoorOpenCoroutine_d__168 __instance, ref bool __result)
    {
        if (!RaidProbe.IsPaused) return true;
        Blocked++;
        __instance.__2__current = null!;
        __result = true;
        return false;
    }
}

// Keep UI selection/drag state intact, but stop dispatch of mouse and
// keyboard events to inventory controls while the plugin owns a pause.
// F9 is read independently in RaidProbe.Update and remains available.
[HarmonyPatch(typeof(EventSystem), "Update")]
internal static class InventoryInputPausePatch
{
    internal static long Blocked;
    [HarmonyPrefix]
    private static bool Prefix()
    {
        if (!RaidProbe.IsPaused) return true;
        Blocked++;
        return false;
    }
}

[HarmonyPatch(typeof(PlayerSearchController), nameof(PlayerSearchController.SearchContents))]
internal static class NewSearchPausePatch
{
    [HarmonyPrefix]
    private static bool Prefix() => !RaidProbe.IsPaused;
}


[HarmonyPatch(typeof(Throwable), nameof(Throwable.Update))]
internal static class ThrowableUpdatePausePatch
{
    [HarmonyPrefix]
    private static bool Prefix(Throwable __instance)
    {
        if (!RaidProbe.IsPaused) return true;
        RaidProbe.FreezeThrowable(__instance);
        return false;
    }
}

[HarmonyPatch(typeof(Throwable), nameof(Throwable.FixedUpdate))]
internal static class ThrowableFixedUpdatePausePatch
{
    [HarmonyPrefix]
    private static bool Prefix(Throwable __instance)
    {
        if (!RaidProbe.IsPaused) return true;
        RaidProbe.FreezeThrowable(__instance);
        return false;
    }
}

// Observe the native task without changing its callbacks, awaiter or completion.
[HarmonyPatch]
internal static class ExaminationTracker
{
    private static readonly List<Il2CppSystem.Threading.Tasks.Task> tasks = new();
    private static System.Reflection.MethodBase TargetMethod() =>
        typeof(EFT.InventoryLogic.ItemController).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
        .Single(m => m.Name == "RunOperation" && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(ExamineOperation));
    [HarmonyPostfix]
    private static void Postfix(Il2CppSystem.Threading.Tasks.Task __result)
    {
        if (__result == null || __result.IsCompleted) return;
        lock (tasks) tasks.Add(__result);
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo("[ExaminePause] Tracking native examination task.");
    }
    internal static bool Busy
    {
        get
        {
            lock (tasks)
            {
                tasks.RemoveAll(t => t == null || t.IsCompleted);
                return tasks.Count > 0;
            }
        }
    }
}

// Diagnostic only: six samples per throwable, reset after resume.
[HarmonyPatch(typeof(Throwable), nameof(Throwable.Update))]
internal static class GrenadeMotionTrace
{
    private sealed record Sample(int Count, double Time, Vector3 Position);
    private static readonly Dictionary<IntPtr, Sample> samples = new();
    internal static void Reset(Throwable source)
    {
        if (source != null) samples.Remove(source.Pointer);
    }
    [HarmonyPostfix]
    private static void Postfix(Throwable __instance)
    {
        if (!Plugin.EnableDiagnostics.Value || RaidProbe.IsPaused || __instance == null || !__instance.gameObject.activeInHierarchy) return;
        var body = __instance.Rigidbody;
        if (body == null) return;
        var now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        samples.TryGetValue(__instance.Pointer, out var last);
        if (last != null && (last.Count >= 6 || now - last.Time < 0.1)) return;
        var measured = last == null ? -1 : Vector3.Distance(body.position, last.Position) / (now - last.Time);
        if (Plugin.EnableDiagnostics.Value) Plugin.Diagnostics.LogInfo($"[GrenadeMotion] SAMPLE id={__instance.Id}, n={(last?.Count ?? 0)}, speed={body.linearVelocity.magnitude:F4}, storedSpeed={__instance.Velocity.magnitude:F4}, measuredSpeed={measured:F4}, scale={Time.timeScale}, delta={Time.deltaTime:F6}, unscaledDelta={Time.unscaledDeltaTime:F6}, fixedDelta={Time.fixedDeltaTime:F8}, fixedUnscaledDelta={Time.fixedUnscaledDeltaTime:F8}, smoothDelta={Time.smoothDeltaTime:F8}, maximumDelta={Time.maximumDeltaTime:F6}, gameTime={Time.timeAsDouble:F6}, fixedTime={Time.fixedTimeAsDouble:F6}, kinematic={body.isKinematic}, netData={__instance.HasNetData}, interpolation={__instance._interpolatorInitialized}");
        if (samples.Count > 128) samples.Clear();
        samples[__instance.Pointer] = new Sample((last?.Count ?? 0) + 1, now, body.position);
    }
}





[HarmonyPatch(typeof(Grenade), nameof(Grenade.LateUpdate))]
internal static class GrenadeLateUpdatePausePatch
{
    internal static long Blocked;
    [HarmonyPrefix]
    private static bool Prefix(Grenade __instance)
    {
        if (!RaidProbe.IsPaused) return true;
        RaidProbe.FreezeThrowable(__instance);
        Blocked++;
        return false;
    }
}

// Native inspection confirmed Update/SmoothSimulate feed a MovingAverage
// whose result is passed to Physics.Simulate. Do not accumulate paused samples.
[HarmonyPatch]
internal static class PhysicsSimulationPausePatch
{
    internal static long Blocked;
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        foreach (var name in new[] { "Update", "FixedUpdate", "SmoothSimulate", "Simulate", "QualityControlUpdate" })
            yield return typeof(PhysicsExtensions.Simulation).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Single(m => m.Name == name);
    }
    [HarmonyPrefix]
    private static bool Prefix()
    {
        if (!RaidProbe.IsPaused) return true;
        Blocked++;
        return false;
    }
}







