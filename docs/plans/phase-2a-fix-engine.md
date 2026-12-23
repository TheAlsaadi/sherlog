# Phase 2A: Fix Engine Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Sherlog can turn off a startup app and run Windows' own file repair, with an undo record saved first, and nothing outside the approved list can run.

**Architecture:** `Sherlog.Fixes` holds the typed actions, the undo store and the engine that runs Describe, save, Apply, Verify, Undo. The CLI uses it directly for actions that need no admin rights. `Sherlog.Fixer.exe` uses the same engine with admin rights: it starts through the Windows prompt, does one fix from a list compiled into it, and closes.

**Tech Stack:** C# / .NET 10 (`net10.0-windows`), Native AOT for the helper, `LibraryImport` for Windows calls, xUnit, Windows Sandbox.

**Spec:** [threat model](../threat-model.md), [approved actions](../approved-actions.md), ADRs 0018 to 0023, `plan.md` section 8 (2A).

**Do not start until the owner has approved the threat model** (the pull request that adds this file is merged).

## Global Constraints

- **Never run a fix, the helper or a registry write on the development PC.** Unit tests use fakes. Real changes run only in Windows Sandbox, a VM or a GitHub-hosted runner.
- Every pull request in this plan needs the owner's approval to merge.
- Failing test first. `TreatWarningsAsErrors` stays on.
- `Sherlog.Fixes` and `Sherlog.Fixer` have **no NuGet packages** and build with `IsAotCompatible`.
- The undo record is on disk before `Apply` runs.
- No action takes a command, a script, or a path from a recipe.
- The helper never opens per-user registry keys or folders.
- Never change System Protection, the restore-point frequency key, the Windows prompt or any security setting on a user's PC.
- User-facing text: plain, no scare words, says what will change, how long it takes and whether it can be undone.
- No real user names, PC names or profile paths in fixtures or records.
- No Claude attribution in commits or pull requests.

## Review Focus

1. **Non-English Windows.** `sfc` prints translated text, so results must not come from its wording. → Task 8, `Sfc_result_never_depends_on_output_text`
2. **The person says No at the Windows prompt, or has no admin password.** Nothing changed; one calm line, exit code 1. → Task 11, `Fix_declined_at_windows_prompt_says_nothing_changed`
3. **The same app in several startup lists** (64-bit, 32-bit, this person, everyone). Sherlog refuses rather than guessing. → Task 6, `Describe_refuses_when_two_entries_match`
4. **No switch value yet.** Most entries never had one, so undo has to delete Sherlog's value, not write an "on" value. → Task 6, `Undo_deletes_value_that_did_not_exist_before`
5. **Entry names in Arabic or other scripts, or with quotes.** They must survive the record and display unchanged. → Task 4, `Record_round_trips_unicode_and_quoted_names`

## File map

```
src/Sherlog.Fixes/                    no packages; used by Core, CLI and the helper
  Actions/   FixAction.cs, ActionParser.cs, ActionPolicy.cs, AllowedLinks.cs
  Engine/    IActionHandler.cs, Change.cs, FixEngine.cs, FixLock.cs
  Undo/      UndoRecord.cs, UndoStore.cs, ProtectedFolder.cs
  Startup/   IStartupLists.cs, RegistryStartupLists.cs, StartupHandler.cs, ProtectedPrograms.cs
  Repair/    IImageHealth.cs, DismImageHealth.cs, SfcRunner.cs, RestorePoints.cs, SystemCheckHandler.cs
  Launch/    ILinkOpener.cs, SafeLauncher.cs, SteamGameFinder.cs
  Catalog/   FixCatalog.cs
src/Sherlog.Fixer/                    the admin helper: Program.cs, Request.cs, Hardening.cs, ConfirmWindow.cs, app.manifest, fix-catalog.json
src/Sherlog.Core/Recipes/             typed actions and rules in RecipeLoader; CatalogBuilder.cs
src/Sherlog.Cli/Commands/             FixCommand.cs, HistoryCommand.cs, UndoCommand.cs
library/guides/*.md                   the texts recipes point to
tests/Sherlog.Fixes.Tests/, tests/Sherlog.Fixer.Tests/
sandbox/                              Run-Fixes.ps1, inside/Run-Fixes-Inside.ps1, test-catalog.json
```

