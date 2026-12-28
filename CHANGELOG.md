# Changes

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

