# Progress

Last updated: 2026-11-28

## Decisions made

- Name: **Nexura Guard**, a free app from Nexura (nexura.uz) for Uzbek users. Repo: `nexura-uz/guard`.
- **Scan, then confirm:** the scan is read-only, and findings are shown with checkboxes. Only checked items are removed, into quarantine, after the user confirms.
- UI languages: Uzbek (Latin) and Russian, with English as the fallback.
- Language and framework: **C# / .NET Framework 4.8 (target 4.7.2), WinForms**. Rust was rejected (see [PLAN.md](PLAN.md)).
- Development happens on a **Windows laptop**, not the Mac.

## Done

- [x] Project docs: [README.md](README.md) (spec), [PLAN.md](PLAN.md) (phases + timeline)
- [x] Reference source added: `reference/` ("Shortcut Virus Removal Tool", Deuterium Software, MIT). Reviewed: useful list of places the virus hides, but its cleaning rules are too broad to ship (see [reference/SOURCE.md](reference/SOURCE.md))
- [x] Git repo created and pushed to GitHub

- [x] First working build (2026-12-12), `src/NexuraGuard/`: scanner (processes, Run/RunOnce, Startup, scheduled tasks, payload files, USB drives), cleaner with quarantine, Restore, WinForms UI in uz/ru/en. Strings are in `Strings.cs` instead of `.resx`.
- [x] `tests/make-fake-usb.ps1` builds a harmless fake infected USB and verifies the result. Tested with a headless mode (`NexuraGuard.exe --scan ROOT [--clean] [--quarantine DIR] [--out FILE]`): 4 payloads and the hidden container found, the normal shortcut untouched, all 7 user files back and visible with identical hashes, Restore brings the payloads back. A full scan of the dev PC showed no false positives.
- Not done yet: tested only on a folder standing in for a drive (no real USB, no VM, no real malware samples), no code signing, no guard mode, no icon. Build with Visual Studio 2022 (`src/NexuraGuard.sln`); the code is C# 5 compatible.

## Next steps

1. On the Windows laptop: install **Visual Studio 2022 Community** (".NET desktop development" workload) and **Git**, then clone `nexura-uz/guard`.
2. Set up an isolated **malware test VM** (Hyper-V or VirtualBox) with a clean snapshot. See README, Testing.
3. Start **Phase 0** in [PLAN.md](PLAN.md). Also **order the code-signing certificate** now, since it can take weeks.
