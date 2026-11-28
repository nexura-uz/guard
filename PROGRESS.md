# Progress

Last updated: 2026-11-18

## Decisions made

- Language and framework: **C# / .NET Framework 4.8 (target 4.7.2), WinForms**. Rust was considered and rejected (see [PLAN.md](PLAN.md)).
- VM software: **VMware Fusion Pro 26H1u1**, free. Chosen over VirtualBox for better USB passthrough and no license issue for paid work.
- Dev machine: Intel Mac (i9-9880H, 16 GB RAM, macOS 26.7). Runs Windows 10 x64 VMs natively.

## Done

- [x] Project docs: [README.md](README.md) (spec + dev setup), [PLAN.md](PLAN.md) (phases + timeline)
- [x] VMware Fusion Pro 26H1u1 downloaded from support.broadcom.com

## Current step: get the Windows 10 ISO

Problem: `microsoft.com/software-download/windows10` returns **"Access Denied"** (an Akamai error). That usually means a VPN/proxy or a region block.

Try in order:
1. Turn the VPN off, or turn it on and connect to a country like Germany or the US, then reload.
2. Use a private window or a different browser.
3. Use the Microsoft Evaluation Center (microsoft.com/evalcenter): **Windows 10 Enterprise LTSC**, 90-day evaluation.

From the official page: edition "Windows 10 (multi-edition ISO)" → language → **64-bit Download** (~6 GB, link valid 24 h).

Never use ISOs from mirrors or torrents. A tampered image would make malware test results worthless.

## Next steps (after the ISO)

1. Create the **dev VM** in Fusion: File → New → drag the ISO in → Windows 10 x64, UEFI, 2–4 cores, 6–8 GB RAM, 64 GB disk.
2. Windows setup: "I don't have a product key" → Windows 10 Pro. No activation needed.
3. Install VMware Tools (Virtual Machine → Install VMware Tools), then take a snapshot named **"clean install"**.
4. Clone that clean snapshot to make the **malware test VM**: no shared folders, no shared clipboard, network off, revert to the snapshot after every test.
5. In the dev VM, install **Visual Studio 2022 Community** with the ".NET desktop development" workload, and **Git**.
6. Start **Phase 0** in [PLAN.md](PLAN.md). Also **order the code-signing certificate** now, since it can take weeks.
