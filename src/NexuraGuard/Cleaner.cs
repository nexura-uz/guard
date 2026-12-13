using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace NexuraGuard
{
    public class CleanResult
    {
        public int Removed;
        public int Failed;
        public int Recovered;
        public string SessionDir;
    }

    /// <summary>Removes only the findings it is given (the checked ones). Nothing is erased: files go to quarantine.</summary>
    public class Cleaner
    {
        readonly Session session;
        CleanResult result;

        public Cleaner(Session session)
        {
            this.session = session;
        }

        public static int RunProcess(string exe, string args)
        {
            var psi = new ProcessStartInfo(exe, args);
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            using (Process p = Process.Start(psi))
            {
                p.WaitForExit(30000);
                return p.HasExited ? p.ExitCode : -1;
            }
        }

        public CleanResult Clean(IList<Finding> items)
        {
            result = new CleanResult();
            result.SessionDir = session.Dir;
            session.Log("Clean started: " + items.Count + " item(s)");

            // 1. Stop the checked script-host processes first, so nothing reinfects the drive.
            foreach (Finding f in items) if (f.Kind == FindingKind.KillProcess) Step(f, KillProcess);
            // 2. Persistence: Run keys, startup items, scheduled tasks (each backed up first).
            foreach (Finding f in items) if (f.Kind == FindingKind.RegValue) Step(f, RemoveRegValue);
            foreach (Finding f in items) if (f.Kind == FindingKind.StartupFile) Step(f, QuarantinePath);
            foreach (Finding f in items) if (f.Kind == FindingKind.ScheduledTask) Step(f, RemoveTask);
            // 3. Payload files on the PC.
            foreach (Finding f in items) if (f.Kind == FindingKind.PcFile) Step(f, QuarantinePath);
            // 4. Explorer "show hidden files" setting.
            foreach (Finding f in items) if (f.Kind == FindingKind.ExplorerFix) Step(f, FixExplorer);
            // 5. Each USB drive: payloads first, then unhide and restore the user's files.
            var drives = new List<string>();
            foreach (Finding f in items)
                if ((f.Kind == FindingKind.UsbFile || f.Kind == FindingKind.RestoreFiles) && f.Drive != null && !drives.Contains(f.Drive))
                    drives.Add(f.Drive);
            foreach (string drive in drives)
            {
                foreach (Finding f in items) if (f.Kind == FindingKind.UsbFile && f.Drive == drive) Step(f, QuarantinePath);
                foreach (Finding f in items)
                    if (f.Kind == FindingKind.RestoreFiles && f.Drive == drive)
                    {
                        try
                        {
                            int n = RestoreDrive(drive);
                            result.Recovered += n;
                            session.Log("Drive " + drive + ": " + n + " item(s) unhidden or moved back");
                        }
                        catch (Exception ex)
                        {
                            result.Failed++;
                            session.Log("Restore of drive " + drive + " failed: " + ex.Message);
                        }
                    }
            }
            session.Log("Clean finished: removed " + result.Removed + ", recovered " + result.Recovered + ", errors " + result.Failed);
            return result;
        }

        void Step(Finding f, Action<Finding> action)
        {
            try
            {
                action(f);
                result.Removed++;
            }
            catch (Exception ex)
            {
                result.Failed++;
                session.Log("FAILED " + f.Title + ": " + ex.Message);
            }
        }

        // ---------- steps ----------

        void KillProcess(Finding f)
        {
            using (Process p = Process.GetProcessById(f.Pid))
            {
                string n = p.ProcessName.ToLowerInvariant();
                if (n != "wscript" && n != "cscript" && n != "mshta")
                    throw new InvalidOperationException("PID " + f.Pid + " is no longer a script host");
                p.Kill();
                p.WaitForExit(3000);
            }
            session.Log("Stopped process " + f.Pid);
        }

        void RemoveRegValue(Finding f)
        {
            using (RegistryKey bk = RegistryKey.OpenBaseKey(f.Hive, f.View))
            using (RegistryKey k = bk.OpenSubKey(f.SubKey, true))
            {
                if (k == null) throw new InvalidOperationException("key not found");
                session.BackupReg(f);
                k.DeleteValue(f.ValueName, true);
            }
            session.Log("Removed registry value " + f.ValueName);
        }

        void QuarantinePath(Finding f)
        {
            session.QuarantineFile(f.Path);
            session.Log("Quarantined " + f.Path);
        }

        void RemoveTask(Finding f)
        {
            session.BackupTask(f);
            int code = RunProcess("schtasks.exe", "/delete /tn \"" + f.TaskName + "\" /f");
            if (code != 0) throw new InvalidOperationException("schtasks exit code " + code);
            session.Log("Removed scheduled task " + f.TaskName);
        }

        void FixExplorer(Finding f)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(f.SubKey, true))
            {
                if (k == null) throw new InvalidOperationException("key not found");
                object old = k.GetValue("Hidden");
                session.BackupExplorer(old == null ? "1" : old.ToString());
                k.SetValue("Hidden", 1, RegistryValueKind.DWord);
            }
            session.Log("Explorer now shows hidden files");
        }

        // ---------- USB: unhide and move the user's files back ----------

        int RestoreDrive(string root)
        {
            int recovered = 0;
            var di = new DirectoryInfo(Fs.L(root));

            // Move the contents of the hidden container folder(s) back to the root. Never overwrite.
            foreach (DirectoryInfo sd in Fs.Dirs(di))
            {
                if (Rules.IsSystemName(sd.Name)) continue;
                FileAttributes a = sd.Attributes;
                if ((a & FileAttributes.Hidden) == 0 || (a & FileAttributes.System) == 0) continue;
                bool strong;
                if (!Rules.IsContainerName(sd.Name, out strong)) continue;
                recovered += MoveOut(sd, di.FullName);
            }

            // attrib -h -s -r on the user's files.
            recovered += Unhide(di, true);
            return recovered;
        }

        int MoveOut(DirectoryInfo container, string rootL)
        {
            int moved = 0;
            try { File.SetAttributes(container.FullName, FileAttributes.Normal); } catch { }
            foreach (FileSystemInfo e in Fs.Entries(container))
            {
                try
                {
                    bool isDir = (e.Attributes & FileAttributes.Directory) != 0;
                    string dest = Unique(Path.Combine(rootL, e.Name), isDir);
                    if (isDir) Directory.Move(e.FullName, dest);
                    else File.Move(e.FullName, dest);
                    moved++;
                }
                catch (Exception ex)
                {
                    result.Failed++;
                    session.Log("Could not move " + Fs.S(e.FullName) + ": " + ex.Message);
                }
            }
            try
            {
                if (Fs.Entries(container).Length == 0)
                {
                    Directory.Delete(container.FullName);
                    session.Log("Removed empty container folder");
                }
            }
            catch (Exception ex)
            {
                session.Log("Could not remove container folder: " + ex.Message);
            }
            return moved;
        }

        static string Unique(string dest, bool isDir)
        {
            if (!File.Exists(dest) && !Directory.Exists(dest)) return dest;
            string dir = Path.GetDirectoryName(dest);
            string name = isDir ? Path.GetFileName(dest) : Path.GetFileNameWithoutExtension(dest);
            string ext = isDir ? "" : Path.GetExtension(dest);
            for (int i = 1; i < 10000; i++)
            {
                string cand = Path.Combine(dir, name + " (" + i + ")" + ext);
                if (!File.Exists(cand) && !Directory.Exists(cand)) return cand;
            }
            throw new IOException("no free name for " + dest);
        }

        int Unhide(DirectoryInfo dir, bool isRoot)
        {
            int n = 0;
            const FileAttributes mask = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReadOnly;
            foreach (FileSystemInfo e in Fs.Entries(dir))
            {
                if (isRoot && Rules.IsSystemName(e.Name)) continue;
                FileAttributes a = e.Attributes;
                if ((a & FileAttributes.ReparsePoint) != 0) continue;
                if ((a & mask) != 0)
                {
                    try
                    {
                        FileAttributes na = a & ~mask;
                        if (na == 0) na = FileAttributes.Normal;
                        e.Attributes = na;
                        if ((a & (FileAttributes.Hidden | FileAttributes.System)) != 0) n++;
                    }
                    catch (Exception ex)
                    {
                        result.Failed++;
                        session.Log("Could not unhide " + Fs.S(e.FullName) + ": " + ex.Message);
                    }
                }
                if ((a & FileAttributes.Directory) != 0)
                    n += Unhide((DirectoryInfo)e, false);
            }
            return n;
        }
    }
}
