# Validation record

These are limited manual observations on the local SPT 5.0.0 build, not an
exhaustive automated test suite or an AFK-safety guarantee.

| Area | Evidence |
| --- | --- |
| Movement/main/transit countdowns | User observed freeze and normal resume. |
| Health/energy/hydration | Logged unchanged non-full values across ~241-second pause. |
| Light bleeding | HP unchanged during pause; user bandaged successfully after resume. Post-resume bleeding-rate coverage limited. |
| Timed healing | HP 375.7209 and 57.639 seconds remaining held through 89.49-second pause; normal healing/duration progression afterward. |
| Timeout | 94.5-second pause crossed original deadline; user confirmed normal timeout after remaining ~minute elapsed after resume. |
| AI | Observed encounter froze; enemy killed player after unpause. Broad AI coverage incomplete. |
| Doors | Mid-swing pause/resume worked with coroutine guard; skipped-advance counters exercised without prior curve error in observed test. |
| Searches/transfers | User reported active search cancellation and inventory blocking worked; manually restart remaining search. |
| Magazine packing/unpacking | User reported cancellation worked. Not a proof covering every ammo transaction or count edge case. |
| Extractions/transits | User reported passes during long test; exact vehicle/transit variants not recorded. Active group-countdown refusal remains. |
| Other gameplay | User reports eating/drinking, checking magazines, car doors/trunks, Alt-Tab, weapon reloads and medical-item tests passed. Individual variants not exhaustively recorded. |
| Examination | User reports pending-pause workaround worked. Log confirmed version loaded but did not independently capture the entire sequence in that check. |
| Flashbang flight | 0.9.11: average 0.015257051 preserved through 57.56-second pause; movement returned to ~13-15 units/sec; zero negative simulation warnings in checked log. |
| Other throwables | User reports passes; exact types/conditions not recorded. |
| Normal-play session | User reported long test without noticed issues on an earlier build; not repeated yet on the latest cleanup. |

## 0.9.12 checks

- Build succeeded with zero compiler warnings/errors.
- Patch attributes and physics target-method list match 0.9.11.
- Diagnostic sample execution and verbose Info logging are gated by config.
- Pause/resume messages and error/refusal logging retained.
- User reported the original 0.9.12 cleanup smoke test looked good.
- Public package retains identical Plugin.cs; release metadata and path-free build settings differ.

Runtime inlining warnings remain distinct from compiler warnings. They are
acknowledged in README.md and deliberately not suppressed.


## 0.9.13 world-time regression
- User reported that the lighting fix appeared to work.
- Retained local log loads 0.9.13 and captures one distinct raid/sky clock.
- Completed pause/resume cycles: 15,993.70 seconds (about 4h26m34s) and 30.90 seconds.
- Internal capture-to-resume drift: 0.000 and 0.007 game seconds. Capture log timestamps are emitted slightly after the internal snapshot, so they differ by less than a game second from resume timestamps.
- World date advanced between pauses; no Error/Fatal log entries in that session.
- A third pause was entered before session end, with no recorded resume. This is not evidence of quit-cleanup success.
- Existing native physics inlining warnings remain. A separate-raid lifecycle check and exhaustive gameplay/mod compatibility regressions were not performed for this change.


## 0.9.17 airdrop regression (SPT 5.0.1)
- User reported pending airdrop, plane-in-flight and crate-descent pause/resume tests passed, repeatedly; landed crate remained searchable.
- Test helper queued one request through the native accepted-flare handler (not a real inventory flare/projectile activation).
- Log confirms separate client and local server managers; local scheduler enabled, initialized and running.
- Five completed pause/resume durations: 155.78, 19.57, 33.45, 1.15 and 31.29 seconds.
- Scheduler captured/held/resumed: 37.929/37.929/37.929, 84.056/84.056/84.056, 102.047/102.047/102.047, 105.919/105.919/105.920 and 112.424/112.424/112.424 seconds.
- Guard counts show pending scheduler updates blocked, then plane updates blocked, then plane and crate updates blocked together.
- No airdrop-specific Error entries or airdrop inlining warnings in the inspected session. Existing physics inlining warnings remain.
- One Unity UtilityOperationEvent error for an MR-153 occurred during pause. Cause/relationship to this mod is unconfirmed; do not describe this session as error-free.
- Natural random-drop and real inventory red-flare activation were not separately verified in this change; neither were all maps, asynchronous spawn-completion timing, existing audio/particles, or every lifecycle scenario.

## 0.9.17 reported Windows sleep/wake tests
- User followed a short sleep/wake test and reported the displayed countdown held and normal active gameplay after resume, with no immediate MIA.
- Log records a 417.27-second total pause with unchanged scheduler timer and zero internal world-time drift. Total pause duration includes time awake around sleep; logs do not measure sleep duration separately.
- Accelerated expiry test: helper shortened the raid to about 90 seconds, then the pause lasted 465.36 seconds. User reported normal behavior on resume. No Error/Fatal entries in that session.
- These are limited, user-reported sleep tests supported by pause logs, not a complete operating-system power-state trace. Repeated sleep/wake over roughly two hours, hibernation, other hardware and server-disconnect cases remain unverified.
- No sleep-specific code change was made. The original community MIA report was not reproduced and remains unresolved.

## 0.9.18 banner/audio checks
- Compiles against the matching installed libraries with zero compiler warnings/errors; Plugin.cs is identical to the user-tested candidate.
- User reported banner positioning and optional muting worked, then confirmed live toggling while paused and sound restoration on resume.
- Saved configuration showed Center positioning. Every custom coordinate, pending-pause placement, resolution change and banner preset was not individually evidenced; do not infer exhaustive coverage from the reported pass.
- Log shows saved listener volume 1.000, restoration to 1.000 during live toggling, re-muting, restoration before normal resumes (107.42 and 2.16-second pauses), and restoration on Component destroyed (16.71-second pause).
- No PauseAudio or Overlay error entries in the inspected session. Existing native physics inlining warnings remain.
- Following browser-process termination/game shutdown, Unity recorded player-destruction animation/voice NullReference errors. Relationship to the mod is unconfirmed; this session is not described as error-free. Component-destruction resume and audio restoration were recorded after those entries.
- Muting is off by default. A prior zero/non-default listener volume, cross-mod audio behavior, pending-pause audio, other power/exit/error paths and exhaustive earlier gameplay regressions were not separately verified for this change.
- The code changes only the game process's Unity listener volume; it does not access system/other-app volume. Runtime audio tests are user reports, not captured audio recordings.
