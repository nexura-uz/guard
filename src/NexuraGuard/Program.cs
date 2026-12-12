using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace NexuraGuard
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Settings.Load();
            if (args.Length >= 2 && args[0] == "--scan") return Headless(args);
            if (args.Length >= 2 && args[0] == "--shot") return Shot(args);
            if (args.Length >= 3 && args[0] == "--restore" && args[1] == "--quarantine") return HeadlessRestore(args[2]);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }

        /// <summary>
        /// Dev mode: NexuraGuard.exe --shot FILE.png [--lang uz|ru|en] [--root FOLDER]
        /// Saves a picture of the window (optionally with the findings of a folder standing in for a drive).
        /// </summary>
        static int Shot(string[] args)
        {
            string root = null;
            bool shotSettings = false;
            for (int i = 2; i + 1 < args.Length; i++)
            {
                if (args[i] == "--root") root = args[i + 1];
                else if (args[i] == "--theme") { Settings.Dark = args[i + 1] == "dark"; Brand.Apply(Settings.Dark); }
                else if (args[i] == "--settings") shotSettings = args[i + 1] == "1";
                else if (args[i] == "--lang") Strings.Lang = args[i + 1] == "ru" ? Strings.Ru : args[i + 1] == "en" ? Strings.En : Strings.Uz;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var f = new MainForm())
            {
                f.Show();
                Application.DoEvents();
                if (root != null) f.DebugShowFindings(new Scanner().ScanRoot(root));
                Application.DoEvents();
                Form target = f;
                SettingsForm sf = null;
                if (shotSettings) { sf = new SettingsForm(f); sf.Show(); Application.DoEvents(); target = sf; }
                using (var bmp = new System.Drawing.Bitmap(target.Width, target.Height))
                {
                    target.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, target.Width, target.Height));
                    bmp.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                }
                if (sf != null) sf.Dispose();
            }
            return 0;
        }

        /// <summary>Test mode: NexuraGuard.exe --restore --quarantine DIR undoes the latest clean.</summary>
        static int HeadlessRestore(string baseDir)
        {
            Session.BaseDir = baseDir;
            Session s = Session.OpenLatest();
            if (s == null) return 2;
            RestoreResult r = s.Restore();
            return r.Failed == 0 ? 0 : 1;
        }

        /// <summary>
        /// Test mode, no window: NexuraGuard.exe --scan ROOT [--clean] [--quarantine DIR] [--out FILE]
        /// Scans one folder that stands in for a USB drive root. With --clean it removes the
        /// high-confidence findings, exactly as pressing Clean would with default checkboxes.
        /// </summary>
        static int Headless(string[] args)
        {
            string root = args[1];
            bool clean = false;
            string outFile = null;
            for (int i = 2; i < args.Length; i++)
            {
                if (args[i] == "--clean") clean = true;
                else if (args[i] == "--quarantine" && i + 1 < args.Length) Session.BaseDir = args[++i];
                else if (args[i] == "--out" && i + 1 < args.Length) outFile = args[++i];
            }
            Strings.Lang = Strings.En;
            var sb = new StringBuilder();

            var findings = new Scanner().ScanRoot(root);
            foreach (Finding f in findings)
                sb.AppendLine((f.Checked ? "[x] " : "[ ] ") + (f.High ? "HIGH " : "low  ") + f.Kind + "  " + f.Title + "  -- " + Strings.Reason(f));
            sb.AppendLine("findings: " + findings.Count);

            if (clean)
            {
                var chosen = findings.FindAll(delegate (Finding f) { return f.Checked; });
                Session s = Session.Create();
                s.OnLog = delegate (string m) { sb.AppendLine(m); };
                CleanResult r = new Cleaner(s).Clean(chosen);
                sb.AppendLine("removed=" + r.Removed + " recovered=" + r.Recovered + " failed=" + r.Failed + " session=" + r.SessionDir);
            }

            if (outFile != null) File.WriteAllText(outFile, sb.ToString(), Encoding.UTF8);
            else Console.Write(sb.ToString());
            return 0;
        }
    }
}
