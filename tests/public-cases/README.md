# Solved public cases

Real crashes from solved tech-support threads, used by Gate 1 to measure accuracy (ADR 0010). Each `*.yaml` file is
one thread. `sherlog eval <folder>` scores every case in a folder:

```powershell
dotnet run --project src/Sherlog.Cli -- eval tests/public-cases/gate-1
```

## Sets

| Folder | Status | Use |
|---|---|---|
| `gate-1/` | **Development set** since 2026-11-27: scored at 56%, then recipes were changed from its misses (ADR 0011) | For checking recipe changes only. Gate 1's accuracy line needs a fresh set |
| `gate-1b/` | **Development set** since 2026-11-27: frozen and scored once (2 of 2 confident answers correct, short of the 10 needed), then the mixed blue-screen rule (ADR 0013) was designed from its pattern. 29 independent cases: pc-1004 is the same thread as `gate-1`'s pc-0001 | For checking recipe changes only. Not edited except to fix a copying mistake; any fix is listed in the gate file |
| `gate-1c/` | Frozen when merged; 44 cases, collected 2026-12-23 (30, then 14 more under ADR 0015) | Gate 1's accuracy line. No thread was used in `gate-1` or `gate-1b`. Don't tune recipes to its misses; if you do, it becomes a development set |

## Labeling convention (from `gate-1c` on)

`true_cause` is a recipe only when **both** hold:

1. **Its match fits the crash recorded.** One of its `match` conditions fits a crash in the case, or, for a pattern
   recipe (ADR 0013), the case's crashes fit its `pattern`. A recipe for a 0x124 blue screen can't label an app crash
   or a 0x3B blue screen, and an antivirus-file recipe can't label a blue screen.
2. **Its summary names the cause the fix addressed**, even if broadly. For example, the 0x124 recipe's "an
   overclock, overheating, or a faulty part" covers a 0x124 case fixed by a new power supply, and the mixed
   blue-screen recipe's "unstable hardware or settings" covers blue screens of 3 or more stop codes fixed by new
   memory, a new processor or a BIOS setting.

Otherwise use `none:<short-name>`, for example `none:faulty-ram-stick` for display resets fixed by new memory.

This replaces the ADR 0011 wording ("the recipe whose summary names the cause"), which didn't say the recipe must fit
the crash. `gate-1b` applied that wording literally, so 13 of its 21 recipe labels name a recipe that can't match the
case's crashes (`docs/gates/phase-1.md`). `gate-1` and `gate-1b` keep their labels as written.

## Case format

```yaml
format: 1
id: pc-0001                           # lowercase letters, digits, dashes; same as the file name
source_url: https://…                 # the thread (https only)
retrieved: 2026-11-27                 # when it was read
query: q01                            # which search in the list below found it
windows: Windows 11 23H2              # optional, as the post says
crashes:                              # what Windows recorded, as the post shows it
  - source: application-error         # application-error, application-hang, wer, display-reset,
                                      # bugcheck, kernel-power or app-popup
    app_name: game.exe                # optional
    faulting_module: nvwgf2umx.dll    # optional (file name only)
    exception_code: "0xc0000005"      # optional
    bugcheck_code: "0x00000116"       # optional (blue screens, live-kernel reports)
    event_name: LiveKernelEvent       # optional (Windows Error Reporting reports)
    count: 3                          # how many times, if the post says (default 1)
    days: 5                           # over how many days, if the post says (default 1)
truth:
  true_cause: gpu-nvidia-driver-reset # a recipe id, or none:<short-name> if no recipe describes the cause
  label_strength: owner-reported      # confirmed-by-fix (stayed fixed 7+ days) or owner-reported
  evidence: "Poster rolled back the driver; no crashes since." # one line, in our own words
```

Write only facts from the post, in our own words. No user names, no quoted text, no screenshots.

## Rules for collecting (ADR 0010)

A thread is used only when:

1. the post gives at least one recorded fact Sherlog reads (faulting module, exception code, stop code or live-kernel
   event name);
2. the person who had the crash says which fix stopped it;
3. the fix is specific enough to name a cause.

For each search below, go through the results in order and keep **every** thread that meets the rules, up to 3 per
search. Never skip a thread because of what Sherlog would say about it. Write the label from the thread **before**
running Sherlog on it.

**One thread, one case, across all sets.** A thread already used in any set is excluded, even when a search shows it
under a different link. Compare the thread, not the URL:

- **Microsoft Q&A:** a link like `learn.microsoft.com/en-us/answers/a/<n>` points to one answer inside a question.
  Open it and compare the question it belongs to (`/answers/questions/<id>/…`) with the questions already used.
- **Other sites:** compare the thread's own id (for example Tom's Hardware's `.<number>/` at the end of the thread
  link) and its title, ignoring page numbers, `#post` anchors and tracking parameters.

`gate-1b`'s pc-1004 (`learn.microsoft.com/en-us/answers/a/6975849`) turned out to be the same thread as `gate-1`'s
pc-0001 (`…/answers/questions/4155833/…`), so `gate-1b` has 29 independent cases, not 30.

## Fixed searches for `gate-1`

Written before collecting started (2026-11-27). Each is run as a web search; results come from any tech-support site.

| Id | Search | Covers |
|---|---|---|
| q01 | `"Faulting module name" nvwgf2umx.dll crash solved` | App crash in the NVIDIA user-mode driver |
| q02 | `"Faulting module name" amdxx64.dll OR atidxx64.dll crash fixed` | App crash in the AMD user-mode driver |
| q03 | `"Faulting module name: ucrtbase.dll" 0xc0000409 solved` | Fast-fail crashes |
| q04 | `"Faulting module name: KERNELBASE.dll" 0xe0434352 solved` | .NET app crashes |
| q05 | `"Faulting module name" GameOverlayRenderer64.dll OR DiscordHook64.dll OR RTSSHooks64.dll solved` | Overlay crashes |
| q06 | `"nvlddmkm stopped responding and has successfully recovered" solved` | NVIDIA driver resets |
| q07 | `"amdkmdag stopped responding" OR "amdwddmg stopped responding" solved` | AMD driver resets |
| q08 | `"rebooted from a bugcheck" 0x00000116 solved` | Graphics timeout blue screens |
| q09 | `"rebooted from a bugcheck" 0x0000001a solved` | Memory-management blue screens |
| q10 | `"rebooted from a bugcheck" 0x00000124 solved` | Hardware-error (WHEA) blue screens |
| q11 | `"Kernel-Power" "event 41" "BugcheckCode 0" solved` | Unexpected shutdowns |
| q12 | `"VCRUNTIME140.dll was not found" OR "MSVCP140.dll was not found" fixed` | Missing runtime |
| q13 | `"LiveKernelEvent" 141 solved` | Live-kernel graphics reports |
| q14 | `"Application Hang" "event 1002" solved` | App hangs |

