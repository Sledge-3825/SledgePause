# Sledge Pause 0.9.18 Preview - Banner position and optional audio muting

## New settings
- **Display > Pause banner position:** TopCenter, Center, BottomCenter or Custom. Custom horizontal/vertical percentages position the banner within screen bounds. Applies to PAUSED and PAUSE PENDING.
- **Audio > Mute audio while paused:** optional, **off by default**. Mutes the game listener during PAUSED and restores its captured volume when you resume. Can be toggled while paused; does not mute Windows or other apps.

Existing top-center placement remains the default. Open the mod configuration manager using your configured key (F12 on the test installation; its default is F1), then select Sledge Pause.

Thanks to **Ptozzo** for the positioning suggestion and **cb12312** for the audio suggestion.

## Install/update
1. Close SPT.
2. Download **SledgePause-0.9.18-preview.zip** below, rather than GitHub's automatic source archives.
3. Merge **BepInEx** into your SPT folder and replace the previous DLL. Keep one installed copy.
4. Press **F9** in a running local solo raid to pause/resume.

Built against the matching SPT **5.0.1 / EFT 1.3.5.1.48982** installation. User reported positioning, muting, live mute toggles and resume restoration passed. Log confirms captured-volume restoration on normal resume and component destruction. Shutdown also logged player-destruction animation/voice errors of unconfirmed cause; see TESTING.md. Every custom coordinate, resolution change and cross-mod audio scenario has not been tested.

Preview release. Fika/multiplayer and retail Tarkov are unsupported. Existing pause behavior and limitations remain: searches/ammo processes require manual restart; examination completes before pending pause begins; active transit groups may prevent pause; post-raid timestamps remain unadjusted; native physics inlining warnings remain. The original extended/repeated-sleep MIA report is unresolved. Development shortcuts remain off by default.

MIT licensed. Sledge directed the project and tested in-game. ChatGPT wrote/revised code and assisted debugging.
