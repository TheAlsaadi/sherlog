# ADR 0018: A one-shot admin helper replaces the always-on service

- **Status:** Accepted (owner decision, 2026-12-23)
- **Date:** 2026-12-23
- **Changes:** plan.md Phase 2A, ADR 0001 (fix executor as a Windows service), ADR 0002 (who accepts recipe IDs)

## Context

The plan had an always-on admin service that took requests from the app over a named pipe. The approval would be a click
in Sherlog's window.

Any program running as the person can talk to that pipe or press that button. The service can't reliably tell malware
from Sherlog. The plan also says an AI agent can never approve its own risky fix, and an agent using the PC as the person
could do exactly that.

## Options

| | Approval | Attack surface | Clicks for an admin fix |
|---|---|---|---|
| **A. One-shot helper** | Windows prompt, then the helper's window | Only while one fix runs | 3 |
| B. Service, click in the app | None that malware can't fake | Always on | 1 or 2 |
| C. Service plus Windows prompt | As strong as A | Always on | 3 |

## Decision

**A.** `Sherlog.Fixer.exe` starts through the Windows permission prompt, does one fix or one undo, and closes.

- It accepts `apply <recipe-id> <fix-id>` or `undo <record-id>`, and nothing else.
- It shows its own window with the exact change and waits for a yes.
- It changes PC-wide things only. The app changes the person's own settings with normal rights.
- It is compiled ahead of time (Native AOT) and uses no third-party packages.
- There is no `Sherlog.Service` and no pipe in Phase 2A.

## Consequences

- An admin fix takes three clicks: Fix, Yes in Windows, Yes in the helper. Safe actions and the person's own settings
  never show the Windows prompt.
- On a standard account, someone has to type an admin password. That is right for a PC-wide change.
- Fixes that need admin rights can never run by themselves. None in the first release should.
- Phase 2B has to decide where the recorder runs. It should have no admin rights; the logs Sherlog reads today don't
  need them.
- **Packaging (2E):** Microsoft says the Store
  [doesn't accept MSIX apps that need admin rights](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-prepare)
  for any part, and MSIX apps can't change PC-wide registry keys. The Store also takes
  [signed MSI and EXE installers](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msi/app-package-requirements),
  so 2E should plan for one of those.
- The rule that the owner approves service changes now covers `src/Sherlog.Fixer/` and `src/Sherlog.Fixes/`.
