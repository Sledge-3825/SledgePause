# Sledge Pause 0.9.12 Preview

Initial public preview for SPT 5.0.0 / EFT 1.3.5.1.48982 only.

F9 pauses/resumes a local solo raid. Includes the PAUSED banner, raid-clock
compensation, survival/effect handling, UI blocking, search/ammo cancellation,
door handling and the tested throwable physics-average fix. Configurable key;
diagnostics and gameplay-altering test shortcuts are disabled by default.

Download SledgePause-0.9.12-preview.zip. With SPT closed, merge BepInEx into
the SPT game folder and replace the old DLL. Keep one installed copy.

Known limits: preview, limited manual tests; searches and packing/unpacking
require manual restart; examination finishes before pending pause begins;
active transit groups may prevent pause; post-raid timestamps remain unadjusted;
native physics inlining warnings remain documented. See README and TESTING.
Other SPT versions, Fika/multiplayer and retail Tarkov are unsupported.

MIT licensed. Sledge directed and tested the project. ChatGPT wrote and revised
the code and assisted debugging. Attribution and known limits are in README.md.
