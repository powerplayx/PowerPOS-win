using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerPosWin
{
    public sealed class QuantityEventArgs : EventArgs
    {
        public double Quantity;
        public QuantityEventArgs(double quantity) { Quantity = quantity; }
    }

    public sealed class CartRow : Control
    {
        public CartLine Line;
        public string CurrencySymbol = "฿";
        public bool CanDeleteLocked = true;
        public bool CanDelete = true;
        public Image Photo;
        public event EventHandler RemoveRequested;
        public event EventHandler<QuantityEventArgs> QuantityChanged;

        private readonly TextBox _qtyBox;
        private bool _hover;
        private bool _suppress;
        private bool _hoverMinus;
        private bool _hoverPlus;
        private bool _hoverRemove;
        private RectangleF _minusRect;
        private RectangleF _plusRect;
        private RectangleF _removeRect;

        public CartRow()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 94;
            Font = Theme.Font(9.5f);
            _qtyBox = new TextBox();
            _qtyBox.BorderStyle = BorderStyle.FixedSingle;
            _qtyBox.TextAlign = HorizontalAlignment.Center;
            _qtyBox.Font = Theme.Bold(9.5f);
            _qtyBox.BackColor = Theme.SurfaceSoft;
            _qtyBox.ForeColor = Theme.Ink;
            _qtyBox.AccessibleName = "Quantity";
            _qtyBox.KeyDown += QtyBoxKeyDown;
            _qtyBox.GotFocus += delegate { _qtyBox.SelectAll(); };
            _qtyBox.LostFocus += delegate { CommitQty(); };
            _qtyBox.Visible = false;
            Controls.Add(_qtyBox);
        }

        public void Sync()
        {
            if (Line == null) return;
            _suppress = true;
            bool locked = Line.Locked;
            _qtyBox.Visible = !locked;
            if (!locked)
            {
                _qtyBox.Text = Quantity.Format(Line.Qty);
                _qtyBox.SetBounds(97, 56, 36, 22);
            }
            _suppress = false;
            Invalidate();
        }

        private void QtyBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                CommitQty();
                Parent.Focus();
            }
            else if (e.KeyCode == Keys.Escape)
            {
                _qtyBox.Text = Quantity.Format(Line.Qty);
                Parent.Focus();
            }
        }

        private void CommitQty()
        {
            if (Line == null || Line.Locked || _suppress) return;
            double value;
            string text = _qtyBox.Text.Trim();
            if (!double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value) || value <= 0d)
            {
                _qtyBox.Text = Quantity.Format(Line.Qty);
                return;
            }
            if (Math.Abs(value - Line.Qty) < 0.0005) return;
            if (QuantityChanged != null) QuantityChanged(this, new QuantityEventArgs(value));
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false; _hoverMinus = false; _hoverPlus = false; _hoverRemove = false;
            Invalidate(); base.OnMouseLeave(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool minus = _minusRect.Contains(e.Location) && Line != null && !Line.Locked;
            bool plus = _plusRect.Contains(e.Location) && Line != null && !Line.Locked;
            bool remove = CanDelete && _removeRect.Contains(e.Location);
            if (minus != _hoverMinus || plus != _hoverPlus || remove != _hoverRemove)
            {
                _hoverMinus = minus;
                _hoverPlus = plus;
                _hoverRemove = remove;
                Cursor = minus || plus || remove ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Line == null) return;
            if (CanDelete && _removeRect.Contains(e.Location))
            {
                if (!Line.Locked || CanDeleteLocked)
                {
                    if (RemoveRequested != null) RemoveRequested(this, EventArgs.Empty);
                }
                return;
            }
            if (!Line.Locked && _minusRect.Contains(e.Location))
            {
                double next = Line.Qty - 1d;
                if (next <= 0d)
                {
                    if (RemoveRequested != null) RemoveRequested(this, EventArgs.Empty);
                }
                else if (QuantityChanged != null) QuantityChanged(this, new QuantityEventArgs(next));
                return;
            }
            if (!Line.Locked && _plusRect.Contains(e.Location))
            {
                if (QuantityChanged != null) QuantityChanged(this, new QuantityEventArgs(Line.Qty + 1d));
                return;
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            if (Line == null) return;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 2f);
            if (_hover)
            {
                using (GraphicsPath path = Theme.RoundRect(rect, 11f))
                using (SolidBrush brush = new SolidBrush(Line.Locked ? Theme.BrandFaint : Theme.SurfaceSoft)) g.FillPath(brush, path);
            }
            if (Line.Locked)
            {
                using (Pen pen = new Pen(Theme.BrandSoft, 2.4f)) g.DrawLine(pen, 2, 12, 2, Height - 12);
            }

            RectangleF thumbRect = new RectangleF(10, 12, 46, 46);
            using (GraphicsPath thumbClip = Theme.RoundRect(thumbRect, 9f))
            {
                if (Photo != null)
                {
                    g.SetClip(thumbClip);
                    float scale = Math.Min(thumbRect.Width / Photo.Width, thumbRect.Height / Photo.Height);
                    float w = Photo.Width * scale;
                    float h = Photo.Height * scale;
                    g.DrawImage(Photo, thumbRect.X + (thumbRect.Width - w) / 2f, thumbRect.Y + (thumbRect.Height - h) / 2f, w, h);
                    g.ResetClip();
                }
                else
                {
                    using (SolidBrush back = new SolidBrush(Theme.SurfaceTint)) g.FillPath(back, thumbClip);
                    Theme.DrawIcon(g, IconKind.Package, new RectangleF(thumbRect.X + 13, thumbRect.Y + 13, 20, 20), Theme.MutedLight, 1.3f);
                }
            }

            float nameLeft = 66;
            float nameWidth = Width - nameLeft - 34;
            Theme.Text(g, Line.Name, Theme.Bold(9.5f), Theme.Ink, new RectangleF(nameLeft, 10, nameWidth, 20), StringAlignment.Near, StringAlignment.Center, false, true);
            string unitPrice = Money.Format(Line.Price, CurrencySymbol) + (string.IsNullOrEmpty(Line.Unit) ? "" : " / " + Line.Unit);
            Theme.Text(g, unitPrice, Theme.Font(8.5f), Theme.Muted, new RectangleF(nameLeft, 29, nameWidth, 18), StringAlignment.Near, StringAlignment.Center, false, true);

            if (Line.Locked)
            {
                Theme.DrawIcon(g, IconKind.Clock, new RectangleF(nameLeft, 50, 12, 12), Theme.Brand, 1.4f);
                Theme.Text(g, "Ordered " + Line.OrderedAt.ToString("HH:mm"), Theme.Font(8.5f), Theme.BrandDeep, new RectangleF(nameLeft + 17, 47, nameWidth, 18), StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, "×" + Quantity.Format(Line.Qty), Theme.Bold(9.5f), Theme.InkSoft, new RectangleF(nameLeft + 17, 64, nameWidth, 18), StringAlignment.Near, StringAlignment.Center, false, true);
            }
            else
            {
                RectangleF stepper = new RectangleF(nameLeft, 52, 98, 30);
                using (GraphicsPath path = Theme.RoundRect(stepper, 8f))
                using (SolidBrush brush = new SolidBrush(Theme.Surface)) g.FillPath(brush, path);
                using (Pen pen = new Pen(Theme.Line, 1f)) Theme.DrawRound(g, pen, stepper, 8f);
                _minusRect = new RectangleF(stepper.X, stepper.Y, 31, stepper.Height);
                _plusRect = new RectangleF(stepper.Right - 31, stepper.Y, 31, stepper.Height);
                if (_hoverMinus) DrawStepperHover(g, _minusRect, true);
                if (_hoverPlus) DrawStepperHover(g, _plusRect, false);
                Theme.DrawIcon(g, IconKind.Minus, new RectangleF(_minusRect.X + 8, _minusRect.Y + 8, 14, 14), Theme.InkSoft, 1.8f);
                Theme.DrawIcon(g, IconKind.Plus, new RectangleF(_plusRect.X + 9, _plusRect.Y + 8, 14, 14), Theme.Brand, 1.9f);
            }

            _removeRect = new RectangleF(Width - 32, 10, 22, 22);
            if (_hoverRemove)
            {
                using (SolidBrush brush = new SolidBrush(Theme.RedSoft)) g.FillEllipse(brush, _removeRect.X, _removeRect.Y, 22, 22);
            }
            if (CanDelete && (!Line.Locked || CanDeleteLocked))
            {
                Theme.DrawIcon(g, IconKind.Close, new RectangleF(_removeRect.X + 4, _removeRect.Y + 4, 14, 14), _hoverRemove ? Theme.Red : Theme.Muted, 1.6f);
            }

            Theme.Text(g, Money.Format(Line.LineTotal, CurrencySymbol), Theme.Bold(10f), Theme.Ink, new RectangleF(Width - 150, 58, 108, 22), StringAlignment.Far, StringAlignment.Center, false, true);
        }

        private void DrawStepperHover(Graphics g, RectangleF zone, bool left)
        {
            RectangleF rounded = new RectangleF(zone.X + 1, zone.Y + 1, zone.Width - 2, zone.Height - 2);
            using (GraphicsPath path = Theme.RoundRect(rounded, 7f))
            using (SolidBrush brush = new SolidBrush(Theme.SurfaceTint)) g.FillPath(brush, path);
        }
    }
}
