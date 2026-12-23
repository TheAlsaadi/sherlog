# Recipe format (v0)

A recipe links something Windows records about a crash to a plain-language cause and to suggested fixes. Recipes live in `library/recipes/`, one YAML file per recipe, and must pass [`library/schema/recipe.schema.json`](../library/schema/recipe.schema.json). The decisions behind the format are in [ADR 0004](adr/0004-recipe-format-v0.md).

Recipes never contain code or commands. In Phase 1 Sherlog only *explains* crashes: fixes are shown as suggestions and nothing is run.

## A complete example

```yaml
id: runtime-vcredist-missing
version: 1
title: Microsoft Visual C++ Redistributable is missing
category: missing-file
references:
  - https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist

# LIKELY: the record names the missing file, and a missing runtime file is the cause (ADR 0011).
match:
  any:
    - source: app-popup
      faulting_module: "vcruntime140*.dll"
    - source: app-popup
      faulting_module: "msvcp140*.dll"

confidence:
  default: likely
  confirmed_when:
    - occurrences_within_days: { count: 3, days: 30 }

diagnosis:
  summary: "This app couldn't start because a Microsoft Visual C++ file it needs isn't installed."

fixes:
  - id: install-vc-redist
    risk: safe
    explain: "Download and install the latest Microsoft Visual C++ Redistributable, then start the app again."
    actions:
      - action: open_url
        params: { url: "https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist" }

examples:
  - source: app-popup
    faulting_module: VCRUNTIME140.dll
```

This is a shortened version of the real recipe in `library/recipes/`.

## Fields

| Field | Required | What it is |
|---|---|---|
| `id` | yes | Lowercase words joined by `-`. Unique across the library. Labels and reports refer to it. |
| `version` | yes | Whole number, starting at 1. Raise it when you change what the recipe matches or says. |
| `title` | yes | Short name for maintainers. Users see `diagnosis.summary` instead. |
| `category` | yes | `crash`, `hang`, `driver-reset`, `bluescreen`, `shutdown` or `missing-file`. |
| `references` | yes | At least one `https://` link supporting the cause and the fixes: vendor docs, Microsoft Learn, or a widely cited bug report. |
| `priority` | no | 1–1000, default 100. Lower wins a tie (see "Which recipe wins"). Broad fallback recipes use a high number. |
| `match.any` | yes, unless `pattern` | One or more conditions. The recipe matches a crash when **any one** condition holds. |
| `pattern` | no | A pattern across all of a PC's blue screens, used **instead of** `match` (see "Patterns across a PC"). |
| `confidence.default` | yes | `likely` or `unclear`. Never `confirmed`: confirmation has to be earned. |
| `confidence.confirmed_when` | no | Rules that raise the diagnosis to Confirmed (see below). |
| `diagnosis.summary` | yes | What happened, in one plain sentence a non-technical person understands. A short second sentence may say how sure we are or name the common causes ("Windows doesn't record which driver."). Under 200 characters. Use "app" for programs in general and "game" only in game-specific recipes; say "blue screen", "graphics driver", "processor" and "memory" rather than technical names. |
| `diagnosis.details` | no | Why this happens, in plain words. |
| `fixes` | no | Suggested fixes, best first. |
| `examples` | yes | At least one crash this recipe must explain (see "Examples"). |

### Conditions

A condition names an evidence `source` and at least one other field. **Every field in a condition must hold for the same crash.**

