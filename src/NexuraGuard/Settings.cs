using System;
using System.IO;

namespace NexuraGuard
{
    /// <summary>User settings, kept in %ProgramData%\NexuraGuard\settings.ini (key=value lines).</summary>
    public static class Settings
    {
        public static bool Dark;
        public static bool ShowLog = true;
        public static bool AutoScan;

        static string FilePath
        {
            get { return Path.Combine(Session.BaseDir, "settings.ini"); }
        }

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim().ToLowerInvariant();
                    switch (key)
                    {
                        case "lang":
                            Strings.Lang = val == "ru" ? Strings.Ru : val == "en" ? Strings.En : Strings.Uz;
                            break;
                        case "theme": Dark = val == "dark"; break;
                        case "showlog": ShowLog = val != "0"; break;
                        case "autoscan": AutoScan = val == "1"; break;
                    }
                }
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Session.BaseDir);
                string lang = Strings.Lang == Strings.Ru ? "ru" : Strings.Lang == Strings.En ? "en" : "uz";
                File.WriteAllText(FilePath,
                    "lang=" + lang + Environment.NewLine +
                    "theme=" + (Dark ? "dark" : "light") + Environment.NewLine +
                    "showlog=" + (ShowLog ? "1" : "0") + Environment.NewLine +
                    "autoscan=" + (AutoScan ? "1" : "0") + Environment.NewLine);
            }
            catch { }
        }
    }
}
