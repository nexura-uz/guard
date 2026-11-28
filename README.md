# LNK Shortcut Virus Remover (Windows 10)

A small Windows app that removes the **shortcut (.lnk) virus** from a PC and its USB drives, and gets the user's hidden files back.

> Name note: the virus spreads through `.lnk` files (lowercase **L**, "link"), not "ink".

## The problem

Many Windows users get the "shortcut virus" (families like Jenxcus/Dinihou, Bundpil, Gamarue, and many VBS/JS worms). What it does:

1. When a USB drive is plugged in, it **hides** the real files and folders (`attrib +h +s`) and moves them into a hidden folder (often one with a blank or odd name).
2. It puts `.lnk` shortcuts on the drive that look like the original folders and files.
3. Clicking a shortcut runs the malware (`wscript.exe`, `cmd.exe`, `rundll32.exe` or a `.vbs`/`.js`/`.exe` file), then opens the real folder so the user notices nothing.
4. On the PC it stays alive through Run registry keys, the Startup folder, scheduled tasks, or a script copied into `%AppData%` / `%Temp%`.

To the user the data looks **deleted**. In most cases it is only **hidden** and can be recovered. Deleting files is not the virus's main behavior. The app must therefore **never delete user data**. It only removes the malware and unhides the files.

## Goals

- One `.exe`, no installer, runs on a stock Windows 10 machine (x64, and x86 where possible).
- Clean the **PC**: kill the malware processes, remove persistence, delete the malware files.
- Clean **USB drives**: delete the malicious `.lnk` files and script payloads, unhide the real files, and move them back from the hidden folder.
- Guard USB drives (optional): clean a new drive automatically when it is plugged in.
- Plain UI with a few buttons: **Scan PC**, **Clean USB**, **Fix All**, and a log.

## Non-goals

- This is not a full antivirus and does no general malware detection.
- No cloud service, accounts or telemetry.
- No changes to Windows Defender settings.

## Detection rules

### PC

| Where | What to look for |
|---|---|
| `HKCU\...\Run`, `HKLM\...\Run`, `RunOnce` | Entries that start `wscript`/`cscript`/`.vbs`/`.js`/`.jse`/`.vbe`, or that point into `%AppData%`, `%Temp%` or `%ProgramData%` with random names |
| `shell:startup` (user and all users) | `.vbs`, `.js`, `.lnk` files that launch script hosts |
| Scheduled tasks | Tasks whose action is `wscript`/`cscript`/`mshta`/`powershell -enc`, or that run from user-writable paths |
| Running processes | `wscript.exe` / `cscript.exe` / `mshta.exe` running scripts from the paths above |
| `HKCU\...\Explorer\Advanced` | `Hidden`, `ShowSuperHidden` or `HideFileExt` changed by the virus so its files stay hidden. Restore the defaults |

### USB drive

- `.lnk` files in the drive root (and first-level folders) whose target is `cmd.exe`, `wscript.exe`, `rundll32.exe`, `mshta.exe`, `powershell.exe`, or a script or `.exe` on the same drive.
- Script or executable payloads in the root: `*.vbs`, `*.vbe`, `*.js`, `*.jse`, `*.wsf`, hidden `*.exe`, and `autorun.inf`.
- A hidden + system folder (blank name, `_`, or a GUID-like name) that holds the user's real files.

## Cleaning steps

The order matters: kill the malware first, otherwise it reinfects the drive while you clean it.

1. Kill the malicious script-host processes.
2. Remove Run keys, startup items and scheduled tasks. Back each one up before removing it (see Safety).
3. Delete the payload files on the PC.
4. Restore the Explorer "show hidden files" settings.
5. On each removable drive:
   1. Delete the malicious `.lnk` files and payloads (matched by the rules above only).
   2. Run `attrib -h -s -r` recursively on the user's files.
   3. Move the contents of the hidden container folder back to the root. On a name clash, rename (`name (1)`); never overwrite.
   4. Remove the container folder if it is empty.
