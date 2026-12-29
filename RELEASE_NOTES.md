# Sledge Pause 0.9.17 Preview — Airdrop fix

Fixes airdrop scheduling and plane/crate movement continuing during pause. The local airdrop timer now pauses without discarding its pending deadlines; both client and local server motion paths are guarded.

Tested on **SPT 5.0.1 / EFT 1.3.5.1.48982**. Pending-drop, plane-in-flight and descending-crate tests passed across repeated pauses, and the landed crate remained searchable. Thanks to **richard_blonski** for reporting the issue.

Short Windows sleep/wake tests also passed, including pausing beyond a shortened raid deadline. **The original repeated-sleep/roughly-two-hour MIA report remains unresolved; this release does not claim a sleep-specific fix.**

## Install/update
1. Close SPT.
2. Download **SledgePause-0.9.17-preview.zip** below (not GitHub's automatic source archives).
3. Merge **BepInEx** into your SPT folder and replace the old DLL. Keep one installed copy.
4. Press **F9** in a running local solo raid to pause/resume.

All development controls are **off by default**. Existing users should turn off any controls enabled for testing. The separately enabled airdrop helper is Ctrl+Alt+F5 and creates a real airdrop request without consuming a flare; use only on disposable test profiles.

Preview release. Fika/multiplayer and retail Tarkov are unsupported. Searches and packing require manual restart; examination finishes before pending pause begins; active transit groups may prevent pausing; post-raid timestamps remain unadjusted. Native physics inlining warnings remain. One weapon-animation UtilityOperationEvent error occurred during the airdrop test; its cause is unconfirmed. See README.md and TESTING.md for coverage and limits.

MIT licensed. Sledge directed requirements and performed in-game tests. ChatGPT wrote/revised code and assisted debugging.
