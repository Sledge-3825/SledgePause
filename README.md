# Sledge Pause 0.9.18 - Preview

A local solo pause plugin for **SPT 5.0.1 / EFT 1.3.5.1.48982** (current release tested on SPT 5.0.1; earlier releases tested on 5.0.0).
Other game versions and multiplayer/Fika are unsupported. Never install into
retail Tarkov. Keep profile backups while testing this preview.

Banner positioning and optional pause muting passed the reported in-game checks. See TESTING.md for the evidence and remaining limits.

## Install or update

1. Download `SledgePause-0.9.18-preview.zip` from [Releases](https://github.com/Sledge-3825/SledgePause/releases), then close SPT (game, launcher and server).
2. Merge the package's `BepInEx` folder into the SPT game folder.
3. Replace `BepInEx/plugins/SledgePause/SledgePause.dll` when prompted.
4. Keep only one installed copy. Source code is available in this repository; the install ZIP contains the plugin and documentation.

## Use

Press **F9** in a running local solo raid to pause. Press it again to resume.
The banner shows `PAUSED` only after the pause is active.

If item examination is running, the banner shows `PAUSE PENDING` until it
finishes, then pauses automatically. **Gameplay continues during pending.**
Press F9 again to cancel a pending request.

Container searches and magazine packing/unpacking are cancelled on pause;
manually restart them after resume. Already revealed items stay known, but
partial progress on the current search item may reset.

An active transit-group countdown may prevent pausing. Refusal reasons are
written to `BepInEx/LogOutput.log`. Check the banner before stepping away.

## Settings

Open SPT's configuration manager with its configured key (F12 on the test installation; the manager default is F1). Alternatively, edit
`BepInEx/config/com.sledge.pause.cfg` with the game closed.

| Section | Setting | Default |
| --- | --- | --- |
| Controls | Pause key | F9 |
| Development | Enable diagnostics | false |
| Development | Enable test shortcuts | false |
| Development | Enable airdrop test shortcut | false |

Diagnostics enables F10 snapshots and detailed grenade, physics and effect
readings. Normal logging keeps pause/resume, warnings and errors.

Keep test shortcuts OFF outside disposable test profiles. When explicitly
enabled, Left Ctrl + Left Alt + F6 requests timed healing, F7 applies a light
bleed, and F8 shortens the current raid to about 90 seconds. A separate airdrop test option enables Left Ctrl + Left Alt + F5 to request one real airdrop per raid without consuming a flare. It uses the accepted-flare scheduler path; it does not add an inventory item. These change gameplay and are disabled by default.

## Banner and audio settings (0.9.18 candidate)

Open your configured mod-settings key (F12 on the test installation), then Sledge Pause.

- Display > Pause banner position: TopCenter (existing default), Center, BottomCenter, or Custom.
- Custom horizontal/vertical percent: choose the banner's center in screen percentages, 0-100; defaults 50/50. Used only in Custom mode. Banners are clamped inside screen bounds, including after a resolution change.
- The position applies to both PAUSED and PAUSE PENDING. Changes apply immediately.
- Audio > Mute audio while paused: false by default. When enabled, sets this game's Unity AudioListener volume to zero during PAUSED, restores the saved listener volume on resume, and supports toggling on/off while paused. It does not mute PAUSE PENDING, change Windows volume, or control audio in other applications.
- Muting silences audio; it does not suspend sound playback timelines or separately pause DSP effects. A crash or forced process kill cannot run cleanup, although the setting changes are limited to the current game process.
- Resume, component destruction, raid-end detection, and pause-error cleanup attempt to restore the captured listener volume. Cross-mod audio compatibility and every raid-end/error path need runtime testing.

## What pauses

The plugin combines simulation-time control, health/effect guards, inventory
process cancellation, UI input blocking, door/throwable guards and raid-clock
compensation. Version 0.9.13 also holds raid/sky world time and excludes paused wall time on resume, fixing day/night catch-up. It protects Tarkov's separate physics-time moving average so
throwables can resume normal flight. See TESTING.md for the evidence and limits.

Version 0.9.17 also pauses the local airdrop scheduling timer and guards plane/crate updates. Pending-drop, in-flight plane and descending-crate tests passed on the test installation, and the landed crate remained searchable after resume.

## Known limitations

- PC sleep/wake: short tests passed, including a pause longer than a shortened raid's remaining time. A user's repeated-sleep/roughly-two-hour MIA report has not been reproduced or resolved. Do not treat these tests as a guarantee for every sleep/hibernate/power configuration.
- Shutdown in the 0.9.18 test session logged player-destruction/voice/animation errors; their relationship to the mod is unconfirmed. Audio restoration was recorded during component destruction.
- One weapon UtilityOperationEvent error occurred in the airdrop test session; its relationship to pause is unconfirmed.
- Post-raid/event timestamps can include paused wall time and are unadjusted.
- Examination completes before pause begins; it is not suspended midway.
- Searches and packing/unpacking require manual restart.
- Native inlining warnings remain for several physics patch targets. Some
  calls execute copied code in their callers. The patched Simulation.Update
  path and restored average passed the observed throwable tests, but this
  does not establish complete coverage. Warnings are not hidden.
- Broader mod/map compatibility, special scripts/objects, in-flight bullets,
  environmental damage, all extraction/transit scenarios, death/quit recovery
  and long-term repeated-raid behaviour are not comprehensively verified.
- If a freeze/resume fails, exit the test raid and retain LogOutput.log.

## Remove

With SPT closed, remove `BepInEx/plugins/SledgePause`. The optional config may
also be removed. Installing the plugin does not edit profile files; gameplay
and deliberately enabled development shortcuts can affect the current raid.

## Source and attribution

Sledge directed requirements, performed in-game testing, reported bugs and
guided revisions. ChatGPT wrote and revised the code and assisted debugging.
AI assistance is disclosed here intentionally.

Build from this repository root with .NET 10 SDK and the matching initialized local SPT installation. Build and package with:

    .\build.ps1 -GameDir "C:\path\to\SPT"

Or compile manually:

    dotnet restore --configfile NuGet.Config
    dotnet build -c Release -p:GameDir="C:\path\to\SPT"

Game/loader dependencies are referenced locally and are not redistributed.
Licensed under the [MIT License](LICENSE). This covers the original mod code, not game or third-party dependencies.

## Bug reports

Open an issue with your game/mod versions, map, reproduction steps, expected/actual behaviour and relevant log excerpts. Review logs for personal details before sharing. Do not upload profiles, credentials or game binaries.





