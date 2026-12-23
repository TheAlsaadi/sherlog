# ADR 0017: Gate 1 asks for a useful answer to every crash, not a limit on Unclear

- **Status:** Accepted (owner decision)
- **Date:** 2026-12-23
- **Changes:** plan.md Gate 1; replaces the 40% limit of ADR 0009. How the share is counted stays the same

**This loosens a line Sherlog was failing.** Gate 1 allowed at most 40% of crashes to be Unclear. On two real PCs the
share was 100% (37 of 37).

We checked what the records of those 37 crashes support (`docs/gates/phase-1.md`, section 4). None shows a cause. The limit
mostly measured how often Windows records one, and the only way to pass on these PCs was to guess.

**The new line.** On at least 2 real PCs, every crash Sherlog shows gets an answer that says:

1. what happened, in plain language;
2. which program it points to, when Windows recorded that the failing file is in that program's own folder;
3. at least one thing to try.

The Unclear share is still counted over every crash and reported. It no longer passes or fails the gate.

**Naming a program is not naming a cause**

- These answers stay **Unclear**, so they don't improve the accuracy line or the Unclear share.
- The program comes only from the recorded paths. Folders many programs share (System32, Downloads, a drive's root) don't
  count.
- Mods and overlays can sit in a game's folder, and bad memory can crash any program. So the text says "this program, or an
  add-on in its folder", and mentions the PC itself when several apps fail this way.

**Consequences**

- The new line is easier to pass. What keeps Sherlog honest is the accuracy line and the limit on wrong Confirmed answers,
  and neither changes.
- "Useful" is checked by tests (every recipe and every kind of crash gives a next step) and by reading each answer. Whether
  people find the answers useful is not tested until Gate 2D, where people try the app.
