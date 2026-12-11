using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerPosWin
{
    public sealed class LoginForm : Form
    {
        private readonly Repo _repo;
        private readonly BrandPanel _brand;
        private readonly Panel _right;
        private TextField _username;
        private TextField _password;
        private FlatButton _submit;
        private Label _error;
        private Label _title;
        private Label _subtitle;
        private Label _userLabel;
        private Label _passLabel;
        private Panel _hint;
        private Label _hintTitle;
        private Label _hintDetail;
        private Label _footer;
        private Label _themeLink;
        private IconButton _close;
        private IconButton _minimize;
        private bool _busy;

        public User AuthenticatedUser { get; private set; }

        public LoginForm(Repo repo)
        {
            _repo = repo;
            Text = "PowerPOS win - Sign in";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1000, 620);
            MinimumSize = new Size(900, 580);
            BackColor = Theme.Surface;
            Font = Theme.Font(10f);
            DoubleBuffered = true;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            _brand = new BrandPanel();
            _brand.Bounds = new Rectangle(0, 0, 440, ClientSize.Height);
            Controls.Add(_brand);

            _right = new Panel();
            _right.BackColor = Theme.Surface;
            _right.Bounds = new Rectangle(440, 0, ClientSize.Width - 440, ClientSize.Height);
            _right.MouseDown += DragStart;
            _right.MouseMove += DragMove;
            Controls.Add(_right);

            _close = new IconButton();
            _close.Icon = IconKind.Close;
            _close.Size = new Size(34, 34);
            _close.IconColor = Theme.Muted;
            _close.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            _right.Controls.Add(_close);

            _minimize = new IconButton();
            _minimize.Icon = IconKind.Minus;
            _minimize.Size = new Size(34, 34);
            _minimize.IconColor = Theme.Muted;
            _minimize.Click += delegate { WindowState = FormWindowState.Minimized; };
            _right.Controls.Add(_minimize);

            _title = MakeLabel("Welcome back", 23f, Theme.Ink, true);
            _subtitle = MakeLabel("Sign in to open the register. Everything runs on this PC.", 10f, Theme.Muted, false);
            _right.Controls.Add(_title);
            _right.Controls.Add(_subtitle);

            _userLabel = MakeLabel("Username", 9f, Theme.InkSoft, true);
            _passLabel = MakeLabel("Password", 9f, Theme.InkSoft, true);
            _right.Controls.Add(_userLabel);
            _right.Controls.Add(_passLabel);

            _username = new TextField();
            _username.Icon = IconKind.User;
            _username.Placeholder = "admin";
            _username.Height = 48;
            _username.Inner.Font = Theme.Font(10.5f);
            _username.Inner.TextChanged += delegate { ClearError(); };
            _right.Controls.Add(_username);

            _password = new TextField();
            _password.Icon = IconKind.Lock;
            _password.Placeholder = "Your password";
            _password.Height = 48;
            _password.Inner.UseSystemPasswordChar = true;
            _password.Inner.Font = Theme.Font(10.5f);
            _password.Inner.TextChanged += delegate { ClearError(); };
            _password.Inner.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AttemptLogin(); }
            };
            _right.Controls.Add(_password);

            _error = MakeLabel("", 9f, Theme.Red, true);
            _error.Height = 22;
            _right.Controls.Add(_error);

            _submit = new FlatButton();
            _submit.Text = "Open register";
            _submit.Variant = ButtonVariant.Primary;
            _submit.Icon = IconKind.Cart;
            _submit.Height = 50;
            _submit.Font = Theme.Bold(10.5f);
            _submit.Click += delegate { AttemptLogin(); };
            _right.Controls.Add(_submit);

            _hint = new Panel();
            _hint.BackColor = Theme.BrandFaint;
            _hint.Paint += PaintHint;
            _right.Controls.Add(_hint);
            _hintTitle = MakeLabel("Demo sign-in", 9f, Theme.BrandDeep, true);
            _hintTitle.BackColor = Color.Transparent;
            _hint.Controls.Add(_hintTitle);
            _hintDetail = MakeLabel("admin / admin123   ·   manager / manager123\ncashier / cashier123", 8.5f, Theme.InkSoft, false);
            _hintDetail.TextAlign = ContentAlignment.MiddleLeft;
            _hintDetail.BackColor = Color.Transparent;
            _hint.Controls.Add(_hintDetail);

            _footer = MakeLabel("Your data never leaves this computer.   ·   Version " + Application.ProductVersion, 8.5f, Theme.Muted, false);
            _right.Controls.Add(_footer);
            _themeLink = MakeLabel(Theme.IsDark ? "Switch to light theme" : "Switch to dark theme", 8.5f, Theme.Brand, true);
            _themeLink.Cursor = Cursors.Hand;
            _themeLink.Click += delegate
            {
                Theme.SavePreference(!Theme.IsDark);
                Application.Restart();
                Application.Exit();
            };
            _right.Controls.Add(_themeLink);

            _right.Resize += delegate { LayoutRight(); };
            Resize += delegate { LayoutForm(); };
            Shown += delegate
            {
                CenterOnScreen();
                LayoutForm();
                _username.Focus();
            };
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AttemptLogin(); }
            };
            LayoutForm();
        }

        private Label MakeLabel(string text, float size, Color color, bool bold)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = false;
            label.BackColor = Color.Transparent;
            label.ForeColor = color;
            label.Font = bold ? Theme.Bold(size) : Theme.Font(size);
            label.TextAlign = ContentAlignment.MiddleLeft;
            return label;
        }

        private void LayoutForm()
        {
            int brandWidth = Math.Max(360, (int)(ClientSize.Width * 0.44));
            _brand.Bounds = new Rectangle(0, 0, brandWidth, ClientSize.Height);
            _right.Bounds = new Rectangle(brandWidth, 0, ClientSize.Width - brandWidth, ClientSize.Height);
            LayoutRight();
        }

        private void LayoutRight()
        {
            int contentWidth = Math.Min(400, Math.Max(300, _right.Width - 120));
            int left = (_right.Width - contentWidth) / 2;
            int top = Math.Max(40, (int)(ClientSize.Height * 0.115));
            _close.Location = new Point(_right.Width - 46, 16);
            _minimize.Location = new Point(_right.Width - 84, 16);
            _title.SetBounds(left, top, contentWidth, 34);
            _subtitle.SetBounds(left, top + 38, contentWidth, 24);
            _userLabel.SetBounds(left, top + 84, contentWidth, 18);
            _username.SetBounds(left, top + 104, contentWidth, 48);
            _passLabel.SetBounds(left, top + 164, contentWidth, 18);
            _password.SetBounds(left, top + 184, contentWidth, 48);
            _error.SetBounds(left, top + 240, contentWidth, 20);
            _submit.SetBounds(left, top + 264, contentWidth, 50);
            _hint.SetBounds(left, top + 334, contentWidth, 76);
            _hintTitle.SetBounds(18, 10, contentWidth - 70, 18);
            _hintDetail.SetBounds(18, 30, contentWidth - 70, 38);
            _footer.SetBounds(left, ClientSize.Height - 46, contentWidth, 20);
            _themeLink.SetBounds(left, ClientSize.Height - 72, contentWidth, 20);
        }

        private void CenterOnScreen()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(work.X + Math.Max(0, (work.Width - Width) / 2), work.Y + Math.Max(0, (work.Height - Height) / 2));
        }

        private void PaintHint(object sender, PaintEventArgs e)
        {
            Theme.SetQuality(e.Graphics);
            using (GraphicsPath path = Theme.RoundRect(new RectangleF(0.5f, 0.5f, _hint.Width - 1f, _hint.Height - 1f), 10f))
            {
                using (SolidBrush brush = new SolidBrush(Theme.BrandFaint)) e.Graphics.FillPath(brush, path);
                using (Pen pen = new Pen(Color.FromArgb(255, 255, 226, 214), 1f)) e.Graphics.DrawPath(pen, path);
            }
            Theme.DrawIcon(e.Graphics, IconKind.Info, new RectangleF(_hint.Width - 40, 16, 18, 18), Theme.Brand, 1.7f);
        }

        private void ClearError()
        {
            if (_error.Text.Length > 0) _error.Text = "";
        }

        private void AttemptLogin()
        {
            if (_busy) return;
            string username = _username.Text.Trim();
            string password = _password.Text;
            if (username.Length == 0)
            {
                _error.Text = "Enter your username.";
                _username.Focus();
                return;
            }
            if (password.Length == 0)
            {
                _error.Text = "Enter your password.";
                _password.Focus();
                return;
            }
            _busy = true;
            _submit.Text = "Signing in…";
            _submit.Enabled = false;
            Application.DoEvents();
            try
            {
                User user = _repo.Authenticate(username, password);
                if (user == null)
                {
                    _error.Text = "Incorrect username or password.";
                    _password.Text = "";
                    _password.Focus();
                    return;
                }
                AuthenticatedUser = user;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception exception)
            {
                _error.Text = exception.Message;
            }
            finally
            {
                _busy = false;
                _submit.Text = "Open register";
                _submit.Enabled = true;
            }
        }

        private void DragStart(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, 0xA1, new IntPtr(0x2), IntPtr.Zero);
        }

        private void DragMove(object sender, MouseEventArgs e)
        {
        }

        private sealed class NativeMethods
        {
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            internal static extern bool ReleaseCapture();
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        }

        /// <summary>Navy brand panel with logo, tagline and feature bullets.</summary>
        private sealed class BrandPanel : Panel
        {
            public BrandPanel()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Theme.Navy;
                DoubleBuffered = true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Theme.SetQuality(g);
                RectangleF bounds = new RectangleF(0, 0, Width, Height);
                using (LinearGradientBrush gradient = new LinearGradientBrush(bounds, Theme.Hex("#0B141D"), Theme.Hex("#14222F"), 55f))
                    g.FillRectangle(gradient, bounds);

                using (SolidBrush glow = new SolidBrush(Color.FromArgb(22, 255, 90, 42)))
                {
                    g.FillEllipse(glow, Width - 210, Height - 230, 420, 420);
                    g.FillEllipse(glow, -160, Height - 120, 320, 320);
                }
                using (Pen line = new Pen(Color.FromArgb(14, 255, 255, 255), 1f))
                {
                    for (int i = 1; i <= 8; i++)
                    {
                        float x = Width * i / 9f;
                        g.DrawLine(line, x, 0, x, Height);
                    }
                }

                float pad = Math.Max(42f, Width * 0.12f);
                float logoSize = Math.Min(58f, Width * 0.14f);
                Theme.DrawLogo(g, new RectangleF(pad, pad + 8, logoSize, logoSize), true);
                Theme.Text(g, "PowerPOS", Theme.Bold(24f), Color.White, new RectangleF(pad + logoSize + 14, pad + 10, Width - pad * 2, 38), StringAlignment.Near, StringAlignment.Center, false, false);
                RectangleF pill = new RectangleF(pad + logoSize + 14, pad + 50, 44, 22);
                using (SolidBrush pillBrush = new SolidBrush(Theme.Brand)) Theme.FillRound(g, pillBrush, pill, 11f);
                Theme.Text(g, "win", Theme.Bold(9f), Color.White, pill, StringAlignment.Center, StringAlignment.Center, false, false);

                float titleY = Height * 0.33f;
                using (StringFormat format = new StringFormat())
                {
                    format.Trimming = StringTrimming.EllipsisWord;
                    using (SolidBrush brush = new SolidBrush(Color.White))
                        g.DrawString("The offline point of sale for your shop.", Theme.Bold(19f), brush, new RectangleF(pad, titleY, Width - pad * 2, 86), format);
                }
                using (StringFormat format = new StringFormat())
                {
                    format.Trimming = StringTrimming.EllipsisWord;
                    using (SolidBrush brush = new SolidBrush(Color.FromArgb(196, 210, 218)))
                        g.DrawString("Sell, hold bills and print receipts without a server, a browser or an internet connection.", Theme.Font(10.5f), brush, new RectangleF(pad, titleY + 92, Width - pad * 2 - 30, 60), format);
                }

                string[] features = new string[] { "Works fully offline, powered by SQLite", "Barcode scanning and photo import", "Hold bills with a short note" };
                float y = titleY + 178;
                foreach (string feature in features)
                {
                    using (SolidBrush dot = new SolidBrush(Color.FromArgb(30, 255, 90, 42))) g.FillEllipse(dot, pad, y, 24, 24);
                    Theme.DrawIcon(g, IconKind.Check, new RectangleF(pad + 5, y + 5, 14, 14), Theme.Hex("#FF8A63"), 1.9f);
                    Theme.Text(g, feature, Theme.Font(10f), Color.FromArgb(226, 235, 240), new RectangleF(pad + 36, y, Width - pad * 2 - 36, 24), StringAlignment.Near, StringAlignment.Center, false, true);
                    y += 40;
                }

                Theme.Text(g, "v1.0  ·  SQLite  ·  Windows", Theme.Font(8.5f), Color.FromArgb(110, 130, 145), new RectangleF(pad, Height - 52, Width - pad * 2, 20), StringAlignment.Near, StringAlignment.Center, false, false);
            }
        }
    }
}