| Field | Compared with |
|---|---|
| `source` | `application-error` (Application Error 1000), `application-hang` (1002), `wer` (Windows Error Reporting 1001, live kernel events), `display-reset` (Display 4101), `bugcheck` (blue screen), `kernel-power` (unexpected shutdown, 41), `app-popup` (an app couldn't start because a DLL is missing: Application Popup 26), `reliability` (Reliability Monitor) |
| `app_name` | The app's file name, for example `Game.exe`. `*` matches any run of characters. |
| `faulting_module` | The file that failed, for example `nvwgf2umx.dll`; the driver name for display resets (`nvlddmkm`); the missing DLL for `app-popup` (`VCRUNTIME140.dll`). `*` allowed. |
| `exception_code` | `0x` plus 8 lowercase hex digits, for example `"0xc0000005"`. Quote it. |
| `bugcheck_code` | Same format, for example `"0x00000116"`. |
| `event_name` | The Windows Error Reporting event name, for example `LiveKernelEvent`. |
| `provider`, `event_id` | The event-log provider name and event ID, for rare cases the source alone doesn't pin down. |
| `message_contains` | Text that must appear in the event's message. Avoid it when a structured field exists: messages are translated on non-English Windows. |

Text comparisons ignore upper and lower case.

### Which recipe wins

When several recipes match the same crash group, Sherlog picks:

1. the one whose matching condition constrains the **most fields** (most specific),
2. then the lower `priority` number,
3. then the recipe `id` in alphabetical order.

So a recipe for "`Game.exe` crashing in `FakeOverlay64.dll`" beats a general "crash in an overlay DLL" recipe, and both beat a fallback recipe with `priority: 900`.

A field with a wildcard counts the same as an exact one, so `nv*.dll` and `nvwgf2umx.dll` are equally specific. Don't add fields only to win a tie; use `priority`, and let the `examples` test show you any overlap.

### Confidence

- A matched recipe gives its `confidence.default` (Likely or Unclear).
- **Choose Likely only when the record narrows the cause to what the summary names** (ADR 0011). Say in the recipe's
  comment what in the record does that. A record that shows what happened but leaves the cause open (a graphics
  timeout can be the driver, an overclock, heat, power or memory) is Unclear.
- A **Likely** recipe becomes **Confirmed** when any `confirmed_when` rule holds. `occurrences_within_days: {count: 3, days: 7}` means at least 3 crashes in the group within the 7 days ending at the most recent one (`count` 3–100, `days` 1–365). The window ends at the latest crash, not today, so a bundle diagnosed later gets the same answer.
- An **Unclear** recipe stays Unclear however often the crash repeats: repeats make a problem more certain, not its cause.
- A crash group no recipe matches is **Unclear**. Sherlog still says what it knows: the app, the file that failed, the error code and how often it happened.

### Patterns across a PC

Some causes show only across several crash groups. A recipe with a `pattern` block instead of `match` looks at all the
blue screens on the PC ([ADR 0013](adr/0013-pc-level-pattern-for-mixed-blue-screens.md)):

```yaml
category: bluescreen
pattern:
  distinct_stop_codes: { count: 3, days: 30 }
```

- **Blue screens** are `bugcheck` records, `kernel-power` records with a non-zero stop code and Reliability Monitor
  blue-screen rows. Live-kernel reports (`wer`) and Kernel-Power 41 with stop code 0 aren't blue screens and don't
  count.
- The pattern holds when the blue screens within `days` days, ending at the PC's most recent blue screen, have at
  least `count` **different** non-zero stop codes (`count` 3–20, `days` 1–90). Repeats of one code count once.
- When it holds, the recipe explains **every** blue-screen group with a crash in that window, and it wins over
  single-code recipes. Other groups are diagnosed as usual. Between pattern recipes, the lower `priority`, then the
  `id`, wins.
- A pattern recipe has `category: bluescreen` and no `confirmed_when`: the pattern already uses the repeats, so it can
  say Likely at most.
- Its `examples` together describe one PC: each entry is one blue screen. The library test diagnoses them all
  together and checks every group lands on the recipe, so list at least `count` different stop codes.

### Fixes

| Field | What it is |
|---|---|
| `id` | Lowercase words joined by `-`. |
| `risk` | `safe`, `moderate` or `advanced`. |
| `explain` | What the fix does and why, in plain words. |
| `actions` | Steps from the approved-actions list only (see "Approved actions"). |
| `when` | Conditions that need the change timeline (Phase 2). Recorded now, not checked yet. |
| `verify.no_recurrence_days` | How many crash-free days count as "fixed". |

### Approved actions

| Action | `params` | Lowest `risk` | Allowed when Unclear |
|---|---|---|---|
| `show_guidance` | `guide`: a guide name, for example `update-bios` | `safe` | Yes |
| `open_settings_page` | `uri`: one of the approved `ms-settings:` pages | `safe` | Yes |
| `open_url` | `url`: an `https://` link to an approved site | `safe` | Yes |
| `verify_game_files` | none: Sherlog finds the game itself | `safe` | Yes |
| `run_system_check` | `check`: `dism` or `sfc` | `moderate` | Yes: it only looks, and offers the repair if it finds damage |
| `disable_startup_entry` | `program`: a file name such as `Example.exe` | `moderate` | **No** |

- A recipe with a missing, extra or unapproved parameter doesn't load.
- `run_system_check` and `disable_startup_entry` must be the only action in their fix, so one approval means one change.
- The approved sites and pages are in `src/Sherlog.Fixes/Actions/AllowedLinks.cs`. Adding one needs the owner's approval.
- The reasons are in [approved-actions.md](approved-actions.md), [ADR 0020](adr/0020-approved-actions-for-the-first-release.md)
  and [ADR 0021](adr/0021-changes-need-likely-or-confirmed.md).

### Guides

Every guide a recipe names is a file in `library/guides/`, named after the guide: `update-bios.md`.

```markdown
# Update the app or game

1. Save your work and close the app.
2. Install the update.

Source: https://example.com/the-page-the-steps-come-from
```

- One `#` title, 1 to 8 numbered steps with each step on one line, and an `https://` source as the last line.
- Write steps anyone can follow, and say what to expect, for example that the screen may flicker.
- Never tell people to turn off or remove a security feature or an antivirus.
- Tests fail if a recipe names a guide that doesn't exist, or if no recipe uses a guide.

### Examples

Each entry under `examples` is the evidence of one crash this recipe must explain: a `source` plus the fields Windows would record (no wildcards). A test diagnoses every example against the **whole** library and fails if it lands on a different recipe or none. If your new recipe overlaps an existing one, that test tells you in your pull request. A pattern recipe's examples are diagnosed together, as one PC (see "Patterns across a PC").

## Checking a recipe

```powershell
dotnet test
```

CI also validates every file in `library/recipes/` against the schema. The schema checks a fix's shape only; the tests
check the approved actions and their parameters.
