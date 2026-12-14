using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;

namespace PowerPosWin
{
    public enum NavSection
    {
        Register,
        Import,
        Sales,
        Categories,
        Reports,
        Pending,
        Upgrade,
        Settings
    }

    /// <summary>Main window: navy sidebar, top bar and the register content.</summary>
    public sealed class MainForm : Form
    {
        private readonly Repo _repo;
        private readonly Shop _shop;
        private readonly User _user;
        private readonly Sidebar _sidebar;
        private readonly TopBar _topbar;
        private readonly PosView _pos;
        private readonly ToastBanner _toast;
        private readonly Timer _clock;
        private bool _maximized;
        private bool _sidebarVisible = true;
        private IconButton _sidebarToggle;
        private IconButton _syncBadge;
        private ToolTip _toolTip;
        private Rectangle _restoreBounds;

        public bool LogoutRequested { get; private set; }

        public MainForm(Repo repo, Shop shop, User user)
        {
            _repo = repo;
            _shop = shop;
            _user = user;
            Text = "PowerPOS win";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(1100, 700);
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            int windowWidth = Math.Min(1440, Math.Max(1100, work.Width - 24));
            int windowHeight = Math.Min(900, Math.Max(700, work.Height - 24));
            ClientSize = new Size(windowWidth, windowHeight);
            Location = new Point(work.X + Math.Max(0, (work.Width - windowWidth) / 2), work.Y + Math.Max(0, (work.Height - windowHeight) / 2));
            BackColor = Theme.Bg;
            Font = Theme.Font(10f);
            DoubleBuffered = true;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            _sidebar = new Sidebar();
            _sidebar.SetUser(_user);
            _sidebar.SetShop(_shop.Name);
            _sidebar.NavSelected += SidebarNavSelected;
            _sidebar.LogoutClicked += delegate { RequestLogout(); };
            Controls.Add(_sidebar);

            _topbar = new TopBar();
            _topbar.Title = "Point of Sale";
            _topbar.Eyebrow = _shop.Name;
            _topbar.CurrencySymbol = _shop.CurrencySymbol;
            _topbar.LeftInset = 62;
            _topbar.MouseDown += TopBarMouseDown;
            _topbar.MouseMove += TopBarMouseMove;
            _topbar.MouseUp += delegate { _dragging = false; };
            _topbar.DoubleClick += delegate { ToggleMaximize(); };
            Controls.Add(_topbar);

            _sidebarToggle = new IconButton();
            _sidebarToggle.Icon = IconKind.ChevronLeft;
            _sidebarToggle.Size = new Size(34, 34);
            _sidebarToggle.IconColor = Theme.Muted;
            _sidebarToggle.Click += delegate { ToggleSidebar(); };
            _sidebarToggle.Name = "sidebarToggle";
            _topbar.Controls.Add(_sidebarToggle);

            IconButton close = new IconButton();
            close.Icon = IconKind.Close;
            close.Size = new Size(34, 34);
            close.IconColor = Theme.Muted;
            close.Click += delegate { Close(); };
            _topbar.Controls.Add(close);
            close.Name = "windowClose";

            IconButton minimize = new IconButton();
            minimize.Icon = IconKind.Minus;
            minimize.Size = new Size(34, 34);
            minimize.IconColor = Theme.Muted;
            minimize.Click += delegate { WindowState = FormWindowState.Minimized; };
            _topbar.Controls.Add(minimize);
            minimize.Name = "windowMinimize";

            _syncBadge = new IconButton();
            _syncBadge.Icon = IconKind.Check;
            _syncBadge.IconColor = Theme.Green;
            _syncBadge.Size = new Size(34, 34);
            _syncBadge.Visible = false;
            _syncBadge.Name = "syncBadge";
            _syncBadge.AccessibleName = "Online sync status";
            _syncBadge.Click += delegate { OpenUpgrade(); };
            _topbar.Controls.Add(_syncBadge);
            _toolTip = new ToolTip();

            _pos = new PosView(_repo, _shop, _user);
            _pos.Notify = delegate(string message, ToastKind kind) { _toast.Show(this, message, kind); };
            _pos.DataChanged += delegate { UpdateChrome(); };
            Controls.Add(_pos);

            _toast = new ToastBanner();
            Controls.Add(_toast);

            _clock = new Timer();
            _clock.Interval = 1000;
            _clock.Tick += delegate { Tick(); };
            _clock.Start();

            Resize += delegate { LayoutChrome(); };
            Shown += delegate
            {
                LayoutChrome();
                _pos.FocusSearch();
                _sidebar.SetActive(NavSection.Register);
                SyncStatus.Refresh();
                UpdateSyncBadge();
                UpdateChrome();
            };
            KeyDown += MainKeyDown;
            LayoutChrome();
        }

