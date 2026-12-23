# ADR 0020: Approved actions for the first release

- **Status:** Proposed. The `rollback_driver` part is accepted (owner decision, 2026-12-23).
- **Date:** 2026-12-23
- **Changes:** plan.md Appendix C

## Decision

After checking all nine actions ([approved-actions.md](../approved-actions.md)):

- **Build six:** `show_guidance`, `open_settings_page`, `open_url`, `verify_game_files`, `disable_startup_entry` and
  `run_system_check`.
- **Remove `rollback_driver`.** Recipes show steps instead. Undo isn't reliable, and it can't be tested without a real
  graphics card.
- **Postpone `end_process`** to Phase 3 and raise it to Moderate, because unsaved work can't be brought back.
- **Postpone `set_allowlisted_setting`** until a recipe needs a particular setting.
- **The recipe schema allows only the six**, with typed parameters for each.

Only two actions change the PC: turning off a startup app, and Windows' own file repair.

## Consequences

- No recipe uses the two postponed actions, so nothing is lost today.
- Ten recipes change from an automatic rollback to a guide.
- No recipe turns off a startup app yet. It's still built now: its undo is exact, so it proves the engine, and phases 2B
  and 2C need it.
- Graphics driver problems, the most common gaming crash, stay a guided fix. That is the biggest gap against the "99%
  automated" goal. The way back to automating it is written in approved-actions.md.
