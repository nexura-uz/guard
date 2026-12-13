using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace NexuraGuard
{
    public class RestoreResult
    {
        public int Restored;
        public int Failed;
    }

    /// <summary>
    /// One clean (or restore) session. Everything that is removed is first copied or moved here,
    /// and every action is written to manifest.tsv (for Restore) and actions.log.
    /// </summary>
    public class Session
    {
        /// <summary>%ProgramData%\NexuraGuard. Tests can point this somewhere else.</summary>
        public static string BaseDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "NexuraGuard");

        public string Dir { get; private set; }
        public Action<string> OnLog;

        string filesDir;
        string manifestPath;
        string logPath;
        int counter;

        Session() { }

        public static Session Create()
        {
            var s = new Session();
            string name = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string dir = Path.Combine(Path.Combine(BaseDir, "sessions"), name);
            int n = 1;
            while (Directory.Exists(dir)) dir = Path.Combine(Path.Combine(BaseDir, "sessions"), name + "-" + (n++));
            s.Open(dir);
            Directory.CreateDirectory(s.filesDir);
            return s;
        }

        /// <summary>The newest session that has a manifest and has not been restored, or null.</summary>
        public static Session OpenLatest()
        {
            string root = Path.Combine(BaseDir, "sessions");
            if (!Directory.Exists(root)) return null;
            string[] dirs = Directory.GetDirectories(root);
            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            for (int i = dirs.Length - 1; i >= 0; i--)
            {
                if (File.Exists(Path.Combine(dirs[i], "restored.flag"))) continue;
                if (!File.Exists(Path.Combine(dirs[i], "manifest.tsv"))) continue;
                var s = new Session();
                s.Open(dirs[i]);
                return s;
            }
            return null;
        }

        void Open(string dir)
        {
            Dir = dir;
            filesDir = Path.Combine(dir, "files");
            manifestPath = Path.Combine(dir, "manifest.tsv");
            logPath = Path.Combine(dir, "actions.log");
            Directory.CreateDirectory(dir);
            counter = Directory.Exists(filesDir) ? Directory.GetFiles(filesDir).Length : 0;
        }

        public void Log(string msg)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + msg;
            try { File.AppendAllText(logPath, line + Environment.NewLine, Encoding.UTF8); } catch { }
            Action<string> h = OnLog;
            if (h != null) h(line);
        }

        static string Esc(string s)
        {
            return (s ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
        }

        void Manifest(params string[] cols)
        {
            var parts = new string[cols.Length];
            for (int i = 0; i < cols.Length; i++) parts[i] = Esc(cols[i]);
            File.AppendAllText(manifestPath, string.Join("\t", parts) + Environment.NewLine, Encoding.UTF8);
        }

        // ---------- backup / quarantine ----------

        /// <summary>Move a file into quarantine. Throws on failure.</summary>
        public void QuarantineFile(string path)
        {
            string src = Fs.L(path);
            if (!File.Exists(src)) throw new FileNotFoundException(path);
            string name = Path.GetFileName(path);
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            if (name.Trim().Length == 0) name = "file";
            counter++;
            Directory.CreateDirectory(filesDir);
            string stored = Path.Combine(filesDir, counter.ToString("0000") + "_" + name);
            FileAttributes attrs = FileAttributes.Normal;
            try { attrs = File.GetAttributes(src); } catch { }
            try { File.SetAttributes(src, FileAttributes.Normal); } catch { }
            File.Move(src, stored);
            Manifest("FILE", path, stored, ((int)attrs).ToString());
        }

        public void BackupReg(Finding f)
        {
            Manifest("REG", f.Hive.ToString(), f.View.ToString(), f.SubKey, f.ValueName, f.ValueKind.ToString(), f.ValueData);
        }

        public void BackupTask(Finding f)
        {
            counter++;
            string stored = Path.Combine(filesDir, counter.ToString("0000") + "_task.xml");
            File.Copy(f.Path, stored, true);
            Manifest("TASK", f.TaskName, stored);
        }

        public void BackupExplorer(string oldValue)
        {
            Manifest("EXPLORER", oldValue);
        }

        // ---------- restore ----------

        public RestoreResult Restore()
        {
            var r = new RestoreResult();
            string[] lines = File.Exists(manifestPath) ? File.ReadAllLines(manifestPath, Encoding.UTF8) : new string[0];
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string[] c = lines[i].Split('\t');
                if (c.Length == 0 || c[0].Length == 0) continue;
                try
                {
                    switch (c[0])
                    {
                        case "FILE":
                            RestoreFile(c[1], c[2], c.Length > 3 ? c[3] : null);
                            break;
                        case "REG":
                            RestoreReg(c);
                            break;
                        case "TASK":
                            if (Cleaner.RunProcess("schtasks.exe", "/create /tn \"" + c[1] + "\" /xml \"" + c[2] + "\" /f") != 0)
                                throw new IOException("schtasks failed");
                            Log("Restored task " + c[1]);
                            break;
                        case "EXPLORER":
                            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"))
                                k.SetValue("Hidden", int.Parse(c[1]), RegistryValueKind.DWord);
                            Log("Restored Explorer setting");
                            break;
                        default:
                            continue;
                    }
                    r.Restored++;
                }
                catch (Exception ex)
                {
                    r.Failed++;
                    Log("Restore failed (" + c[0] + "): " + ex.Message);
                }
            }
            try { File.WriteAllText(Path.Combine(Dir, "restored.flag"), DateTime.Now.ToString("s")); } catch { }
            return r;
        }

        void RestoreFile(string original, string stored, string attrs)
        {
            string dest = Fs.L(original);
            if (File.Exists(dest)) throw new IOException("already exists: " + original);
            string parent = Path.GetDirectoryName(dest);
            if (parent != null) Directory.CreateDirectory(parent);
            File.Move(stored, dest);
            int a;
            if (attrs != null && int.TryParse(attrs, out a))
            {
                try { File.SetAttributes(dest, (FileAttributes)a); } catch { }
            }
            Log("Restored " + original);
        }

        void RestoreReg(string[] c)
        {
            RegistryHive hive = (RegistryHive)Enum.Parse(typeof(RegistryHive), c[1]);
            RegistryView view = (RegistryView)Enum.Parse(typeof(RegistryView), c[2]);
            RegistryValueKind kind = (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), c[5]);
            using (RegistryKey bk = RegistryKey.OpenBaseKey(hive, view))
            using (RegistryKey k = bk.CreateSubKey(c[3]))
            {
                k.SetValue(c[4], c.Length > 6 ? c[6] : "", kind);
            }
            Log("Restored registry value " + c[4]);
        }
    }
}