Each of q01–q14 was run twice on 2026-11-27, in standard and then extended mode, and the results of both were
checked in order. About 230 threads were read; 14 met the rules.

### Added 2026-11-27: solved-tag searches (ADR 0010 amendment)

Added because q01–q14 yielded too few cases. Written before any of them was run. Same rules and same order-taking,
up to 3 kept per search. A site's "solved" tag only finds the thread; the poster must still confirm the fix in the
thread itself (rule 2).

| Id | Search | Covers |
|---|---|---|
| q15 | `site:forums.tomshardware.com "[SOLVED]" "faulting module name"` | App crashes |
| q16 | `site:forums.tomshardware.com "[SOLVED]" "rebooted from a bugcheck"` | Blue screens |
| q17 | `site:forums.tomshardware.com "[SOLVED]" nvlddmkm "stopped responding"` | Graphics driver resets |
| q18 | `site:tenforums.com "Solved" BSOD bugcheck` | Blue screens |
| q19 | `site:elevenforum.com "Solved" BSOD` | Blue screens |
| q20 | `site:reddit.com/r/techsupport solved "faulting module name"` | App crashes |
| q21 | `site:reddit.com/r/techsupport solved LiveKernelEvent` | Live-kernel reports |
| q22 | `site:tenforums.com "Solved" "faulting module"` | App crashes |

## Fixed searches for `gate-1b`

`gate-1b` is the fresh set for Gate 1's accuracy line (ADR 0010: `gate-1` became a development set under ADR 0011).
Labels follow the convention above. The list below was written on 2026-11-27 **before any search was run**, and it
reuses none of the exact query texts of q01–q22. Same rules as for `gate-1`: each search is run in standard mode (and
extended mode when standard gives few threads), results are taken in order, every thread that meets the three rules
is kept up to 3 per search, and URLs already in `gate-1/` are excluded. If these run dry before 30 cases, more
searches are added to this section, written down before they are run.

| Id | Search | Covers |
|---|---|---|
| q101 | `"Faulting module name: nvwgf2umx.dll" game crashing fixed by` | App crash in the NVIDIA user-mode driver |
| q102 | `"Faulting module name: atidxx64.dll" OR "amdxx64.dll" game crashes fixed` | App crash in the AMD user-mode driver |
| q103 | `"Faulting module name: igd10iumd64.dll" OR "igdumdim64.dll" crash fixed` | App crash in the Intel user-mode driver |
| q104 | `"Faulting module name: ntdll.dll" "0xc0000374" heap corruption fixed` | Heap-corruption crashes |
| q105 | `"Faulting module name: KERNELBASE.dll" "0xc0000005" OR "0x80000003" fixed` | Crashes inside a Windows system file |
| q106 | `"Faulting module name: ucrtbase.dll" "0xc0000409" game crash fixed by` | Fast-fail crashes in games |
| q107 | `"Faulting module name: clr.dll" OR "coreclr.dll" crash fixed .NET` | .NET runtime crashes |
| q108 | `"Faulting module name: d3d11.dll" OR "dxgi.dll" OR "d3d12.dll" crash fixed` | Direct3D crashes |
| q109 | `"Faulting module name" "MSVCP140.dll" OR "VCRUNTIME140.dll" crash solved` | Crashes inside the C++ runtime |
| q110 | `"Faulting module name" "0xc000001d" illegal instruction game crash solved` | Illegal-instruction crashes |
| q111 | `"Faulting module name" BEClient OR EasyAntiCheat OR vgk crash solved` | Anti-cheat crashes |
| q112 | `"Faulting module name" overlay OR hook dll crash disabled fixed game` | Overlay and injected-DLL crashes |
| q113 | `"Faulting module name" avghookx OR aswhook OR atcuf64 OR sysfer crash fixed` | Security-software crashes |
| q114 | `"Faulting application name" "Application Hang" "stopped interacting with Windows" fixed` | App hangs |
| q115 | `"Display driver nvlddmkm stopped responding and has successfully recovered" fixed by` | NVIDIA driver resets |
| q116 | `"Display driver amdkmdap stopped responding" OR "amdwddmg stopped responding" fixed by` | AMD driver resets |
| q117 | `"Display driver igfx stopped responding" OR "igfxn stopped responding" fixed` | Intel driver resets |
| q118 | `"VIDEO_TDR_FAILURE" bugcheck "0x00000116" fixed by` | Graphics timeout blue screens |
| q119 | `"LiveKernelEvent" "WATCHDOG" OR "141" OR "117" "Hardware Error" fixed by` | Live-kernel graphics reports |
| q120 | `"WHEA_UNCORRECTABLE_ERROR" "0x124" fixed by` | Hardware-error blue screens |
| q121 | `"MEMORY_MANAGEMENT" OR "PAGE_FAULT_IN_NONPAGED_AREA" "0x0000001a" OR "0x00000050" fixed by` | Memory blue screens |
| q122 | `"DRIVER_IRQL_NOT_LESS_OR_EQUAL" OR "IRQL_NOT_LESS_OR_EQUAL" "0x000000d1" OR "0x0000000a" fixed` | Driver blue screens |
| q123 | `"SYSTEM_SERVICE_EXCEPTION" OR "KERNEL_SECURITY_CHECK_FAILURE" "0x0000003b" OR "0x00000139" fixed` | Blue screens in system services |
| q124 | `"CRITICAL_PROCESS_DIED" OR "DPC_WATCHDOG_VIOLATION" OR "CLOCK_WATCHDOG_TIMEOUT" fixed by` | Watchdog and critical-process blue screens |
| q125 | `"INACCESSIBLE_BOOT_DEVICE" OR "KERNEL_DATA_INPAGE_ERROR" OR "NTFS_FILE_SYSTEM" bugcheck fixed` | Disk-related blue screens |
| q126 | `"Kernel-Power" "41" "BugcheckCode" "0" random restart fixed by` | Unexpected shutdowns |
| q127 | `"The system has rebooted without cleanly shutting down" Kernel-Power 41 power supply OR RAM fixed` | Unexpected shutdowns |
| q128 | `"was not found" "VCRUNTIME140_1.dll" OR "MSVCP140.dll" OR "api-ms-win-crt-runtime" fixed by installing` | Missing C++ runtime |
| q129 | `"xinput1_3.dll" OR "d3dx9_43.dll" OR "MSVCR100.dll" "was not found" fixed by installing` | Missing DirectX or old runtime |
| q130 | `"Application Popup" OR "System Error" "was not found" dll game won't start fixed` | Missing-file startup failures |
| q131 | `".NET" "Application Error" "0xe0434352" "Exception info" fixed by` | .NET unhandled exceptions |
| q132 | `site:answers.microsoft.com OR site:learn.microsoft.com/en-us/answers "bugcheck" "I fixed it by"` | Blue screens, Microsoft Q&A |
| q133 | `site:forums.tomshardware.com "faulting module name" "fixed it" OR "problem solved"` | App crashes, Tom's Hardware |
| q134 | `site:steamcommunity.com "Faulting module name" "fixed" crash discussion` | Game crashes, Steam |
| q135 | `site:reddit.com "Faulting module name" "fixed it" OR "that fixed" crash` | App crashes, Reddit |
| q136 | `site:reddit.com "rebooted from a bugcheck" "fixed" OR "solved"` | Blue screens, Reddit |
| q137 | `site:github.com issues "Faulting module name" windows crash fixed by` | App crashes, GitHub issues |
| q138 | `site:community.adobe.com OR site:dell.com/community "Faulting module name" fixed` | App crashes, vendor communities |

