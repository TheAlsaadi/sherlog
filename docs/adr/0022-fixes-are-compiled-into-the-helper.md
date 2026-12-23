# ADR 0022: The helper's list of fixes is compiled into it

- **Status:** Accepted (approved by the owner with PR #65, 2026-12-23)
- **Date:** 2026-12-23
- **Builds on:** ADR 0002 (recipe IDs from the installed, signed library only)

## Context

The admin helper has to know what `apply <recipe-id> <fix-id>` means. Reading YAML files at run time would need a file
signature scheme, plus a YAML parser and a schema library running with admin rights.

## Decision

- A command checks every recipe and writes the fixes that need admin rights into one small JSON file,
  `src/Sherlog.Fixer/fix-catalog.json`. The file is committed, so a pull request that adds an admin fix shows it, and a
  test fails when the file doesn't match the recipes.
- That file is embedded in `Sherlog.Fixer.exe`, so the program's own code signature covers it.
- The helper has no option to load another list.
- The app and CLI keep reading the YAML recipes to diagnose crashes. A changed YAML file can alter what the person reads,
  never what the helper can do.

## Consequences

- A new admin fix needs a new Sherlog release. Until an online library exists (Phase 4), that is true of all recipes.
- If the app and helper come from different versions, the helper refuses an unknown fix and the app says to update.
- Phase 4's signed online library needs its own ADR and a threat-model update before the helper trusts anything
  downloaded.
