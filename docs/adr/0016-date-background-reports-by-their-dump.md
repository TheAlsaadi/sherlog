# ADR 0016: Background reports are dated by their dump, and one black screen counts once

- **Status:** Accepted
- **Date:** 2026-12-23

On the dev PC, Sherlog listed 28 background graphics reports as recent. 25 of them shared one minute in November, yet their
dump files were made between July 2025 and November 2026.

Windows logs a queued report again on every retry, here about 350 times each. Sherlog kept the earliest event of each
report. That is only right while the first event is still in the Application log, and this log reached back six weeks.

**Decision**

- A live-kernel report takes its time from the dump's file name (`WATCHDOG-20261018-0954.dmp`) when that is earlier than the
  oldest event left. Otherwise it keeps the event's time. The 90-day window is applied after that, as before.
- A 0x1b8 report within 60 seconds of a 0x1a8 report is the same black screen and is dropped. Windows' graphics kernel
  writes one and the graphics driver the other. A 0x1b8 on its own stays.

**Consequences**

- The dev PC goes from 35 crashes to 13. The 22 that went were 18 reports older than 90 days and 4 second
  copies of a recent black screen.
- ADR 0009 says hiding records is not a fix. These records were wrong: old problems shown as new, or one problem shown
  twice. The Unclear share stays at 100% either way, so this doesn't help the gate.
- File names use the PC's local time. A bundle read on a PC in another time zone can be off by some hours.
