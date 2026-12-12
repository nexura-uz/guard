using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NexuraGuard
{
    /// <summary>Nexura palette v2. The palette has no red, so warnings use one danger color.</summary>
    static class Brand
    {
        public static readonly Color Primary = Color.FromArgb(11, 93, 75);
        public static readonly Color PrimaryHover = Color.FromArgb(8, 74, 60);
        public static readonly Color Accent = Color.FromArgb(61, 220, 151);
        public static readonly Color Ink = Color.FromArgb(15, 31, 27);
        public static readonly Color Gray = Color.FromArgb(91, 107, 102);
        public static readonly Color Light = Color.FromArgb(244, 247, 245);
        public static readonly Color Danger = Color.FromArgb(192, 57, 43);
        public static readonly Color Border = Color.FromArgb(220, 229, 225);
        public static readonly Color Tint = Color.FromArgb(230, 242, 237);

        public static Image Load(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) return null;
                using (var bmp = new Bitmap(s)) return new Bitmap(bmp);
            }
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
            g.Clear(Parent != null ? Parent.BackColor : Color.White);

            Color fill, text, border;
            if (!Enabled)
            {
                fill = Color.FromArgb(236, 241, 238);
                text = Color.FromArgb(150, 163, 158);
                border = fill;
            }
            else if (Primary)
            {
                fill = (hover || down) ? Brand.PrimaryHover : Brand.Primary;
                text = Color.White;
                border = fill;
            }
            else
            {
                fill = (hover || down) ? Brand.Tint : Color.White;
                text = Brand.Primary;
                border = Brand.Primary;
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
                if (Focused && ShowFocusCues && Enabled)
                {
                    var inner = new Rectangle(4, 4, Width - 8, Height - 8);
                    using (var p = new Pen(Color.FromArgb(120, text), 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot })
                        g.DrawRectangle(p, inner);
                }
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    public class MainForm : Form
    {
        enum EmptyMode { Ready, Scanning, Clean }

        Panel header, accentLine, body, toolbar, listHost, emptyPanel, statusPanel, logHost;
        PictureBox logo, emptyIcon;
        Label nexuraWord, guardWord, subtitle, emptyTitle, emptyHint, lblScope, status;
        LinkLabel site;
        ComboBox lang, scope;
        Button btnScan, btnClean, btnRestore, btnOpen;
        ListView list;
        ProgressBar bar;
        TextBox log;

        List<Finding> findings = new List<Finding>();
        bool populating;
        bool busy;
        EmptyMode emptyMode = EmptyMode.Ready;
        string emptyHintOverride;

        /// <summary>Screen scale (1.0 at 96 DPI, 1.25 at 120 DPI). All pixel sizes go through S().</summary>
        float k = 1f;

        static readonly int[] LangByIndex = { Strings.Uz, Strings.Ru, Strings.En };

        int S(int px) { return (int)Math.Round(px * k); }

        public MainForm()
        {
            // The layout is computed by hand with S(), so WinForms' own autoscaling is off.
            AutoScaleMode = AutoScaleMode.None;
            using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;
            Text = "Nexura Guard";
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(S(1000), wa.Width - 60), Math.Min(S(720), wa.Height - 90));
            MinimumSize = new Size(S(820), S(600));
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Brand.Light;
            ForeColor = Brand.Ink;
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            BuildUi();
            ApplyLanguage();
            if (!IsAdmin()) AppendLog(Strings.T("need_admin"));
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
            header.BackColor = Color.White;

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
            nexuraWord.ForeColor = Brand.Ink;
            nexuraWord.Left = logo.Right + S(12); nexuraWord.Top = S(10);
            guardWord = new Label();
            guardWord.Text = "Guard";
            guardWord.AutoSize = true;
            guardWord.Font = new Font("Segoe UI Semibold", 17f);
            guardWord.ForeColor = Brand.Primary;
            int nexuraWidth = TextRenderer.MeasureText("Nexura", nexuraWord.Font, Size.Empty, TextFormatFlags.NoPadding).Width;
            guardWord.Left = nexuraWord.Left + nexuraWidth - S(4); guardWord.Top = S(10);
            subtitle = new Label();
            subtitle.AutoSize = true;
            subtitle.ForeColor = Brand.Gray;
            subtitle.Font = new Font("Segoe UI", 9.5f);
            subtitle.Left = logo.Right + S(14); subtitle.Top = S(48);

            site = new LinkLabel();
            site.Text = "nexura.uz";
            site.AutoSize = true;
            site.LinkColor = Brand.Primary;
            site.ActiveLinkColor = Brand.PrimaryHover;
            site.LinkBehavior = LinkBehavior.HoverUnderline;
            site.Top = S(14);
            site.LinkClicked += delegate { try { Process.Start("https://nexura.uz"); } catch { } };
            lang = new ComboBox();
            lang.DropDownStyle = ComboBoxStyle.DropDownList;
            lang.Items.AddRange(new object[] { "O'zbekcha", "Русский", "English" });
            lang.Width = S(124);
            lang.Top = S(44);
            lang.SelectedIndex = Array.IndexOf(LangByIndex, Strings.Lang);
            lang.SelectedIndexChanged += delegate { Strings.Lang = LangByIndex[lang.SelectedIndex]; ApplyLanguage(); };
            header.Controls.AddRange(new Control[] { logo, nexuraWord, guardWord, subtitle, site, lang });
            header.Resize += delegate { PlaceHeaderRight(); };

            accentLine = new Panel();
            accentLine.Dock = DockStyle.Top;
            accentLine.Height = S(3);
            accentLine.BackColor = Brand.Accent;

            // --- toolbar card ---
            toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = S(116);
            toolbar.BackColor = Color.White;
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
            lblScope.ForeColor = Brand.Gray;
            lblScope.Left = S(18); lblScope.Top = S(76);
            scope = new ComboBox();
            scope.DropDownStyle = ComboBoxStyle.DropDownList;
            scope.Top = S(72);
            scope.DropDown += delegate { RefreshScopes(); };
            toolbar.Controls.AddRange(new Control[] { btnScan, btnClean, btnRestore, btnOpen, lblScope, scope });
            toolbar.Resize += delegate { PlaceScope(); };

            // --- list card with empty state on top ---
            listHost = new Panel();
            listHost.Dock = DockStyle.Fill;
            listHost.BackColor = Color.White;
            listHost.Padding = new Padding(1);
            listHost.Paint += PaintBorder;

            list = new ListView();
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.CheckBoxes = true;
            list.FullRowSelect = true;
            list.ShowGroups = true;
            list.HideSelection = false;
            list.BackColor = Color.White;
            list.BorderStyle = BorderStyle.None;
            list.Font = new Font("Segoe UI", 9.5f);
            var rowHeight = new ImageList();
            rowHeight.ImageSize = new Size(1, S(30));
            list.SmallImageList = rowHeight;
            list.Columns.Add("", S(400));
            list.Columns.Add("", S(400));
            list.Columns.Add("", S(100));
            list.Resize += delegate { FitColumns(); };
            list.ItemCheck += OnItemCheck;
            list.ItemChecked += delegate { UpdateButtons(); };
            list.SelectedIndexChanged += delegate { UpdateButtons(); };
            list.DoubleClick += delegate { OpenSelected(); };

            emptyPanel = new Panel();
            emptyPanel.Dock = DockStyle.Fill;
            emptyPanel.BackColor = Color.White;
            emptyIcon = new PictureBox();
            emptyIcon.Image = Brand.Load("icon-192.png");
            emptyIcon.SizeMode = PictureBoxSizeMode.Zoom;
            emptyIcon.Size = new Size(S(84), S(84));
            emptyTitle = new Label();
            emptyTitle.AutoSize = false;
            emptyTitle.TextAlign = ContentAlignment.MiddleCenter;
            emptyTitle.Font = new Font("Segoe UI Semibold", 15f);
            emptyTitle.ForeColor = Brand.Ink;
            emptyTitle.Height = S(40);
            emptyHint = new Label();
            emptyHint.AutoSize = false;
            emptyHint.TextAlign = ContentAlignment.TopCenter;
            emptyHint.ForeColor = Brand.Gray;
            emptyHint.Height = S(56);
            emptyPanel.Controls.AddRange(new Control[] { emptyIcon, emptyTitle, emptyHint });
            emptyPanel.Resize += delegate { PlaceEmpty(); };

            listHost.Controls.Add(emptyPanel);
            listHost.Controls.Add(list);
            emptyPanel.BringToFront();

            var gap = new Panel();
            gap.Dock = DockStyle.Top;
            gap.Height = S(12);
            gap.BackColor = Brand.Light;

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
            log.BackColor = Color.White;
            log.ForeColor = Brand.Gray;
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
            statusPanel.BackColor = Color.White;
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
            status.ForeColor = Brand.Gray;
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
            lang.Left = header.ClientSize.Width - lang.Width - S(24);
            site.Left = header.ClientSize.Width - site.Width - S(26);
        }

        void PlaceScope()
        {
            scope.Left = lblScope.Right + S(10);
            scope.Width = Math.Max(S(220), toolbar.ClientSize.Width - scope.Left - S(16));
        }

        void FitColumns()
        {
            int w = list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - S(4);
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

        // ---------- text ----------

        void ApplyLanguage()
        {
            subtitle.Text = Strings.T("app_sub");
            btnScan.Text = Strings.T("btn_scan");
            btnRestore.Text = Strings.T("btn_restore");
            btnOpen.Text = Strings.T("btn_open");
            list.Columns[0].Text = Strings.T("col_item");
            list.Columns[1].Text = Strings.T("col_reason");
            list.Columns[2].Text = Strings.T("col_conf");
            lblScope.Text = Strings.T("lbl_scope");
            PlaceScope();
            RefreshScopes();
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

        sealed class ScopeChoice
        {
            public ScanMode Mode;
            public string Root;
            public string Text;
            public override string ToString() { return Text; }
        }

        /// <summary>Fill the "what to scan" list: PC + all USB, PC only, and each ready non-system drive.</summary>
        void RefreshScopes()
        {
            ScopeChoice cur = scope.SelectedItem as ScopeChoice;
            ScanMode keepMode = cur != null ? cur.Mode : ScanMode.All;
            string keepRoot = cur != null ? cur.Root : null;

            scope.Items.Clear();
            scope.Items.Add(new ScopeChoice { Mode = ScanMode.All, Text = Strings.T("scope_all") });
            scope.Items.Add(new ScopeChoice { Mode = ScanMode.PcOnly, Text = Strings.T("scope_pc") });
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType != DriveType.Removable && d.DriveType != DriveType.Fixed) continue;
                    if (!d.IsReady || Scanner.IsSystemDrive(d.Name)) continue;
                    string kind = Strings.T(d.DriveType == DriveType.Removable ? "scope_usb" : "scope_disk");
                    string label = string.IsNullOrEmpty(d.VolumeLabel) ? "" : d.VolumeLabel + ", ";
                    string size = (d.TotalSize / (1024L * 1024 * 1024)) + " GB";
                    scope.Items.Add(new ScopeChoice
                    {
                        Mode = ScanMode.Drive,
                        Root = d.Name,
                        Text = Strings.F("scope_drive", d.Name.TrimEnd('\\'), label + kind + ", " + size)
                    });
                }
                catch { }
            }
            int pick = 0;
            for (int i = 0; i < scope.Items.Count; i++)
            {
                var c = (ScopeChoice)scope.Items[i];
                if (c.Mode == keepMode && string.Equals(c.Root, keepRoot, StringComparison.OrdinalIgnoreCase)) { pick = i; break; }
            }
            scope.SelectedIndex = pick;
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
            lang.Enabled = !busy;
            scope.Enabled = !busy;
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
            ScopeChoice choice = scope.SelectedItem as ScopeChoice;
            ScanMode mode = choice != null ? choice.Mode : ScanMode.All;
            string root = choice != null ? choice.Root : null;
            string first = mode == ScanMode.Drive ? Strings.F("scan_drive", root) : Strings.T("scan_pc");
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
