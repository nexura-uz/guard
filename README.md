# Nexura Guard

A free Windows app from [Nexura](https://nexura.uz) that removes the **shortcut (.lnk) virus** ("yarlik virus") from a PC and its USB drives ("fleshka"), and gets the user's hidden files back.

Main audience: users in Uzbekistan, especially print shops (kopiya markazlari), universities, schools and offices where many USB drives go into one PC.

## The problem

The "shortcut virus" (families like Jenxcus/Dinihou, Bundpil, Gamarue, and many VBS/JS worms) does this:

1. When a USB drive is plugged in, it **hides** the real files and folders (`attrib +h +s`) and moves them into a hidden folder (often one with a blank or odd name).
2. It puts `.lnk` shortcuts on the drive that look like the original folders and files.
3. Clicking a shortcut runs the malware (`wscript.exe`, `cmd.exe`, `rundll32.exe` or a `.vbs`/`.js`/`.exe` file), then opens the real folder so the user notices nothing.
4. On the PC it stays alive through Run registry keys, the Startup folder, scheduled tasks, or a script copied into `%AppData%` / `%Temp%`.

To the user the data looks **deleted**. In most cases it is only **hidden** and can be recovered.

## Goals

- One `.exe`, no installer, runs on a stock Windows 10 machine (x64, and x86 where possible).
- **Scan, then confirm.** The scan changes nothing. It shows every suspicious item in a list with a checkbox. Only the checked items are removed, and only after the user clicks **Tozalash** ("Clean").
- Clean the **PC**: malware processes, persistence entries, payload files.
- Clean **USB drives**: malicious `.lnk` files and script payloads, then unhide the real files and move them back out of the hidden folder.
- Guard mode (later): scan a new drive automatically when it is plugged in and show the results. Still nothing is removed without the user's confirmation.
- UI in **Uzbek (Latin)** and **Russian**, with English as the fallback.
- A visible "nexura.uz" link in the window.

## Brand

App name: **Nexura Guard** (window title, `.exe` name `NexuraGuard.exe`, publisher "Nexura"). Colors come from the Nexura palette v2 (source of truth: `nexura-website/brand/colors.css`):

| Token | Hex | WinForms | Use in the app |
|---|---|---|---|
| primary | `#0B5D4B` deep green | `Color.FromArgb(11, 93, 75)` | Header bar, main buttons (white text) |
| accent | `#3DDC97` mint | `Color.FromArgb(61, 220, 151)` | Highlights, "clean" success state, CTAs on the green header (dark text) |
| black | `#0F1F1B` ink | `Color.FromArgb(15, 31, 27)` | Headings and body text |
| gray | `#5B6B66` | `Color.FromArgb(91, 107, 102)` | Secondary text: paths, reasons, log |
| light-gray | `#F4F7F5` | `Color.FromArgb(244, 247, 245)` | Window background, list background |

The palette has no red. For virus warnings (high-confidence findings) use one danger color, `#C0392B` (`Color.FromArgb(192, 57, 43)`), and nothing else outside the palette. Do not use `#10A47A`: that is EasySale's color.

## Non-goals

- This is not a full antivirus and does no general malware detection.
- No cloud service, accounts or telemetry.
- No changes to Windows Defender settings.

## User flow

1. The user clicks **Tekshirish** ("Scan"): the PC plus every removable drive.
2. A results list appears, grouped as **Processes**, **Startup / registry**, **Scheduled tasks**, **Files on PC** and **USB drive X:**. Each row shows:
   - a checkbox (checked by default only for high-confidence matches);
   - the full path, or the registry value or task name;
   - the reason it was flagged (for example "shortcut runs wscript.exe with x.vbs");
   - an "Open folder" link, so the user can look before deciding.
3. The user unchecks anything they want to keep and clicks **Tozalash**. A confirm dialog shows the count ("12 items will be removed").
4. The app removes only the checked items, then unhides and restores the user's files.
5. A summary appears: what was removed, how many files were recovered, and where the backup is.

Unhiding and restoring the user's files is not destructive, so it runs as part of step 4 without a separate checkbox. It does appear in the summary.

## Detection rules

### PC

| Where | What to look for |
|---|---|
| `HKCU\...\Run`, `HKLM\...\Run`, `RunOnce` | Entries that start `wscript`/`cscript`/`.vbs`/`.js`/`.jse`/`.vbe`, or that point into `%AppData%`, `%Temp%` or `%ProgramData%` with random names |
| `shell:startup` (user and all users) | `.vbs`, `.js`, `.lnk` files that launch script hosts |
| Scheduled tasks | Tasks whose action is `wscript`/`cscript`/`mshta`/`powershell -enc`, or that run from user-writable paths |
| Running processes | `wscript.exe` / `cscript.exe` / `mshta.exe` **running a script from the paths above**. Never match by process name alone |
| `HKCU\...\Explorer\Advanced` | `Hidden`, `ShowSuperHidden` or `HideFileExt` changed by the virus so its files stay hidden. Restore the defaults |

### USB drive

- `.lnk` files whose target is `cmd.exe`, `wscript.exe`, `rundll32.exe`, `mshta.exe`, `powershell.exe`, or a script or `.exe` on the same drive. **A shortcut to a normal file or folder is never flagged.**
- Script or executable payloads in the root: `*.vbs`, `*.vbe`, `*.js`, `*.jse`, `*.wsf`, hidden `*.exe`, and `autorun.inf`.
- A hidden + system folder (blank name, `_`, or a GUID-like name) that holds the user's real files.

## Cleaning order

The order matters: stop the malware first, otherwise it reinfects the drive during cleaning. Every step acts **only on the items the user checked**.

1. Stop the checked script-host processes.
2. Remove the checked Run keys, startup items and scheduled tasks, backing up each one first.
3. Delete the checked payload files on the PC.
4. Restore the Explorer "show hidden files" settings.
5. On each removable drive:
   1. Delete the checked `.lnk` files and payloads.
   2. Run `attrib -h -s -r` recursively on the user's files.
   3. Move the contents of the hidden container folder back to the root. On a name clash, rename (`name (1)`); never overwrite.
   4. Remove the container folder if it is empty.
6. Show the summary.

## Safety rules (do not cut)

- **Nothing is deleted without the user's confirmation.** The scan is read-only.
- **Never delete user documents, photos or other data.** Only files that match a malware rule can appear in the list.
- Deleted files are **moved to quarantine** (`%ProgramData%\NexuraGuard\quarantine\<timestamp>`), not erased, and registry values and tasks are exported to `%ProgramData%\NexuraGuard\backup\<timestamp>`. A **Restore** button undoes the last clean.
- Requires admin rights (`requireAdministrator` in the manifest) for HKLM, all-users startup and scheduled tasks.
- Never change permissions on system folders (for example `System Volume Information`).
- Log every action to a file next to the backup.

## Tech choice

- **C# / .NET Framework 4.8 (target 4.7.2), WinForms.** .NET 4.8 ships with Windows 10 (1903+), so the result is a single small `.exe` with no runtime to install. Rust was considered and rejected (see [PLAN.md](PLAN.md)).
- `.lnk` targets are read with the `WScript.Shell` COM object (`IWshShortcut.TargetPath` / `Arguments`). No extra dependencies.
- Scheduled tasks: `schtasks /query /xml` and `schtasks /delete`, or the Task Scheduler COM API.
- USB arrival (guard mode): `WM_DEVICECHANGE` / `DBT_DEVICEARRIVAL`.
- Results list: a `ListView` with `CheckBoxes = true`, grouped by category.

## Project layout (planned)

```
src/
  NexuraGuard.sln
  NexuraGuard/
    Program.cs
    MainForm.cs          # scan button, checkbox results list, clean button, log
    Scanner.cs           # read-only: builds the list of findings
    Cleaner.cs           # removes only the checked findings
    Rules.cs             # detection rules in one place
    Quarantine.cs        # file quarantine, registry/task backup, restore, log
    Strings.uz.resx      # Uzbek UI text
    Strings.ru.resx      # Russian UI text
    app.manifest         # requireAdministrator
tests/
  samples/               # harmless fake infected USB layouts for testing
reference/               # third-party MIT code, reference only (see reference/SOURCE.md)
```

## Reference code

`reference/` holds the source of "Shortcut Virus Removal Tool" by Deuterium Software (MIT). It is a reference for where the virus hides, not a base to ship. Its unsafe parts are listed in [reference/SOURCE.md](reference/SOURCE.md). If any of its code is copied into `src/`, keep its copyright notice and the MIT license text.

## Testing

- Build a **fake infected USB** with a script: hidden container folder, fake `.lnk` files pointing at `cmd.exe /c start x.vbs`, a dummy `x.vbs` that only writes a text file, and a **normal shortcut to a real document** that must not be flagged.
- Check that after cleaning: every user file is visible and back in place, the fake payloads are in quarantine, unchecked items are untouched, and file counts and sizes match from before infection to after cleaning.
- Test on a clean Windows 10 VM (snapshot first) with fake Run keys and scheduled tasks.
- Build and debug on the Windows laptop with Visual Studio 2022 (".NET desktop development" workload).
- Use real malware samples **only inside an isolated VM** on that laptop (Hyper-V or VirtualBox): no shared folders, no shared clipboard, network off, and a clean snapshot to revert to after every test. Never open samples on the laptop itself.

## Plan

Phases and estimates are in [PLAN.md](PLAN.md). Current status is in [PROGRESS.md](PROGRESS.md).
