# ADR 0021: Sherlog changes a PC only when it is at least Likely about the cause

- **Status:** Accepted (owner decision, 2026-12-23)
- **Date:** 2026-12-23

## Context

Phase 1 showed that confident answers are rare: 11 of 44 public cases, 10 of them right. All 37 real crashes on the
owner's two PCs are Unclear.

## Decision

| Confidence | Sherlog may offer |
|---|---|
| **Unclear** | Steps, links, settings pages, game file checks, and Windows' own system file **check** |
| **Likely** | The above, plus changes, after asking |
| **Confirmed** | The same as Likely |

- **The exception:** the Windows file **repair** is offered at any level, but only after the check finds damage. The
  damage is then a fact, not a guess about the crash.
- **Nothing runs without asking** in the first release, whatever the confidence.
- **Checked when Sherlog is built:** a recipe whose default confidence is Unclear can't contain a changing action. The
  helper therefore doesn't need to trust what the app says about confidence.

## Consequences

- No Likely recipe asks for a change today, so the first release mostly explains and guides. On the owner's PCs the only
  change it could offer is the Windows file repair.
- More automatic fixes need better evidence first. The change timeline (2B) is the best source.
