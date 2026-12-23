# ADR 0023: Fix actions are tested in Windows Sandbox twice, and on hosted runners

- **Status:** Accepted (approved by the owner with PR #65, 2026-12-23)
- **Date:** 2026-12-23
- **Builds on:** ADR 0007 (seeded crashes)

## Context

Fixes never run on the development PC. We checked what Windows Sandbox can really test, with a throwaway script and
networking off (Windows build 26100, 2026-12-23):

| Question | Result |
|---|---|
| Is the Windows permission prompt on? | **No.** Every program has admin rights (`EnableLUA` is 0) |
| Can it be turned on inside the Sandbox? | **Yes.** After a restart a normal program had no admin rights, and a PC-wide registry change was refused |
| Does the Startup apps switch work, and last through a restart? | Yes. The app switched off didn't start; the other did |
| Can it make a restore point? | Yes, after turning System Protection on inside the Sandbox |
| Do Windows' file checks run? | Yes. `sfc` took about 3 minutes. DISM reported the fresh Sandbox as "repairable" |
| Does the Sandbox's start command run again after a restart? | Yes, so scripts must expect it |

## Decision

- **Sandbox run 1, as it starts:** each action is applied, verified and undone.
- **Sandbox run 2, with the prompt turned on and a restart:** the permission tests. This makes the Sandbox stricter, so
  it doesn't break the rule against weakening security. A person clicks the prompts.
- **GitHub's hosted Windows machines, on every pull request:** the tests that need no window or restart. Each job gets a
  new virtual machine. GitHub
  [turns the prompt off](https://docs.github.com/en/actions/reference/runners/github-hosted-runners) there, so they can't
  replace run 2.
- **Not covered:** real graphics drivers, a standard account with a separate admin, and Administrator protection. A
  Hyper-V VM can cover the last two; ask the owner before setting one up.

## Consequences

- Run 2 takes a few minutes of the owner's or Claude's time before each release that touches the helper.
- CLAUDE.md and plan.md allow only "Windows Sandbox or a Hyper-V VM". If the owner accepts this ADR, Task 12 adds
  GitHub-hosted runners to that rule. Until then, no fix action runs on them.
