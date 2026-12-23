# Threat model: fixes, undo and updates

- **Status:** Approved by the owner (2026-12-23)
- **Date:** 2026-12-23
- **Covers:** Phase 2A. Update it before adding an action, a service, an online library or agent access.

## Short version

Sherlog needs admin rights for a few fixes. Whatever holds those rights is worth attacking, so the design keeps it small:

- **No admin program waits in the background.** A small helper starts when a fix needs it, does one fix and closes.
- **Windows asks first.** Its permission prompt appears for every fix that needs admin rights.
- **The helper shows the exact change itself** and waits for a second yes. Ordinary programs can't click that window.
- **The helper only knows fixes built into it.** It takes a fix's name, never instructions.
- **Nobody without admin rights can edit its undo records**, and it checks each one before using it.

The biggest risk that stays: malware already running on the PC can wait until the person approves something and try to
join in. The design makes that hard, but no app can fully prevent it.

## What we protect, and from whom

**Worth protecting:** admin rights on the PC, a working Windows, the ability to undo, and private data.

| Who | What they can do |
|---|---|
| **M: malware running as the person** | Start Sherlog's programs, edit the person's own files and settings, fake crash records. No admin rights |
| **S: another standard user of the PC** | The same, from their own account |
| **L: a careless or hostile library contributor** | Propose a recipe in a pull request |
| **U: someone attacking downloads or the build** | Swap a release or a dependency |
| **A: an AI agent** (Phase 4) | Ask Sherlog for fixes, and use the PC as the person |
| **X: accidents** | Bugs, power cuts, two fixes at once |