### Added 2026-11-27 for `gate-1b`: more searches (q139–q160)

Added because q101–q138 (standard mode) gave too few cases from about 300 threads read: most Microsoft Q&A threads end
without a word from the poster. Written before any of these were run. Same rules and same order-taking. Several aim at
sites where posters more often report back (Tom's Hardware solved threads, Steam discussions, vendor communities).

| Id | Search | Covers |
|---|---|---|
| q139 | `forums.tomshardware.com [SOLVED] BSOD PAGE_FAULT_IN_NONPAGED_AREA replaced RAM` | Memory blue screens |
| q140 | `forums.tomshardware.com [SOLVED] WHEA_UNCORRECTABLE_ERROR 0x124 fixed` | Hardware-error blue screens |
| q141 | `forums.tomshardware.com [SOLVED] "stopped responding and has successfully recovered" fixed` | Graphics driver resets |
| q142 | `forums.tomshardware.com [SOLVED] Kernel-Power 41 random restart fixed` | Unexpected shutdowns |
| q143 | `forums.tomshardware.com [SOLVED] game crashes "faulting module" fixed` | App crashes |
| q144 | `forums.tomshardware.com [SOLVED] KERNEL_DATA_INPAGE_ERROR OR CRITICAL_PROCESS_DIED BSOD` | Disk and critical-process blue screens |
| q145 | `forums.tomshardware.com [SOLVED] DRIVER_IRQL_NOT_LESS_OR_EQUAL OR SYSTEM_SERVICE_EXCEPTION BSOD` | Driver blue screens |
| q146 | `forums.tomshardware.com [SOLVED] VIDEO_TDR_FAILURE nvlddmkm OR atikmpag` | Graphics timeout blue screens |
| q147 | `forums.tomshardware.com [SOLVED] MEMORY_MANAGEMENT 0x1a BSOD` | Memory blue screens |
| q148 | `steamcommunity.com discussions "Faulting module name" "I fixed it"` | Game crashes, Steam |
| q149 | `steamcommunity.com discussions crash "Event Viewer" "exception code" "solved by"` | Game crashes, Steam |
| q150 | `techcommunity.microsoft.com "faulting module" crash resolved` | App crashes |
| q151 | `community.adobe.com "faulting module" crash "solved" OR "fixed" Windows` | App crashes, Adobe |
| q152 | `"Application Error" "faulting module" "after updating" crash fixed rolled back` | App crashes after updates |
| q153 | `"Faulting module name" crash "disabled" "no more crashes" overlay OR antivirus` | Overlay and security-software crashes |
| q154 | `"stopped responding and has successfully recovered" "after I replaced" OR "turned out to be"` | Graphics driver resets |
| q155 | `"LiveKernelEvent" 141 OR 117 "problem went away" OR "turned out to be"` | Live-kernel graphics reports |
| q156 | `"Kernel-Power" 41 "after replacing" OR "turned out to be" power supply stopped restarting` | Unexpected shutdowns |
| q157 | `"bugcheck" "0x00000124" OR "0x00000116" "turned out to be" OR "problem went away"` | Hardware-error and graphics blue screens |
| q158 | `"was not found" "VCRUNTIME140.dll" OR "MSVCP140.dll" game "that worked" OR "problem solved"` | Missing runtime |
| q159 | `"Application Hang" "Event 1002" "turned out to be" OR "solved" fixed` | App hangs |
| q160 | `"Faulting module name" "0xc0000005" "turned out to be" OR "culprit was" crash` | App crashes |

### Added 2026-11-27 for `gate-1b`: more Tom's Hardware solved-thread searches (q161–q175)

q139–q147 found that Tom's Hardware threads, where posters tend to report back, qualified more often than other sites.
These variations were written before any of them was run. Same rules.

| Id | Search | Covers |
|---|---|---|
| q161 | `forums.tomshardware.com [SOLVED] "stopped responding" nvlddmkm replaced OR rolled back` | Graphics driver resets |
| q162 | `forums.tomshardware.com [SOLVED] random shutdown power supply replaced fixed` | Unexpected shutdowns |
| q163 | `forums.tomshardware.com [SOLVED] BSOD "new RAM" OR "bad RAM" fixed` | Memory blue screens |
| q164 | `forums.tomshardware.com [SOLVED] BSOD graphics driver rollback fixed` | Driver blue screens |
| q165 | `forums.tomshardware.com [SOLVED] BSOD XMP OR overclock disabled fixed` | Overclock-related blue screens |
| q166 | `forums.tomshardware.com [SOLVED] game crashes to desktop "Application Error" event viewer` | App crashes |
| q167 | `forums.tomshardware.com [SOLVED] LiveKernelEvent OR "event 141"` | Live-kernel reports |
| q168 | `forums.tomshardware.com [SOLVED] 0xc0000005 crash overclock OR undervolt OR XMP` | App crashes |
| q169 | `forums.tomshardware.com [SOLVED] amdkmdag OR atikmpag black screen driver timeout` | AMD driver resets |
| q170 | `forums.tomshardware.com [SOLVED] WHEA Logger 0x124 CPU voltage OR BIOS` | Hardware-error blue screens |
| q171 | `forums.tomshardware.com [SOLVED] CLOCK_WATCHDOG_TIMEOUT OR DPC_WATCHDOG_VIOLATION` | Watchdog blue screens |
| q172 | `forums.tomshardware.com [SOLVED] "VCRUNTIME140" OR "MSVCP140" OR "xinput1_3" missing` | Missing runtime |
| q173 | `forums.tomshardware.com [SOLVED] application "not responding" freezing "event 1002" OR hang` | App hangs |
| q174 | `forums.tomshardware.com [SOLVED] SYSTEM_THREAD_EXCEPTION_NOT_HANDLED OR KMODE_EXCEPTION_NOT_HANDLED` | Driver blue screens |
| q175 | `forums.tomshardware.com [SOLVED] UNEXPECTED_STORE_EXCEPTION OR "INACCESSIBLE_BOOT_DEVICE" OR NTFS_FILE_SYSTEM` | Disk-related blue screens |

### Added 2026-11-27 for `gate-1b`: posts where the poster writes up their own fix (q176–q190)

q101–q175 gave about 18 cases from over 400 threads, and the best ones were threads where the poster came back to say
what fixed it. These searches aim at that kind of post. Written before any of them was run. Same rules.

| Id | Search | Covers |
|---|---|---|
| q176 | `"how I fixed" "Faulting module name" crash game Windows` | App crashes |
| q177 | `"how I fixed" BSOD bugcheck "my fix"` | Blue screens |
| q178 | `"[Fixed]" CTD "exception code" forum` | Game crashes |
| q179 | `"what fixed it for me" "Faulting module name"` | App crashes |
| q180 | `"my solution" "nvlddmkm" OR "amdkmdag" display driver stopped responding` | Graphics driver resets |
| q181 | `"for anyone else" "faulting module" "the fix was"` | App crashes |
| q182 | `"for anyone with this problem" bugcheck "the fix was" OR "what worked"` | Blue screens |
| q183 | `"LiveKernelEvent" "for anyone" "what worked" OR "the fix was"` | Live-kernel reports |
| q184 | `"Kernel-Power" 41 "for anyone" "the fix was" OR "what worked"` | Unexpected shutdowns |
| q185 | `"was not found" "for anyone" "what worked" OR "the fix was" dll game launch` | Missing runtime |
| q186 | `forums.flightsimulator.com "[Fixed]" OR "solved" CTD "exception code" OR "faulting module"` | Game crashes |
| q187 | `forums.ageofempires.com OR forum.paradoxplaza.com crash "faulting module" "fixed it"` | Game crashes |
| q188 | `github.com issues Windows crash "0xc0000005" "faulting module" "was caused by" OR "fixed by updating"` | App crashes, GitHub issues |
| q189 | `community.adobe.com "faulting module" "solved" "I fixed" Photoshop OR Premiere OR Lightroom` | App crashes, Adobe |
| q190 | `forums.unrealengine.com OR forum.unity.com "faulting module" crash "fixed by" Windows editor` | App crashes, game engines |

### Added 2026-11-27 for `gate-1b`: more Tom's Hardware searches by outcome wording (q191–q200)

Written before any of them was run. Tom's Hardware threads gave the best yield so far, so these vary the wording that
solved threads tend to contain. Same rules.

| Id | Search | Covers |
|---|---|---|
| q191 | `forums.tomshardware.com [SOLVED] BSOD "replaced the" PSU OR RAM OR GPU "no more"` | Blue screens |
| q192 | `forums.tomshardware.com [SOLVED] "stopped crashing" after BIOS update OR "BIOS update" BSOD` | Blue screens |
| q193 | `forums.tomshardware.com [SOLVED] ntoskrnl.exe BSOD "was the RAM" OR "was the PSU" OR "was the GPU"` | Blue screens |
| q194 | `forums.tomshardware.com [SOLVED] random restarts "event 41" "it was the"` | Unexpected shutdowns |
| q195 | `forums.tomshardware.com [SOLVED] game crashing "0xc0000005" "it was the"` | App crashes |
| q196 | `forums.tomshardware.com [SOLVED] nvlddmkm OR LiveKernelEvent "it was the"` | Graphics driver resets |
| q197 | `forums.tomshardware.com [SOLVED] WHEA "it was the"` | Hardware-error blue screens |
| q198 | `forums.tomshardware.com [SOLVED] BSOD "Core Performance Boost" OR "Precision Boost" OR XMP disabled stable` | Overclock-related blue screens |
| q199 | `forums.tomshardware.com [SOLVED] GPU undervolt OR underclock black screen crash fixed` | Graphics driver resets |
| q200 | `forums.tomshardware.com [SOLVED] "Application Error" OR "Event ID 1000" crash fixed "it was"` | App crashes |

### Added 2026-11-27 for `gate-1b`: other forums (q201–q210)

q101–q200 gave 24 cases from about 550 threads, short of 30. These aim at other forums where posters report back.
Written before any of them was run. Same rules.

| Id | Search | Covers |
|---|---|---|
| q201 | `forums.tomsguide.com [SOLVED] BSOD bugcheck fixed replaced` | Blue screens |
| q202 | `forums.tomsguide.com [SOLVED] "stopped responding" display driver OR LiveKernelEvent fixed` | Graphics driver resets |
| q203 | `forums.tomsguide.com [SOLVED] random restart Kernel-Power 41 fixed` | Unexpected shutdowns |
| q204 | `bleepingcomputer.com forums BSOD bugcheck "the problem was" OR "fixed it"` | Blue screens |
| q205 | `forums.anandtech.com BSOD OR "Kernel-Power" fixed "it was the"` | Blue screens, shutdowns |
| q206 | `overclock.net BSOD WHEA OR 0x124 OR LiveKernelEvent "it was the" fixed` | Hardware-error blue screens |
| q207 | `techsupportforum.com OR geekstogo.com BSOD crash bugcheck "problem solved"` | Blue screens |
| q208 | `forums.whirlpool.net.au BSOD OR "Kernel-Power" crash fixed "it was"` | Blue screens, shutdowns |
| q209 | `forum.notebookreview.com OR community.acer.com OR forums.lenovo.com BSOD OR "stopped responding" fixed laptop` | Laptop crashes |
| q210 | `windowscentral.com forums OR howtogeek.com BSOD crash fixed bugcheck` | Blue screens |

### Added 2026-11-27 for `gate-1b`: Tom's Hardware solved threads by symptom (q211–q226)

q201–q210 (other forums) gave no new cases, so these go back to Tom's Hardware solved threads with more symptom
wording. Written before any of them was run. Same rules.

| Id | Search | Covers |
|---|---|---|
| q211 | `forums.tomshardware.com [SOLVED] game crash to desktop nvidia driver fixed` | App crashes |
| q212 | `forums.tomshardware.com [SOLVED] games crash AMD Radeon driver timeout fixed` | App crashes, graphics resets |
| q213 | `forums.tomshardware.com [SOLVED] PC freezes random event viewer fixed` | Hangs |
| q214 | `forums.tomshardware.com [SOLVED] BSOD 0x0000009f OR 0x0000001e OR 0x0000007e fixed` | Blue screens |
| q215 | `forums.tomshardware.com [SOLVED] BSOD SSD OR HDD replaced fixed kernel data inpage` | Disk-related blue screens |
| q216 | `forums.tomshardware.com [SOLVED] BSOD new build motherboard replaced fixed` | Blue screens |
| q217 | `forums.tomshardware.com [SOLVED] BSOD after Windows update rolled back fixed` | Blue screens |
| q218 | `forums.tomshardware.com [SOLVED] BSOD driver uninstalled fixed dump` | Driver blue screens |
| q219 | `forums.tomshardware.com [SOLVED] application not responding hang fixed program` | App hangs |
| q220 | `forums.tomshardware.com [SOLVED] BSOD overheating CPU cooler fixed` | Blue screens |
| q221 | `forums.tomshardware.com [SOLVED] BSOD network OR wifi OR audio OR USB driver fixed` | Driver blue screens |
| q222 | `forums.tomshardware.com [SOLVED] laptop random shutdown battery OR charger fixed Kernel-Power` | Unexpected shutdowns |
| q223 | `forums.tomshardware.com [SOLVED] PC crash during gaming PSU replaced fixed` | Unexpected shutdowns, crashes |
| q224 | `forums.tomshardware.com [SOLVED] BSOD Curve Optimizer OR undervolt Ryzen WHEA fixed` | Hardware-error blue screens |
| q225 | `forums.tomshardware.com [SOLVED] MEMORY_MANAGEMENT OR PAGE_FAULT_IN_NONPAGED_AREA RAM replaced fixed` | Memory blue screens |
| q226 | `forums.tomshardware.com [SOLVED] IRQL_NOT_LESS_OR_EQUAL RAM OR driver fixed` | Driver blue screens |

### Added 2026-11-27 for `gate-1b`: more Tom's Hardware solved threads by fix wording (q227–q236)

q101–q226 gave 26 cases from about 665 threads, still short of 30. Written before any of these were run. Same rules.

| Id | Search | Covers |
|---|---|---|
| q227 | `forums.tomshardware.com [SOLVED] BSOD RMA CPU OR GPU OR motherboard "no more BSOD"` | Blue screens |
| q228 | `forums.tomshardware.com [SOLVED] BSOD chipset driver fixed WHEA OR clock watchdog` | Hardware-error blue screens |
| q229 | `forums.tomshardware.com [SOLVED] GPU RMA new card fixed nvlddmkm OR atikmpag BSOD` | Graphics blue screens |
| q230 | `forums.tomshardware.com [SOLVED] BIOS update fixed random restart OR BSOD Ryzen OR Intel` | Unexpected shutdowns, blue screens |
| q231 | `forums.tomshardware.com [SOLVED] Intel 13th OR 14th gen crashes 0xc0000005 OR BSOD voltage microcode fixed` | App crashes, blue screens |
| q232 | `forums.tomshardware.com [SOLVED] Windows 11 BSOD 24H2 driver fixed` | Driver blue screens |
| q233 | `forums.tomshardware.com [SOLVED] SATA cable OR power cable OR RAM slot BSOD fixed` | Blue screens |
| q234 | `forums.tomshardware.com [SOLVED] antivirus OR Malwarebytes OR Norton uninstalled BSOD fixed` | Security-software blue screens |
| q235 | `forums.tomshardware.com [SOLVED] MSI Afterburner OR RTSS OR Razer OR iCUE uninstalled BSOD OR crash fixed` | Overlay and tuning-tool crashes |
| q236 | `forums.tomshardware.com [SOLVED] hibernation OR fast startup disabled BSOD OR crash fixed` | Blue screens, shutdowns |

### Added 2026-11-27 for `gate-1b`: last additions (q237–q240)

Written before any of them were run, and before q232 and q236 (already listed above) were run. Same rules.

| Id | Search | Covers |
|---|---|---|
| q237 | `forums.tomshardware.com [SOLVED] "stopped responding and has successfully recovered" Event 4101 AMD OR NVIDIA fixed by` | Graphics driver resets |
| q238 | `forums.tomshardware.com [SOLVED] laptop BSOD Dell OR HP OR Lenovo OR Asus fixed` | Laptop blue screens |
| q239 | `forums.tomshardware.com [SOLVED] ntdll.dll OR KERNELBASE.dll crash fixed game` | App crashes |
| q240 | `forums.tomshardware.com [SOLVED] dxgkrnl OR dxgmms2 OR "video scheduler" BSOD fixed` | Graphics blue screens |

### What was run for `gate-1b`

Of the searches listed above (q101–q240), q151, q155, q158, q188, q190 and q210 were written but never run. The others
were run in standard mode, and a number also in extended mode. About 730 threads were opened or attempted, and 30 met
the rules. Cases `pc-1001` to `pc-1030` are in `gate-1b/`; `query` names the search whose results first showed the
thread. Labels follow the convention above, taken literally: a replaced processor, motherboard or power supply is
labeled with the 0x124 recipe, whose summary names "a faulty part", and a memory fix with the memory recipe.

## Fixed searches for `gate-1c`

`gate-1c` is the fresh set for Gate 1's accuracy line, after `gate-1` (ADR 0011) and `gate-1b` (ADR 0013) became
development sets. The list below was written on 2026-11-27 **before any search was run**. It reuses none of the exact
query texts of q01–q240 and covers every crash kind Sherlog reads: app crashes, hangs, graphics driver resets, blue
screens with one stop code and with several, unexpected shutdowns, missing runtimes and live-kernel reports.

Rules, as above and as ADR 0010 says:

- Each search is run in standard mode, and also in extended mode when standard gives few threads.
- Results are taken **in order**, and every thread that meets the three rules is kept, up to 3 per search. A thread is
  never skipped because of what Sherlog would say about it. Blog and guide pages are skipped.
- Excluded: any thread already used in `gate-1` or `gate-1b`, compared **by thread** (its own id and title), not only
  by link (see "One thread, one case, across all sets"). Within `gate-1c`, a thread is also used once.
- Labels are written with the labeling convention above and committed before `sherlog eval` is run on the set.
- If these run dry before 30 cases, more searches are added to this section and recorded before they are run.

| Id | Search | Covers |
|---|---|---|
| q301 | `"Faulting module name: nvwgf2umx.dll" "Exception code: 0xc0000005" resolved after` | App crash in the NVIDIA user-mode driver |
| q302 | `"Faulting module name: amdxx64.dll" crash "that solved" OR "this resolved"` | App crash in the AMD user-mode driver |
| q303 | `"Faulting module name: UnityPlayer.dll" OR "GameAssembly.dll" crash solution worked` | Unity game crashes |
| q304 | `"-Win64-Shipping.exe" "Faulting module name" crash fix worked` | Unreal Engine game crashes |
| q305 | `"Faulting module name: ntdll.dll" "0xc0000005" game "problem solved"` | Crashes inside a Windows system file |
| q306 | `"Exception code: 0xc0000409" "Faulting module name" crash "issue resolved"` | Fast-fail crashes |
| q307 | `"Exception code: 0xe06d7363" crash fixed by` | Unhandled C++ exception crashes |
| q308 | `"Faulting module name" "0xc0000005" Premiere OR "After Effects" OR DaVinci OR Blender crash solved` | Creative-app crashes |
| q309 | `"Faulting application name" chrome.exe OR msedge.exe OR firefox.exe crash "Event 1000" fixed Windows 11` | Browser crashes |
| q310 | `"Faulting module name: d3d12core.dll" OR "Faulting module name: dxgi.dll" crash resolved` | Direct3D crashes |
| q311 | `"Faulting application name" OUTLOOK.EXE OR EXCEL.EXE OR WINWORD.EXE crash resolved add-in disabled` | Office crashes |
| q312 | `"Faulting module name: KERNEL32.DLL" OR "Faulting module name: kernelbase.dll" game crash "solved by"` | Crashes inside a Windows system file |
| q313 | `"Event ID 1000" "Faulting module" "I changed" crash stopped` | App crashes, poster's own change |
| q314 | `"Event 1002" "Application Hang" "Hanging application" solved by` | App hangs |
| q315 | `"stopped interacting with Windows" explorer.exe OR chrome.exe hang "solved"` | App hangs |
| q316 | `"Windows Explorer" "not responding" "Event ID 1002" OR "Event ID 1000" fixed` | Explorer hangs |
| q317 | `"Display driver nvlddmkm stopped responding" "Event ID 4101" resolved` | NVIDIA driver resets |
| q318 | `"amdkmdap stopped responding" "Event ID 4101" resolved after` | AMD driver resets |
| q319 | `Event 141 LiveKernelEvent nvlddmkm fixed after replacing` | Live-kernel graphics reports |
| q320 | `"VIDEO_TDR_FAILURE" atikmpag.sys OR nvlddmkm.sys solved` | Graphics timeout blue screens |
| q321 | `"VIDEO_SCHEDULER_INTERNAL_ERROR" OR "0x00000119" solved` | Graphics scheduler blue screens |
| q322 | `black screen "driver stopped responding" GPU RMA OR "new card" solved` | Graphics driver resets |
| q323 | `LiveKernelEvent 1a8 OR 1b8 black screen fixed` | Live-kernel black-screen reports |
| q324 | `igfx OR igfxEM "display driver stopped responding" laptop solved` | Intel driver resets |
| q325 | `WHEA_UNCORRECTABLE_ERROR "WHEA-Logger" "event 18" solved` | Hardware-error blue screens |
| q326 | `"0x00000124" bugcheck "problem solved" OR "issue resolved" BIOS` | Hardware-error blue screens |
| q327 | `MEMORY_MANAGEMENT "0x0000001a" memtest "replaced" solved` | Memory blue screens |
| q328 | `PAGE_FAULT_IN_NONPAGED_AREA "0x00000050" "after replacing" solved` | Memory blue screens |
| q329 | `IRQL_NOT_LESS_OR_EQUAL "0x0000000a" fixed after driver OR RAM` | Driver blue screens |
| q330 | `KERNEL_SECURITY_CHECK_FAILURE "0x00000139" solved OR resolved` | Blue screens, damaged data |
| q331 | `SYSTEM_SERVICE_EXCEPTION "0x0000003b" solved OR resolved` | Blue screens in system services |
| q332 | `DPC_WATCHDOG_VIOLATION "0x00000133" solved SSD OR firmware OR driver` | Watchdog blue screens |
| q333 | `CRITICAL_PROCESS_DIED "0x000000ef" resolved` | Critical-process blue screens |
| q334 | `KERNEL_DATA_INPAGE_ERROR "0x0000007a" OR NTFS_FILE_SYSTEM "0x00000024" solved` | Disk-related blue screens |
| q335 | `CLOCK_WATCHDOG_TIMEOUT "0x00000101" resolved BIOS` | Processor blue screens |
| q336 | `DRIVER_POWER_STATE_FAILURE OR "0x0000009f" solved` | Power-state blue screens |
| q337 | `UNEXPECTED_STORE_EXCEPTION "0x00000154" solved` | Disk and store blue screens |
| q338 | `SYSTEM_THREAD_EXCEPTION_NOT_HANDLED "0x0000007e" solved` | Driver blue screens |
| q339 | `"different BSOD" "every time" "turned out to be" RAM OR CPU OR PSU solved` | Mixed blue screens |
| q340 | `"random BSODs" "various stop codes" solved replaced` | Mixed blue screens |
| q341 | `"multiple different bugchecks" "bad RAM" OR "faulty PSU" OR "bad CPU" solved` | Mixed blue screens |
| q342 | `BSOD "a different error each time" fixed BIOS OR XMP` | Mixed blue screens |
| q343 | `forums.tomshardware.com [SOLVED] "different BSOD" every time` | Mixed blue screens, Tom's Hardware |
| q344 | `"every BSOD is different" OR "different blue screen every time" fixed` | Mixed blue screens |
| q345 | `"Event ID 41" "Kernel-Power" "BugcheckCode" 0 PSU solved` | Unexpected shutdowns |
| q346 | `"computer turns off by itself" "Kernel-Power" 41 solved replaced` | Unexpected shutdowns |
| q347 | `"Event 41" Kernel-Power Critical shutdown gaming fixed BIOS` | Unexpected shutdowns |
| q348 | `"Event ID 6008" "unexpected shutdown" solved` | Unexpected shutdowns |
| q349 | `"MSVCP140.dll is missing" OR "VCRUNTIME140.dll is missing" "installed the" "that fixed"` | Missing C++ runtime |
| q350 | `"MSVCR120.dll" OR "MSVCP120.dll" missing "installing" fixed` | Missing older C++ runtime |
| q351 | `"d3dx9_43.dll" OR "X3DAudio1_7.dll" OR "xinput1_3.dll" missing "I installed" fixed` | Missing DirectX or old runtime |
| q352 | `".NET Framework" "0xe0434352" repair OR reinstall solved` | .NET crashes |
| q353 | `"api-ms-win-crt" OR "VCRUNTIME140_1.dll" missing solved` | Missing C++ runtime |
| q354 | `LiveKernelEvent 117 OR 141 "Hardware Error" "problem solved"` | Live-kernel graphics reports |
| q355 | `"LiveKernelEvent" 141 "resolved by" OR "solved by" OR "fixed by"` | Live-kernel graphics reports |
| q356 | `reliability monitor "Hardware error" LiveKernelEvent "fixed by"` | Live-kernel reports |
| q357 | `forums.tomshardware.com [SOLVED] "event viewer" "faulting module" "problem fixed"` | App crashes, Tom's Hardware |
| q358 | `forums.tomshardware.com [SOLVED] BSOD minidump "was the culprit"` | Blue screens, Tom's Hardware |
| q359 | `forums.tomshardware.com [SOLVED] "random BSOD" "different codes"` | Mixed blue screens, Tom's Hardware |
| q360 | `forums.tomshardware.com [SOLVED] WHEA RMA OR "new CPU" BSOD` | Hardware-error blue screens, Tom's Hardware |
| q361 | `forums.tomshardware.com [SOLVED] "stopped responding" amdkmdap OR nvlddmkm "new GPU" OR "new PSU"` | Graphics driver resets, Tom's Hardware |
| q362 | `forums.tomshardware.com [SOLVED] "Kernel-Power" "event 41" BIOS` | Unexpected shutdowns, Tom's Hardware |
| q363 | `forums.tomshardware.com [SOLVED] LiveKernelEvent` | Live-kernel reports, Tom's Hardware |
| q364 | `forums.tomshardware.com [SOLVED] Warzone OR Fortnite OR Valorant OR "Elden Ring" crash faulting` | Game crashes, Tom's Hardware |
| q365 | `forums.tomshardware.com [SOLVED] "0xc0000005" OR "0xc0000409" game crash "Windows 11"` | App crashes, Tom's Hardware |
| q366 | `forums.tomshardware.com [SOLVED] "rebooted from a bugcheck" "Windows 11" fixed` | Blue screens, Tom's Hardware |
| q367 | `answers.microsoft.com bugcheck "I replaced" "no more blue screens"` | Blue screens, Microsoft Answers |
| q368 | `learn.microsoft.com/en-us/answers/questions "Faulting module name" "this fixed" crash` | App crashes, Microsoft Q&A |
| q369 | `techcommunity.microsoft.com "Faulting module name" resolved crash` | App crashes, Tech Community |
| q370 | `site:reddit.com/r/buildapc BSOD "turned out" "event viewer" fixed` | Blue screens, Reddit |
| q371 | `site:reddit.com/r/techsupport WHEA OR bugcheck "fixed it" replaced` | Blue screens, Reddit |
| q372 | `site:steamcommunity.com "Faulting module name" crash "this fixed"` | Game crashes, Steam |
| q373 | `site:dell.com/community "Event 1000" OR "faulting module" fixed` | App crashes, Dell |
| q374 | `site:superuser.com "Faulting module name" crash answer accepted` | App crashes, Super User |
| q375 | `forums.tomshardware.com [SOLVED] "Application Hang" OR "not responding" fixed` | Hangs, Tom's Hardware |

**How it was collected.** All 75 searches ran on 2026-11-27 and gave 1,232 links. 656 were forum threads that weren't
already used and weren't on a site known to refuse automated reading. The reading stopped that day at a usage limit and
was finished on 2026-12-23. Every one of the 656 was opened or tried; 17 refused to load.

1. A first reader sorted each thread, leaning towards "maybe". 64 went on to a second check.
2. A second, stricter reader re-read those 64 in full and kept 37.
3. A last review dropped 7 of the 37, leaving 30.

Borderline rules, fixed before any case was scored:

- One change gets the credit. Other things tried earlier that failed are fine; two changes made together are not.
- The poster states it as fixed, or reports at least one full day without a crash. Short tests don't count.
- A new user profile, a Windows reinstall, a system-file check alone, or avoiding the app is not a cause.
- The crash must not come back later in the thread.
- For blue screens, every stop code the poster's PC recorded before the fix is listed, including ones raised while
  Windows' Driver Verifier was on.
- A dump whose bucket starts with `LKD_` is a live-kernel report (`wer`), not a blue screen, even though its analysis
  prints a bug-check code. pc-2028 was corrected for this after scoring (`docs/gates/phase-1.md`, 3d).

### Fifteen more cases for `gate-1c` (ADR 0015)

Written on 2026-12-23 **before any of them was run**. Same rules, taken in order, up to 3 per search. The first fifteen
threads that qualify become `pc-2031` to `pc-2045`. No search is added if the list yields fewer.

| Id | Search | Covers |
|---|---|---|
| q401 | `"Faulting module name: nvoglv64.dll" crash "fixed it"` | App crash in the NVIDIA OpenGL driver |
| q402 | `"Faulting module name: atidxx64.dll" game crash solved driver` | App crash in the AMD user-mode driver |
| q403 | `"BugCheck 0x0000001E" KMODE_EXCEPTION_NOT_HANDLED "solved"` | Driver blue screens |
| q404 | `"display driver" "stopped responding" replaced cable OR PSU "no more"` | Graphics driver resets |
| q405 | `"Exception code: 0xc0000374" "Faulting module name" fixed` | Heap-corruption crashes |
| q406 | `"different stop codes" memtest errors "replaced the RAM" solved` | Mixed blue screens |
| q407 | `"Kernel-Power 41" random restarts "new PSU" OR "new power supply" fixed` | Unexpected shutdowns |
| q408 | `"Exception code: 0xc000001d" crash "fixed"` | Illegal-instruction crashes |
| q409 | `"LiveKernelEvent" 193 OR 1a1 "fixed" graphics` | Live-kernel reports |
| q410 | `"mfc140u.dll" OR "msvcp140_1.dll" "was not found" fixed installing` | Missing C++ runtime |
| q411 | `"Faulting application name" "Faulting module name" antivirus OR overlay disabled "stopped crashing"` | App crashes caused by other software |
| q412 | `PFN_LIST_CORRUPT "0x0000004e" solved` | Memory blue screens |
| q413 | `"BAD_POOL_CALLER" OR "BAD_POOL_HEADER" solved driver uninstalled` | Driver blue screens |
| q414 | `"Hanging application" OR "AppHangB1" fixed "turned off" OR "uninstalled"` | App hangs |
| q415 | `"Faulting module name: clr.dll" OR "coreclr.dll" crash fixed` | .NET runtime crashes |
| q416 | `forums.tomshardware.com [SOLVED] "faulting application" game "fixed"` | Game crashes, Tom's Hardware |
| q417 | `"VIDEO_TDR_TIMEOUT_DETECTED" OR "0x00000117" fixed undervolt OR driver` | Graphics timeouts |
| q418 | `"0x00000124" WHEA "new CPU" OR "replaced the CPU" fixed` | Hardware-error blue screens |
| q419 | `forums.tomshardware.com [SOLVED] multiple BSOD "bad stick" OR "faulty RAM"` | Mixed blue screens, Tom's Hardware |
| q420 | `"Event ID 41" "Kernel-Power" gaming shutdown overheating "fixed"` | Unexpected shutdowns |
| q421 | `"xinput1_4.dll" OR "d3dcompiler_47.dll" OR "d3dx11_43.dll" missing solved` | Missing DirectX files |
| q422 | `"Faulting module name: igd10" OR "igxelpicd64.dll" crash fixed` | App crash in the Intel graphics driver |
| q423 | `NTFS_FILE_SYSTEM OR "0x00000024" SSD replaced solved` | Disk-related blue screens |
| q424 | `"Faulting module path" Steam game "after disabling" crash gone` | Game crashes |
| q425 | `"nvlddmkm" "Event ID 153" OR "Event ID 14" fixed` | NVIDIA driver errors and resets |
| q426 | `"DRIVER_IRQL_NOT_LESS_OR_EQUAL" network OR wifi driver "fixed the"` | Driver blue screens |
| q427 | `"BSOD" "different error codes" XMP disabled "no crashes since"` | Mixed blue screens |
| q428 | `explorer.exe crash "Faulting module name" shell extension uninstalled fixed` | Explorer crashes |
| q429 | `"0x00000133" DPC_WATCHDOG_VIOLATION "fixed by" driver OR firmware` | Watchdog blue screens |
| q430 | `"LiveKernelEvent" 141 "new graphics card" OR "RMA" fixed` | Live-kernel graphics reports |
| q431 | `site:learn.microsoft.com/en-us/answers "Faulting module name" "problem solved" uninstalled` | App crashes, Microsoft Q&A |
| q432 | `"msvcr110.dll" OR "msvcr100.dll" missing "solved" OR "fixed"` | Missing older C++ runtime |
| q433 | `"amdkmdag" "stopped responding" "solved" OR "fixed" Radeon` | AMD driver resets |
| q434 | `"CRITICAL_PROCESS_DIED" SSD OR firmware "fixed" OR "solved"` | Critical-process blue screens |
| q435 | `"SYSTEM_SERVICE_EXCEPTION" "uninstalled" "no more BSOD"` | Blue screens in system services |
| q436 | `"PC shuts down" "Kernel-Power" BIOS update "solved"` | Unexpected shutdowns |
| q437 | `"random blue screens" motherboard OR CPU replaced "problem gone"` | Mixed blue screens |
| q438 | `site:steamcommunity.com "Faulting module name" "fixed it"` | Game crashes, Steam |
| q439 | `"not responding" "Event ID 1002" "problem solved" OR "fixed the problem"` | App hangs |
| q440 | `"Faulting module name: nvwgf2umx.dll" "turned out"` | App crash in the NVIDIA user-mode driver |

**What it gave.** 746 links, of which 297 were new forum threads. About 45 couldn't be read, most of them because Intel's
forum now refuses automated reading. 27 went on to the strict check, 15 passed it, and the audit removed `pc-2039`,
because Windows recorded nothing about the file the poster found missing. Its number isn't reused.