        private void LayoutChrome()
        {
            if (_sidebar == null) return;
            int sidebarWidth = _sidebarVisible ? 236 : 0;
            int topHeight = 76;
            _sidebar.Visible = _sidebarVisible;
            _sidebar.SetBounds(0, 0, 236, ClientSize.Height);
            _topbar.SetBounds(sidebarWidth, 0, ClientSize.Width - sidebarWidth, topHeight);
            _pos.SetBounds(sidebarWidth, topHeight, ClientSize.Width - sidebarWidth, ClientSize.Height - topHeight);
            if (_sidebarToggle != null) _sidebarToggle.Location = new Point(16, 20);
            foreach (Control control in _topbar.Controls)
            {
                if (control.Name == "windowClose") control.Location = new Point(_topbar.Width - 44, 20);
                if (control.Name == "windowMinimize") control.Location = new Point(_topbar.Width - 82, 20);
                if (control.Name == "syncBadge") control.Location = new Point(_topbar.Width - 556, 20);
            }
            if (_toast != null) _toast.BringToFront();
        }

        private void ToggleSidebar()
        {
            _sidebarVisible = !_sidebarVisible;
            if (_sidebarToggle != null)
            {
                _sidebarToggle.Icon = _sidebarVisible ? IconKind.ChevronLeft : IconKind.ChevronRight;
                _sidebarToggle.Invalidate();
            }
            LayoutChrome();
        }

        private void Tick()
        {
            _topbar.SetClock(DateTime.Now);
            int second = DateTime.Now.Second;
            if (second % 10 == 0) UpdateChrome();
        }

        private void UpdateChrome()
        {
            try
            {
                DayStats stats = _repo.GetDayStats(_shop.Id);
                _topbar.SetStats(stats);
                _topbar.Note = _pos.CartNote;
                _sidebar.SetPending(stats.PendingCount);
                _topbar.Invalidate();
            }
            catch (Exception)
            {
            }
        }

        private void SidebarNavSelected(object sender, NavSection section)
        {
            _sidebar.SetActive(section);
            switch (section)
            {
                case NavSection.Register:
                    _pos.FocusSearch();
                    break;
                case NavSection.Import:
                    OpenImport();
                    break;
                case NavSection.Sales:
                    OpenSales();
                    break;
                case NavSection.Categories:
                    OpenCategories();
                    break;
                case NavSection.Reports:
                    OpenReports();
                    break;
                case NavSection.Pending:
                    _pos.OpenPendingBills();
                    UpdateChrome();
                    break;
                case NavSection.Upgrade:
                    OpenUpgrade();
                    break;
                case NavSection.Settings:
                    OpenSettings();
                    break;
            }
            if (section != NavSection.Register) _sidebar.SetActive(NavSection.Register);
        }

        private void OpenImport()
        {
            if (!_user.CanImport)
            {
                _toast.Show(this, "Your account is not allowed to import products.", ToastKind.Error);
                return;
            }
            using (ImportDialog dialog = new ImportDialog(_repo, _shop, _user))
            {
                DialogResult result = ModalHost.Show(this, dialog);
                if (dialog.Imported)
                {
                    _pos.RefreshAll();
                    UpdateChrome();
                    _toast.Show(this, "Product photos imported.", ToastKind.Success);
                }
            }
        }

        private void OpenSales()
        {
            using (SalesDialog dialog = new SalesDialog(_repo, _shop, _user))
            {
                ModalHost.Show(this, dialog);
            }
            UpdateChrome();
        }

        private void OpenCategories()
        {
            if (!_user.CanManage)
            {
                _toast.Show(this, "Only an Administrator or Manager can manage categories.", ToastKind.Error);
                return;
            }
            using (CategoryManagerDialog dialog = new CategoryManagerDialog(_repo, _shop, _user))
            {
                ModalHost.Show(this, dialog);
                if (dialog.Changed)
                {
                    _pos.RefreshAll();
                    UpdateChrome();
                    _toast.Show(this, "Categories updated.", ToastKind.Success);
                }
            }
        }

