# ADR 0015: `gate-1c` gets fifteen more cases, once

- **Status:** Accepted (owner decision)
- **Date:** 2026-12-23
- **Changes:** ADR 0010's frozen set, for `gate-1c` only

## Context

`gate-1c` scored 8 of 9 confident cases correct (89%) on 30 cases. ADR 0012 asks for at least 10 confident cases, so the
accuracy line fails by one. The owner chose to add cases instead of lowering the bar.

Adding cases after seeing a score is risky. Anyone who keeps adding until the line passes will always pass in the end.
So the size, the searches and the stopping rule are fixed here, before any new search is run.

## Decision

1. **Fifteen more cases**, `pc-2031` to `pc-2045`, in the same folder. The set is then 45 cases.
2. **A fixed list of 40 searches** (q401 to q440 in `tests/public-cases/README.md`), committed before the first is run. It
   keeps about the same mix of crash kinds as q301 to q375, so it doesn't lean towards the crashes Sherlog answers
   confidently.
3. **Order decides.** Searches are taken in number order and results in result order, with the same rules and the same
   limit of 3 per search. The first fifteen threads that qualify are the cases. If the list yields fewer than fifteen,
   those are the cases, and no search is added.
4. **An audit before scoring.** Someone who didn't write the case files checks the crash facts and the label of every new
   case against its thread. Corrections are made before `sherlog eval` is run.
5. **One score, on all 45.** The result counts whatever it is. The line stays the same: at least 10 confident cases and
   at least 80% of them correct (ADR 0012, ADR 0014).
6. **No second top-up.** If the line fails, the next step is better recipes and a new set, not more cases.
7. **No recipe or engine change** between the first score and this one.

## Consequences

- The first 30 cases were already scored, so their part of the result is known: 9 confident, 8 correct. The new fifteen
  decide whether the line passes. It passes with one more confident case, right or wrong (9 or 8 of 10), and fails if
  the new cases bring none, or enough wrong ones to fall below 80%.
- That makes the line easy to pass from here, so the gate file also reports the new fifteen on their own.
- `pc-2016`'s label is debatable (`docs/gates/phase-1.md`, 3d). The gate file reports the result with that label both
  ways.

## Outcome (2026-12-23)

The list yielded fifteen threads and the audit removed one, so the set has 44 cases, not 45. The line passed with 10 of 11
confident cases correct (`docs/gates/phase-1.md`, 3e).