---

## Group A: What a fix may contain (PR 1)

### Task 1: Typed actions

**Files:** Create `src/Sherlog.Fixes/Sherlog.Fixes.csproj`, `Actions/FixAction.cs`, `Actions/ActionParser.cs`, `Actions/AllowedLinks.cs`; `tests/Sherlog.Fixes.Tests/Actions/ActionParserTests.cs`. Modify `Sherlog.slnx`, `.github/CODEOWNERS` (add `/src/Sherlog.Fixes/`, `/src/Sherlog.Fixer/`, `/sandbox/`).

**Interfaces — Produces:**
```csharp
namespace Sherlog.Fixes.Actions;
public abstract record FixAction;
public sealed record ShowGuidance(string Guide) : FixAction;
public sealed record OpenSettingsPage(string Page) : FixAction;      // without "ms-settings:"
public sealed record OpenUrl(Uri Url) : FixAction;
public sealed record VerifyGameFiles : FixAction;
public sealed record DisableStartupEntry(string Program) : FixAction; // file name only, e.g. "Example.exe"
public sealed record RunSystemCheck(SystemCheck Check) : FixAction;
public enum SystemCheck { Dism, Sfc }

public static class ActionParser {
  // Throws FormatException with a plain message for anything not exactly allowed.
  public static FixAction Parse(string action, IReadOnlyDictionary<string, string> parameters);
}
public static class AllowedLinks { public static bool IsAllowed(Uri url); public static bool IsAllowedSettingsPage(string page); }
```
The allowed sites are the exact hosts in `library/recipes/` today; the allowed pages are `windowsupdate`, `windowsupdate-optionalupdates` and `appsfeatures`.

- [x] **Step 1:** Write `Parses_each_approved_action` (six cases) and a theory `Refuses` with: action `run_command`, `rollback_driver`, `end_process`, `set_allowlisted_setting`; a missing parameter; an extra parameter; `http://learn.microsoft.com/`; `https://learn.microsoft.com.evil.example/`; `https://user@learn.microsoft.com/`; `https://learn.microsoft.com:8443/`; page `privacy`; program `C:\x\a.exe`; program `*.exe`; program `..\a.exe`; check `chkdsk`.
- [x] **Step 2:** `dotnet test tests/Sherlog.Fixes.Tests` → FAIL (types missing).
- [x] **Step 3:** Implement the types and parser.
- [x] **Step 4:** Same command → PASS.
- [x] **Step 5:** Commit `feat(fixes): typed approved actions`.

### Task 2: Recipe rules

**Files:** Modify `library/schema/recipe.schema.json`, `src/Sherlog.Core/Recipes/Recipe.cs`, `RecipeLoader.cs`, `src/Sherlog.Core/Sherlog.Core.csproj` (reference `Sherlog.Fixes`), `docs/recipe-format.md`, `library/recipes/*.yaml` (the ten with `rollback_driver`). Create `src/Sherlog.Fixes/Actions/ActionPolicy.cs`. Test: `tests/Sherlog.Core.Tests/Recipes/FixRulesTests.cs`.

**Interfaces — Consumes:** Task 1. **Produces:**
```csharp
public sealed record FixSuggestion(string Id, string Risk, string Explain, IReadOnlyList<FixAction> Actions);
public static class ActionPolicy {
  public static bool ChangesThePc(FixAction action);        // true only for DisableStartupEntry
  public static bool AllowedWhenUnclear(FixAction action);  // false only for DisableStartupEntry
  public static string MinimumRisk(FixAction action);       // "moderate" for DisableStartupEntry and RunSystemCheck, else "safe"
}
```
JSON output keeps `actions` as a list of action names, so existing readers don't break.

