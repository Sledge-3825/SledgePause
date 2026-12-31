# Changes

## 0.9.18
- Add configurable TopCenter, Center, BottomCenter and Custom banner placement, including pending-pause banners and screen-bound clamping.
- Preserve top-center placement by default.
- Add optional game-listener muting during pause, off by default, with captured-volume restoration on resume/cleanup.
- Support live placement and mute-setting changes while paused.
- Add UnityEngine.AudioModule as a local compile reference only; no game dependencies redistributed.
- Requests from Ptozzo (placement) and cb12312 (optional muting).
- User reported banner positioning, muting, live toggling and resume restoration passed; log confirms 1.000 listener-volume restoration on resume and component destruction. See TESTING.md for limitations.


## 0.9.17
- Pause the local airdrop scheduler using its native timer pause API, preserving pending drop deadlines.
- Guard client/server plane and crate updates during pause.
- Resolve the separate local server scheduler on ClientSynchronizableObjectLogicProcessor.
- Add a separately enabled, off-by-default Ctrl+Alt+F5 airdrop test request.
- Airdrop tests passed on SPT 5.0.1; see TESTING.md for measured timer readings and coverage.
- Short sleep/wake tests passed, including crossing a shortened raid deadline. No sleep-specific fix is claimed; the original long/repeated-sleep MIA report remains unresolved.
- Thanks to richard_blonski for reporting the airdrop and sleep issues.
- Private candidates 0.9.14-0.9.16 were not public releases.


## 0.9.13
- Fix day/night time jumping forward after a pause by holding raid/sky world-time calculations and rebasing their real-time origins before resume.
- Preserve the existing time factors and calendar configuration.
- Add clock capture and resume-drift logging.
- User reported visual success; retained log shows completed pauses of 15,993.70 and 30.90 seconds, world-time progression between pauses, and no Error/Fatal entries.
- Existing native physics inlining warnings remain; broader regression testing is limited.
- Thanks to Dukekr for reporting the day/night issue.

## 0.9.12
- Gate detailed Info logs and grenade sampling behind Enable diagnostics.
- Preserve normal pause/resume, refusal, error and developer-action feedback.
- Retain 0.9.11 physics/door/health/UI/search/throwable patch targets and logic.
- Document settings, manual tests, native inlining warnings and limitations.
- Include explicit ChatGPT collaboration attribution and editable source.

## 0.9.11
- Protect nested physics simulation updates and preserve pre-pause physics
  averaging state. Flashbang resumed-flight test and other reported throwable
  checks passed after earlier velocity-focused candidates failed.

Earlier previews added clocks, health/effect guards, AI/simulation freeze,
door coroutine handling, search/ammo cancellation, UI blocking, examination
pending mode, configurable keybinding and disabled-by-default test controls.




