using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>Rounded, flat button matching the web app's button family.</summary>
    public sealed class FlatButton : Control
    {
        private bool _hover;
        private bool _pressed;
        public ButtonVariant Variant = ButtonVariant.Primary;
        public IconKind? Icon;
        public int IconSize = 18;
        public float Radius = 11f;
        public bool Compact;

        public FlatButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = Theme.Bold(9.5f);
            Cursor = Cursors.Hand;
            Size = new Size(140, 44);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Color fill;
            Color text;
            Color border;
            ResolveColors(out fill, out text, out border);
            using (GraphicsPath path = Theme.RoundRect(rect, Radius))
            {
                using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
                if (border.A > 0)
                {
                    using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, path);
                }
            }

            float iconWidth = Icon.HasValue ? IconSize : 0f;
            float gap = Icon.HasValue ? 8f : 0f;
            string label = Text ?? "";
            SizeF textSize = g.MeasureString(label, Font);
            float totalWidth = iconWidth + gap + textSize.Width;
            float startX = (Width - totalWidth) / 2f;
            if (Icon.HasValue)
            {
                RectangleF iconRect = new RectangleF(startX, (Height - IconSize) / 2f, IconSize, IconSize);
                Theme.DrawIcon(g, Icon.Value, iconRect, text, 1.8f);
                startX += iconWidth + gap;
            }
            Theme.Text(g, label, Font, text, new RectangleF(startX, 0, Width - startX, Height), StringAlignment.Near, StringAlignment.Center, false, true);
        }

        private void ResolveColors(out Color fill, out Color text, out Color border)
        {
            fill = Theme.Surface;
            text = Theme.Ink;
            border = Color.Transparent;
            if (!Enabled)
            {
                fill = Theme.SurfaceTint;
                text = Theme.MutedLight;
                border = Theme.Line;
                return;
            }
            switch (Variant)
            {
                case ButtonVariant.Primary:
                    fill = _pressed ? Theme.BrandDeep : (_hover ? Theme.BrandDark : Theme.Brand);
                    text = Color.White;
                    border = fill;
                    break;
                case ButtonVariant.Outline:
                    fill = _pressed ? Theme.SurfaceTint : (_hover ? Theme.SurfaceSoft : Theme.Surface);
                    text = Theme.Ink;
                    border = _hover ? Theme.LineStrong : Theme.LineStrong;
                    break;
                case ButtonVariant.Soft:
                    fill = _pressed ? Theme.BrandDark : (_hover ? Theme.Brand : Theme.BrandSoft);
                    text = _pressed || _hover ? Color.White : Theme.BrandDeep;
                    border = Color.Transparent;
                    break;
                case ButtonVariant.Ghost:
                    fill = _pressed ? Theme.SurfaceTint : (_hover ? Theme.SurfaceSoft : Color.Transparent);
                    text = Theme.InkSoft;
                    border = Color.Transparent;
                    break;
                case ButtonVariant.Dark:
                    fill = _pressed ? Theme.Navy : (_hover ? Theme.NavySoft : Theme.Navy);
                    text = Color.White;
                    border = fill;
                    break;
                case ButtonVariant.Danger:
                    fill = _pressed ? Theme.Red : (_hover ? Theme.Mix(Theme.Red, Color.White, 0.18) : Theme.RedSoft);
                    text = _pressed || _hover ? Color.White : Theme.Red;
                    border = Color.Transparent;
                    break;
                case ButtonVariant.Blue:
                    fill = _pressed || _hover ? Theme.Blue : Theme.BlueSoft;
                    text = _pressed || _hover ? Color.White : Theme.Blue;
                    border = Color.Transparent;
                    break;
                case ButtonVariant.Purple:
                    fill = _pressed || _hover ? Theme.Purple : Theme.PurpleSoft;
                    text = _pressed || _hover ? Color.White : Theme.Purple;
                    border = Color.Transparent;
                    break;
                case ButtonVariant.SuccessSoft:
                    fill = _pressed || _hover ? Theme.Green : Theme.GreenSoft;
                    text = _pressed || _hover ? Color.White : Theme.Green;
                    border = Color.Transparent;
                    break;
                case ButtonVariant.Success:
                    fill = _pressed ? Theme.Green : (_hover ? Theme.Mix(Theme.Green, Color.Black, 0.08) : Theme.Green);
                    text = Color.White;
                    border = fill;
                    break;
            }
        }
    }

    public sealed class IconButton : Control
    {
        private bool _hover;
        private bool _pressed;
        public IconKind Icon = IconKind.Close;
        public Color IconColor = Theme.InkSoft;
        public Color HoverBack = Theme.SurfaceTint;
        public float IconWeight = 1.8f;
        public bool Round = true;

        public IconButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Size = new Size(34, 34);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            if (_hover || _pressed)
            {
                Color back = _pressed ? Theme.Mix(HoverBack, Color.Black, 0.06) : HoverBack;
                using (SolidBrush brush = new SolidBrush(back)) g.FillEllipse(brush, 0, 0, Width - 1, Height - 1);
            }
            float pad = Math.Max(6f, Width * 0.24f);
            Theme.DrawIcon(g, Icon, new RectangleF(pad, pad, Width - pad * 2, Height - pad * 2), Enabled ? IconColor : Theme.MutedLight, IconWeight);
        }
    }

    /// <summary>Rounded text input with icon and placeholder support.</summary>
    public sealed class TextField : Control
    {
        private readonly TextBox _box;
        private bool _focused;
        private bool _hover;
        public IconKind? Icon;
        public bool ShowClear;
        public bool RightAlign;
        private bool _clearHover;
        private string _placeholder = "";

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        public TextField()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            _box = new TextBox();
            _box.BorderStyle = BorderStyle.None;
            _box.BackColor = Theme.Surface;
            _box.ForeColor = Theme.Ink;
            _box.Font = Theme.Font(10.5f);
            _box.TextChanged += delegate { OnTextChanged(EventArgs.Empty); Invalidate(); };
            _box.GotFocus += delegate { _focused = true; Invalidate(); };
            _box.LostFocus += delegate { _focused = false; Invalidate(); };
            _box.KeyDown += delegate(object sender, KeyEventArgs e) { OnKeyDown(e); };
            _box.KeyPress += delegate(object sender, KeyPressEventArgs e) { OnKeyPress(e); };
            _box.MouseEnter += delegate { _hover = true; Invalidate(); };
            _box.MouseLeave += delegate { _hover = false; Invalidate(); };
            _box.DoubleClick += delegate { _box.SelectAll(); };
            Controls.Add(_box);
            Height = 46;
        }

        public TextBox Inner { get { return _box; } }

        public override string Text
        {
            get { return _box.Text; }
            set { _box.Text = value; }
        }

        public string Placeholder
        {
            get { return _placeholder; }
            set
            {
                _placeholder = value ?? "";
                if (_box.IsHandleCreated) SendMessage(_box.Handle, 0x1501, new IntPtr(1), _placeholder);
                Invalidate();
            }
        }

        public bool ReadOnlyField
        {
            get { return _box.ReadOnly; }
            set { _box.ReadOnly = value; }
        }

        public new void Focus()
        {
            _box.Focus();
        }

        public void SelectAll()
        {
            _box.SelectAll();
        }

        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            if (_box != null && !_box.Focused) _box.Focus();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!string.IsNullOrEmpty(_placeholder)) SendMessage(_box.Handle, 0x1501, new IntPtr(1), _placeholder);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutInner();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            LayoutInner();
        }

        private void LayoutInner()
        {
            if (_box == null) return;
            int left = Icon.HasValue ? 42 : 14;
            int right = ShowClear ? 36 : 14;
            int boxHeight = _box.PreferredHeight;
            _box.SetBounds(left, Math.Max(0, (Height - boxHeight) / 2), Math.Max(10, Width - left - right), boxHeight);
            _box.TextAlign = RightAlign ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        }

        public void RefreshLayout()
        {
            LayoutInner();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _clearHover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool clear = ShowClear && e.X >= Width - 34 && e.X <= Width - 6 && e.Y >= 8 && e.Y <= Height - 8;
            if (clear != _clearHover) { _clearHover = clear; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            bool clear = ShowClear && e.X >= Width - 34 && e.X <= Width - 6 && e.Y >= 8 && e.Y <= Height - 8;
            if (clear)
            {
                Text = "";
                Focus();
                return;
            }
            Focus();
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            Color border = _focused ? Theme.Brand : (_hover ? Theme.LineStrong : Theme.Line);
            Color fill = Theme.Surface;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Theme.RoundRect(rect, 12f))
            {
                using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
                using (Pen pen = new Pen(border, _focused ? 1.6f : 1f)) g.DrawPath(pen, path);
            }
            if (Icon.HasValue)
            {
                RectangleF iconRect = new RectangleF(14, (Height - 18) / 2f, 18, 18);
                Theme.DrawIcon(g, Icon.Value, iconRect, _focused ? Theme.Brand : Theme.Muted, 1.7f);
            }
            if (ShowClear && (Text.Length > 0 || _clearHover))
            {
                RectangleF clearRect = new RectangleF(Width - 30, (Height - 18) / 2f, 18, 18);
                if (_clearHover)
                {
                    using (SolidBrush brush = new SolidBrush(Theme.SurfaceTint)) g.FillEllipse(brush, clearRect.X - 4, clearRect.Y - 4, 26, 26);
                }
                Theme.DrawIcon(g, IconKind.Close, clearRect, _clearHover ? Theme.Ink : Theme.Muted, 1.7f);
            }
        }
    }

    /// <summary>Category chip with a colored dot and optional count.</summary>
    public sealed class ChipButton : Control
    {
        private bool _hover;
        private bool _isActive;
        public Color DotColor = Theme.Brand;
        public int Count = -1;
        public float Radius = 18f;

        public bool IsActive
        {
            get { return _isActive; }
            set
            {
                if (_isActive == value) return;
                _isActive = value;
                Invalidate();
            }
        }

        public ChipButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = Theme.Font(9.5f);
            Height = 36;
            Cursor = Cursors.Hand;
        }

        public void UpdateWidth()
        {
            using (Graphics g = CreateGraphics())
            {
                int textWidth = (int)Math.Ceiling(g.MeasureString(Text, Font).Width);
                int extra = Count >= 0 ? 34 : 0;
                Width = 42 + textWidth + extra;
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            Color fill;
            Color text;
            if (IsActive)
            {
                fill = Theme.Brand;
                text = Color.White;
            }
            else if (_hover)
            {
                fill = Theme.Surface;
                text = Theme.Ink;
            }
            else
            {
                fill = Theme.SurfaceTint;
                text = Theme.InkSoft;
            }
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Theme.RoundRect(rect, Radius))
            using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
            if (!IsActive)
            {
                using (Pen pen = new Pen(_hover ? Theme.LineStrong : Theme.Line, 1f))
                using (GraphicsPath path = Theme.RoundRect(rect, Radius)) g.DrawPath(pen, path);
            }
            using (SolidBrush dot = new SolidBrush(IsActive ? Color.White : DotColor)) g.FillEllipse(dot, 13, Height / 2f - 4, 8, 8);
            string label = Text ?? "";
            float textX = 28;
            Theme.Text(g, label, Font, text, new RectangleF(textX, 0, Width - textX - (Count >= 0 ? 34 : 10), Height), StringAlignment.Near, StringAlignment.Center, false, true);
            if (Count >= 0)
            {
                string count = Count.ToString();
                SizeF size = g.MeasureString(count, Theme.Font(8.5f));
                RectangleF badge = new RectangleF(Width - size.Width - 18, Height / 2f - 10, size.Width + 12, 20);
                using (SolidBrush badgeBrush = new SolidBrush(IsActive ? Color.FromArgb(60, 255, 255, 255) : Theme.Surface))
                    Theme.FillRound(g, badgeBrush, badge, 10);
                Theme.Text(g, count, Theme.Font(8.5f), IsActive ? Color.White : Theme.Muted, badge, StringAlignment.Center, StringAlignment.Center, false, false);
            }
        }
    }

    /// <summary>Styled select field (rounded, with chevron) backed by a context menu.</summary>
    public sealed class DropdownField : Control
    {
        private readonly List<string> _items = new List<string>();
        private bool _hover;
        private ContextMenuStrip _menu;
        public int SelectedIndex = -1;
        public event EventHandler SelectionChanged;

        public DropdownField()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Height = 44;
            Cursor = Cursors.Hand;
        }

        public void SetItems(IEnumerable<string> items)
        {
            _items.Clear();
            foreach (string item in items) _items.Add(item);
            if (SelectedIndex < 0 || SelectedIndex >= _items.Count) SelectedIndex = _items.Count > 0 ? 0 : -1;
            Invalidate();
        }

        public string SelectedItem
        {
            get { return SelectedIndex >= 0 && SelectedIndex < _items.Count ? _items[SelectedIndex] : ""; }
        }

        public void SelectItem(string item)
        {
            int index = _items.IndexOf(item);
            if (index >= 0) { SelectedIndex = index; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (_items.Count == 0) return;
            if (_menu == null)
            {
                _menu = new ContextMenuStrip();
                _menu.BackColor = Theme.Surface;
                _menu.ForeColor = Theme.Ink;
                _menu.Font = Theme.Font(9.5f);
                _menu.ShowImageMargin = false;
                _menu.Padding = new Padding(4);
                _menu.Renderer = new ToolStripProfessionalRenderer(new MenuColors());
            }
            while (_menu.Items.Count > 0)
            {
                ToolStripItem old = _menu.Items[0];
                _menu.Items.RemoveAt(0);
                old.Dispose();
            }
            for (int i = 0; i < _items.Count; i++)
            {
                int index = i;
                ToolStripMenuItem item = new ToolStripMenuItem(_items[i]);
                item.Padding = new Padding(7, 3, 7, 3);
                if (i == SelectedIndex) item.Font = Theme.Bold(9.5f);
                item.Click += delegate
                {
                    SelectedIndex = index;
                    Invalidate();
                    if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
                };
                _menu.Items.Add(item);
            }
            _menu.Show(this, new Point(0, Height + 4), ToolStripDropDownDirection.BelowRight);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _menu != null)
            {
                _menu.Dispose();
                _menu = null;
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Theme.RoundRect(rect, 11f))
            {
                using (SolidBrush brush = new SolidBrush(Theme.Surface)) g.FillPath(brush, path);
                using (Pen pen = new Pen(_hover ? Theme.Brand : Theme.LineStrong, 1.2f)) g.DrawPath(pen, path);
            }
            string text = SelectedItem;
            if (text.Length == 0) text = "Select…";
            Theme.Text(g, text, Theme.Font(10f), Theme.Ink, new RectangleF(14, 0, Width - 44, Height), StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.DrawIcon(g, IconKind.ChevronDown, new RectangleF(Width - 30, Height / 2f - 8, 16, 16), Theme.Muted, 1.7f);
        }

        private sealed class MenuColors : ProfessionalColorTable
        {
            public override Color MenuItemSelected { get { return Theme.SurfaceTint; } }
            public override Color MenuItemSelectedGradientBegin { get { return Theme.SurfaceTint; } }
            public override Color MenuItemSelectedGradientEnd { get { return Theme.SurfaceTint; } }
            public override Color MenuItemBorder { get { return Theme.BrandSoft; } }
            public override Color MenuBorder { get { return Theme.LineStrong; } }
        }
    }

    /// <summary>Panel with rounded white card styling.</summary>
    public class CardPanel : Panel
    {
        public float Radius = 14f;
        public Color Fill = Theme.Surface;
        public Color BorderColor = Theme.Line;
        public bool DrawShadow;
        public int ShadowSpread = 4;
        public int ShadowAlpha = 20;

        public CardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            if (DrawShadow) Theme.Shadow(g, new RectangleF(2, 3, Width - 4, Height - 6), Radius, ShadowSpread, ShadowAlpha);
            using (GraphicsPath path = Theme.RoundRect(rect, Radius))
            {
                using (SolidBrush brush = new SolidBrush(Fill)) g.FillPath(brush, path);
                using (Pen pen = new Pen(BorderColor, 1f)) g.DrawPath(pen, path);
            }
        }
    }

    /// <summary>Small on/off switch used in settings.</summary>
    public sealed class ToggleSwitch : Control
    {
        public bool Checked;
        private bool _hover;
        public event EventHandler CheckedChanged;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(44, 24);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            Invalidate();
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Color fill = Checked ? Theme.Brand : (_hover ? Theme.LineStrong : Theme.Line);
            using (GraphicsPath path = Theme.RoundRect(rect, Height / 2f))
            using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
            float knob = Height - 6f;
            float x = Checked ? Width - knob - 3f : 3f;
            using (SolidBrush knobBrush = new SolidBrush(Color.White)) g.FillEllipse(knobBrush, x, 3f, knob, knob);
        }
    }

    public enum ToastKind { Info, Success, Error }

    public sealed class ToastBanner : Control
    {
        private string _message = "";
        private ToastKind _kind = ToastKind.Info;
        private readonly Timer _timer;

        public ToastBanner()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Visible = false;
            _timer = new Timer();
            _timer.Interval = 2800;
            _timer.Tick += delegate { _timer.Stop(); Visible = false; };
        }

        public void Show(Control host, string message, ToastKind kind)
        {
            if (host == null) return;
            Parent = host;
            _message = message ?? "";
            _kind = kind;
            Visible = true;
            BringToFront();
            using (Graphics g = CreateGraphics())
            {
                int width = (int)Math.Ceiling(g.MeasureString(_message, Theme.Bold(10f)).Width) + 72;
                Width = Math.Min(Math.Max(240, width), host.Width - 60);
                Height = 48;
                Left = Math.Max(16, (host.Width - Width) / 2);
                Top = host.Height - Height - 26;
            }
            Invalidate();
            _timer.Stop();
            _timer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Color accent = _kind == ToastKind.Error ? Theme.Red : (_kind == ToastKind.Success ? Theme.Green : Theme.Blue);
            using (GraphicsPath path = Theme.RoundRect(rect, 12f))
            {
                using (SolidBrush brush = new SolidBrush(Theme.Navy)) g.FillPath(brush, path);
            }
            using (SolidBrush accentBrush = new SolidBrush(accent)) g.FillEllipse(accentBrush, 12, Height / 2f - 11, 22, 22);
            IconKind icon = _kind == ToastKind.Error ? IconKind.Alert : (_kind == ToastKind.Success ? IconKind.Check : IconKind.Info);
            Theme.DrawIcon(g, icon, new RectangleF(16, Height / 2f - 7, 14, 14), Color.White, 1.8f);
            Theme.Text(g, _message, Theme.Bold(9.5f), Color.White, new RectangleF(46, 0, Width - 56, Height), StringAlignment.Near, StringAlignment.Center, false, true);
        }
    }

    /// <summary>Dim layer shown behind modal dialogs.</summary>
    public sealed class OverlayForm : Form
    {
        public OverlayForm(Form owner)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            Opacity = 0.34;
            TopMost = true;
            Bounds = owner.RectangleToScreen(owner.ClientRectangle);
        }
    }

    public static class ModalHost
    {
        public static DialogResult Show(Form owner, Form dialog)
        {
            using (OverlayForm overlay = new OverlayForm(owner))
            {
                overlay.Show(owner);
                overlay.BringToFront();
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.TopMost = true;
                try
                {
                    return dialog.ShowDialog(overlay);
                }
                finally
                {
                    dialog.TopMost = false;
                    overlay.Hide();
                }
            }
        }
    }

    /// <summary>Shared chrome for app dialogs: header, body, footer.</summary>
    public class ModalForm : Form
    {
        protected Panel Header;
        protected Panel Body;
        protected Panel Footer;
        protected IconButton CloseButton;
        private readonly string _title;
        private readonly string _subtitle;
        private Point _dragStart;
        private bool _dragging;
        protected bool ConfirmOnCancel;
        protected string CancelConfirmMessage = "Discard changes?";
        private bool _cancelConfirmed;

        public ModalForm(string title, string subtitle, int width, int height)
        {
            _title = title ?? "";
            _subtitle = subtitle ?? "";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            ClientSize = new Size(width, height);
            BackColor = Theme.Surface;
            Text = title;
            Font = Theme.Font(10f);
            DoubleBuffered = true;
            KeyPreview = true;

            Header = new Panel();
            Header.BackColor = Theme.Surface;
            Header.MouseDown += HeaderMouseDown;
            Header.MouseMove += HeaderMouseMove;
            Header.MouseUp += delegate { _dragging = false; };
            Header.Paint += delegate(object sender, PaintEventArgs e) { PaintHeader(e.Graphics); };

            Body = new Panel();
            Body.BackColor = Theme.Surface;

            Footer = new Panel();
            Footer.BackColor = Theme.SurfaceSoft;
            Footer.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.Line, 1f)) e.Graphics.DrawLine(pen, 0, 0.5f, Footer.Width, 0.5f);
            };

            CloseButton = new IconButton();
            CloseButton.Icon = IconKind.Close;
            CloseButton.Size = new Size(34, 34);
            CloseButton.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Header.Controls.Add(CloseButton);
            Controls.Add(Header);
            Controls.Add(Body);
            Controls.Add(Footer);
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            };
            OnResize(EventArgs.Empty);
        }

        protected bool ConfirmDiscard(string message)
        {
            return MessageBox.Show(this, message, "Discard changes?",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        protected void RequestCancel(string message)
        {
            if (!ConfirmDiscard(message)) return;
            _cancelConfirmed = true;
            DialogResult = DialogResult.Cancel;
            Close();
        }

        protected void CloseWithoutCancelConfirm()
        {
            _cancelConfirmed = true;
            DialogResult = DialogResult.Cancel;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (ConfirmOnCancel && !_cancelConfirmed && DialogResult != DialogResult.OK &&
                e.CloseReason == CloseReason.UserClosing)
            {
                if (!ConfirmDiscard(CancelConfirmMessage))
                {
                    e.Cancel = true;
                    DialogResult = DialogResult.None;
                    return;
                }
                _cancelConfirmed = true;
            }
            base.OnFormClosing(e);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Header == null || Footer == null || Body == null || CloseButton == null) return;
            int headerHeight = 84;
            int footerHeight = 78;
            Header.SetBounds(0, 0, ClientSize.Width, headerHeight);
            Footer.SetBounds(0, ClientSize.Height - footerHeight, ClientSize.Width, footerHeight);
            Body.SetBounds(0, headerHeight, ClientSize.Width, ClientSize.Height - headerHeight - footerHeight);
            CloseButton.Location = new Point(ClientSize.Width - 48, 18);
            UpdateRegion();
        }

        private void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            using (GraphicsPath path = Theme.RoundRect(new RectangleF(0, 0, Width, Height), 16f))
            {
                Region previous = Region;
                Region = new Region(path);
                if (previous != null) previous.Dispose();
            }
        }

        protected void PaintHeader(Graphics g)
        {
            Theme.SetQuality(g);
            Theme.Text(g, _title, Theme.Bold(15f), Theme.Ink, new RectangleF(26, 20, Header.Width - 90, 26), StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.Text(g, _subtitle, Theme.Font(9.5f), Theme.Muted, new RectangleF(26, 46, Header.Width - 90, 22), StringAlignment.Near, StringAlignment.Center, false, true);
            using (Pen pen = new Pen(Theme.Line, 1f)) g.DrawLine(pen, 26, Header.Height - 1, Header.Width - 26, Header.Height - 1);
        }

        private void HeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            _dragging = true;
            _dragStart = e.Location;
        }

        private void HeaderMouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            Point screen = Header.PointToScreen(e.Location);
            Point formPoint = PointToScreen(_dragStart);
            Location = new Point(screen.X - _dragStart.X, screen.Y - _dragStart.Y);
        }

        protected FlatButton AddFooterButton(string text, ButtonVariant variant, int width, EventHandler click, IconKind? icon)
        {
            FlatButton button = new FlatButton();
            button.Text = text;
            button.Variant = variant;
            button.Icon = icon;
            button.Size = new Size(width, 44);
            if (click != null) button.Click += click;
            Footer.Controls.Add(button);
            RelayoutFooter();
            return button;
        }

        protected Panel AddFooterLeft(Control control, int width)
        {
            control.Width = width;
            Footer.Controls.Add(control);
            RelayoutFooter();
            return Footer;
        }

        protected void RelayoutFooter()
        {
            int x = Footer.Width - 26;
            for (int i = Footer.Controls.Count - 1; i >= 0; i--)
            {
                Control control = Footer.Controls[i];
                if (!(control is FlatButton)) continue;
                x -= control.Width;
                control.Location = new Point(x, (Footer.Height - control.Height) / 2);
                x -= 10;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RelayoutFooter();
        }
    }
}