        private void OpenReports()
        {
            using (ReportsDialog dialog = new ReportsDialog(_repo, _shop, _user))
            {
                ModalHost.Show(this, dialog);
            }
            UpdateChrome();
        }

        private void OpenUpgrade()
        {
            if (!_user.IsAdmin)
            {
                _toast.Show(this, "Only an Administrator can sync to the online database.", ToastKind.Error);
                return;
            }
            using (SyncDialog dialog = new SyncDialog(_repo, _shop, _user))
            {
                ModalHost.Show(this, dialog);
            }
            UpdateSyncBadge();
        }

        /// <summary>Show the green sync check on the top bar when the last sync succeeded.</summary>
        private void UpdateSyncBadge()
        {
            if (_syncBadge == null) return;
            SyncStatus.Refresh();
            bool ok = SyncStatus.LastSuccess.HasValue && _user.IsAdmin;
            _syncBadge.Visible = ok;
            if (!ok) return;
            string tip = SyncStatus.Label;
            if (!string.IsNullOrEmpty(SyncStatus.Message)) tip += "\n" + SyncStatus.Message;
            _toolTip.SetToolTip(_syncBadge, tip);
            _syncBadge.AccessibleName = "Online sync OK — " + SyncStatus.Label;
        }

        private void OpenSettings()
        {
            if (!_user.CanManage)
            {
                _toast.Show(this, "Only an Administrator or Manager can change shop settings.", ToastKind.Error);
                return;
            }
            using (SettingsDialog dialog = new SettingsDialog(_repo, _shop, _user))
            {
                DialogResult result = ModalHost.Show(this, dialog);
                Shop latest = _repo.GetShop(_shop.Id);
                if (latest != null)
                {
                    _shop.PromptPayId = latest.PromptPayId;
                    _shop.PromptPayName = latest.PromptPayName;
                }
                if (result == DialogResult.OK)
                {
                    Shop saved = dialog.Shop;
                    _shop.Name = saved.Name;
                    _shop.Address = saved.Address;
                    _shop.Phone = saved.Phone;
                    _shop.ReceiptHeader = saved.ReceiptHeader;
                    _shop.ReceiptFooter = saved.ReceiptFooter;
                    _shop.CurrencySymbol = saved.CurrencySymbol;
                    _shop.VatPercent = saved.VatPercent;
                    _shop.ServiceChargePercent = saved.ServiceChargePercent;
                    _shop.DailyBillQuota = saved.DailyBillQuota;
                    _shop.AllowNegativeStock = saved.AllowNegativeStock;
                    _shop.PromptPayId = saved.PromptPayId;
                    _shop.PromptPayName = saved.PromptPayName;
                    _topbar.Eyebrow = _shop.Name;
                    _topbar.CurrencySymbol = _shop.CurrencySymbol;
                    _sidebar.SetShop(_shop.Name);
                    _pos.RefreshAll();
                    UpdateChrome();
                    _toast.Show(this, "Shop settings saved.", ToastKind.Success);
                }
            }
        }

        private void RequestLogout()
        {
            DialogResult result = MessageBox.Show(this, "Log out of PowerPOS win?", "Log out",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (result != DialogResult.Yes) return;
            LogoutRequested = true;
            Close();
        }

        private void MainKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F2) { _pos.FocusSearch(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.F4) { _pos.HoldCurrentBill(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.F8) { _pos.OpenCheckout(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.F9) { _pos.OpenPendingBills(); e.SuppressKeyPress = true; }
        }

        // ---------------------------------------------------------- chrome -----

        private Point _dragOffset;
        private bool _dragging;

        private void TopBarMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (_maximized) return;
            _dragging = true;
            _dragOffset = e.Location;
        }

        private void TopBarMouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            Point screen = _topbar.PointToScreen(e.Location);
            Location = new Point(screen.X - _dragOffset.X, screen.Y - _dragOffset.Y);
        }

