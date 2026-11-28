# Project Plan

Estimates assume **one developer** working full days. Totals are working days.

## Framework decision

**Chosen: C# on .NET Framework 4.8 (target 4.7.2), with WinForms.**

| | C# / .NET Framework + WinForms | Rust |
|---|---|---|
| Runtime on Windows 10 | Built in (4.7.2 since 1803, 4.8 since 1903). Nothing to install | Not needed. Static `.exe` |
| Exe size | ~100–300 KB | ~1–5 MB with a GUI crate |
| GUI | WinForms designer, fast to build | egui / Slint / native-windows-gui. Works, but slower to build and less "native" looking |
| Reading `.lnk` targets | `WScript.Shell` COM in ~5 lines | `windows` crate `IShellLinkW` + `IPersistFile`. Verbose `unsafe` COM code |
| Registry, processes, scheduled tasks | All in the standard library or a one-line COM call | `windows`/`winreg` crates. More code |
| Speed | More than enough. The work is I/O-bound (disk, registry) | Faster, but no visible difference for this app |
| Memory safety | Managed, so also safe | Safe |
| Antivirus false positives | Unsigned builds can be flagged | Same. Signing matters, not the language |
| Time to build | **Baseline** | About **+40–60%**, more if the team is new to Rust |

**Why not Rust:** Rust's strengths are speed, memory safety without a GC, and no runtime. This app gets nothing visible from the first two: a scan is limited by the disk, not the CPU. And Windows 10 already ships the .NET runtime, so the third doesn't matter either. Where this app spends its effort (COM shortcuts, registry, Task Scheduler, a simple GUI), Rust needs more and harder code.

**When Rust *would* be the right call:** if the team already knows Rust well, if it must run on machines with a broken or removed .NET, or if it later grows into a real-time scanning service. If that happens, the detection rules (`Rules.cs`) are small and easy to port.

## Phases

### Phase 0: Research and setup (2–3 days)
- Set up a Windows 10 VM (snapshots, no network share to the host) and a dev machine with Visual Studio 2022.
- Collect 3–5 real shortcut-virus samples from known malware repositories, **inside the VM only**. Record what each one changes: files, registry, tasks, processes.
- Write the final detection rules from that record.
- **Done when:** there is a written list of the indicators for each family, and the solution builds an empty app.

### Phase 1: USB cleaner, command line (4–5 days)
- Find removable drives (`DriveInfo`, `DriveType.Removable`).
- Read `.lnk` targets and arguments, and match them against the rules.
- Delete matched `.lnk` files, script payloads and `autorun.inf`.
- Unhide user files (clear Hidden/System/ReadOnly), move them out of the container folder, and rename on a name clash. Never overwrite.
- A script that builds a fake infected USB (folder or VHD) for repeatable tests.
- **Done when:** on the fake drive, every user file is back and visible, file counts and hashes match the original, and every payload is gone.

### Phase 2: PC cleaner with backup and dry-run (5–7 days)
- Kill matching `wscript`/`cscript`/`mshta` processes.
- Scan and clean: Run/RunOnce (HKCU and HKLM, both 32- and 64-bit views), Startup folders, scheduled tasks, payload files in `%AppData%`, `%Temp%` and `%ProgramData%`.
- Restore the Explorer hidden-file settings.
- Back up every registry value and task to `%ProgramData%\LnkRemover\backup\<timestamp>` before removing it, plus a one-click restore.
- Dry-run mode for everything, and an action log.
- **Done when:** on an infected VM snapshot, after cleaning and a reboot, there are no malware processes or persistence entries left, and plugging in a clean USB doesn't infect it.

### Phase 3: GUI (3–4 days)
- WinForms window: **Scan**, **Fix All**, **Clean USB**, **Restore backup**, a results list and a log panel.
- Run work on a background thread so the window stays responsive. Show progress.
- `app.manifest` with `requireAdministrator`. Icon and version info.
- **Done when:** a non-technical user can clean an infected PC and USB with one button, and the summary is understandable.

### Phase 4: USB guard mode, optional (2–3 days)
- Listen for `WM_DEVICECHANGE` / `DBT_DEVICEARRIVAL` and clean new drives automatically.
- Tray icon, and an option to start with Windows (a normal, visible startup entry).
- **Done when:** plugging in an infected drive while the guard runs cleans it with no user action.

### Phase 5: Testing and hardening (3–5 days)
- Run every collected sample on fresh VM snapshots: Windows 10 1809, 21H2 and 22H2, both x64 and x86 if possible.
- Edge cases: write-protected drives, full drives, long paths, Unicode file names, NTFS/FAT32/exFAT, a USB pulled out mid-clean, no admin rights.
- False-positive check: run on clean PCs with normal software (Office, browsers, game launchers) and confirm nothing legitimate gets flagged.
- **Done when:** all samples are cleaned, there are zero false positives on clean machines, and no user data is lost in any edge-case test.

### Phase 6: Release (2–3 days)
- Code-sign the `.exe` (an OV or EV certificate; EV gets past SmartScreen faster). Buying the certificate can take days or weeks, so **order it in Phase 0**.
- Submit the exe to Microsoft and the major AV vendors as a false positive if it gets flagged.
- A short user guide (with screenshots) and a release zip.
- **Done when:** a signed exe is published and downloads and runs on a clean Windows 10 with no AV block.

## Timeline summary

| Phase | Days |
|---|---|
| 0. Research and setup | 2–3 |
| 1. USB cleaner | 4–5 |
| 2. PC cleaner | 5–7 |
| 3. GUI | 3–4 |
| 4. USB guard (optional) | 2–3 |
| 5. Testing | 3–5 |
| 6. Release | 2–3 |
| **Total** | **21–30 days ≈ 4–6 weeks** |

- **MVP** (phases 0–3 plus a short test pass, no guard, unsigned): **~3 weeks**.
- **Same scope in Rust:** about **6–9 weeks**.
- Biggest schedule risks: how many virus variants the samples show (Phase 0 can grow), and certificate and AV whitelisting delays (Phase 6).