**Out of scope:** someone who already has admin rights. Microsoft doesn't treat
[administrator to kernel](https://www.microsoft.com/en-us/msrc/windows-security-servicing-criteria) as a boundary, and
neither can we.

## How a fix runs

```mermaid
flowchart LR
    App["App or CLI<br/>normal rights<br/>diagnoses and explains"] -->|"recipe ID + fix ID"| UAC{"Windows<br/>permission prompt"}
    UAC -->|yes| H["Sherlog.Fixer<br/>admin rights, one fix"]
    H --> C{"Its own window:<br/>the exact change"}
    C -->|yes| R["1. Save undo record<br/>2. Apply<br/>3. Verify"]
    R --> Store[("ProgramData\Sherlog\undo<br/>only admins can write")]
    Store -->|read only| App
    App -->|"safe actions, own settings"| User["The person's own session"]
```

Anything that needs no admin rights (steps, links, settings pages, game file checks, the person's own startup apps) runs
in the app with the person's normal rights. It never reaches the helper.

The plan had an always-on admin service with a named pipe. [ADR 0018](adr/0018-one-shot-elevated-helper-instead-of-a-service.md)
replaces both. The rules that would apply if they return are at the end.

## Threats

Letters after each title are STRIDE: **S**poofing, **T**ampering, **R**epudiation (no trace), **I**nformation leak,
**D**enial of service, **E**levation of privilege.

### Approval and the admin helper

#### T1. A program asks for a fix the person never wanted (S, E)
- **What could happen:** malware or an AI agent starts the helper itself, hoping for a quick yes.
- **Mitigation:** Windows shows its [permission prompt](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/user-account-control/how-it-works),
  by default on a [separate secure desktop](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/user-account-control/settings-and-configuration).
  The helper then shows its own window naming the exact change. Windows blocks programs from
  [sending clicks to a window with higher rights](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput).
  "Cancel" is the default button. There is no "yes to all" or silent option.
- **Test:** without admin rights the helper can't start; a normal-rights program can't press its button; no command-line
  option skips the window.
- **Risk left:** a person can say yes without reading. The worst result is one listed, reviewed fix. Assistive tools
  that Windows trusts can still press the button.

#### T2. The Windows prompt is turned off on this PC (E)
- **What could happen:** some people switch User Account Control off, so nothing asks.
- **Mitigation:** the helper's own window always appears. Sherlog never changes this setting.
- **Test:** run a fix with the prompt off (Windows Sandbox starts that way) and check the window still appears.
- **Risk left:** with the prompt off, every program on that PC already has admin rights. Sherlog can't repair that; the
  health check (2C) can point it out.

#### T3. Malware slips code into the helper as it starts (E, T)
- **What could happen:** a normal .NET program loads extra code named in settings the person's account controls, such as
  [startup hooks](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-environment-variables) and
  [profilers](https://learn.microsoft.com/en-us/dotnet/core/runtime-config/debugging-profiling). Windows can also be
  tricked into [loading a planted DLL](https://learn.microsoft.com/en-us/windows/win32/dlls/dynamic-link-library-security).
- **Mitigation:** the helper is compiled ahead of time ([Native AOT](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)),
  which has no dynamic code loading. It's installed where only admins can write, loads DLLs only from System32, starts
  from a fixed path, and doesn't use the person's temp folder. Windows already
  [ignores the person's own COM settings](https://learn.microsoft.com/en-us/previous-versions/bb756926(v=msdn.10)) for admin programs.
- **Test:** plant a startup hook, a profiler and a DLL in the current folder and on `PATH`; none may load.
- **Risk left:** Microsoft lists the prompt as a
  [safety feature, not a guaranteed boundary](https://www.microsoft.com/en-us/msrc/windows-security-servicing-criteria),
  so new bypasses will appear. They would affect every app that uses it.

#### T4. The wrong person's settings are changed (T)
- **What could happen:** a standard user gets an admin to type a password. The helper then runs as that admin, and "my
  settings" means the admin's. [Administrator protection](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/administrator-protection/)
  also uses a separate hidden account.
- **Mitigation:** the helper changes PC-wide things only. The app changes the person's own settings, without admin rights.
- **Test:** no helper code opens a per-user registry key or folder; approve with a second admin account in a VM.
- **Risk left:** very low.

### The request

#### T5. A request carries more than a fix name (T, E)
- **What could happen:** a crafted request smuggles in a path, a command or a setting.
- **Mitigation:** exactly two forms: `apply <recipe-id> <fix-id>` and `undo <record-id>`. IDs are checked against a strict
  pattern and length, then looked up in the built-in list. Unknown means refuse. The request can't carry parameters.
- **Test:** wrong counts, long input, path characters, unknown IDs and every "safe" fix are refused before any change.
- **Risk left:** very low.

#### T6. The app lies about how sure Sherlog is (S)
- **What could happen:** malware can write fake crash records, or ask for a fix that doesn't match any crash.
- **Mitigation:** the build rejects any recipe that offers a change while its confidence is Unclear (ADR 0021), so such a
  fix isn't in the helper. The helper doesn't read crash records, so faked ones can't reach admin code.
- **Test:** a library with a forbidden pairing fails the build.
- **Risk left:** a valid fix can be requested when there was no crash. T1's two approvals still apply, and it can be undone.

#### T7. Something changes between "yes" and the fix (T)
- **What could happen:** the helper shows one change, then the PC changes before it acts.
- **Mitigation:** the helper reads the state again after the yes. If it differs from what was shown, it stops.
- **Test:** change the entry while the window is open; nothing is applied.
- **Risk left:** a gap of milliseconds. The entries involved are ones only admins can change.

### Fixes and the library

#### T8. A harmful recipe is accepted into the library (T, E)
- **What could happen:** a recipe turns off security software at startup, or links to a malicious site.
- **Mitigation:** recipes only pick from approved actions with typed parameters. The startup action refuses Windows and
  security programs. Links must be `https` on an approved list of sites. Library changes need the owner's review.
- **Test:** a set of bad recipes, each breaking one rule, must all fail the check that runs on every pull request.
- **Risk left:** a reviewer can still approve a poor but allowed fix. An approved site could be hacked.
- **Found while writing this:** today's schema accepts any parameters and any link. Tasks 2 and 3 fix that before
  anything runs.

#### T9. The library is changed on the PC (T)
- **What could happen:** malware edits recipe files to change what a fix does.
- **Mitigation:** the fixes are compiled into the helper, so its code signature covers them (ADR 0022). It never reads
  recipe files from disk.
- **Test:** edit, delete and add recipe files next to the helper; its list doesn't change.
- **Risk left:** until signing starts in Phase 2E, nothing proves a build is ours. Builds before that are for testing only.

#### T10. A Windows repair tool is misused (E, T)
- **What could happen:** a fake `sfc.exe` is started, or extra options are passed.
- **Mitigation:** the full System32 path, fixed options written in code, no shell and a clean set of environment
  variables. DISM is used through Microsoft's
  [programming interface](https://learn.microsoft.com/en-us/windows-hardware/manufacture/desktop/dism/dismcheckimagehealth-function).
- **Test:** put a fake `sfc.exe` first on `PATH`; it never runs.
- **Risk left:** very low. This is not a "run command" action: a recipe chooses from two named checks.

### Undo records and restore points

#### T11. A forged undo record makes the helper do something new (T, E)
- **What could happen:** undo means "put this value back". Someone who can edit the record chooses the value.
- **Mitigation:** only admins can write to the folder. A record names a known fix and a small set of old values, never a
  registry path or a command. The helper checks it like a fresh request, and refuses if the current state isn't what
  Sherlog left.
- **Test:** a standard user can't create, edit, delete or rename records; records with unknown fixes, extra fields or
  out-of-range values are refused.
- **Risk left:** none beyond an attacker who is already admin.

#### T12. The undo folder is planted before Sherlog is installed (T, E)
- **What could happen:** ordinary users can create folders in `C:\ProgramData` (checked on Windows 11). Malware makes
  `ProgramData\Sherlog` first and stays its owner, or points it somewhere else.
- **Mitigation:** the helper creates the folder with its own access list. If it exists, the helper checks the owner, the
  access list and that it isn't a link. If anything is wrong it stops, without repairing or deleting it. The access list
  also keeps a file's owner from unlocking it, because a Windows policy can make the person the owner of new files.
- **Test:** plant a folder, a folder with open access, and a [link](https://learn.microsoft.com/en-us/windows/win32/fileio/reparse-points); each is refused.
- **Risk left:** malware can block fixes this way until an admin removes the folder. It gains nothing else.

#### T13. The PC loses power halfway through a fix (D, X)
- **What could happen:** the change is made but there is no way back, or History shows the wrong thing.
- **Mitigation:** the record is written and flushed to disk before the change, then marked applied, verified, failed or
  undone. A record left at "started" shows as "didn't finish", with Undo.
- **Test:** stop the helper after every step; each time, undo returns the earlier state.
- **Risk left:** a failing drive can lose anything.

#### T14. Undo overwrites something newer (T, X)
- **What could happen:** the person or an update changes the same setting later, and undo wipes that out.
- **Mitigation:** undo runs only if the current state is what Sherlog left. Otherwise it explains and changes nothing.
- **Test:** change the entry after the fix, then undo.
- **Risk left:** the person then has to change it by hand; Sherlog says where.

#### T15. A restore point is trusted too much (D)
- **What could happen:** Windows says "success" but
  [made no new restore point](https://learn.microsoft.com/en-us/windows/win32/sr/calling-srsetrestorepoint) because one
  already exists from the last 24 hours. System Protection may also be off.
- **Mitigation:** Sherlog compares restore-point numbers before and after, and says "new", "an earlier one from today" or
  "none". It never calls one an undo, never turns System Protection on, and never changes the 24-hour rule.
- **Test:** ask twice in a row; the second is reported as the earlier one. Ask with protection off.
- **Risk left:** repairing Windows files has no exact undo. The person is told before saying yes.

#### T16. Two fixes run at once (D, X)
- **What could happen:** two helpers save and change the same thing out of order.
- **Mitigation:** one at a time, using a locked file inside the protected folder. A second helper says so and closes.
- **Test:** start two together.
- **Risk left:** every user can read the folder, so malware can hold the lock file or a record open and block fixes. It
  gains nothing else: if a change can't be recorded, it is put back. A Windows repair can't be, so Sherlog reports what
  its check found and says the record couldn't be updated.

#### T17. Nobody can tell what was changed (R)
- **What could happen:** a change isn't in History, or a program deletes its trace.
- **Mitigation:** the undo record is also the log, and only admins can change it. Refused and cancelled requests change
  nothing, so they aren't stored.
- **Test:** every applied fix has exactly one record with its time, recipe, fix and result.
- **Risk left:** an admin can delete records.

### Privacy

#### T18. Records reveal something private (I)
- **What could happen:** a startup entry can contain a user name, and every user of the PC can read the folder.
- **Mitigation:** PC-wide records hold the entry name and its on/off state, not its command line. The person's own
  records stay in their profile. Nothing leaves the PC, and exports are still redacted (ADR 0005).
- **Test:** apply a fix to an entry whose command line contains a made-up name; the name isn't in the record.
- **Risk left:** another user can see that, for example, "Discord" was turned off for everyone.

### Installing and updating

#### T19. Someone hands out a fake or changed Sherlog (S, T)
- **What could happen:** a copy with malware in it shows a convincing permission prompt.
- **Mitigation:** signed releases from Phase 2E, through the Microsoft Store, winget and GitHub. Windows then names the
  publisher; unsigned programs get a [yellow "unknown" prompt](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/user-account-control/how-it-works).
  Until then, no public builds with fixes.
- **Test:** the release workflow fails if any program or DLL is unsigned.
- **Risk left:** people can still ignore the warning.

#### T20. An update is swapped or rolled back (T, E)
- **What could happen:** an attacker installs an older Sherlog with a known hole.
- **Mitigation:** Sherlog has no updater of its own. The Store or winget updates it. The installer refuses to replace a
  newer version. An online library needs its own signature, version check and threat-model update first (Phase 4).
- **Test:** install an older version over a newer one in the Sandbox; it's refused (Phase 2E).
- **Risk left:** the person can uninstall and install an old version.

#### T21. The build itself is attacked (T)
- **What could happen:** a hacked dependency or workflow puts bad code in a real release.
- **Mitigation:** the helper uses only what ships with .NET, no third-party packages. Release changes need the owner's
  approval, and Dependabot and CodeQL are on.
- **Test:** the build fails if the helper gains a package reference.
- **Risk left:** the .NET tools, GitHub and the owner's account are trusted. Two-factor sign-in on that account matters.

#### T22. Uninstalling leaves changes behind (D)
- **What could happen:** Sherlog is removed and its changes can't be undone.
- **Mitigation:** turning off a startup app uses the same switch as Windows' own Startup apps page, so it can be turned
  back on there. Undo records stay after uninstall, and the uninstaller says so.
- **Test:** uninstall after a fix, then turn the app back on in Windows.
- **Risk left:** small.

## If a service or a pipe is ever added

Phase 2B's recorder is planned to run without admin rights, so it doesn't bring these back. If a later phase needs an
admin service, that takes an ADR, an update here and the owner's approval. It must meet these rules:

| Risk | Rule |
|---|---|
| Any program on the account can talk to it, and proving a caller is really Sherlog isn't reliable, since malware can run inside or alongside a trusted program | A connection never counts as approval. Changes still need the Windows prompt |
| The [default pipe permissions](https://learn.microsoft.com/en-us/windows/win32/ipc/named-pipe-security-and-access-rights) let Everyone and anonymous users read | Set an explicit access list: SYSTEM and the signed-in session only |
| Another program creates the pipe name first and pretends to be the service | [Create it as the first instance](https://learn.microsoft.com/en-us/windows/win32/api/namedpipeapi/nf-namedpipeapi-createnamedpipew) and stop if that fails; the app checks who owns the pipe |
| Another PC connects | Reject remote clients |
| The service acts with its own rights for a weaker caller | [Impersonate the caller](https://learn.microsoft.com/en-us/windows/win32/ipc/impersonating-a-named-pipe-client) when reading anything for them |
| [LocalSystem](https://learn.microsoft.com/en-us/windows/win32/services/localsystem-account) has very wide rights, and Microsoft says most services don't need it | Use LocalService unless a written reason says otherwise |
| Floods of requests | Size, rate and time limits |

## What the owner should watch

1. **T3:** new ways around the Windows prompt. The outside security review before 1.0 should start here.
2. **T8:** library review. It's the only place where someone else's idea turns into a change on a user's PC.
3. **T19 to T21:** signing and the GitHub account, from Phase 2E.