        private void ToggleMaximize()
        {
            if (_maximized)
            {
                Bounds = _restoreBounds;
                _maximized = false;
            }
            else
            {
                _restoreBounds = Bounds;
                Rectangle work = Screen.FromControl(this).WorkingArea;
                Bounds = work;
                _maximized = true;
            }
            LayoutChrome();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84)
            {
                base.WndProc(ref m);
                if ((int)m.Result == 1)
                {
                    Point screen = new Point(m.LParam.ToInt32() & 0xFFFF, m.LParam.ToInt32() >> 16);
                    Point point = PointToClient(screen);
                    int edge = 6;
                    bool left = point.X <= edge;
                    bool right = point.X >= ClientSize.Width - edge;
                    bool top = point.Y <= edge;
                    bool bottom = point.Y >= ClientSize.Height - edge;
                    int result = 0;
                    if (top && left) result = 13;
                    else if (top && right) result = 14;
                    else if (bottom && left) result = 16;
                    else if (bottom && right) result = 17;
                    else if (left) result = 10;
                    else if (right) result = 11;
                    else if (top) result = 12;
                    else if (bottom) result = 15;
                    if (result != 0)
                    {
                        m.Result = new IntPtr(result);
                        return;
                    }
                }
                return;
            }
            base.WndProc(ref m);
        }
    }

    /// <summary>Navy navigation rail.</summary>
    public sealed class Sidebar : Panel
    {
        private readonly List<NavButton> _buttons = new List<NavButton>();
        private readonly IconButton _logout;
        private string _shopName = "";
        private User _user;

        public event EventHandler<NavSection> NavSelected;
        public event EventHandler LogoutClicked;

        public Sidebar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Navy;
            DoubleBuffered = true;

            AddButton(NavSection.Register, "Register", IconKind.Cart);
            AddButton(NavSection.Import, "Import photos", IconKind.Upload);
            AddButton(NavSection.Sales, "Sales", IconKind.Receipt);
            AddButton(NavSection.Categories, "Categories", IconKind.Tag);
            AddButton(NavSection.Reports, "Reports", IconKind.Trend);
            AddButton(NavSection.Pending, "Pending bills", IconKind.Clock);
            AddButton(NavSection.Upgrade, "Upgrade", IconKind.Refresh);
            AddButton(NavSection.Settings, "Shop settings", IconKind.Settings);

            _logout = new IconButton();
            _logout.Icon = IconKind.Logout;
            _logout.Size = new Size(32, 32);
            _logout.IconColor = Color.FromArgb(160, 179, 193);
            _logout.HoverBack = Color.FromArgb(30, 255, 255, 255);
            _logout.Click += delegate { if (LogoutClicked != null) LogoutClicked(this, EventArgs.Empty); };
            Controls.Add(_logout);
        }

        private void AddButton(NavSection section, string label, IconKind icon)
        {
            NavButton button = new NavButton();
            button.Section = section;
            button.Label = label;
            button.Icon = icon;
            button.AccessibleName = label;
            button.AccessibleRole = AccessibleRole.PushButton;
            button.Click += delegate
            {
                if (NavSelected != null) NavSelected(this, section);
            };
            Controls.Add(button);
            _buttons.Add(button);
        }

        public void SetUser(User user)
        {
            _user = user;
            foreach (NavButton button in _buttons)
            {
                button.Visible = button.Section != NavSection.Upgrade || (user != null && user.IsAdmin);
            }
            LayoutButtons();
            Invalidate();
        }

        public void SetShop(string shopName)
        {
            _shopName = shopName ?? "";
            Invalidate();
        }

        public void SetActive(NavSection section)
        {
            foreach (NavButton button in _buttons) button.Active = button.Section == section;
        }

        public void SetPending(int count)
        {
            foreach (NavButton button in _buttons)
            {
                if (button.Section == NavSection.Pending) button.Badge = count;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutButtons();
            _logout.Location = new Point(Width - 44, Height - 62);
        }

        private void LayoutButtons()
        {
            int y = 142;
            foreach (NavButton button in _buttons)
            {
                if (!button.Visible) continue;
                button.SetBounds(12, y, Math.Max(80, Width - 24), 44);
                y += 48;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            RectangleF bounds = new RectangleF(0, 0, Width, Height);
            using (LinearGradientBrush gradient = new LinearGradientBrush(bounds, Theme.Hex("#0B141D"), Theme.Hex("#111F2B"), 90f))
                g.FillRectangle(gradient, bounds);

            Theme.DrawLogo(g, new RectangleF(20, 22, 34, 34), true);
            Theme.Text(g, "PowerPOS", Theme.Bold(13.5f), Color.White, new RectangleF(62, 22, Width - 70, 24), StringAlignment.Near, StringAlignment.Center, false, true);
            RectangleF pill = new RectangleF(62, 46, 38, 18);
            using (SolidBrush brush = new SolidBrush(Theme.Brand)) Theme.FillRound(g, brush, pill, 9f);
            Theme.Text(g, "win", Theme.Bold(7.8f), Color.White, pill, StringAlignment.Center, StringAlignment.Center, false, false);

            using (Pen line = new Pen(Color.FromArgb(22, 255, 255, 255), 1f)) g.DrawLine(line, 20, 96, Width - 20, 96);
            Theme.Text(g, "WORKSPACE", Theme.Bold(7.5f), Color.FromArgb(120, 140, 156), new RectangleF(22, 108, Width - 44, 16), StringAlignment.Near, StringAlignment.Center, false, false);

            if (_shopName.Length > 0)
            {
                Theme.Text(g, _shopName, Theme.Font(8.2f), Color.FromArgb(110, 132, 148), new RectangleF(22, Height - 116, Width - 44, 16), StringAlignment.Near, StringAlignment.Center, false, true);
            }

            using (Pen line = new Pen(Color.FromArgb(22, 255, 255, 255), 1f)) g.DrawLine(line, 20, Height - 92, Width - 20, Height - 92);
            if (_user != null)
            {
                RectangleF avatar = new RectangleF(20, Height - 74, 38, 38);
                using (SolidBrush brush = new SolidBrush(Theme.Brand)) g.FillEllipse(brush, avatar);
                Theme.Text(g, _user.Initials, Theme.Bold(11f), Color.White, avatar, StringAlignment.Center, StringAlignment.Center, false, false);
                Theme.Text(g, _user.FullName, Theme.Bold(9f), Color.White, new RectangleF(68, Height - 74, Width - 110, 18), StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, _user.RoleLabel, Theme.Font(8f), Color.FromArgb(150, 170, 184), new RectangleF(68, Height - 55, Width - 110, 16), StringAlignment.Near, StringAlignment.Center, false, true);
            }
        }
    }

    public sealed class NavButton : Control
    {
        public NavSection Section;
        public string Label = "";
        public IconKind Icon = IconKind.Cart;
        private bool _active;
        public int Badge;
        private bool _hover;

        public bool Active
        {
            get { return _active; }
            set
            {
                if (_active == value) return;
                _active = value;
                Invalidate();
            }
        }

        public NavButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Height = 44;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            RectangleF rect = new RectangleF(0, 0, Width, Height);
            if (Active || _hover)
            {
                using (GraphicsPath path = Theme.RoundRect(rect, 10f))
                using (SolidBrush brush = new SolidBrush(Active ? Color.FromArgb(30, 255, 90, 42) : Color.FromArgb(10, 255, 255, 255)))
                    g.FillPath(brush, path);
            }
            if (Active)
            {
                using (SolidBrush bar = new SolidBrush(Theme.Brand)) Theme.FillRound(g, bar, new RectangleF(0, 12, 3, 20), 1.5f);
            }
            Theme.DrawIcon(g, Icon, new RectangleF(16, 13, 18, 18), Active ? Theme.Brand : Color.FromArgb(150, 172, 188), 1.7f);
            Theme.Text(g, Label, Active ? Theme.Bold(9.5f) : Theme.Font(9.5f), Active ? Color.White : Color.FromArgb(196, 210, 220),
                new RectangleF(46, 0, Width - (Badge > 0 ? 76 : 54), Height), StringAlignment.Near, StringAlignment.Center, false, true);
            if (Badge > 0)
            {
                string text = Badge > 99 ? "99+" : Badge.ToString();
                float width = Math.Max(22f, g.MeasureString(text, Theme.Bold(8f)).Width + 12f);
                RectangleF badge = new RectangleF(Width - width - 12, Height / 2f - 10, width, 20);
                using (SolidBrush brush = new SolidBrush(Theme.Brand)) Theme.FillRound(g, brush, badge, 10f);
                Theme.Text(g, text, Theme.Bold(8f), Color.White, badge, StringAlignment.Center, StringAlignment.Center, false, false);
            }
        }
    }

    /// <summary>White top bar with page title, today's totals and a live clock.</summary>
    public sealed class TopBar : Panel
    {
        public string Title = "";
        public string Eyebrow = "";
        public string Note = "";
        public int LeftInset = 28;
        public string CurrencySymbol = "฿";
        private string _time = "";
        private string _date = "";
        private DayStats _stats;

        public TopBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            DoubleBuffered = true;
        }

        public void SetClock(DateTime now)
        {
            string time = now.ToString("HH:mm");
            string date = now.ToString("ddd, MMM d");
            if (time != _time || date != _date)
            {
                _time = time;
                _date = date;
                Invalidate();
            }
        }

        public void SetStats(DayStats stats)
        {
            _stats = stats;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            using (SolidBrush brush = new SolidBrush(Theme.Surface)) g.FillRectangle(brush, ClientRectangle);
            using (Pen pen = new Pen(Theme.Line, 1f)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);

            Theme.Text(g, Eyebrow.ToUpperInvariant(), Theme.Bold(7.8f), Theme.Muted, new RectangleF(LeftInset, 12, Math.Max(20f, Width - 600f), 16), StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.Text(g, Title, Theme.Bold(16f), Theme.Ink, new RectangleF(LeftInset, 28, Math.Max(20f, Width - 600f), 30), StringAlignment.Near, StringAlignment.Center, false, true);

            string note = Note == null ? "" : Note.Trim();
            if (note.Length > 0)
            {
                Font titleFont = Theme.Bold(16f);
                Font noteFont = Theme.Bold(13f);
                {
                    float titleWidth = g.MeasureString(Title, titleFont).Width;
                    float left = LeftInset + titleWidth + 12;
                    float maxRight = Width - 530;
                    if (maxRight > left + 100)
                    {
                        string shown = note.Length > 32 ? note.Substring(0, 29) + "..." : note;
                        float width = Math.Min(Math.Min(330f, maxRight - left), g.MeasureString(shown, noteFont).Width + 26);
                        RectangleF pill = new RectangleF(left, 23, width, 40);
                        using (GraphicsPath path = Theme.RoundRect(pill, 20f))
                        {
                            using (SolidBrush brush = new SolidBrush(Theme.BrandSoft)) g.FillPath(brush, path);
                            using (Pen pen = new Pen(Theme.BrandSoft, 1f)) g.DrawPath(pen, path);
                        }
                        Theme.Text(g, shown, noteFont, Theme.BrandDeep, new RectangleF(left + 13, 23, width - 26, 40), StringAlignment.Near, StringAlignment.Center, false, true);
                    }
                }
            }

            RectangleF chip = new RectangleF(Width - 510, 16, 262, 44);
            using (GraphicsPath path = Theme.RoundRect(chip, 12f))
            using (SolidBrush brush = new SolidBrush(Theme.SurfaceTint)) g.FillPath(brush, path);
            Theme.DrawIcon(g, IconKind.Trend, new RectangleF(chip.X + 14, chip.Y + 14, 16, 16), Theme.Green, 1.7f);
            if (_stats != null)
            {
                string value = Money.Format(_stats.Revenue, CurrencySymbol);
                Theme.Text(g, "Today  ·  " + _stats.BillCount + " bill" + (_stats.BillCount == 1 ? "" : "s"), Theme.Font(8f), Theme.Muted, new RectangleF(chip.X + 38, chip.Y + 7, chip.Width - 50, 16), StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, value, Theme.Bold(11f), Theme.Ink, new RectangleF(chip.X + 38, chip.Y + 22, chip.Width - 50, 18), StringAlignment.Near, StringAlignment.Center, false, true);
            }

            Theme.Text(g, _time, Theme.Bold(12f), Theme.Ink, new RectangleF(Width - 214, 16, 116, 20), StringAlignment.Far, StringAlignment.Center, false, false);
            Theme.Text(g, _date, Theme.Font(8f), Theme.Muted, new RectangleF(Width - 214, 38, 116, 16), StringAlignment.Far, StringAlignment.Center, false, true);
        }
    }
}
