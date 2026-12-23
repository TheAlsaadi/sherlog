# ADR 0019: Undo records are small protected files, checked before use

- **Status:** Accepted (approved by the owner with PR #65, 2026-12-23)
- **Date:** 2026-12-23
- **Changes:** ADR 0001 and plan.md Phase 2A (undo records in SQLite)

## Context

An undo record tells an admin program what to write. Whoever can edit it can steer that program. The plan stored records
in SQLite, which would put a large native library inside the admin helper.

## Decision

- **One JSON file per fix**, named by a random ID. The change timeline (2B) can still use SQLite.
- **Two places:** `C:\ProgramData\Sherlog\undo` for PC-wide fixes, where only admins and SYSTEM can write and users can
  read; and the person's own `AppData\Local\Sherlog\undo` for their own settings. The helper never opens the second.
- **Written first.** The record is on disk before `Apply` starts. Its state goes from `started` to `applied`, then
  `verified`, `failed` or `undone`.
- **Data, not instructions.** It names a known recipe, fix and action, plus that action's old and new values. It never
  holds a path or a command for the helper to follow.
- **Checked like a new request.** Undo refuses unknown fields, unknown fixes and values the action wouldn't have written,
  and stops if the PC is no longer in the state Sherlog left.
- **The folder is checked every time:** right owner, right access list, not a link. The list also has a read-only rule for
  "owner rights", because Windows otherwise lets a file's owner change who may edit it. If not, the helper stops.
- **Restore points** are tried only when a fix has no exact undo. In the first release that is the Windows file repair.

## Consequences

- No signature on records. Someone who can write to the folder is already admin, and could sign a fake too.
- The plan wanted a restore point before every moderate fix. Turning off a startup app no longer makes one: its undo is
  exact, a restore point is slow, and it could use up the only one Windows allows in 24 hours.
- Records are kept after uninstall and aren't deleted by age, since they are the only way back.
