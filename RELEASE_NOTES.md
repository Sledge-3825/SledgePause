# Sledge Pause 0.9.13 Preview

Fixes the reported day/night cycle jump after resuming a paused solo raid.

The mod now holds the raid/sky world-time clocks while paused and excludes the paused interval before resuming. Existing time factors and calendar settings are preserved.

Thanks to Dukekr for reporting the issue. Sledge reported visual success; the retained test log includes a 4h26m pause and a second 31-second pause, with near-zero measured world-time drift and normal time progression between pauses. No Error/Fatal entries appeared in that session. Existing native physics inlining warnings remain documented.

## Install/update
1. Close SPT.
2. Download **SledgePause-0.9.13-preview.zip** below.
3. Merge its **BepInEx** folder into your SPT installation and replace the old DLL.
4. Keep only one installed copy. Press **F9** in a local solo raid to pause/resume.

**SPT 5.0.0 / EFT 1.3.5.1.48982 only. Preview release; Fika/multiplayer and retail Tarkov are unsupported.** Searches and magazine packing/unpacking require manual restart; examination finishes before pending pause begins; active transit groups may prevent pause; post-raid timestamps remain unadjusted. See README.md and TESTING.md for limits and test coverage.

MIT licensed. Sledge directed requirements and performed in-game testing. ChatGPT wrote/revised code and assisted debugging.
