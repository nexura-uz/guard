using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace NexuraGuard
{
    public enum Verdict { None, Low, High }

    /// <summary>All detection rules in one place. A shortcut to a normal file or folder is never flagged.</summary>
    public static class Rules
    {
        public static readonly string[] BadLnkHosts =
        {
            "cmd.exe", "wscript.exe", "cscript.exe", "rundll32.exe", "mshta.exe", "powershell.exe", "pwsh.exe"
        };

        static readonly string[] StrongScriptExt = { ".vbs", ".vbe", ".jse", ".wsf", ".wsh" };
        static readonly string[] HiddenPayloadExt = { ".exe", ".scr", ".pif", ".com", ".bat", ".cmd" };
        static readonly string[] SystemNames = { "system volume information", "$recycle.bin", "recycler", "found.000" };

        const RegexOptions Ci = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex HostRx = new Regex(@"(^|[\\\s""'])(wscript|cscript|mshta)(\.exe)?(\s|""|'|$)", Ci);
        static readonly Regex StrongFileRx = new Regex(@"\.(vbs|vbe|jse|wsf|wsh)(\s|""|'|$)", Ci);
        static readonly Regex JsRx = new Regex(@"\.js(\s|""|'|$)", Ci);
        static readonly Regex PsEncRx = new Regex(@"powershell(\.exe)?\b.*\s-(e|ec|enc|encodedcommand)\s", Ci);
        static readonly Regex GuidRx = new Regex(@"^\{?[0-9a-f]{8}-([0-9a-f]{4}-){3}[0-9a-f]{12}\}?$", Ci);
        static readonly Regex ScriptPathRx = new Regex(@"[A-Za-z]:\\[^""<>|]*?\.(vbs|vbe|js|jse|wsf|wsh)(?=$|[\s""'])", Ci);

        // ---------- user-writable roots ----------

        static List<string> roots;

        public static List<string> UserRoots()
        {
            if (roots == null)
            {
                var r = new List<string>();
                AddRoot(r, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
                AddRoot(r, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
                AddRoot(r, Path.GetTempPath());
                AddRoot(r, Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
                roots = r;
            }
            return roots;
        }

        static void AddRoot(List<string> list, string p)
        {
            if (string.IsNullOrEmpty(p)) return;
            p = p.TrimEnd('\\');
            foreach (string x in list) if (string.Equals(x, p, StringComparison.OrdinalIgnoreCase)) return;
            list.Add(p);
        }

        /// <summary>True when the file sits directly inside AppData, LocalAppData, Temp or ProgramData.</summary>
        public static bool IsUserRootFile(string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (dir == null) return false;
                dir = dir.TrimEnd('\\');
                foreach (string r in UserRoots())
                    if (string.Equals(r, dir, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
            return false;
        }

        public static bool IsUnderUserRoot(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            foreach (string r in UserRoots())
                if (path.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // ---------- extensions and names ----------

        public static bool IsStrongScript(string ext)
        {
            return Array.IndexOf(StrongScriptExt, (ext ?? "").ToLowerInvariant()) >= 0;
        }

        public static bool IsHiddenPayloadExt(string ext)
        {
            return Array.IndexOf(HiddenPayloadExt, (ext ?? "").ToLowerInvariant()) >= 0;
        }

        public static bool IsSystemName(string name)
        {
            return Array.IndexOf(SystemNames, (name ?? "").ToLowerInvariant()) >= 0;
        }

        // ---------- command lines (Run keys, scheduled tasks, startup shortcuts) ----------

        public static Verdict Judge(string command, out string reasonKey)
        {
            reasonKey = null;
            if (string.IsNullOrWhiteSpace(command)) return Verdict.None;
            // Windows' own scripts (for example the GatherNetworkInfo task) are never malware.
            if (IsWindowsOwned(FindScriptPath(command))) return Verdict.None;
            if (HostRx.IsMatch(command)) { reasonKey = "r_scripthost"; return Verdict.High; }
            if (StrongFileRx.IsMatch(command)) { reasonKey = "r_scriptfile"; return Verdict.High; }
            if (PsEncRx.IsMatch(command)) { reasonKey = "r_psenc"; return Verdict.High; }
            if (JsRx.IsMatch(command)) { reasonKey = "r_jsfile"; return Verdict.Low; }
            string exe = ExtractExe(command);
            if (exe != null && IsUserRootFile(exe)) { reasonKey = "r_userroot"; return Verdict.Low; }
            return Verdict.None;
        }

        static bool IsWindowsOwned(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\');
            return win.Length > 0 && path.StartsWith(win + "\\", StringComparison.OrdinalIgnoreCase);
        }

        static string ExtractExe(string command)
        {
            string c = Environment.ExpandEnvironmentVariables(command.Trim());
            if (c.StartsWith("\""))
            {
                int e = c.IndexOf('"', 1);
                return e > 1 ? c.Substring(1, e - 1) : null;
            }
            Match m = Regex.Match(c, @"^(.+?\.(exe|bat|cmd|scr|com))(\s|$)", Ci);
            return m.Success ? m.Groups[1].Value : null;
        }

        /// <summary>First script file path (vbs/vbe/js/jse/wsf/wsh) in a command line, or null.</summary>
        public static string FindScriptPath(string command)
        {
            if (string.IsNullOrEmpty(command)) return null;
            Match m = ScriptPathRx.Match(Environment.ExpandEnvironmentVariables(command));
            return m.Success ? m.Value : null;
        }

        // ---------- USB hidden container folder ----------

        public static bool IsBlankName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            foreach (char ch in name)
            {
                if (char.IsWhiteSpace(ch) || char.IsControl(ch)) continue;
                UnicodeCategory cat = char.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.Format) continue;
                if (ch == 'ㅤ' || ch == '⠀' || ch == 'ᅟ' || ch == 'ᅠ' || ch == ' ') continue;
                return false;
            }
            return true;
        }

        /// <summary>Blank name (strong), "_" or a GUID-like name (weak) can be the virus's container folder.</summary>
        public static bool IsContainerName(string name, out bool strong)
        {
            strong = false;
            if (IsBlankName(name)) { strong = true; return true; }
            if (name == "_") return true;
            return GuidRx.IsMatch(name);
        }
    }
}
