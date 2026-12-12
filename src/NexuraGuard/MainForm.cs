using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NexuraGuard
{
    /// <summary>
    /// Nexura palette v2 in a light and a dark variant. The palette has no red, so warnings use one
    /// danger color. Everything else reads these fields, so switching the theme is one call to Apply().
    /// </summary>
    static class Brand
    {
        public static readonly Color Primary = Color.FromArgb(11, 93, 75);
        public static readonly Color PrimaryHover = Color.FromArgb(8, 74, 60);
        public static readonly Color Accent = Color.FromArgb(61, 220, 151);

        public static bool Dark;
        public static Color Light;        // window background
        public static Color Card;         // cards, header, list
        public static Color Ink;          // main text
        public static Color Gray;         // secondary text
        public static Color Border;
        public static Color Tint;         // hover fill of outline buttons
        public static Color Outline;      // outline button text and border, links
        public static Color Danger;
        public static Color DisabledFill;
        public static Color DisabledText;

        static Brand() { Apply(false); }

        public static void Apply(bool dark)
        {
            Dark = dark;
            if (!dark)
            {
                Light = Color.FromArgb(244, 247, 245);
                Card = Color.White;
                Ink = Color.FromArgb(15, 31, 27);
                Gray = Color.FromArgb(91, 107, 102);
                Border = Color.FromArgb(220, 229, 225);
                Tint = Color.FromArgb(230, 242, 237);
                Outline = Primary;
                Danger = Color.FromArgb(192, 57, 43);
                DisabledFill = Color.FromArgb(236, 241, 238);
                DisabledText = Color.FromArgb(150, 163, 158);
            }
            else
            {
                Light = Color.FromArgb(13, 26, 23);
                Card = Color.FromArgb(21, 38, 33);
                Ink = Color.FromArgb(232, 241, 237);
                Gray = Color.FromArgb(150, 172, 164);
                Border = Color.FromArgb(40, 63, 56);
                Tint = Color.FromArgb(30, 56, 48);
                Outline = Accent;
                Danger = Color.FromArgb(238, 98, 83);
                DisabledFill = Color.FromArgb(30, 48, 42);
                DisabledText = Color.FromArgb(98, 118, 111);
            }
        }

        public static Image Load(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) return null;
                using (var bmp = new Bitmap(s)) return new Bitmap(bmp);
            }
        }
    }

    /// <summary>Windows calls for the dark title bar and dark list/scrollbar styling.</summary>
    static class Native
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        public static void DarkTitleBar(Form f, bool dark)
        {
            try
            {
                if (!f.IsHandleCreated) return;
                int v = dark ? 1 : 0;
                // 20 on Windows 10 2004+ and 11; 19 on the first builds that had it.
                if (DwmSetWindowAttribute(f.Handle, 20, ref v, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref v, 4);
            }
            catch { }
        }

        public static void ThemeControl(Control c, bool dark)
        {
            try
            {
                if (!c.IsHandleCreated) return;
                string theme = c is ComboBox ? (dark ? "DarkMode_CFD" : "CFD") : (dark ? "DarkMode_Explorer" : "Explorer");
                SetWindowTheme(c.Handle, theme, null);
            }
            catch { }
        }

        public static void ThemeListHeader(ListView lv, bool dark)
        {
            try
            {
                if (!lv.IsHandleCreated) return;
                IntPtr header = SendMessage(lv.Handle, 0x101F, IntPtr.Zero, IntPtr.Zero); // LVM_GETHEADER
                if (header != IntPtr.Zero) SetWindowTheme(header, dark ? "DarkMode_ItemsView" : "Explorer", null);
            }
            catch { }
        }
    }

    /// <summary>Flat button with anti-aliased rounded corners, hover and disabled looks.</summary>
    sealed class RoundButton : Button
    {
        public bool Primary;
        public int Radius = 8;
        bool hover, down;

        public RoundButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            TabStop = true;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Brand.Card);

            Color fill, text, border;
            if (!Enabled)
            {
                fill = Brand.DisabledFill;
                text = Brand.DisabledText;
                border = fill;
            }
            else if (Primary)
            {
                fill = (hover || down) ? Brand.PrimaryHover : Brand.Primary;
                text = Color.White;
                border = Brand.Dark ? Brand.Accent : fill;
                if (Brand.Dark && !(hover || down)) border = Brand.Primary;
            }
            else
            {
                fill = (hover || down) ? Brand.Tint : Brand.Card;
                text = Brand.Outline;
                border = Brand.Outline;
            }

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float d = Radius * 2;
            using (var path = new System.Drawing.Drawing2D.GraphicsPath())
            {
                path.AddArc(rect.X, rect.Y, d, d, 180, 90);
                path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
                path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
                path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                using (var p = new Pen(border, 1f)) g.DrawPath(p, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    public class MainForm : Form
    {
        enum EmptyMode { Ready, Scanning, Clean }

        Panel header, accentLine, body, toolbar, gap, listHost, emptyPanel, statusPanel, logHost;
        PictureBox logo, emptyIcon;
        Label nexuraWord, guardWord, subtitle, emptyTitle, emptyHint, lblScope, status;
        LinkLabel site;
        // What to scan: three toggles. The two that include a flash drive are grayed out while none is plugged in.
        RoundButton bPc, bUsb, bBoth;
        Label usbInfo;
        ScanMode scopeMode = ScanMode.All;
        bool usbPresent;
        Button btnScan, btnClean, btnRestore, btnOpen, btnSettings;
        ListView list;
        ProgressBar bar;
        TextBox log;
        ToolTip tip = new ToolTip();

        List<Finding> findings = new List<Finding>();
        bool populating;
        bool busy;
        EmptyMode emptyMode = EmptyMode.Ready;
        string emptyHintOverride;

        /// <summary>Screen scale (1.0 at 96 DPI, 1.25 at 120 DPI). All pixel sizes go through S().</summary>
        float k = 1f;

        int S(int px) { return (int)Math.Round(px * k); }

        public MainForm()
        {
            Brand.Apply(Settings.Dark);
            // The layout is computed by hand with S(), so WinForms' own autoscaling is off.
            AutoScaleMode = AutoScaleMode.None;
            using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;
            Text = "Nexura Guard";
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(S(1000), wa.Width - 60), Math.Min(S(720), wa.Height - 90));
            MinimumSize = new Size(S(820), S(600));
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            BuildUi();
            ApplyLanguage();
            ApplyTheme();
            ApplyLayoutOptions();
            if (!IsAdmin()) AppendLog(Strings.T("need_admin"));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DarkTitleBar(this, Brand.Dark);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ApplyTheme();
            if (Settings.AutoScan) StartScan();
        }

        /// <summary>Dev helper for --shot: show the given findings as if a scan had just finished.</summary>
        public void DebugShowFindings(List<Finding> items)
        {
            findings = items;
            emptyMode = EmptyMode.Clean;
            Render();
            UpdateButtons();
            ShowState();
        }

        static bool IsAdmin()
        {
            try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
            catch { return false; }
        }

        /// <summary>Stops the flicker: turns on double buffering for a control and everything inside it.</summary>
        static void Buffer(Control c)
        {
            try
            {
                PropertyInfo p = typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);
                if (p != null) p.SetValue(c, true, null);
            }
            catch { }
            foreach (Control child in c.Controls) Buffer(child);
        }

        // ---------- layout ----------

        void BuildUi()
        {
            SuspendLayout();

            // --- header ---
            header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = S(84);

            // Small Nexura logo: white "n" on its own green tile.
            logo = new PictureBox();
            logo.Image = Brand.Load("icon-192.png");
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.Size = new Size(S(52), S(52));
            logo.Left = S(20); logo.Top = S(16);
            nexuraWord = new Label();
            nexuraWord.Text = "Nexura";
            nexuraWord.AutoSize = true;
            nexuraWord.Font = new Font("Segoe UI Semibold", 17f);
            nexuraWord.Left = logo.Right + S(12); nexuraWord.Top = S(10);
            guardWord = new Label();
            guardWord.Text = "Guard";
            guardWord.AutoSize = true;
            guardWord.Font = new Font("Segoe UI Semibold", 17f);
            int nexuraWidth = TextRenderer.MeasureText("Nexura", nexuraWord.Font, Size.Empty, TextFormatFlags.NoPadding).Width;
            guardWord.Left = nexuraWord.Left + nexuraWidth - S(4); guardWord.Top = S(10);
            subtitle = new Label();
            subtitle.AutoSize = true;
            subtitle.Font = new Font("Segoe UI", 9.5f);
            subtitle.Left = logo.Right + S(14); subtitle.Top = S(48);

            site = new LinkLabel();
            site.Text = "nexura.uz";
            site.AutoSize = true;
            site.LinkBehavior = LinkBehavior.HoverUnderline;
            site.Top = S(16);
            site.LinkClicked += delegate { try { Process.Start("https://nexura.uz"); } catch { } };

            // Gear button (Segoe MDL2 Assets glyph E713) opens the settings window.
            var gear = new RoundButton();
            gear.Font = new Font("Segoe MDL2 Assets", 13f);
            gear.Text = "";
            gear.Radius = S(10);
            gear.Width = S(44);
            gear.Height = S(38);
            gear.Top = S(38);
            gear.Click += delegate { OpenSettings(); };
            btnSettings = gear;
            tip.SetToolTip(gear, "");
            header.Controls.AddRange(new Control[] { logo, nexuraWord, guardWord, subtitle, site, gear });
            header.Resize += delegate { PlaceHeaderRight(); };

            accentLine = new Panel();
            accentLine.Dock = DockStyle.Top;
            accentLine.Height = S(3);
            accentLine.BackColor = Brand.Accent;

            // --- toolbar card ---
            toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = S(116);
            toolbar.Paint += PaintBorder;

            btnScan = MakeButton(true);
            btnClean = MakeButton(true);
            btnRestore = MakeButton(false);
            btnOpen = MakeButton(false);
            btnOpen.Width = S(170);
            btnScan.Left = S(16); btnScan.Top = S(16);
            btnClean.Left = btnScan.Right + S(10); btnClean.Top = S(16);
            btnRestore.Left = btnClean.Right + S(10); btnRestore.Top = S(16);
            btnOpen.Left = btnRestore.Right + S(10); btnOpen.Top = S(16);
            btnScan.Click += delegate { StartScan(); };
            btnClean.Click += delegate { StartClean(); };
            btnRestore.Click += delegate { StartRestore(); };
            btnOpen.Click += delegate { OpenSelected(); };

            lblScope = new Label();
            lblScope.AutoSize = true;
            lblScope.Left = S(18); lblScope.Top = S(76);
            bPc = MakeScopeButton(ScanMode.PcOnly);
            bUsb = MakeScopeButton(ScanMode.UsbOnly);
            bBoth = MakeScopeButton(ScanMode.All);
            usbInfo = new Label();
            usbInfo.AutoSize = true;
            toolbar.Controls.AddRange(new Control[] { btnScan, btnClean, btnRestore, btnOpen, lblScope, bPc, bUsb, bBoth, usbInfo });
            toolbar.Resize += delegate { PlaceScope(); };

            // --- list card with empty state on top ---
            listHost = new Panel();
            listHost.Dock = DockStyle.Fill;
            listHost.Padding = new Padding(1);
            listHost.Paint += PaintBorder;

            list = new ListView();
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.CheckBoxes = true;
            list.FullRowSelect = true;
            list.ShowGroups = true;
            list.HideSelection = false;
            list.BorderStyle = BorderStyle.None;
            list.Font = new Font("Segoe UI", 9.5f);
            var rowHeight = new ImageList();
            rowHeight.ImageSize = new Size(1, S(30));
            list.SmallImageList = rowHeight;
            list.Columns.Add("", S(400));
            list.Columns.Add("", S(400));
            list.Columns.Add("", S(100));
            // Owner-drawn only so the column header follows the theme; rows and check boxes use the default look.
            list.OwnerDraw = true;
            list.DrawColumnHeader += delegate (object s, DrawListViewColumnHeaderEventArgs e)
            {
                using (var b = new SolidBrush(Brand.Dark ? Brand.Tint : Brand.Light)) e.Graphics.FillRectangle(b, e.Bounds);
                using (var p = new Pen(Brand.Border)) e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                var r = new Rectangle(e.Bounds.Left + S(6), e.Bounds.Top, e.Bounds.Width - S(8), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, list.Font, r, Brand.Ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            };
            list.DrawItem += delegate (object s, DrawListViewItemEventArgs e) { e.DrawDefault = true; };
            list.DrawSubItem += delegate (object s, DrawListViewSubItemEventArgs e) { e.DrawDefault = true; };
            list.Resize += delegate { FitColumns(); };
            list.ItemCheck += OnItemCheck;
            list.ItemChecked += delegate { UpdateButtons(); };
            list.SelectedIndexChanged += delegate { UpdateButtons(); };
            list.DoubleClick += delegate { OpenSelected(); };

            emptyPanel = new Panel();
            emptyPanel.Dock = DockStyle.Fill;
            emptyIcon = new PictureBox();
            emptyIcon.Image = Brand.Load("icon-192.png");
            emptyIcon.SizeMode = PictureBoxSizeMode.Zoom;
            emptyIcon.Size = new Size(S(84), S(84));
            emptyTitle = new Label();
            emptyTitle.AutoSize = false;
            emptyTitle.TextAlign = ContentAlignment.MiddleCenter;
            emptyTitle.Font = new Font("Segoe UI Semibold", 15f);
            emptyTitle.Height = S(40);
            emptyHint = new Label();
            emptyHint.AutoSize = false;
            emptyHint.TextAlign = ContentAlignment.TopCenter;
            emptyHint.Height = S(56);
            emptyPanel.Controls.AddRange(new Control[] { emptyIcon, emptyTitle, emptyHint });
            emptyPanel.Resize += delegate { PlaceEmpty(); };

            listHost.Controls.Add(emptyPanel);
            listHost.Controls.Add(list);
            emptyPanel.BringToFront();

            gap = new Panel();
            gap.Dock = DockStyle.Top;
            gap.Height = S(12);

            body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(S(16), S(16), S(16), S(8));
            body.Controls.Add(listHost);
            body.Controls.Add(gap);
            body.Controls.Add(toolbar);

            // --- log + status bar ---
            log = new TextBox();
            log.Dock = DockStyle.Fill;
            log.Multiline = true;
            log.ReadOnly = true;
            log.ScrollBars = ScrollBars.Vertical;
            log.BorderStyle = BorderStyle.FixedSingle;
            log.Font = new Font("Consolas", 9f);
            logHost = new Panel();
            logHost.Dock = DockStyle.Bottom;
            logHost.Height = S(110);
            logHost.Padding = new Padding(S(16), 0, S(16), S(10));
            logHost.Controls.Add(log);

            statusPanel = new Panel();
            statusPanel.Dock = DockStyle.Bottom;
            statusPanel.Height = S(42);
            statusPanel.Padding = new Padding(S(18), S(10), S(16), S(10));
            statusPanel.Paint += delegate (object s, PaintEventArgs e)
            {
                using (var p = new Pen(Brand.Border)) e.Graphics.DrawLine(p, 0, 0, statusPanel.Width, 0);
            };
            bar = new ProgressBar();
            bar.Dock = DockStyle.Right;
            bar.Width = S(190);
            bar.Style = ProgressBarStyle.Blocks;
            status = new Label();
            status.Dock = DockStyle.Fill;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.AutoEllipsis = true;
            statusPanel.Controls.Add(status);
            statusPanel.Controls.Add(bar);

            // Docking: later controls are laid out first (outermost).
            Controls.Add(body);
            Controls.Add(logHost);
            Controls.Add(statusPanel);
            Controls.Add(accentLine);
            Controls.Add(header);

            Buffer(this);
            ResumeLayout(true);
            PlaceHeaderRight();
            PlaceScope();
            FitColumns();
            PlaceEmpty();
        }

        static void PaintBorder(object sender, PaintEventArgs e)
        {
            var c = (Control)sender;
            using (var p = new Pen(Brand.Border))
                e.Graphics.DrawRectangle(p, 0, 0, c.Width - 1, c.Height - 1);
        }

        void PlaceHeaderRight()
        {
            btnSettings.Left = header.ClientSize.Width - btnSettings.Width - S(22);
            site.Left = header.ClientSize.Width - site.Width - S(26);
        }

        void PlaceScope()
        {
            lblScope.Top = S(76);
            int x = lblScope.Right + S(10);
            foreach (RoundButton b in new[] { bPc, bUsb, bBoth })
            {
                b.Left = x; b.Top = S(68);
                x = b.Right + S(8);
            }
            usbInfo.Left = x + S(8); usbInfo.Top = S(77);
        }

        void FitColumns()
        {
            int w = list.ClientSize.Width - 1; // fill the whole header so no bare strip is left on the right
            if (w < S(300)) return;
            int conf = S(100);
            list.Columns[2].Width = conf;
            list.Columns[0].Width = (int)((w - conf) * 0.55);
            list.Columns[1].Width = w - conf - list.Columns[0].Width;
        }

        void PlaceEmpty()
        {
            int cx = emptyPanel.ClientSize.Width / 2;
            int top = Math.Max(S(10), emptyPanel.ClientSize.Height / 2 - S(110));
            emptyIcon.Left = cx - emptyIcon.Width / 2; emptyIcon.Top = top;
            emptyTitle.Width = Math.Max(S(200), Math.Min(emptyPanel.ClientSize.Width - S(40), S(640)));
            emptyTitle.Left = cx - emptyTitle.Width / 2; emptyTitle.Top = emptyIcon.Bottom + S(12);
            emptyHint.Width = emptyTitle.Width;
            emptyHint.Left = emptyTitle.Left; emptyHint.Top = emptyTitle.Bottom + S(2);
        }

        Button MakeButton(bool primary)
        {
            var b = new RoundButton();
            b.Primary = primary;
            b.Radius = S(10);
            b.Width = S(132);
            b.Height = S(40);
            b.Font = new Font("Segoe UI Semibold", 9.5f);
            b.Cursor = Cursors.Hand;
            return b;
        }

        // ---------- theme and options ----------

        /// <summary>Paint every control with the current (light or dark) palette.</summary>
        public void ApplyTheme()
        {
            SuspendLayout();
            BackColor = Brand.Light;
            ForeColor = Brand.Ink;
            header.BackColor = Brand.Card;
            nexuraWord.ForeColor = Brand.Ink;
            guardWord.ForeColor = Brand.Dark ? Brand.Accent : Brand.Primary;
            subtitle.ForeColor = Brand.Gray;
            site.LinkColor = Brand.Dark ? Brand.Accent : Brand.Primary;
            site.ActiveLinkColor = Brand.Dark ? Color.White : Brand.PrimaryHover;
            toolbar.BackColor = Brand.Card;
            lblScope.ForeColor = Brand.Gray;
            usbInfo.ForeColor = Brand.Gray;
            foreach (RoundButton b in new[] { bPc, bUsb, bBoth }) b.Invalidate();
            gap.BackColor = Brand.Light;
            body.BackColor = Brand.Light;
            listHost.BackColor = Brand.Card;
            list.BackColor = Brand.Card;
            list.ForeColor = Brand.Ink;
            emptyPanel.BackColor = Brand.Card;
            emptyTitle.ForeColor = Brand.Ink;
            emptyHint.ForeColor = Brand.Gray;
            logHost.BackColor = Brand.Light;
            log.BackColor = Brand.Card;
            log.ForeColor = Brand.Gray;
            statusPanel.BackColor = Brand.Card;
            status.ForeColor = Brand.Gray;
            ResumeLayout(true);

            Native.DarkTitleBar(this, Brand.Dark);
            Native.ThemeControl(list, Brand.Dark);
            Native.ThemeListHeader(list, Brand.Dark);
            Native.ThemeControl(log, Brand.Dark);
            Render();
            Invalidate(true);
            foreach (Control c in new Control[] { btnScan, btnClean, btnRestore, btnOpen, btnSettings }) c.Invalidate();
        }

        /// <summary>Show or hide the log panel, as set in the settings.</summary>
        public void ApplyLayoutOptions()
        {
            logHost.Visible = Settings.ShowLog;
        }

        void OpenSettings()
        {
            using (var dlg = new SettingsForm(this))
                dlg.ShowDialog(this);
        }

        /// <summary>Called by the settings window after any change.</summary>
        public void OnSettingsChanged()
        {
            Brand.Apply(Settings.Dark);
            ApplyLanguage();
            ApplyTheme();
            ApplyLayoutOptions();
            Settings.Save();
        }

        // ---------- text ----------

        void ApplyLanguage()
        {
            subtitle.Text = Strings.T("app_sub");
            btnScan.Text = Strings.T("btn_scan");
            btnRestore.Text = Strings.T("btn_restore");
            btnOpen.Text = Strings.T("btn_open");
            tip.SetToolTip(btnSettings, Strings.T("tip_settings"));
            list.Columns[0].Text = Strings.T("col_item");
            list.Columns[1].Text = Strings.T("col_reason");
            list.Columns[2].Text = Strings.T("col_conf");
            lblScope.Text = Strings.T("lbl_scope");
            bPc.Text = Strings.T("sc_pc");
            bUsb.Text = Strings.T("sc_usb");
            bBoth.Text = Strings.T("sc_both");
            RefreshScopes();
            PlaceScope();
            PlaceHeaderRight();
            Render();
            UpdateButtons();
            ShowState();
        }

        /// <summary>Show either the findings list or the big empty-state card.</summary>
        void ShowState()
        {
            bool showList = findings.Count > 0 && !busy;
            emptyPanel.Visible = !showList;
            list.Visible = showList;
            if (showList)
            {
                SetStatus(Strings.F("status_found", findings.Count));
                return;
            }
            switch (emptyMode)
            {
                case EmptyMode.Scanning:
                    emptyTitle.Text = Strings.T("empty_scanning_t");
                    emptyHint.Text = emptyHintOverride ?? "";
                    break;
                case EmptyMode.Clean:
                    emptyTitle.Text = Strings.T("empty_none_t");
                    emptyHint.Text = Strings.T("status_none");
                    SetStatus(Strings.T("status_none"));
                    break;
                default:
                    emptyTitle.Text = Strings.T("empty_ready_t");
                    emptyHint.Text = Strings.T("empty_ready_h");
                    SetStatus(Strings.T("status_ready"));
                    break;
            }
        }

        void SetStatus(string s) { status.Text = s; }

        void AppendLog(string s) { log.AppendText(s + Environment.NewLine); }

        RoundButton MakeScopeButton(ScanMode mode)
        {
            var b = new RoundButton();
            b.Radius = S(10);
            b.Width = S(128);
            b.Height = S(36);
            b.Font = new Font("Segoe UI Semibold", 9.5f);
            b.Click += delegate { scopeMode = mode; UpdateScopeButtons(); };
            return b;
        }

        /// <summary>Highlight the chosen scope and gray out the flash-drive ones when no drive is plugged in.</summary>
        void UpdateScopeButtons()
        {
            bPc.Primary = scopeMode == ScanMode.PcOnly;
            bUsb.Primary = scopeMode == ScanMode.UsbOnly;
            bBoth.Primary = scopeMode == ScanMode.All;
            bPc.Enabled = !busy;
            bUsb.Enabled = !busy && usbPresent;
            bBoth.Enabled = !busy && usbPresent;
            foreach (RoundButton b in new[] { bPc, bUsb, bBoth }) b.Invalidate();
        }

        /// <summary>Look for plugged-in flash drives; called at start, on language change and when Windows reports a device change.</summary>
        void RefreshScopes()
        {
            var names = new List<string>();
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType != DriveType.Removable || !d.IsReady) continue;
                    string label = string.IsNullOrEmpty(d.VolumeLabel) ? "" : " " + d.VolumeLabel;
                    names.Add(d.Name.TrimEnd('\\') + label + " (" + Math.Max(1, d.TotalSize / (1024L * 1024 * 1024)) + " GB)");
                }
                catch { }
            }
            bool had = usbPresent;
            usbPresent = names.Count > 0;
            usbInfo.Text = usbPresent ? Strings.T("usb_found") + " " + string.Join(", ", names.ToArray()) : Strings.T("usb_none");
            // Nothing plugged in: only the PC can be scanned. A drive appearing switches to "both" (the safe default).
            if (!usbPresent) scopeMode = ScanMode.PcOnly;
            else if (!had && scopeMode == ScanMode.PcOnly) scopeMode = ScanMode.All;
            UpdateScopeButtons();
        }

        const int WM_DEVICECHANGE = 0x0219;

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_DEVICECHANGE && IsHandleCreated && !busy)
                BeginInvoke(new Action(delegate { RefreshScopes(); PlaceScope(); }));
        }

        // ---------- list ----------

        static string CategoryName(Category c)
        {
            switch (c)
            {
                case Category.Process: return Strings.T("cat_process");
                case Category.Startup: return Strings.T("cat_startup");
                case Category.Task: return Strings.T("cat_task");
                case Category.PcFile: return Strings.T("cat_pcfile");
                default: return Strings.T("cat_usb");
            }
        }

        void Render()
        {
            if (list == null) return;
            populating = true;
            list.BeginUpdate();
            list.Items.Clear();
            list.Groups.Clear();
            var groups = new Dictionary<string, ListViewGroup>();
            foreach (Finding f in findings)
            {
                string name = CategoryName(f.Category);
                if (f.Category == Category.Usb && f.Drive != null) name += " " + f.Drive.TrimEnd('\\');
                ListViewGroup g;
                if (!groups.TryGetValue(name, out g))
                {
                    g = new ListViewGroup(name);
                    groups[name] = g;
                    list.Groups.Add(g);
                }
                var item = new ListViewItem(f.Title);
                item.SubItems.Add(Strings.Reason(f));
                item.SubItems.Add(f.High ? Strings.T("conf_high") : Strings.T("conf_low"));
                item.ForeColor = f.High ? Brand.Danger : Brand.Gray;
                item.Tag = f;
                item.Group = g;
                list.Items.Add(item);
                item.Checked = f.Checked;
            }
            list.EndUpdate();
            populating = false;
        }

        void OnItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (populating) return;
            Finding f = list.Items[e.Index].Tag as Finding;
            if (f == null) return;
            if (f.Locked) { e.NewValue = CheckState.Checked; return; }
            f.Checked = e.NewValue == CheckState.Checked;
        }

        int CheckedCount()
        {
            int n = 0;
            foreach (Finding f in findings) if (f.Checked) n++;
            return n;
        }

        void UpdateButtons()
        {
            int n = CheckedCount();
            btnClean.Text = Strings.T("btn_clean") + (n > 0 ? " (" + n + ")" : "");
            btnScan.Enabled = !busy;
            btnClean.Enabled = !busy && n > 0;
            btnRestore.Enabled = !busy;
            btnOpen.Enabled = !busy && list.SelectedItems.Count == 1 && CanOpen(list.SelectedItems[0].Tag as Finding);
            btnSettings.Enabled = !busy;
            if (bPc != null) UpdateScopeButtons();
        }

        void SetBusy(bool b)
        {
            busy = b;
            bar.Style = b ? ProgressBarStyle.Marquee : ProgressBarStyle.Blocks;
            bar.MarqueeAnimationSpeed = b ? 30 : 0;
            UpdateButtons();
        }

        /// <summary>A row can be opened if it has a file path, or is a registry value (opened in Regedit).</summary>
        static bool CanOpen(Finding f)
        {
            return f != null && (!string.IsNullOrEmpty(f.Path) || !string.IsNullOrEmpty(f.SubKey));
        }

        static void OpenInRegedit(Finding f)
        {
            string hive = f.Hive == RegistryHive.CurrentUser ? "HKEY_CURRENT_USER" : "HKEY_LOCAL_MACHINE";
            // Regedit opens at the key stored in LastKey.
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Applets\Regedit"))
                k.SetValue("LastKey", "Computer\\" + hive + "\\" + f.SubKey);
            Process.Start("regedit.exe");
        }

        void OpenSelected()
        {
            if (list.SelectedItems.Count != 1) return;
            Finding f = list.SelectedItems[0].Tag as Finding;
            if (!CanOpen(f)) return;
            try
            {
                if (string.IsNullOrEmpty(f.Path))
                    OpenInRegedit(f);
                else if (File.Exists(f.Path))
                    Process.Start("explorer.exe", "/select,\"" + f.Path + "\"");
                else if (Directory.Exists(f.Path))
                    Process.Start("explorer.exe", "\"" + f.Path + "\"");
                else
                {
                    string dir = Path.GetDirectoryName(f.Path);
                    if (dir != null && Directory.Exists(dir)) Process.Start("explorer.exe", "\"" + dir + "\"");
                }
            }
            catch { }
        }

        // ---------- scan ----------

        void StartScan()
        {
            RefreshScopes();
            ScanMode mode = scopeMode;
            string root = null;
            string first = Strings.T(mode == ScanMode.UsbOnly ? "scan_usb" : "scan_pc");
            SetBusy(true);
            emptyMode = EmptyMode.Scanning;
            emptyHintOverride = first;
            ShowState();
            SetStatus(first);
            var w = new BackgroundWorker();
            w.WorkerReportsProgress = true;
            w.DoWork += delegate (object s, DoWorkEventArgs e)
            {
                var sc = new Scanner();
                sc.Progress = delegate (string m) { w.ReportProgress(0, m); };
                e.Result = sc.Scan(mode, root);
            };
            w.ProgressChanged += delegate (object s, ProgressChangedEventArgs e)
            {
                SetStatus((string)e.UserState);
                emptyHintOverride = (string)e.UserState;
                emptyHint.Text = emptyHintOverride;
            };
            w.RunWorkerCompleted += delegate (object s, RunWorkerCompletedEventArgs e)
            {
                SetBusy(false);
                if (e.Error != null)
                {
                    AppendLog(e.Error.Message);
                    emptyMode = EmptyMode.Ready;
                    ShowState();
                    SetStatus(e.Error.Message);
                    return;
                }
                findings = (List<Finding>)e.Result;
                emptyMode = EmptyMode.Clean;
                Render();
                UpdateButtons();
                ShowState();
            };
            w.RunWorkerAsync();
        }

        // ---------- clean ----------

        void StartClean()
        {
            var chosen = new List<Finding>();
            foreach (Finding f in findings) if (f.Checked) chosen.Add(f);
            if (chosen.Count == 0)
            {
                MessageBox.Show(this, Strings.T("nothing_checked"), Strings.T("confirm_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, Strings.F("confirm_clean", chosen.Count), Strings.T("confirm_title"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            SetBusy(true);
            SetStatus(Strings.T("status_cleaning"));
            var w = new BackgroundWorker();
            w.WorkerReportsProgress = true;
            w.DoWork += delegate (object s, DoWorkEventArgs e)
            {
                Session session = Session.Create();
                session.OnLog = delegate (string m) { w.ReportProgress(0, m); };
                e.Result = new Cleaner(session).Clean(chosen);
            };
            w.ProgressChanged += delegate (object s, ProgressChangedEventArgs e) { AppendLog((string)e.UserState); };
            w.RunWorkerCompleted += delegate (object s, RunWorkerCompletedEventArgs e)
            {
                SetBusy(false);
                if (e.Error != null)
                {
                    AppendLog(e.Error.Message);
                    MessageBox.Show(this, e.Error.Message, Strings.T("confirm_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                var r = (CleanResult)e.Result;
                MessageBox.Show(this, Strings.F("summary", r.Removed, r.Recovered, r.Failed, r.SessionDir),
                    "Nexura Guard", MessageBoxButtons.OK, r.Failed == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                StartScan();
            };
            w.RunWorkerAsync();
        }

        // ---------- restore ----------

        void StartRestore()
        {
            Session latest = null;
            try { latest = Session.OpenLatest(); } catch { }
            if (latest == null)
            {
                MessageBox.Show(this, Strings.T("restore_none"), Strings.T("confirm_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, Strings.F("restore_confirm", Path.GetFileName(latest.Dir)), Strings.T("confirm_title"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            SetBusy(true);
            var w = new BackgroundWorker();
            w.WorkerReportsProgress = true;
            w.DoWork += delegate (object s, DoWorkEventArgs e)
            {
                latest.OnLog = delegate (string m) { w.ReportProgress(0, m); };
                e.Result = latest.Restore();
            };
            w.ProgressChanged += delegate (object s, ProgressChangedEventArgs e) { AppendLog((string)e.UserState); };
            w.RunWorkerCompleted += delegate (object s, RunWorkerCompletedEventArgs e)
            {
                SetBusy(false);
                if (e.Error != null) { AppendLog(e.Error.Message); return; }
                var r = (RestoreResult)e.Result;
                MessageBox.Show(this, Strings.F("restore_done", r.Restored, r.Failed), "Nexura Guard",
                    MessageBoxButtons.OK, r.Failed == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                StartScan();
            };
            w.RunWorkerAsync();
        }
    }
}
