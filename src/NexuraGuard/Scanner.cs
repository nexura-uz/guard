using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.Win32;

namespace NexuraGuard
{
    /// <summary>Read-only. Builds the list of findings and never changes anything.</summary>
    public class Scanner
    {
        public Action<string> Progress;

        readonly HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<Finding> results = new List<Finding>();

        const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunOncePath = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";
        const string ExplorerAdvanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";

        void Say(string s)
        {
            Action<string> p = Progress;
            if (p != null) p(s);
        }

        void Reset()
        {
            results = new List<Finding>();
            seen.Clear();
        }

        // ---------- entry points ----------

        /// <summary>The PC plus every removable drive.</summary>
        public List<Finding> ScanAll()
        {
            return Scan(ScanMode.All, null);
        }

        /// <summary>
        /// All = PC + every removable drive; PcOnly = PC only; Drive = just the drive root given
        /// (a USB stick or an external disk; the system drive is refused).
        /// </summary>
        public List<Finding> Scan(ScanMode mode, string driveRoot)
        {
            Reset();
            if (mode == ScanMode.Drive)
            {
                if (string.IsNullOrEmpty(driveRoot)) throw new ArgumentException("drive root");
                driveRoot = Fs.EnsureSlash(driveRoot);
                if (IsSystemDrive(driveRoot)) throw new InvalidOperationException("The system drive is not scanned as a USB drive.");
                ScanDrive(driveRoot);
                return Finish();
            }
            if (mode == ScanMode.UsbOnly)
            {
                // Flash drives only: no PC checks at all.
                ScanRemovableDrives();
                return Finish();
            }
            Say(Strings.T("scan_pc"));
            ScanProcesses();
            ScanRegistry();
            ScanStartup();
            ScanTasks();
            ScanPcFiles();
            if (mode == ScanMode.All)
            {
                ScanRemovableDrives();
            }
            ScanExplorer();
            return Finish();
        }

        void ScanRemovableDrives()
        {
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                bool ok = false;
                try { ok = d.DriveType == DriveType.Removable && d.IsReady; } catch { }
                if (ok) ScanDrive(d.RootDirectory.FullName);
            }
        }

