# Project Plan

Estimates assume **one developer** working full days. Totals are working days.

## Framework decision

**Chosen: C# on .NET Framework 4.8 (target 4.7.2), with WinForms.**

The runtime ships with Windows 10, the `.exe` stays around 100–300 KB, and COM shortcuts, the registry and Task Scheduler each take a few lines. Rust was rejected: it would take about 40–60% longer, and its speed and no-runtime benefits don't matter for an app limited by disk speed on machines that already have .NET.

## Phases

### Phase 0: Research and setup (2–3 days)
- On the Windows laptop: install Visual Studio 2022 and Git, and set up an isolated malware test VM (see README, Testing).
- Read `reference/Form1.cs` for the list of places the virus hides. Note which of its rules are too broad (see `reference/SOURCE.md`).
- Collect 3–5 real shortcut-virus samples from known malware repositories, **inside the test VM only**. Record what each one changes: files, registry, tasks, processes.
- Write the final detection rules from that record.
- **Order the code-signing certificate** (publisher "Nexura"). It can take weeks.
- **Done when:** there is a written list of indicators for each family, and the solution builds an empty app.

### Phase 1: Scanner, read-only (4–5 days)
- Find removable drives (`DriveInfo`, `DriveType.Removable`).
- Read `.lnk` targets and arguments, and match them against the rules.
- Scan PC locations: Run/RunOnce (HKCU and HKLM, both 32- and 64-bit views), Startup folders, scheduled tasks, payload files in `%AppData%`, `%Temp%` and `%ProgramData%`, and script-host processes with their command lines.
- Output a list of findings, each with a path, a reason and a confidence (high or low).
- A script that builds a fake infected USB (folder or VHD) for repeatable tests, including a normal shortcut that must not be flagged.
- **Done when:** on the fake drive and a test VM, the scan finds every planted item, flags no normal shortcut, and changes nothing.

### Phase 2: Cleaner with quarantine and restore (4–6 days)
- Remove only the findings passed in (the checked ones), in the order from the README.
- Move files to quarantine instead of deleting them. Export registry values and tasks before removing them. A restore that undoes the last clean.
- Unhide user files (clear Hidden/System/ReadOnly), move them out of the container folder, and rename on a name clash. Never overwrite.
- Restore the Explorer hidden-file settings. Write an action log.
- **Done when:** on an infected VM snapshot, after cleaning and a reboot, no malware is left; unchecked items are untouched; file counts and hashes match the original; and restore brings everything back.

### Phase 3: GUI (3–4 days)
- WinForms window: **Tekshirish** (Scan), a grouped `ListView` with checkboxes, **Tozalash** (Clean) with a confirm dialog, **Tiklash** (Restore), and a log panel.
- Each row: checkbox, path, reason, and an "Open folder" link. High-confidence items are checked by default; low-confidence items are not.
- Uzbek (Latin) and Russian UI text in `.resx` files, with English as the fallback.
- A visible "nexura.uz" link and an About box (including the MIT notice if reference code is used).
- Run work on a background thread with progress. `app.manifest` with `requireAdministrator`. Icon and version info.
- **Done when:** a non-technical Uzbek user can scan, review the list, and clean an infected PC and USB without help.

### Phase 4: USB guard mode, optional (2–3 days)
- Listen for `WM_DEVICECHANGE` / `DBT_DEVICEARRIVAL` and **scan** new drives automatically.
- If something is found, show a tray notification that opens the results list. Nothing is removed without confirmation.
- Tray icon, and an option to start with Windows (a normal, visible startup entry).
- **Done when:** plugging in an infected drive while the guard runs shows the findings within seconds.

### Phase 5: Testing and hardening (3–5 days)
- Run every collected sample on fresh VM snapshots: Windows 10 1809, 21H2 and 22H2, both x64 and x86 if possible.
- Edge cases: write-protected drives, full drives, long paths, Unicode (including Cyrillic) file names, NTFS/FAT32/exFAT, a USB pulled out mid-clean, no admin rights.
- False-positive check: run on clean PCs with normal software (Office, browsers, 1C, game launchers) and confirm nothing legitimate gets flagged as high confidence.
- **Done when:** all samples are found and cleaned, there are zero high-confidence false positives on clean machines, and no user data is lost in any edge-case test.

### Phase 6: Release (2–3 days)
- Code-sign the `.exe`.
- Submit the exe to Microsoft and the major AV vendors (including Kaspersky, which is common in Uzbekistan) as a false positive if it gets flagged.
- A download page at nexura.uz/guard in Uzbek and Russian, using the search terms "yarlik virus", "fleshka virus" and "ярлык вирус".
- Short user guide with screenshots. Share through Telegram channels, print shops and university IT staff.
- **Done when:** a signed exe is published and downloads and runs on a clean Windows 10 with no AV block.

## Timeline summary

| Phase | Days |
|---|---|
| 0. Research and setup | 2–3 |
| 1. Scanner | 4–5 |
| 2. Cleaner | 4–6 |
| 3. GUI | 3–4 |
| 4. USB guard (optional) | 2–3 |
| 5. Testing | 3–5 |
| 6. Release | 2–3 |
| **Total** | **20–29 days ≈ 4–6 weeks** |

- **MVP** (USB scan and clean, checkbox list, Uzbek UI, unsigned, short test pass): **~2–3 weeks**. PC cleaning and guard mode can follow in later versions.
- Biggest schedule risks: how many virus variants the samples show (Phase 0 can grow), and certificate and AV whitelisting delays (Phase 6).