6. Show a summary: what was found, what was removed, how many files were recovered.

## Safety rules (do not cut)

- **Never delete user documents, photos or other data.** Delete only files that match a malware rule.
- Back up every registry value and scheduled task before removing it (export to `%ProgramData%\LnkRemover\backup\<timestamp>`), so a mistake can be undone.
- Dry-run mode: **Scan** lists everything it would do and changes nothing.
- Requires admin rights (`requireAdministrator` in the manifest) for HKLM, all-users startup and scheduled tasks.
- Log every action to a file next to the backup.

## Tech choice

- **C# / .NET Framework 4.8, WinForms.** .NET 4.8 ships with Windows 10 (1903+), so the result is a single small `.exe` with no runtime to install.
- `.lnk` targets are read with the `WScript.Shell` COM object (`IWshShortcut.TargetPath` / `Arguments`). No extra dependencies.
- Scheduled tasks: `schtasks /query /xml` and `schtasks /delete`, or the Task Scheduler COM API.
- USB arrival (optional guard mode): `WM_DEVICECHANGE` / `DBT_DEVICEARRIVAL`.

Alternative: a single PowerShell script. Easier to write, but execution policy and antivirus warnings make it harder for regular users to run.

## Project layout (planned)

```
src/
  LnkRemover.sln
  LnkRemover/
    Program.cs
    MainForm.cs          # buttons + log
    PcCleaner.cs         # processes, registry, startup, tasks
    UsbCleaner.cs        # lnk/payload removal, unhide, restore
    Rules.cs             # detection rules in one place
    Backup.cs            # registry/task export + action log
    app.manifest         # requireAdministrator
tests/
  samples/               # harmless fake infected USB layouts for testing
```

## Testing

- Build a **fake infected USB** with a script: hidden container folder, fake `.lnk` files pointing at `cmd.exe /c start x.vbs`, and a dummy `x.vbs` that only writes a text file. Use real malware samples only inside an isolated VM (see PLAN.md, Phase 0).
- Check that after cleaning: every user file is visible and back in place, the fake payloads are gone, and file counts and sizes match from before infection to after cleaning.
- Test on a clean Windows 10 VM (snapshot first) with fake Run keys and scheduled tasks.

## Development setup (Intel Mac)

The app uses the Windows registry, COM and Task Scheduler, so it can only run and be debugged on Windows. Development happens in a Windows VM.

| Tool | Where | Why |
|---|---|---|
| VMware Fusion Pro (free for personal use) or VirtualBox | Mac | Runs Windows 10 x64 natively on an Intel Mac |
| Windows 10 22H2 x64 ISO (microsoft.com/software-download/windows10) | VM | Activation not needed for dev and test |
| Visual Studio 2022 Community, ".NET desktop development" workload | Dev VM | WinForms designer, debugger, .NET Framework 4.8 targeting |
| Git | Mac or dev VM | Source control |
| VS Code + .NET 8 SDK (`brew install --cask dotnet-sdk`), optional | Mac | Edit and `dotnet build` on the Mac. Running and debugging still happen in the VM |

Use **two separate VMs**:

1. **Dev VM:** Visual Studio, shared folder with the Mac, network on.
2. **Malware test VM:** a clean Windows 10 with no shared folders, no clipboard sharing, networking off or host-only, and a clean snapshot to revert to after every test. Copy the built `.exe` in through an ISO or a USB passthrough that is wiped afterwards. **Never** open virus samples in the dev VM or on the Mac.

With 16 GB of RAM, run one VM at a time with 6–8 GB assigned.

Release signing: `signtool` in the dev VM, or `osslsigncode` on the Mac. The certificate is kept on a hardware token or cloud HSM, as CAs now require.

## Plan

Phases, estimates and the C# vs Rust comparison are in [PLAN.md](PLAN.md).
