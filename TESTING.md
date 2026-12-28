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