- [x] **Step 1:** Tests, each loading one synthetic recipe: `Unclear_recipe_with_startup_change_is_rejected`; `Likely_recipe_with_startup_change_loads`; `Unclear_recipe_with_system_check_loads`; `Risk_below_the_action_minimum_is_rejected`; `Unknown_parameter_is_rejected`; `Rollback_driver_is_no_longer_accepted`; `Fix_mixing_admin_and_safe_actions_is_rejected`; and `Every_library_recipe_loads` (0 errors).
- [x] **Step 2:** `dotnet test tests/Sherlog.Core.Tests --filter FixRulesTests` → FAIL.
- [x] **Step 3:** Tighten the schema (only the six actions, one text parameter at most) and check parameters and policy in `RecipeLoader`. *Changed while building: the schema has no branch per action, so the rules live in one place.*
- [x] **Step 4:** In the ten recipes, replace `rollback_driver` with `show_guidance`, `guide: roll-back-graphics-driver`; raise each `version` by 1; the guide itself is written in Task 3. Update `RecipeLoaderTests` and the action table in `docs/recipe-format.md`.
- [x] **Step 5:** `dotnet test` and `dotnet run --project src/Sherlog.Cli -- recipes check` → PASS, `52 recipes OK`.
- [x] **Step 6:** Commit `feat(core): typed fix parameters and the confidence rule`.

### Task 3: Guide texts

**Files:** Create one `library/guides/<guide>.md` for every guide named in recipes. Modify `RecipeLoader.cs`, `src/Sherlog.Cli/Output/TextRenderer.cs`. Test: `tests/Sherlog.Core.Tests/Recipes/GuideTests.cs`.

**Interfaces — Produces:** `public sealed record Guide(string Id, string Title, IReadOnlyList<string> Steps, string Source)`; `GuideLibrary.Load(string folder) : IReadOnlyDictionary<string, Guide>`. Format: a `#` title, numbered steps, and a last line `Source: https://…`.

- [x] **Step 1:** Tests: `Every_guide_named_in_a_recipe_exists`; `Every_guide_is_used`; `Every_guide_has_steps_and_a_source`; `Explain_prints_the_steps_of_the_first_guide`.
- [x] **Step 2:** Run → FAIL, listing the missing guides.
- [x] **Step 3:** Write the guides from the recipes' own sources, at most 8 steps each, then a `design:ux-copy` pass. No guide may tell people to turn off a security feature.
- [x] **Step 4:** Run → PASS. Commit `feat(library): guides for every suggested step`.

---

## Group B: Undo and the engine (PR 2)

### Task 4: Undo records

**Files:** Create `src/Sherlog.Fixes/Engine/Change.cs`, `Undo/UndoRecord.cs`, `UndoStore.cs`, `ProtectedFolder.cs`. Test: `tests/Sherlog.Fixes.Tests/Undo/`.

**Interfaces — Produces:**
```csharp
public abstract record Change;
public sealed record StartupChange(StartupList List, string EntryName, byte[]? OldValue, byte[] NewValue) : Change;
public sealed record RepairChange(SystemCheck Check, string Before, string? After, RestorePointResult RestorePoint) : Change;
public enum StartupList { UserRun, UserFolder, MachineRun, MachineRun32, MachineFolder }
public enum RestorePointResult { None, New, EarlierToday }
public enum RecordState { Started, Applied, Verified, Failed, Undone }
public sealed record UndoRecord(int Format, Guid Id, DateTimeOffset Time, string RecipeId, string FixId, RecordState State, Change Change);

public sealed class UndoStore(string folder, IFolderGuard guard) {
  public void Save(UndoRecord record);              // temp file, flush to disk, rename over
  public UndoRecord Read(Guid id);                  // throws InvalidRecordException
  public IReadOnlyList<UndoRecord> List();          // newest first; unreadable files are skipped and counted
  public int UnreadableCount { get; }
}
public interface IFolderGuard { void EnsureSafe(string folder); }   // throws UnsafeFolderException
public sealed class ProtectedFolder : IFolderGuard { }               // admin store
public sealed class PersonalFolder : IFolderGuard { }                // the person's own store
```
`ProtectedFolder` creates the folder with a protected access list: SYSTEM and Administrators full control, Users read, and a file's owner read only ("owner rights"). For an existing folder it requires an owner of SYSTEM or Administrators, no write access for anyone else, the "owner rights" rule, and no reparse point on `Sherlog` or `Sherlog\undo`. It never repairs. JSON uses source generation and `UnmappedMemberHandling.Disallow`.

