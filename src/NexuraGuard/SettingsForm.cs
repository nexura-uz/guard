using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace NexuraGuard
{
    /// <summary>Settings window: theme (light / dark), language, log panel, auto-scan. Changes apply and save at once.</summary>
    sealed class SettingsForm : Form
    {
        readonly MainForm owner;
        float k = 1f;

        Label title, lblTheme, lblLang, about;
        RoundButton bLight, bDark, bUz, bRu, bEn, bClose, bShortcut;
        CheckBox cbLog, cbAuto;
        LinkLabel link;

        int S(int px) { return (int)Math.Round(px * k); }

        public SettingsForm(MainForm owner)
        {
            this.owner = owner;
            AutoScaleMode = AutoScaleMode.None;
            using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9.5f);
            ClientSize = new Size(S(520), S(416));
            Icon = owner.Icon;
            DoubleBuffered = true;

            title = new Label();
            title.AutoSize = true;
            title.Font = new Font("Segoe UI Semibold", 15f);
            title.Left = S(24); title.Top = S(18);

            lblTheme = MakeLabel(S(84));
            bLight = MakeToggle(S(150), S(78), S(110));
            bDark = MakeToggle(S(270), S(78), S(110));

            lblLang = MakeLabel(S(140));
            bUz = MakeToggle(S(150), S(134), S(110));
            bRu = MakeToggle(S(270), S(134), S(110));
            bEn = MakeToggle(S(390), S(134), S(110));
            bUz.Text = "O'zbekcha";
            bRu.Text = "Русский";
            bEn.Text = "English";

            cbLog = MakeCheck(S(204));
            cbAuto = MakeCheck(S(240));

            bShortcut = new RoundButton();
            bShortcut.Radius = S(10);
            bShortcut.Left = S(24); bShortcut.Top = S(282);
            bShortcut.Width = S(300); bShortcut.Height = S(38);
            bShortcut.Font = new Font("Segoe UI Semibold", 9.5f);
            bShortcut.Click += delegate { CreateDesktopShortcut(); };

            about = new Label();
            about.AutoSize = false;
            about.Left = S(24); about.Top = S(336);
            about.Width = S(472); about.Height = S(24);

            link = new LinkLabel();
            link.Text = "nexura.uz";
            link.AutoSize = true;
            link.LinkBehavior = LinkBehavior.HoverUnderline;
            link.Left = S(24); link.Top = S(362);
            link.LinkClicked += delegate { try { Process.Start("https://nexura.uz"); } catch { } };

            bClose = new RoundButton();
            bClose.Primary = true;
            bClose.Radius = S(10);
            bClose.Width = S(120); bClose.Height = S(38);
            bClose.Left = ClientSize.Width - bClose.Width - S(24);
            bClose.Top = ClientSize.Height - bClose.Height - S(18);
            bClose.Font = new Font("Segoe UI Semibold", 9.5f);
            bClose.Click += delegate { Close(); };
            AcceptButton = bClose;
            CancelButton = bClose;

            bLight.Click += delegate { Settings.Dark = false; Changed(); };
            bDark.Click += delegate { Settings.Dark = true; Changed(); };
            bUz.Click += delegate { Strings.Lang = Strings.Uz; Changed(); };
            bRu.Click += delegate { Strings.Lang = Strings.Ru; Changed(); };
            bEn.Click += delegate { Strings.Lang = Strings.En; Changed(); };
            cbLog.Click += delegate { Settings.ShowLog = cbLog.Checked; Changed(); };
            cbAuto.Click += delegate { Settings.AutoScan = cbAuto.Checked; Changed(); };

            Controls.AddRange(new Control[] { title, lblTheme, bLight, bDark, lblLang, bUz, bRu, bEn, cbLog, cbAuto, bShortcut, about, link, bClose });
            Refresh_();
        }

        /// <summary>Put a "Nexura Guard" shortcut with the Nexura icon on the user's desktop.</summary>
        void CreateDesktopShortcut()
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string lnkPath = System.IO.Path.Combine(desktop, "Nexura Guard.lnk");
                string exe = Application.ExecutablePath;
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(t);
                dynamic lnk = shell.CreateShortcut(lnkPath);
                lnk.TargetPath = exe;
                lnk.WorkingDirectory = System.IO.Path.GetDirectoryName(exe);
                lnk.IconLocation = exe + ",0";
                lnk.Description = "Nexura Guard";
                lnk.Save();
                MessageBox.Show(this, Strings.F("shortcut_done", lnkPath), Strings.T("set_title"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, Strings.T("shortcut_fail") + "\n" + ex.Message, Strings.T("set_title"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        Label MakeLabel(int top)
        {
            var l = new Label();
            l.AutoSize = true;
            l.Left = S(24); l.Top = top;
            return l;
        }

        RoundButton MakeToggle(int left, int top, int width)
        {
            var b = new RoundButton();
            b.Radius = S(10);
            b.Left = left; b.Top = top;
            b.Width = width; b.Height = S(38);
            b.Font = new Font("Segoe UI Semibold", 9.5f);
            return b;
        }

        CheckBox MakeCheck(int top)
        {
            var c = new CheckBox();
            c.AutoSize = true;
            c.Left = S(24); c.Top = top;
            c.Cursor = Cursors.Hand;
            return c;
        }

        void Changed()
        {
            owner.OnSettingsChanged();
            Refresh_();
        }

        /// <summary>Update texts, colors and the selected look of the toggles.</summary>
        void Refresh_()
        {
            BackColor = Brand.Card;
            ForeColor = Brand.Ink;
            title.Text = Strings.T("set_title");
            Text = Strings.T("set_title");
            title.ForeColor = Brand.Ink;
            lblTheme.Text = Strings.T("set_theme");
            lblLang.Text = Strings.T("set_lang");
            foreach (Label l in new[] { lblTheme, lblLang }) l.ForeColor = Brand.Gray;
            bLight.Text = Strings.T("theme_light");
            bDark.Text = Strings.T("theme_dark");
            bLight.Primary = !Settings.Dark;
            bDark.Primary = Settings.Dark;
            bUz.Primary = Strings.Lang == Strings.Uz;
            bRu.Primary = Strings.Lang == Strings.Ru;
            bEn.Primary = Strings.Lang == Strings.En;
            cbLog.Text = Strings.T("set_showlog");
            cbAuto.Text = Strings.T("set_autoscan");
            cbLog.Checked = Settings.ShowLog;
            cbAuto.Checked = Settings.AutoScan;
            foreach (CheckBox c in new[] { cbLog, cbAuto }) { c.BackColor = Brand.Card; c.ForeColor = Brand.Ink; }
            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            about.Text = Strings.F("set_about", v.Major + "." + v.Minor + "." + v.Build);
            about.ForeColor = Brand.Gray;
            link.LinkColor = Brand.Dark ? Brand.Accent : Brand.Primary;
            bClose.Text = Strings.T("btn_close");
            bShortcut.Text = Strings.T("set_shortcut");
            bShortcut.Invalidate();
            Native.DarkTitleBar(this, Brand.Dark);
            foreach (RoundButton b in new[] { bLight, bDark, bUz, bRu, bEn, bClose }) b.Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DarkTitleBar(this, Brand.Dark);
        }
    }
}
