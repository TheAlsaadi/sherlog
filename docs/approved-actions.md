# Approved actions: what each one changes and how it's undone

- **Status:** Approved by the owner (2026-12-23)
- **Date:** 2026-12-23
- **Decision:** [ADR 0020](adr/0020-approved-actions-for-the-first-release.md). Threats: [threat model](threat-model.md).

A recipe can only use actions on this list. Each one has four parts: `Describe` (say what will change), `Apply`,
`Verify` and `Undo`.

## Summary

| Action | Needs admin | Undo | Testable without a real PC | First release |
|---|---|---|---|---|
| `show_guidance` | No | Nothing to undo | Yes | **Keep** |
| `open_settings_page` | No | Nothing to undo | Yes | **Keep**, fixed list of pages |
| `open_url` | No | Nothing to undo | Yes | **Keep**, fixed list of sites |
| `verify_game_files` | No | None: the launcher replaces damaged files | Partly | **Keep**, Steam first |
| `disable_startup_entry` | Only for entries that affect every user | Exact | Yes | **Keep**, Run keys and Startup folders only |
| `run_system_check` | Yes | **None** | Partly | **Keep**, check first, repair only if damage is found |
| `rollback_driver` | Yes | **Not reliable** | **No** | **Replace with steps** (owner decision) |
| `end_process` | No | **None**: unsaved work is lost | Yes | **Postpone** to Phase 3 |
| `set_allowlisted_setting` | Depends | Exact | Depends | **Postpone** until a recipe needs it |

Three actions can't be safely undone: `rollback_driver`, `run_system_check` and `end_process`.

## Kept

### `show_guidance`
- **Changes:** nothing. Sherlog shows steps the person follows.
- **Verify:** the guide exists. The build fails if a recipe names a guide that doesn't.
- **Undo record:** none.
- **Gap today:** 87 recipe steps name guides such as `check-pc-temperatures`, but no guide texts exist yet.

### `open_settings_page`
- **Changes:** nothing. It opens a page in Windows Settings.
- **Limits:** a fixed list of `ms-settings:` pages. Recipes use three today: `windowsupdate`,
  `windowsupdate-optionalupdates` and `appsfeatures`.
- **Verify:** Windows accepted the link. Sherlog can't know what the person then did, and doesn't claim to.
- **Undo record:** none.

### `open_url`
- **Changes:** nothing. It opens the person's browser.
- **Limits:** `https` only, an exact list of sites, no user name or port in the link. The list starts with the sites
  recipes already use, and the owner approves additions.
- **Verify:** as above.
- **Undo record:** none.

### `verify_game_files`
- **Changes:** Steam checks the game's files and downloads damaged or missing ones again. This can remove mods that
  replaced game files, so Sherlog says so first.
- **Limits:** the link is always `steam://validate/<number>`. Sherlog finds the number from the crashed game's folder;
  a recipe can't supply it. Other launchers get steps instead.
- **Verify:** Steam opened. The result is in Steam, so Sherlog asks the person or watches for new crashes.
- **Undo:** none, and none needed for original files. Mods have to be installed again.
- **Testing:** finding the number is tested with made-up Steam folders. The real check needs one try on a PC with Steam.

### `disable_startup_entry`
- **Changes:** switches off one app that starts with Windows, using the same on/off switch as Windows' own Startup apps
  page. The app's entry isn't deleted, so the person can also turn it back on in Windows, even without Sherlog.
- **Covers:** [Run keys](https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys) and
  Startup folders. Services and scheduled tasks are left out: switching off the wrong one can break Windows or security
  software. `RunOnce` is left out because Windows removes those by itself.
- **Refuses:** Windows' own entries, security programs, and any request matching more than one entry.
- **Admin:** the person's own entries are changed by the app. Entries for every user go through the helper.
- **Verify:** read the switch again. The full effect shows at the next sign-in.
- **Undo record:** which list the entry is in, its name, the exact old switch value (or that there was none) and the
  value Sherlog wrote.
- **Can't undo:** if the app was uninstalled or removed its entry, there is nothing to turn back on. Sherlog says so.
- **Risk:** Microsoft doesn't document this switch (`StartupApproved`, 12 bytes). Sherlog stops if the value isn't the
  expected shape. In the Sandbox (build 26100) it worked and lasted through a restart. The test is repeated on each new
  Windows version.

### `run_system_check`
- **Changes:** the *check* only looks. The *repair* replaces damaged Windows files with good copies.
- **Two named checks:** `dism` (Windows' store of spare files) and
  [`sfc`](https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/sfc) (the files in use). If
  both are needed, `dism` runs first because `sfc` uses its files.
- **Steps:** check, show the result, ask again before repairing, try for a restore point, repair, check again.
- **Verify:** the second check finds no damage.
- **Undo record:** what was run, the results before and after, and whether a restore point exists. It is marked "can't be
  undone", so History shows no Undo button.
- **Can't undo:** the repair. It also replaces system files someone changed on purpose, for example with a theme tool.
- **Internet:** the `dism` repair
  [may download files from Windows Update](https://learn.microsoft.com/en-us/windows-hardware/manufacture/desktop/dism/dismrestoreimagehealth-function).
  Sherlog says so first.
- **Testing:** both checks run in the Sandbox (tried on 2026-12-23; `sfc` took about 3 minutes). DISM reports a fresh
  Sandbox as "repairable", so there is real damage to repair there, with networking on. We haven't tried that repair yet.
- **Open question:** Microsoft doesn't document how `sfc` tells another program its result. Task 8 settles this first.

## Replaced with steps

### `rollback_driver` (owner decision, 2026-12-23)
- **Would change:** the graphics driver, using
  [DiRollbackDriver](https://learn.microsoft.com/en-us/windows/win32/api/newdev/nf-newdev-dirollbackdriver).
- **Why undo isn't reliable:** Windows usually deletes the newer driver as part of the rollback, so undo needs a full
  copy saved first. The matching control app isn't part of that copy.
- **Why it often wouldn't work:** Windows keeps at most one older driver, and sometimes none.
- **Why we can't test it:** the Sandbox and virtual machines don't install a real graphics driver of their own. A failure
  can leave a black screen, where an Undo button is no help.
- **Security:** going back can bring back a driver with a known hole. Windows
  [blocks some of these](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/app-control-for-business/design/microsoft-recommended-driver-block-rules), not all.
- **Value today:** all 10 recipes that use it are Unclear, so the confidence rule would block it anyway.
- **Instead:** a guide that explains when a rollback is worth trying and walks through Device Manager.
- **To bring it back:** a spare PC with a real graphics card, a tested driver copy and reinstall, and the change timeline
  (2B) showing that crashes began after a driver update.

## Postponed

### `end_process`
- **Would change:** closes a stuck program. Unsaved work is lost and can't be brought back.
- **Why wait:** no recipe uses it. Phase 3 (lag) is where it helps.
- **When it returns:** always ask first, only the person's own programs, never Windows or security programs, and check the
  program's start time so a reused number can't close the wrong one. It should be **Moderate**, not Safe, because Safe
  fixes may one day run without asking.

### `set_allowlisted_setting`
- **Would change:** one setting from a reviewed list.
- **Why wait:** no recipe uses it, and nobody has proposed a setting. An empty list is only extra code to attack.
- **When it returns:** one ADR per setting, saying what it does, its allowed values and how it's undone. Security
  settings are never allowed.