- [x] **Step 1:** Store tests in a temp folder with a fake guard: `Record_round_trips_unicode_and_quoted_names` (names `لعبة "تجربة"` and `Ünïcode & Co`); `Unknown_field_is_rejected`; `Unknown_format_is_rejected`; `File_name_must_match_record_id`; `Record_over_64_KB_is_rejected`; `Save_leaves_old_record_when_interrupted_before_rename`; `One_bad_file_does_not_hide_the_others`; `Record_holds_no_command_line`.
- [x] **Step 2:** Guard tests that need no admin rights: `Refuses_folder_owned_by_a_normal_user`; `Refuses_a_junction`; `Expected_access_list_matches` (compares the built security descriptor's SDDL).
- [x] **Step 3:** Run → FAIL. Implement. Run → PASS.
- [x] **Step 4:** Commit `feat(fixes): protected undo records`.

### Task 5: The engine

**Files:** Create `src/Sherlog.Fixes/Engine/IActionHandler.cs`, `FixEngine.cs`, `FixLock.cs`. Test: `tests/Sherlog.Fixes.Tests/Engine/FixEngineTests.cs` with a fake handler that logs calls.

**Interfaces — Consumes:** Task 4. **Produces:**
```csharp
public interface IActionHandler {
  bool Handles(FixAction action);
  bool Handles(Change change);
  Description Describe(FixAction action);        // reads only
  Change Apply(Change planned);                  // returns the change with results filled in
  bool Verify(Change applied);
  bool CanUndo(Change applied);
  bool IsAsLeft(Change applied);                 // is the PC still as Sherlog left it?
  bool IsAsBefore(Change applied);               // is the PC as it was before the change?
  Description DescribeUndo(Change applied);      // what undo would change, for the person to approve
  void Undo(Change applied);
}
public sealed record Description(string? NothingToDo, Change? Planned, string Text, bool CanBeUndone, string Duration);
public enum FixOutcome { Done, NothingToDo, Declined, Refused, FailedAndUndone, FailedNeedsUndo, Busy }
public sealed class FixEngine(IReadOnlyList<IActionHandler> handlers, UndoStore store, Func<Description, bool> confirm, FixLock fixLock, TimeProvider clock) {
  public FixOutcome Apply(string recipeId, string fixId, FixAction action);
  public FixOutcome Undo(Guid id);
}
```
Order: lock, Describe, confirm, Describe again (stop if the plan differs), save `Started`, Apply, save `Applied`, Verify, save `Verified`. If Apply or Verify fails, undo when possible and save the result. `FixLock` opens `lock` in the store folder with `FileShare.None`.

**Changed while building (three additions):**
- `Undo` asks through `confirm` too, using `DescribeUndo`. The first version had no question, so `undo <record-id>` would have skipped the helper's window (T1).
- `IsAsBefore` tells "the fix was cut off before it changed anything" apart from "someone changed it later" (T13, T14). Without it, such a record could never be closed. It also proves an undo worked, instead of trusting that no error means success.
- `Problem` holds the reason for a refusal or failure in plain words, for the helper and the app to show.

`Undone` also covers a fix that went wrong and was put back. `Failed` means the earlier state is not back.

- [x] **Step 1:** Tests: `Record_is_saved_before_apply`; `Declined_changes_nothing_and_saves_nothing`; `State_changed_after_confirm_stops`; `Verify_failure_is_undone_and_recorded`; `Save_failure_means_apply_never_runs`; `Crash_after_each_step_leaves_an_undoable_record` (a theory that throws after every step); `Undo_stops_when_state_is_not_as_left`; `Undo_twice_is_refused`; `Undo_is_refused_for_a_repair`; `Action_without_a_handler_is_refused`; `Second_run_reports_busy`.
- [x] **Step 2:** Run → FAIL. Implement. Run → PASS.
- [x] **Step 3:** Commit `feat(fixes): engine with undo saved before every change`.

---

## Group C: The actions (PR 3)

### Task 6: Turn off a startup app

**Files:** Create `src/Sherlog.Fixes/Startup/*`. Test: `tests/Sherlog.Fixes.Tests/Startup/StartupHandlerTests.cs` with an in-memory `IStartupLists`.

**Interfaces — Produces:**
```csharp
public sealed record StartupEntry(StartupList List, string Name, string ProgramPath, byte[]? Switch);
public interface IStartupLists { IReadOnlyList<StartupEntry> Read(); void WriteSwitch(StartupList list, string name, byte[]? value); }
public sealed class StartupHandler(IStartupLists lists, IReadOnlySet<StartupList> allowed) : IActionHandler { }
```
The switch is the value under `Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\{Run|Run32|StartupFolder}`, in `HKLM` or `HKCU`: 12 bytes, where the lowest bit of the first byte set means off. "Off" is `03` followed by eleven zero bytes. The helper allows only the `Machine*` lists; the CLI only the `User*` lists. `ProtectedPrograms` refuses anything under the Windows folder or the Windows Defender folders, and the process names of the security products already named in `library/recipes/security-*.yaml`.

- [ ] **Step 1:** Tests: `Describe_finds_entry_by_program_name`; `Describe_refuses_when_two_entries_match`; `Already_off_is_nothing_to_do`; `No_entry_is_nothing_to_do`; `Switch_of_unexpected_length_is_refused`; `Security_program_is_refused`; `Windows_program_is_refused`; `Entry_outside_allowed_lists_is_refused`; `Undo_restores_the_exact_old_bytes`; `Undo_deletes_value_that_did_not_exist_before`; `Undo_when_entry_is_gone_says_so`; `Command_line_with_quotes_and_arguments_gives_the_program`.
- [ ] **Step 2:** Run → FAIL. Implement; `RegistryStartupLists` is the only class that touches the registry, and its write tests run only in Task 12. Run → PASS.
- [ ] **Step 3:** Commit `feat(fixes): turn off a startup app, with exact undo`.

### Task 7: Safe actions

**Files:** Create `src/Sherlog.Fixes/Launch/*`. Test: `tests/Sherlog.Fixes.Tests/Launch/`.

**Interfaces — Produces:** `public interface ILinkOpener { bool Open(string link); }`; `SafeLauncher(ILinkOpener opener).Run(FixAction action, string? crashedAppPath) : LaunchResult`; `public enum LaunchResult { Opened, NotOpened, ShowStepsInstead }`; `SteamGameFinder.FindAppId(string appPath) : uint?` (reads `steamapps\appmanifest_*.acf` in the library that holds the app).

- [ ] **Step 1:** Tests: `Settings_page_opens_the_ms_settings_link`; `Url_is_checked_again_before_opening`; `Steam_game_opens_validate_with_its_number`; `Not_a_steam_game_shows_steps_instead`; `Manifest_with_a_text_id_is_ignored`; `Two_manifests_for_one_folder_shows_steps_instead`.
- [ ] **Step 2:** Run → FAIL. Implement. Run → PASS. Commit `feat(fixes): open links, settings and Steam's file check`.

### Task 8: Windows file check and repair

**Files:** Create `src/Sherlog.Fixes/Repair/*`. Test: `tests/Sherlog.Fixes.Tests/Repair/`.

**Interfaces — Produces:**
```csharp
public enum ImageHealth { Healthy, Damaged, NotRepairable, Unknown }
public interface IImageHealth { ImageHealth Check(); ImageHealth Repair(IProgress<int> progress, CancellationToken cancel); }
public sealed class RestorePoints(ISystemRestore api) { public RestorePointResult TryCreate(string description); }
public sealed class SystemCheckHandler(IImageHealth dism, IImageHealth sfc, RestorePoints restore) : IActionHandler { }
```
`DismImageHealth` calls `DismCheckImageHealth` and `DismRestoreImageHealth` in `dismapi.dll`. `SfcRunner` starts `GetSystemDirectory()\sfc.exe` with exactly `/verifyonly` or `/scannow`, no shell, and an environment built from scratch.

The engine calls `Describe` twice, before and after the question. The handler has to reuse the first check's result, or the person waits three minutes twice.

- [ ] **Step 1: Find out how `sfc` reports its result.** In the Sandbox and on a hosted runner, record `sfc`'s exit code for a healthy PC (one Sandbox run gave 0 after 187 seconds), and look for a safe way to make one damaged file. For DISM, a fresh Sandbox already reports "repairable": try the repair there with networking on. Microsoft's page doesn't document exit codes. Write the finding in `docs/approved-actions.md`. If there is no reliable signal, `SfcRunner` returns `Unknown`, Sherlog says "Windows finished its check, but Sherlog can't read the result", and doesn't offer the repair from `sfc` alone.
- [ ] **Step 2:** Tests: `Healthy_offers_no_repair`; `Damaged_asks_before_repairing`; `Unknown_offers_no_repair`; `Repair_is_checked_again`; `Repair_cannot_be_undone`; `Sfc_result_never_depends_on_output_text`; `Sfc_ignores_a_fake_program_on_path`; `Only_two_argument_lists_exist`; `Same_restore_number_means_earlier_today`; `Protection_off_means_none`; `Repair_continues_without_a_restore_point_after_saying_so`; `Dism_repair_says_it_may_use_the_internet`.
- [ ] **Step 3:** Run → FAIL. Implement. Run → PASS. Commit `feat(fixes): Windows file check and repair`.

---

## Group D: The admin helper (PR 4)

### Task 9: The compiled fix list

**Files:** Create `src/Sherlog.Fixes/Catalog/FixCatalog.cs`, `src/Sherlog.Core/Recipes/CatalogBuilder.cs`, `src/Sherlog.Fixer/fix-catalog.json`. Modify `src/Sherlog.Cli/Commands/RecipesCommand.cs` (`recipes catalog --out <file>`). Test: `tests/Sherlog.Core.Tests/Recipes/CatalogBuilderTests.cs`.

**Interfaces — Produces:** `FixCatalog.Parse(ReadOnlySpan<byte> json) : FixCatalog`; `FixCatalog.Find(string recipeId, string fixId) : CatalogFix?`; `public sealed record CatalogFix(string RecipeId, string FixId, string Explain, FixAction Action)`.

- [ ] **Step 1:** Tests: `Holds_only_fixes_that_need_admin_rights`; `Committed_catalog_matches_the_library`; `Output_is_the_same_every_time`; `Unknown_fix_is_null`; `Fix_with_two_admin_actions_is_rejected`.
- [ ] **Step 2:** Run → FAIL. Implement, generate the file. Run → PASS. Commit `feat(fixes): committed list of admin fixes`.

### Task 10: `Sherlog.Fixer.exe`

**Files:** Create `src/Sherlog.Fixer/Sherlog.Fixer.csproj`, `Program.cs`, `Request.cs`, `Hardening.cs`, `ConfirmWindow.cs`, `app.manifest`. Modify `.github/workflows/ci.yml` (AOT publish in the `package` job; artifact `sherlog-fixer-test`). Test: `tests/Sherlog.Fixer.Tests/`.

**Interfaces — Consumes:** Tasks 5, 6, 8, 9. **Produces:** `Request.TryParse(string[] args, out Request? request)` with `ApplyRequest(string RecipeId, string FixId)` and `UndoRequest(Guid Id)`; exit codes `0` done, `1` declined, `2` refused, `3` nothing to do, `4` failed and undone, `5` failed and needs undo, `6` busy.

Manifest: `requireAdministrator`, `uiAccess="false"`, common controls 6. `Hardening.Apply()` is the first line of `Main`: `SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32)`, current folder to System32, `TEMP` and `TMP` to `%SystemRoot%\Temp`. `ConfirmWindow` uses `TaskDialogIndirect` with Cancel as the default button. The catalog path is the MSBuild property `FixCatalogPath`, defaulting to the committed file, so the Sandbox can use a test list. CI fails if a published artifact other than `sherlog-fixer-test` sets it.

- [ ] **Step 1:** Tests: `Only_two_request_forms_parse` (a theory: no arguments, extra arguments, 200 characters, `..`, `/`, spaces, uppercase, a GUID with braces); `Unknown_fix_is_refused_before_any_window`; `Undo_of_a_record_with_an_unknown_fix_is_refused` (the engine can't check this, because it doesn't know the catalog); `Cancel_is_the_default_button`; `No_option_skips_the_window`; `Project_has_no_package_references`; `No_per_user_registry_or_folder_is_referenced` (scans the compiled code for `HKEY_CURRENT_USER`, `Registry.CurrentUser`, `LocalApplicationData`).
- [ ] **Step 2:** Run → FAIL. Implement. Run → PASS; the CI AOT publish gives 0 warnings.
- [ ] **Step 3:** Commit `feat(fixer): one-shot admin helper`.

### Task 11: CLI commands

**Files:** Create `src/Sherlog.Cli/Commands/FixCommand.cs`, `HistoryCommand.cs`, `UndoCommand.cs`. Modify `CliEnvironment.cs`, `CliApp.cs`, `README.md`. Test: `tests/Sherlog.Cli.Tests/FixCommandTests.cs`.

**Interfaces — Consumes:** Tasks 5, 7, 9, 10. **Produces:** `sherlog fix <crash-id> [--fix <number>]`, `sherlog history`, `sherlog undo <record-id>`; `public interface IFixerLauncher { FixerResult Run(Request request); }`. The launcher starts `Sherlog.Fixer.exe` from the CLI's own folder with the `runas` verb.

- [ ] **Step 1:** Tests: `Fix_declined_at_windows_prompt_says_nothing_changed` (Windows error 1223, exit code 1); `Own_startup_entry_never_starts_the_helper`; `Admin_fix_sends_only_ids`; `Unclear_crash_offers_only_allowed_actions`; `History_shows_both_stores_newest_first`; `History_marks_unfinished_changes`; `Repair_shows_no_undo`; `Missing_helper_is_a_plain_message`; one test per exit code.
- [ ] **Step 2:** Run → FAIL. Implement, with a `design:ux-copy` pass. Run → PASS. Commit `feat(cli): fix, history and undo`.

---

## Group E: Proof (PR 5)

### Task 12: Sandbox test harness

**Files:** Create `sandbox/Run-Fixes.ps1`, `sandbox/inside/Run-Fixes-Inside.ps1`, `sandbox/test-catalog.json`. Modify `sandbox/README.md`, `.github/workflows/ci.yml` (a `fix actions` job on `windows-latest`).

**Interfaces — Consumes:** the `sherlog-fixer-test` artifact. **Produces:** `sandbox/.work/out/fixes.json` with one line per check, and exit code 0 only when all pass.

Two Sandbox runs, as ADR 0023 describes. **Run 1**, as the Sandbox starts: apply, verify and undo each action, and compare the registry lists before and after. **Run 2**, with the Windows prompt switched on and the Sandbox restarted: the permission tests. A person clicks the prompts; the script says which button to press. The Sandbox runs its start command again after a restart, so the inside script must check which stage it is in.

- [ ] **Step 1:** Run 1 checks: a startup entry goes off, stays off after a restart, and undo restores the exact earlier state; a planted `ProgramData\Sherlog` is refused; stopping the helper after each step leaves an undoable record; a restore point is reported correctly twice in a row; file check runs.
- [ ] **Step 2:** Run 2 checks: without approval the helper can't start; a normal program can't write the undo folder; it can't click the helper's window; a planted startup hook, profiler and DLL don't load; a fake `sfc.exe` on `PATH` doesn't run.
- [ ] **Step 3:** With ADR 0023 accepted, add GitHub-hosted runners to the testing rule in `CLAUDE.md` and `plan.md`. CI job: the Run 1 checks that need no window or restart, on a hosted runner.
- [ ] **Step 4:** Run all three, fix what fails, commit `test(sandbox): prove every fix action`.

### Task 13: Gate 2A

**Files:** Create `docs/gates/phase-2a.md`. Modify `docs/threat-model.md` (tick each test with its name), `plan.md`, `docs/GLOSSARY.md`, `SECURITY.md`.

- [ ] **Step 1:** Fill in a table: every threat T1 to T18, its test, and the result. T19 to T22 are checked in Phase 2E; list them as open.
- [ ] **Step 2:** **👤 OWNER:** one real Steam game check (`verify_game_files`) on a PC with Steam. This changes nothing on Windows itself.
- [ ] **Step 3:** Run `security-review` on the whole phase and fix the findings.
- [ ] **Step 4:** **👤 OWNER** reviews the gate evidence. Commit `docs: Gate 2A evidence`.