        public static bool IsSystemDrive(string root)
        {
            try
            {
                string sys = Path.GetPathRoot(Environment.SystemDirectory);
                return string.Equals(Fs.EnsureSlash(root), sys, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        /// <summary>Scan one drive root (or a folder that stands in for one, in tests).</summary>
        public List<Finding> ScanRoot(string root)
        {
            Reset();
            ScanDrive(Fs.EnsureSlash(root));
            return Finish();
        }

        List<Finding> Finish()
        {
            bool anyHigh = false;
            foreach (Finding f in results)
                if (f.High && f.Kind != FindingKind.ExplorerFix) anyHigh = true;
            foreach (Finding f in results)
            {
                if (f.Kind == FindingKind.ExplorerFix) f.High = anyHigh;
                f.Checked = f.High;
            }
            results.Sort(delegate (Finding a, Finding b)
            {
                int c = a.Category.CompareTo(b.Category);
                if (c != 0) return c;
                c = string.Compare(a.Drive, b.Drive, StringComparison.OrdinalIgnoreCase);
                if (c != 0) return c;
                if (a.High != b.High) return a.High ? -1 : 1;
                return string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
            });
            return results;
        }

        Finding Add(string key, Category cat, FindingKind kind, string title, bool high, string reasonKey, params string[] args)
        {
            if (!seen.Add(kind + "|" + key)) return null;
            var f = new Finding();
            f.Category = cat;
            f.Kind = kind;
            f.Title = title;
            f.High = high;
            f.ReasonKey = reasonKey;
            f.ReasonArgs = args;
            results.Add(f);
            return f;
        }

        static string Short(string s, int n)
        {
            if (s == null) return "";
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length <= n ? s : s.Substring(0, n) + "...";
        }

        static bool IsRemovablePath(string path)
        {
            try
            {
                if (path.Length < 3 || path[1] != ':') return false;
                return new DriveInfo(path.Substring(0, 1)).DriveType == DriveType.Removable;
            }
            catch { return false; }
        }

        // ---------- processes ----------

        void ScanProcesses()
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT ProcessId, Name, CommandLine FROM Win32_Process"))
                using (ManagementObjectCollection col = searcher.Get())
                {
                    foreach (ManagementBaseObject mo in col)
                    {
                        string name = (mo["Name"] as string) ?? "";
                        string n = name.ToLowerInvariant();
                        // Never match by process name alone: the command line must run a script from a risky place.
                        if (n != "wscript.exe" && n != "cscript.exe" && n != "mshta.exe") continue;
                        string cmd = (mo["CommandLine"] as string) ?? "";
                        string script = Rules.FindScriptPath(cmd);
                        if (script == null) continue;
                        if (!Rules.IsUnderUserRoot(script) && !IsRemovablePath(script)) continue;
                        int pid = Convert.ToInt32(mo["ProcessId"]);
                        Finding f = Add("pid" + pid, Category.Process, FindingKind.KillProcess,
                            name + " (PID " + pid + "): " + Short(cmd, 110), true, "r_proc_script", Short(script, 80));
                        if (f != null)
                        {
                            f.Pid = pid;
                            f.Path = script;
                        }
                        AddReferencedScript(cmd);
                    }
                }
            }
            catch { }
        }

        // ---------- registry Run / RunOnce ----------

        void ScanRegistry()
        {
            var targets = new List<KeyValuePair<RegistryHive, RegistryView>>();
            targets.Add(new KeyValuePair<RegistryHive, RegistryView>(RegistryHive.CurrentUser, RegistryView.Default));
            if (Environment.Is64BitOperatingSystem)
            {
                targets.Add(new KeyValuePair<RegistryHive, RegistryView>(RegistryHive.LocalMachine, RegistryView.Registry64));
                targets.Add(new KeyValuePair<RegistryHive, RegistryView>(RegistryHive.LocalMachine, RegistryView.Registry32));
            }
            else
            {
                targets.Add(new KeyValuePair<RegistryHive, RegistryView>(RegistryHive.LocalMachine, RegistryView.Default));
            }
            foreach (KeyValuePair<RegistryHive, RegistryView> t in targets)
            {
                ScanRunKey(t.Key, t.Value, RunPath);
                ScanRunKey(t.Key, t.Value, RunOncePath);
            }
        }

        void ScanRunKey(RegistryHive hive, RegistryView view, string subKey)
        {
            try
            {
                using (RegistryKey bk = RegistryKey.OpenBaseKey(hive, view))
                using (RegistryKey k = bk.OpenSubKey(subKey, false))
                {
                    if (k == null) return;
                    foreach (string name in k.GetValueNames())
                    {
                        RegistryValueKind kind = k.GetValueKind(name);
                        if (kind != RegistryValueKind.String && kind != RegistryValueKind.ExpandString) continue;
                        string data = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                        if (data == null) continue;
                        string rk;
                        Verdict v = Rules.Judge(data, out rk);
                        if (v == Verdict.None) continue;
                        string hiveName = hive == RegistryHive.CurrentUser ? "HKCU" : "HKLM";
                        string viewTag = view == RegistryView.Registry32 ? " (32-bit)" : "";
                        string title = hiveName + viewTag + "\\" + subKey + "\\" + name + " = " + Short(data, 120);
                        Finding f = Add(hiveName + view + subKey + "|" + name, Category.Startup, FindingKind.RegValue,
                            title, v == Verdict.High, rk);
                        if (f != null)
                        {
                            f.Hive = hive;
                            f.View = view;
                            f.SubKey = subKey;
                            f.ValueName = name;
                            f.ValueData = data;
                            f.ValueKind = kind;
                        }
                        if (v == Verdict.High) AddReferencedScript(data);
                    }
                }
            }
            catch { }
        }

        /// <summary>If a flagged command points at a script file in a risky place, list that file too.</summary>
        void AddReferencedScript(string command)
        {
            string script = Rules.FindScriptPath(command);
            if (script == null) return;
            if (!Rules.IsUnderUserRoot(script) && !IsRemovablePath(script)) return;
            if (!File.Exists(script)) return;
            Finding f = Add(script, Category.PcFile, FindingKind.PcFile, script, true, "r_pcscript");
            if (f != null) f.Path = script;
        }

        // ---------- startup folders ----------

        void ScanStartup()
        {
            ScanStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.Startup));
            ScanStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));
        }

        void ScanStartupFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            foreach (FileInfo fi in Fs.Files(new DirectoryInfo(folder)))
            {
                string ext = fi.Extension.ToLowerInvariant();
                if (Rules.IsStrongScript(ext))
                {
                    AddStartupFile(fi.FullName, true, "r_startup_script");
                }
                else if (ext == ".js")
                {
                    AddStartupFile(fi.FullName, false, "r_jsfile");
                }
                else if (ext == ".bat" || ext == ".cmd")
                {
                    AddStartupFile(fi.FullName, false, "r_startup_script");
                }
                else if (ext == ".lnk")
                {
                    string target, args;
                    if (!Lnk.Read(fi.FullName, out target, out args)) continue;
                    string rk;
                    Verdict v = Rules.Judge(target + " " + args, out rk);
                    if (v == Verdict.High) AddStartupFile(fi.FullName, true, "r_startup_lnk", Short(target + " " + args, 80));
                }
            }
        }

        void AddStartupFile(string path, bool high, string reason, params string[] args)
        {
            Finding f = Add(path, Category.Startup, FindingKind.StartupFile, path, high, reason, args);
            if (f != null) f.Path = path;
        }

        // ---------- scheduled tasks ----------

        void ScanTasks()
        {
            string tasksDir = Path.Combine(Environment.SystemDirectory, "Tasks");
            if (!Directory.Exists(tasksDir)) return;
            var files = new List<string>();
            Walk(tasksDir, files, 0);
            foreach (string file in files)
            {
                try
                {
                    var doc = new XmlDocument();
                    doc.Load(file);
                    XmlNodeList execs = doc.SelectNodes("//*[local-name()='Exec']");
                    if (execs == null) continue;
                    foreach (XmlNode ex in execs)
                    {
                        XmlNode c = ex.SelectSingleNode("*[local-name()='Command']");
                        XmlNode a = ex.SelectSingleNode("*[local-name()='Arguments']");
                        string cmd = (c != null ? c.InnerText : "") + " " + (a != null ? a.InnerText : "");
                        string rk;
                        Verdict v = Rules.Judge(cmd, out rk);
                        if (v == Verdict.None) continue;
                        string rel = file.Substring(tasksDir.Length);
                        // Windows' own tasks sit under \Microsoft\: only high-confidence hits are reported there.
                        if (v == Verdict.Low && rel.StartsWith("\\Microsoft\\", StringComparison.OrdinalIgnoreCase)) continue;
                        Finding f = Add(rel, Category.Task, FindingKind.ScheduledTask, rel + ": " + Short(cmd.Trim(), 110),
                            v == Verdict.High, rk);
                        if (f != null)
                        {
                            f.TaskName = rel;
                            f.Path = file;
                        }
                        if (v == Verdict.High) AddReferencedScript(cmd);
                        break;
                    }
                }
                catch { }
            }
        }

        static void Walk(string dir, List<string> files, int depth)
        {
            if (depth > 6) return;
            try { files.AddRange(Directory.GetFiles(dir)); } catch { }
            string[] subs;
            try { subs = Directory.GetDirectories(dir); } catch { return; }
            foreach (string s in subs) Walk(s, files, depth + 1);
        }

        // ---------- payload files on the PC ----------

        void ScanPcFiles()
        {
            var scriptRoots = new List<string>(Rules.UserRoots());
            var exeRoots = new List<string>();
            exeRoots.Add(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData).TrimEnd('\\'));
            exeRoots.Add(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData).TrimEnd('\\'));
            exeRoots.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData).TrimEnd('\\'));

            foreach (string root in scriptRoots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (FileInfo fi in Fs.Files(new DirectoryInfo(root)))
                {
                    string ext = fi.Extension.ToLowerInvariant();
                    if (Rules.IsStrongScript(ext)) AddPcFile(fi.FullName, true, "r_pcscript");
                    else if (ext == ".js") AddPcFile(fi.FullName, false, "r_jsfile");
                }
            }
            foreach (string root in exeRoots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (FileInfo fi in Fs.Files(new DirectoryInfo(root)))
                {
                    if (fi.Extension.Equals(".exe", StringComparison.OrdinalIgnoreCase))
                        AddPcFile(fi.FullName, false, "r_pcexe");
                }
            }
        }

        void AddPcFile(string path, bool high, string reason)
        {
            Finding f = Add(path, Category.PcFile, FindingKind.PcFile, path, high, reason);
            if (f != null) f.Path = path;
        }

        // ---------- Explorer "hide hidden files" setting ----------

        void ScanExplorer()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(ExplorerAdvanced, false))
                {
                    if (k == null) return;
                    object v = k.GetValue("Hidden");
                    if (!(v is int) || (int)v != 2) return;
                    Finding f = Add("explorer", Category.Startup, FindingKind.ExplorerFix,
                        "HKCU\\" + ExplorerAdvanced + "\\Hidden = 2", false, "r_explorer");
                    if (f != null)
                    {
                        f.Hive = RegistryHive.CurrentUser;
                        f.View = RegistryView.Default;
                        f.SubKey = ExplorerAdvanced;
                        f.ValueName = "Hidden";
                        f.ValueData = "2";
                        f.ValueKind = RegistryValueKind.DWord;
                    }
                }
            }
            catch { }
        }

        // ---------- USB drives ----------

        void ScanDrive(string root)
        {
            Say(Strings.F("scan_drive", root));
            var di = new DirectoryInfo(Fs.L(root));
            var driveFindings = new List<Finding>();
            int hiddenCount = 0;
            int containers = 0;
            bool strongContainer = false;

            // Files in the root.
            foreach (FileInfo fi in Fs.Files(di))
            {
                string ext = fi.Extension.ToLowerInvariant();
                bool hidden = (fi.Attributes & FileAttributes.Hidden) != 0;
                string shown = Fs.S(fi.FullName);
                Finding f = null;
                if (Rules.IsStrongScript(ext))
                    f = AddUsb(root, shown, true, "r_usbscript");
                else if (ext == ".js")
                    f = AddUsb(root, shown, false, "r_usbjs");
                else if (fi.Name.Equals("autorun.inf", StringComparison.OrdinalIgnoreCase))
                    f = AddUsb(root, shown, AutorunLaunches(fi.FullName), AutorunLaunches(fi.FullName) ? "r_autorun" : "r_autorun_plain");
                else if (hidden && Rules.IsHiddenPayloadExt(ext))
                    f = AddUsb(root, shown, true, "r_usbexe_hidden");
                if (f != null) driveFindings.Add(f);
                else if (hidden && !Rules.IsSystemName(fi.Name)) hiddenCount++;
            }

            // Shortcuts, a few levels deep.
            WalkLnk(di, 0, root, driveFindings);

            // Hidden + system folders in the root: possible container of the user's real files.
            foreach (DirectoryInfo sd in Fs.Dirs(di))
            {
                if (Rules.IsSystemName(sd.Name)) continue;
                FileAttributes a = sd.Attributes;
                bool hidden = (a & FileAttributes.Hidden) != 0;
                bool system = (a & FileAttributes.System) != 0;
                bool strong;
                if (hidden && system && Rules.IsContainerName(sd.Name, out strong))
                {
                    containers++;
                    if (strong) strongContainer = true;
                }
                else if (hidden)
                {
                    hiddenCount++;
                }
            }

            bool anyHigh = false;
            foreach (Finding f in driveFindings) if (f.High) anyHigh = true;

            if (containers > 0 || (anyHigh && hiddenCount > 0))
            {
                bool high = anyHigh || strongContainer;
                Finding r = Add(root, Category.Usb, FindingKind.RestoreFiles, root, high, "r_restore",
                    containers.ToString(), hiddenCount.ToString());
                if (r != null)
                {
                    r.Drive = root;
                    r.Path = root;
                    r.Locked = high;
                }
            }
        }

        Finding AddUsb(string root, string path, bool high, string reason, params string[] args)
        {
            Finding f = Add(path, Category.Usb, FindingKind.UsbFile, path, high, reason, args);
            if (f != null)
            {
                f.Drive = root;
                f.Path = path;
            }
            return f;
        }

        static bool AutorunLaunches(string path)
        {
            try
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    string l = line.Trim().ToLowerInvariant();
                    if (l.StartsWith("open=") || l.StartsWith("run=") || l.StartsWith("shellexecute=") || l.StartsWith("shell\\open\\command="))
                        return true;
                }
            }
            catch { }
            return false;
        }

        void WalkLnk(DirectoryInfo dir, int depth, string root, List<Finding> driveFindings)
        {
            foreach (FileInfo fi in Fs.Files(dir))
            {
                if (!fi.Extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase)) continue;
                JudgeLnk(fi, root, driveFindings);
            }
            if (depth >= 4) return;
            foreach (DirectoryInfo sd in Fs.Dirs(dir))
            {
                if (depth == 0 && Rules.IsSystemName(sd.Name)) continue;
                if ((sd.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                WalkLnk(sd, depth + 1, root, driveFindings);
            }
        }

        static readonly Regex PayloadTokenRx = new Regex(@"[^\s""]+\.(vbs|vbe|js|jse|wsf|wsh|exe|scr|bat|cmd)", RegexOptions.IgnoreCase);

        void JudgeLnk(FileInfo fi, string root, List<Finding> driveFindings)
        {
            string path = Fs.S(fi.FullName);
            string target, args;
            if (!Lnk.Read(path, out target, out args)) return;
            if (string.IsNullOrEmpty(target)) return;

            string targetName = Path.GetFileName(target).ToLowerInvariant();
            string targetExt = Path.GetExtension(target).ToLowerInvariant();
            bool sameDrive = target.StartsWith(root, StringComparison.OrdinalIgnoreCase);
            Finding f = null;
            bool badHost = Array.IndexOf(Rules.BadLnkHosts, targetName) >= 0;

            if (badHost)
                f = AddUsb(root, path, true, "r_lnk_host", targetName + " " + Short(args, 70));
            else if (sameDrive && Rules.IsStrongScript(targetExt))
                f = AddUsb(root, path, true, "r_lnk_script", Short(target, 80));
            else if (sameDrive && Rules.IsHiddenPayloadExt(targetExt))
                f = AddUsb(root, path, false, "r_lnk_exe", Short(target, 80));

            if (f == null) return;
            driveFindings.Add(f);

            // Payloads started by a malicious shortcut, such as "cmd /c start x.vbs".
            if (!badHost && !(sameDrive && Rules.IsStrongScript(targetExt))) return;
            string sourceText = badHost ? args : target;
            foreach (Match m in PayloadTokenRx.Matches(sourceText ?? ""))
            {
                string tok = m.Value.Trim('"');
                string cand = null;
                try
                {
                    if (tok.Length > 2 && tok[1] == ':') cand = tok;
                    else cand = Path.Combine(root, tok);
                    if (!cand.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!File.Exists(Fs.L(cand))) continue;
                }
                catch { continue; }
                Finding p = AddUsb(root, cand, true, "r_payload_ref", fi.Name);
                if (p != null) driveFindings.Add(p);
            }
        }
    }
}
