# Gate 1: Prove it (draft)

- **Status:** **Passed.** Every line passes, and the owner signed off on 2026-12-23. Phase 2 can start.
- **Read this first:** the last line passes because its rule changed. The old rule, at most 40% Unclear, was failing at
  100%. The owner replaced it because the records don't support better answers (ADR 0017, section 4).
- **Carried over, not blocking:** both field bundles are labeled `unknown` or not at all, so they say nothing about
  accuracy. A follow-up is only possible if a fix is tried (issues #10 and #18 stay open for that).

## Gate checks

| Gate 1 line (`plan.md` §7, as changed by ADR 0010) | Result | Status |
|---|---|---|
| 100% of seeded crashes read and matched | 4 of 4 | Passed |
| ≥ 10 cases with a Confirmed or Likely answer, ≥ 80% of them correct, on ≥ 30 solved public cases (ADR 0012; counted per case since ADR 0014) | `gate-1c` (44 cases): **11 answers, 10 correct (91%)**. Earlier sets are development sets (ADR 0011, ADR 0013) | Passed |
| No more than 1 wrong Confirmed | 0 (public cases and field bundles) | Passed |
| Every crash on ≥ 2 real PCs gets a useful answer (ADR 0017) | 37 of 37 crashes on 2 PCs. Reported, not a gate line: 100% Unclear | Passed |
| `sherlog explain` under 5 s on a typical PC | Median 2.40 s (dev PC), 3.12 s (owner's laptop) | Passed |
| Results and misses written here | This file | Passed |

## 1. Seeded crashes: 4 of 4

Run in Windows Sandbox with `sandbox/Run-Seeded.ps1` on 2026-11-25 and 2026-11-26, using the programs CI builds
(artifact `seeded-programs`, see `sandbox/README.md`). Every seeded crash was read and matched to its expected cause.
GitHub's runners never log crash events, so this check runs in Sandbox, not on CI (ADR 0007 amendment).

| Seeded program | What it does | Expected record | Result |
|---|---|---|---|
| `SherlogSeedCrash.exe` | Crashes inside `SherlogSeedModule.dll` | Application Error 1000, module `SherlogSeedModule.dll`, `0xc0000005` | Matched |
| `SherlogSeedOverflow.exe` | Runs out of stack | Application Error 1000, `0xc00000fd` | Matched |
| `SherlogSeedFastFail.exe` | Ends itself with `__fastfail` | Application Error 1000, `0xc0000409` | Matched |
| `SherlogSeedNeedsRuntime.exe` | Needs the Visual C++ runtime, which the sandbox lacks | Application Popup 26 naming `VCRUNTIME140.dll`, recipe `runtime-vcredist-missing` | Matched |

Not covered yet: a seeded hang (Application Hang 1002); it's listed as deferred in `sandbox/README.md`.

## 2. Explain timing: median 2.40 s

`sherlog explain --latest`, 5 runs on the dev PC with output discarded (`Measure-Command`), 2026-11-26. Exit code 0
on every run.

| Build | Runs (s) | Median |
|---|---|---|
| Release build (`dotnet build -c Release`) | 2.70, 2.40, 2.38, 2.38, 2.40 | **2.40 s** |
| Field-test kit (self-contained single-file `sherlog.exe`) | 2.50, 2.39, 2.51, 2.52, 2.51 | **2.51 s** |

Both are under the 5 s limit. Earlier runs were 3.57 s (Task 8) and 2.24 s (Task 10, after error-report retries were
read once each).

A second PC (the owner's laptop: Windows 11 Home, build 26300, Intel Core Ultra 7, 15 GB) ran the field-test kit on
2026-11-27: 3.96, 3.70, 3.10, 3.10, 3.12 s, **median 3.12 s**, all exit 0. Also under 5 s.

## 3. Solved public cases (`gate-1`): 17 cases, 56%

Collected 2026-11-27 under ADR 0010 and its amendment (`tests/public-cases/README.md`). The 14 fixed searches
(standard and extended) gave 14 cases from about 230 threads. The 8 solved-tag searches gave 3 more from about
75 threads; Ten Forums and Eleven Forum refused automated reading, and no Reddit threads came up. About 1 thread in
18 qualified. Most threads end with a helper's suggestion and no word from the poster, or with the poster still
crashing. All labels were written before Sherlog was run on them.

`sherlog eval tests/public-cases/gate-1` (2026-11-27):

| Measure | Result |
|---|---|
| Cases | 17 (gate needs 30) |
| Confirmed or Likely correct | **5 of 9 (56%)**, gate needs 80% |
| By label strength | confirmed-by-fix 1 of 2; owner-reported 4 of 7 |
| Wrong Confirmed | 0 |
| Unclear (not a gate line here) | 13 of 22 problems |

### Misses

Confident and wrong (4):

| Case | What Sherlog said | What fixed it |
|---|---|---|
| pc-0001 | NVIDIA driver reset (`gpu-nvidia-driver-reset`, Likely) | A faulty RAM stick |
| pc-0012 | Graphics timeout blue screen (`gpu-video-tdr-failure`, Likely) | Underclocking the graphics card |
| pc-0013 | Hardware error blue screen (`bsod-whea-uncorrectable-error`, Likely) | Lowering the AMD card's clock |
| pc-0016 | Hardware error blue screen (`bsod-whea-uncorrectable-error`, Likely), one of four groups | Replacing the power supply |

Unclear (Sherlog didn't claim a cause): pc-0003 and pc-0015 (RAM), pc-0004 (an AMD driver version), pc-0005 (Explorer's
Quick Access cache), pc-0008 (a network driver), pc-0011 (Media Feature Pack missing on an N edition), pc-0016's other
three groups (power supply), and pc-0017 (Norton).

### What it shows

- **Sherlog's "Likely" graphics answers are too sure.** Half of its confident misses blame the graphics driver when
  the real cause was unstable hardware (RAM or clocks). A driver reset or timeout is the symptom; the driver is often
  not the cause.
- **A labeling question to settle before the next set.** pc-0013 and pc-0016 were labeled with the specific cause
  (GPU clocks, power supply), not with `bsod-whea-uncorrectable-error`, whose summary says only "a hardware problem".
  The labels are left as written, because changing them after scoring would bias the result. The next set's README
  should say whether a broad recipe counts as correct when the fix found the specific part.
- **Recipe changes made from these misses turn `gate-1` into a development set** (ADR 0010). The gate then needs a
  fresh set.

### After ADR 0011 (development set, not a gate result)

The five graphics-timeout recipes (NVIDIA, AMD and Intel resets, LiveKernelEvent 141/117 and 0x116) changed from Likely
to Unclear, and their fixes now cover overclocks, heat and memory. Re-running `eval` on `gate-1` gives **4 of 6 (67%)**,
0 wrong Confirmed, and 16 of 22 problems Unclear:

- **Now Unclear instead of wrong:** pc-0001 (RAM) and pc-0012 (GPU clocks).
- **Now Unclear instead of right:** pc-0002 (a real AMD driver fix). The record can't tell it apart from the others.
- **Still counted as wrong:** pc-0013 and pc-0016 on 0x124. Under ADR 0011's labeling convention they'd count as right,
  because that recipe's summary names their causes. The labels here stay as written.

`gate-1` is a development set from here on (`tests/public-cases/README.md`), so this isn't a gate result.

## 3b. Solved public cases (`gate-1b`): 30 cases, 2 of 2 confident answers correct

The fresh set for the accuracy line (ADR 0010, after ADR 0011 made `gate-1` a development set). Collected on
2026-11-27 with the fixed searches in `tests/public-cases/README.md`. The list q101–q138 was committed before any
search ran; every later batch (q139–q240) was committed before it was run. Labels were written and committed
(`gate-1b: 30 solved public cases with labels, written before scoring`) before `sherlog eval` was first run on the set.
No recipe, code or `gate-1` file was changed.

### How it was collected

| | |
|---|---|
| Searches written / run | 140 (q101–q240) / 134. Never run: q151, q155, q158, q188, q190, q210 |
| Threads opened or attempted | about 730; about 50 couldn't be read (blocked, 403/404, empty page, wrong page) |
| Cases that met the three rules | **30**, so about 4 threads in 100 (the first pass found 1 in 18) |
| Label strength | 5 `confirmed-by-fix`, 25 `owner-reported` |
| Sources | Tom's Hardware forums 16, Microsoft Q&A and Tech Community 9, Steam 2, Dell 1, Adobe 1, GOG 1 |

- Collecting stopped at 30, the minimum the gate asks for, with about 270 of the 1000 allowed reads unused.
- Threads were read by sub-agents that were told to read every page and answer NO unless the original poster, not a
  helper, said one change stopped the crash. Several long pages came back partly summarized by the fetch tool; the
  yes-cases rest on the posters' own posts as reported, so a few details (for example a stop code) may be slightly off.
- **The bar I applied** (the three ADR 0010 rules): the post shows a recorded fact; the poster reports the result as a
  fact (not "maybe", "for now", "so far today"); one change, not several at once; no Windows reinstall; no fix that
  later failed. Several dozen near-misses were left out on that bar, for example a poster who credited a CPU swap done
  together with a motherboard swap, or a fix that held one evening. A looser bar would have reached 30 sooner but
  every case on it is a judgment call, so the cases here lean to the clear ones.
- Medium-confidence cases kept: pc-1007 and pc-1009 (a power-supply swap happened around the same time), pc-1016
  (motherboard swapped after a power-supply swap failed), pc-1021, pc-1026 and pc-1027 (a processor replaced after other
  swaps), pc-1015 (XMP off, only 6 hours reported), pc-1018 and pc-1020 (posters' own answers, no duration).
- Where Windows records only a family of stop codes, the posts name them in words; they were turned into their usual
  hex codes (for example IRQL_NOT_LESS_OR_EQUAL as `0x0000000a`).

### Result (2026-11-27)

`sherlog eval tests/public-cases/gate-1b`:

| Measure | Result |
|---|---|
| Cases | 30 (gate needs 30) |
| Problems (groups of crashes) | 54 |
| Confirmed or Likely correct | **2 of 2 (100%)**, gate needs 80% |
| By label strength | confirmed-by-fix 0 of 0; owner-reported 2 of 2 |
| Wrong Confirmed | 0 |
| Unclear (not a gate line here) | 52 of 54 problems (96%) |

The two confident answers: **pc-1006** (the Cyberpunk launcher missing `MSVCP140_1.dll`, `runtime-vcredist-missing`)
and **pc-1022** (stop code 0x124, fixed by a new power supply, `bsod-whea-uncorrectable-error`). Both were correct.

### Misses

Confident and wrong: **none**. Every other problem was Unclear. The cases are listed by what fixed them, with what
Sherlog could and couldn't name:

| What fixed it | Cases | What Sherlog could name |
|---|---|---|
| A replaced part: memory (6) | pc-1004, 1007, 1008, 1009, 1013, 1029 | Only 0x1A, 0x50 and 0x124 stop codes point at memory, and those are Unclear. A graphics reset (pc-1004) came out as an NVIDIA driver reset, Unclear |
| A replaced part: processor (4) | pc-1001, 1021, 1026, 1027 | Nothing names a processor except 0x124 |
| A replaced part: motherboard (2), power supply (1), graphics card (1) | pc-1016, 1024, 1022 (confident, right), 1028 | Kernel-Power 41 alone says nothing about the part |
| A BIOS, memory or processor setting (6) | pc-1002, 1014, 1015, 1018, 1019, 1020 | No recipe covers a setting that isn't an overclock stop code |
| Software: a driver, overlay, antivirus, app build or service pack (9) | pc-1003, 1005, 1010, 1011, 1012, 1017, 1023, 1025, 1030 | Overlay and antivirus recipes are for named products (not GOG Galaxy or Avast on a 0x12B); app crashes in core Windows files stay Unclear |
| Missing Visual C++ file (1) | pc-1006 | Likely, correct |

For 6 of the 52 Unclear problems the matching recipe agreed with the label even though it said Unclear: pc-1007,
pc-1008 and pc-1009 (0x50, memory), pc-1025 (0xA, driver), and one group each in pc-1005 (0x139) and pc-1013 (0x1A).
Counting those would not change the gate line, which scores only Confirmed and Likely.

Labels, by recipe: `bsod-whea-uncorrectable-error` 9 (processor, motherboard or power-supply fixes, an overclock),
`bsod-memory-management` 5, `bsod-page-fault-in-nonpaged-area` 3, one each for `bsod-kernel-security-check-failure`,
`bsod-irql-not-less-or-equal`, `runtime-vcredist-missing` and `security-avast-avg-aswhook`, and 9 `none:` labels. Under
ADR 0011's convention, eight of the nine 0x124 labels sit on cases whose records have no 0x124 code, so Sherlog could
never say that recipe there; it doesn't affect the accuracy line, which only counts confident answers.

### What it shows

- **As first written, the accuracy line passed and told us almost nothing.** Two confident answers, both right. After
  ADR 0011 Sherlog says Unclear for 96% of these problems, so the line mostly rewarded staying quiet. On `gate-1` the
  same rules gave 4 of 6. The owner decided (ADR 0012) that the line needs at least 10 confident answers, so
  `gate-1b` now **fails** it (2 of 10).
- **Most fixes in solved threads are hardware or settings, not software.** 14 of 30 were a replaced part and 6 a
  BIOS or tuning setting. The records Windows keeps rarely tell those apart from a driver problem, which is why they
  come out Unclear.
- **Where Sherlog could be useful next** (each would need its own recipe rule and examples, and nothing is changed
  here): a Kernel-Power 41 with no stop code and a fix menu that includes the BIOS and power settings; blue screens
  with many different stop codes in one PC (pc-1005, 1013, 1014, 1021, 1024, 1026, 1027) pointing at hardware, which is
  the pattern the ADR 0011 note suggested.
- **`gate-1b` is frozen when this PR merges.** Cases aren't edited afterwards except to fix a copying mistake, and each
  such fix is listed here. If recipes change because of these misses, it becomes a development set and the gate needs
  `gate-1c`.

### Found after scoring (2026-11-27)

No case file was changed for either point.

- **A duplicate thread.** pc-1004 (`learn.microsoft.com/en-us/answers/a/6975849`) is an answer link inside the same
  Microsoft Q&A question as `gate-1`'s pc-0001 (`…/answers/questions/4155833/…`). The URL check didn't catch it,
  because the links differ. So `gate-1b` has **29 independent cases**, one short of the 30 the gate asks for. The
  collecting rules now compare threads, not links (`tests/public-cases/README.md`).
- **Labels that misapplied the old wording.** ADR 0011 said `true_cause` is "the recipe whose summary names the
  cause", and didn't say the recipe must also fit the crash. Taken literally, **13 of the 21 recipe labels** name a
  recipe whose match can't fit the case's crashes, so Sherlog could never give that answer there:
  - `bsod-whea-uncorrectable-error` (0x124) on cases with no 0x124: pc-1001 (an app crash), 1014, 1016 (Kernel-Power
    41 with no code), 1019 (app crashes), 1021, 1024, 1026, 1027;
  - `bsod-memory-management` (0x1A) on cases with no 0x1A: pc-1004 (display resets), 1015 (app crashes), 1020 (0x12B),
    1029 (0x7E and 0x139);
  - `security-avast-avg-aswhook` (an app crash in an Avast file) on pc-1030 (a 0x12B blue screen).

  The README's labeling convention now requires both: the recipe fits the kind of crash recorded, and its summary
  names the cause. Otherwise the label is `none:<name>`. This doesn't change the accuracy line's result on
  `gate-1b`, which counts confident answers only, but it would have changed which answers count as right.

## 3c. Mixed blue-screen rule (ADR 0013): development, not a gate result

ADR 0013 lets a recipe look across all of a PC's blue screens. The first such recipe,
`hardware-unstable-mixed-bluescreens`, says Likely when the PC's blue screens within 30 days (ending at the latest
one) have **at least 3 different non-zero stop codes**, and then explains every blue screen in that window. Live-kernel
reports and Kernel-Power 41 with code 0 don't count, and it never reaches Confirmed.

It was designed from `gate-1b`'s pattern, so `gate-1b` is now a **development set**, like `gate-1`. These numbers are
`sherlog eval` runs on development sets, **not a gate result**:

| | `gate-1` before | `gate-1` after | `gate-1b` before | `gate-1b` after |
|---|---|---|---|---|
| Confirmed or Likely correct, labels as written | 4 of 6 (67%) | 4 of 9 (44%) | 2 of 2 (100%) | 2 of 28 (7%) |
| Wrong Confirmed | 0 | 0 | 0 | 0 |
| Unclear problems | 16 of 22 | 13 of 22 | 52 of 54 | 26 of 54 |

- **Why "after" looks worse.** Every new answer is counted as wrong, because the labels were written before the
  recipe existed and name a single-code recipe or a `none:` cause. The labels stay as written (ADR 0010).
- **Read by what fixed it** (informal, the case files aren't changed): the rule answered for 7 `gate-1b` PCs (pc-1005,
  1013, 1014, 1021, 1024, 1026, 1027) and 1 `gate-1` PC (pc-0016). Seven of the eight were fixed by hardware or a BIOS
  setting: new memory, a processor, a motherboard, a power supply, or boost turned off. **pc-1005 was not**: going back
  to an older AMD graphics driver fixed it, so the rule was wrong there. pc-1029 (2 stop codes, new memory) and pc-0017
  (2 codes, Norton) stay out, as designed. Under the new labeling convention `gate-1b` would read 24 of 28 (86%) and
  `gate-1` 8 of 9, but that relabeling is after the fact, so it is no evidence for the gate.
- **The answers come in bunches.** The gate counts problems (crash groups), and one PC with 4 different stop codes is
  4 confident answers, right or wrong together. On `gate-1b` the rule's 26 answers come from 7 PCs. On `gate-1c`, 3
  such PCs could reach the 10-answer floor on their own. That is worth deciding on before `gate-1c` is scored, for
  example by also reporting the result per PC.
- **What it means for Gate 1.** Nothing yet. The rule has to be scored on `gate-1c`, a fresh set collected the same
  way, with no thread from `gate-1` or `gate-1b`.
- **Decided: count per case** (ADR 0014). Scored that way, with labels as written, the development sets read `gate-1`
  3 of 5 confident cases correct and `gate-1b` 2 of 9. Still development data, not a gate result.

## 3d. Solved public cases (`gate-1c`): 30 cases, 8 of 9 confident answers correct

Collected with 75 new searches written down before any was run, from 656 forum threads
(`tests/public-cases/README.md`). Every label was committed (`20e40f8`) before `sherlog eval` was run on the set.

| | Result | Gate needs |
|---|---|---|
| Cases | 30 | 30 |
| Cases with a Confirmed or Likely answer | **9** | 10 |
| Of those, correct | **8 (89%)** | 80% |
| Wrong Confirmed | 0 | at most 1 |
| By problem, for context | 34 of 40 correct; 36 of 76 Unclear | |

**The first score was 9 of 10, which would have passed. It was wrong.** An independent audit of the ten deciding cases
against their threads found a copying mistake in pc-2028: it listed three 0x124 blue screens, but the thread's own dump
(`LKD_0x124`) shows Windows saved a live-kernel report while the PC froze, with no blue screen. Corrected to what
Windows recorded, Sherlog has no confident answer there, and the label becomes `none:faulty-graphics-card`, because no
recipe fits that report. This is the only change made after scoring.

**Where the confident answers came from**

| Answer | Right | Wrong |
|---|---|---|
| Mixed blue screens mean unstable hardware (ADR 0013) | pc-2011, 2014, 2015, 2016, 2017 | pc-2018 |
| A Visual C++ or DirectX file is missing | pc-2020, 2021, 2022 | |

- **The mixed blue-screen rule held up on data it wasn't designed from:** 5 of 6 PCs (memory twice, a motherboard, a
  graphics card and a BIOS setting).
- **The one wrong answer, pc-2018:** six different stop codes that ended when the Razer Synapse software was removed. A
  faulty driver can produce mixed codes, as ADR 0013 says.

**What the audit left open**

- **pc-2016's label is debatable.** Two of its three stop codes came up during Driver Verifier testing and the repair
  after it. The auditor would have labeled it `bsod-whea-uncorrectable-error`; both recipes fit. The label stays as
  committed. With the auditor's label the result would read 7 of 9 (78%), below the bar.
- **pc-2015** also had one app crash with no module recorded, which a case file can't hold.
- **pc-2011's** poster had only about a day without a crash when they reported the fix.

**The misses that stayed Unclear** (21 cases) were outdated BIOS versions (2), faulty graphics cards (3), graphics driver
or app settings (3), and single causes such as dust, a dead drive, Fast Startup, RivaTuner and a storage driver, plus
cases whose recipe names the cause but only as one of several. Sherlog named no wrong cause for any of them. The full
list is the output of `sherlog eval tests/public-cases/gate-1c`.

- **One small gap in the case format:** a Kernel-Power 41 crash with no stop code written down matches no recipe, although
  a real record carries code 0 and would match `power-unexpected-shutdown` (Unclear). It doesn't change the score.

## 3e. `gate-1c` after its one top-up: 44 cases, 10 of 11 confident answers correct

ADR 0015 fixed the size, 40 new searches and the stopping rule before any new search was run. The searches gave 297 new
threads. Fifteen met the rules, and an audit removed one, so fourteen cases were added (`pc-2031` to `pc-2045`, without
`pc-2039`). The labels were committed (`b0a5c46`) before scoring, and the set was scored once.

| | First 30 | New 14 | All 44 | Gate needs |
|---|---|---|---|---|
| Cases with a Confirmed or Likely answer | 9 | 2 | **11** | 10 |
| Of those, correct | 8 | 2 | **10 (91%)** | 80% |
| Wrong Confirmed | 0 | 0 | 0 | at most 1 |

- **The new right answers:** pc-2041 (four different stop codes, fixed with other memory) and pc-2043 (a missing Visual
  C++ file).
- **It holds with the debatable label too.** With `pc-2016` labeled the auditor's way (3d), the result is 9 of 11 (82%).
- **What the audit changed before scoring.** It removed pc-2039, whose poster learned about the missing file from a web
  search and showed no Windows message; that would most likely have been another right answer. It took out one invented
  driver reset, added three Kernel-Power 41 events, corrected one evidence line and broadened two labels.

**What this result does and doesn't show**

- **When Sherlog is confident, it's usually right:** 10 of 11 PCs it had never seen.
- **It is confident rarely:** 11 of 44 cases, and only 2 of the new 14. For the other 33 it said Unclear.
- **Two kinds of answer carry the result:** mixed blue screens (6 of 7 right) and missing runtime files (4 of 4).
  App crashes, single-code blue screens and graphics resets still get no confident answer.
- **The sample is small.** With 11 answers, one more wrong one would give 83% and two more 77%.
- **The top-up made passing easier.** The first 30 cases were one answer short, as ADR 0015 says. The bar, the searches and
  the case count were fixed beforehand, and there is no second top-up.
- Three new cases rest on thin evidence: pc-2032, pc-2036 and pc-2038 (a short or unstated time without a crash).
  Sherlog said Unclear on all three, so they don't affect the line.

## 4. Field bundles: 2 received, 0 counting toward accuracy

To fill in as bundles are labeled: precision by label strength, wrong Confirmed, Unclear share (over crashes and over
groups), number of qualifying bundles, and every miss. Bundles stay outside the repo (`docs/field-test.md`); this file
describes them by category only.

So far: 2 bundles, none with a known cause, 0 Confirmed or Likely answers,
**Unclear 37 of 37 crashes (100%)**, 22 of 22 groups.

### own-01: the owner's laptop, 2026-11-27

- **Collected by** double-clicking the kit. 24 crashes in 14 groups over 90 days; the bundle is 14.5 KB.
- **Name removal, checked on that PC:** the PC name, user name, profile path (`\`, `\\` and `/` forms), account SID and
  Microsoft account email were all **not found** anywhere in the bundle. The domain check was skipped (it was
  `WORKGROUP` or the PC name).
- **Owner answers:** a chat app crashes sometimes while working or browsing; nothing changed; nothing tried yet.
- **Labels:** all 14 groups are `unknown`. The answers don't name a cause, and no fix has been tried, so nothing counts
  toward accuracy yet. If the owner updates or reinstalls the chat app, a follow-up a week later could make its label
  `confirmed-by-fix`.
- **What was Unclear:**

  | What crashed | Groups | Crashes | Notes |
  |---|---|---|---|
  | PC-maker and Intel background helpers (power and thermal tuning, networking, device service, audio add-in) | 8 | 15 | Most crash in their own vendor DLL. One service alone has 3 groups and 10 crashes |
  | A .NET chat app | 2 | 2 | One unhandled .NET exception, one crash inside the .NET runtime |
  | Microsoft Store and Windows services | 3 | 6 | Store crashed in a module that had already been unloaded (`…dll_unloaded`); one Windows helper hung twice |
  | A virtual-machine app | 1 | 1 | A hang |

  6 groups matched a recipe, all of them Unclear by design: `runtime-dotnet-unhandled-exception` ×2,
  `windows-app-not-responding` ×2, `runtime-app-fail-fast` and `game-own-code-access-violation`. The other 8 matched none.

- **What it suggests (one bundle, so not acted on yet):** on laptops, the maker's background helpers can be most of
  the list. A recipe for "a background helper crashed in its own files" could explain them honestly, and
  `game-own-code-access-violation` talks about games even when the app is a background service. Wait for more bundles
  before writing recipes from this.
- **Fixed from this bundle:** question 1 listed the chat app twice with no way to tell the two apart. The choices now
  show when each one last happened.

### own-02: the dev PC, 2026-12-23

- **Collected with** `sherlog collect --no-questions`. 13 crashes in 8 groups over 90 days, all Unclear. No labels.
- **It first showed 35 crashes.** 22 were old background reports dated wrongly, or second copies of one black screen.
  Fixed in ADR 0016.
- **What was Unclear:** 4 black-screen reports, 2 other background reports, 2 shutdowns without a blue screen, 3 app
  hangs and 2 Office crashes.

### Can 40% be reached on these two PCs? Not honestly

40% of 37 crashes allows 14 Unclear, so 23 would need a Confirmed or Likely answer.

| What Windows recorded | Crashes | What Sherlog could honestly say |
|---|---|---|
| A program failed in its own folder's files | 14 | **Which program** it points to, but not why |
| A program stopped on its own error | 3 | **Which program** it was, but not why |
| A program failed in a file from elsewhere, or one already unloaded | 4 | Probably that program, but the paths don't prove it |
| App stopped responding | 6 | Nothing: Windows records no reason |
| Background graphics and hardware reports | 6 | What happened, not why. Newer Windows also masks the trigger |
| Shutdown without a blue screen | 2 | Nothing: a power cut and a held power button look the same |
| App failed inside a shared Windows file | 2 | Nothing: the file named is rarely the one at fault |

- **As the 40% line read**, a confident answer names the cause. For these 37 crashes the records support none.
- **If "it's this program, not your PC" also counted**, the best case is 21 explained and 16 Unclear: **43%**, still over.
- Guessing would pass the line and break the promise the accuracy line just showed Sherlog keeps.
- Neither PC has a game crash in its records, so they say little about gamers' PCs.

### The rule that replaced it: a useful answer to every crash (ADR 0017)

Every answer on both PCs was read on 2026-12-23. All 37 crashes (22 groups) say what happened and give at least one thing
to try. 14 crashes also say which program they point to, from the recorded file paths. All 37 stay Unclear.

- **Thin answers:** 7 crashes in 5 groups have no recipe and only general advice, such as "check for updates".
- **Not tested:** whether people find these answers useful, and how the program answer does on a gaming PC, where mods and
  overlays often sit in the game's folder. The public cases can't show it either: they have no file paths.

## How Gate 1 counts Unclear (decided)

The owner decided on 2026-11-26 to **count every crash Sherlog shows**, background live-kernel reports included
(ADR 0009). Since ADR 0017 the share is reported and is no longer a gate line. It is `sherlog eval`'s Unclear share over crashes; the share over groups is shown for context
only.

This is strict. On the dev PC, **41 of 44 crashes** in the last 90 days came out Unclear, and about half of them are
Windows background "live kernel" reports (codes 0x1a8 and 0x1b8) left by short display or driver hiccups. If the field
test fails this line for that reason, the next step is recipes that explain those reports honestly, or grouping that
stops one hiccup from counting as several crashes. Hiding records is not a fix.

## Misses

- **Wrong confident answer on the frozen set:** pc-2018. Sherlog said unstable hardware (Likely); the poster's fix was
  removing Razer Synapse.
- **No confident answer:** 33 of the 44 `gate-1c` cases, and all 37 field crashes (sections 3e and 4).
- Misses on the earlier development sets are listed in sections 3 and 3b.
