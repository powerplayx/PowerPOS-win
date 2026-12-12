using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerPosWin
{
    public sealed class ProductCard : Control
    {
        public Product Product;
        public int Tier = 1;
        public bool AllowNegativeStock;
        public string CurrencySymbol = "฿";
        public Image Photo;
        public event EventHandler AddRequested;
        public event EventHandler BarcodeRequested;
        public event EventHandler EditRequested;
        public bool CanEdit;

        private bool _hover;
        private bool _pressed;
        private RectangleF _barcodeRect;
        private RectangleF _editRect;
        private RectangleF _imageRect;
        private RectangleF _plusRect;

        public ProductCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Size = new Size(210, 262);
        }

        public double Price
        {
            get { return Product == null ? 0d : Product.PriceForTier(Tier); }
        }

        public bool IsOutOfStock
        {
            get { return Product != null && Product.Qty <= 0d && !AllowNegativeStock; }
        }

        public bool IsLowStock
        {
            get { return Product != null && Product.Qty > 0d && Product.Qty <= Product.LowStockLevel; }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (CanEdit && _editRect.Contains(e.Location)) return;
            if (!IsOutOfStock && AddRequested != null && _imageRect.Contains(e.Location) &&
                !_barcodeRect.Contains(e.Location) && !_plusRect.Contains(e.Location))
                AddRequested(this, EventArgs.Empty);
            base.OnMouseDoubleClick(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && CanEdit && _editRect.Contains(e.Location))
            {
                if (EditRequested != null) EditRequested(this, EventArgs.Empty);
                return;
            }
            if (e.Button == MouseButtons.Left && _barcodeRect.Contains(e.Location) && BarcodeRequested != null)
            {
                BarcodeRequested(this, EventArgs.Empty);
                return;
            }
            if (e.Button == MouseButtons.Left && !IsOutOfStock && _plusRect.Contains(e.Location) && AddRequested != null)
            {
                AddRequested(this, EventArgs.Empty);
                return;
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            if (Product == null) return;

            RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 2f);
            bool isOut = IsOutOfStock;
            if (_hover && !isOut) Theme.Shadow(g, new RectangleF(3, 4, Width - 6, Height - 8), 14f, 5, 26);
            using (GraphicsPath path = Theme.RoundRect(card, 14f))
            {
                using (SolidBrush brush = new SolidBrush(isOut ? Theme.SurfaceSoft : Theme.Surface)) g.FillPath(brush, path);
                Color border = _hover && !isOut ? Theme.Brand : Theme.Line;
                using (Pen pen = new Pen(border, _hover && !isOut ? 1.4f : 1f)) g.DrawPath(pen, path);
            }

            float imageHeight = Math.Min(120f, Height * 0.46f);
            RectangleF imageRect = new RectangleF(8, 8, Width - 16, imageHeight);
            _imageRect = imageRect;
            using (GraphicsPath clip = Theme.RoundRect(imageRect, 10f))
            {
                if (Photo != null)
                {
                    g.SetClip(clip);
                    float scale = Math.Min(imageRect.Width / Photo.Width, imageRect.Height / Photo.Height);
                    float drawWidth = Photo.Width * scale;
                    float drawHeight = Photo.Height * scale;
                    g.DrawImage(Photo, imageRect.X + (imageRect.Width - drawWidth) / 2f, imageRect.Y + (imageRect.Height - drawHeight) / 2f, drawWidth, drawHeight);
                    g.ResetClip();
                }
                else
                {
                    using (LinearGradientBrush fill = new LinearGradientBrush(imageRect, Theme.SurfaceTint, Theme.BgDeep, 45f)) g.FillPath(fill, clip);
                    Theme.DrawIcon(g, IconKind.Package, new RectangleF(imageRect.X + imageRect.Width / 2f - 20, imageRect.Y + imageRect.Height / 2f - 20, 40, 40), Theme.MutedLight, 1.4f);
                }
                if (isOut)
                {
                    using (SolidBrush dim = new SolidBrush(Color.FromArgb(150, 251, 250, 247))) g.FillPath(dim, clip);
                }
            }

            DrawStockBadge(g, imageRect);

            if (!isOut)
            {
                float size = _hover ? 32f : 30f;
                RectangleF plusRect = new RectangleF(imageRect.Right - size - 8, imageRect.Bottom - size - 8, size, size);
                _plusRect = plusRect;
                if (_hover) Theme.Shadow(g, new RectangleF(plusRect.X + 1, plusRect.Y + 2, plusRect.Width, plusRect.Height), size / 2f, 3, 30);
                using (SolidBrush brush = new SolidBrush(_pressed ? Theme.BrandDeep : Theme.Brand)) g.FillEllipse(brush, plusRect);
                Theme.DrawIcon(g, IconKind.Plus, new RectangleF(plusRect.X + 8, plusRect.Y + 8, size - 16, size - 16), Color.White, 2.2f);
            }

            if (_hover && CanEdit)
            {
                float editSize = 26f;
                _editRect = new RectangleF(imageRect.Right - editSize - 8, imageRect.Top + 8, editSize, editSize);
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(235, 255, 255, 255))) g.FillEllipse(brush, _editRect);
                using (Pen pen = new Pen(Theme.LineStrong, 1f)) g.DrawEllipse(pen, _editRect);
                Theme.DrawIcon(g, IconKind.Edit, new RectangleF(_editRect.X + 5, _editRect.Y + 5, editSize - 10, editSize - 10), Theme.InkSoft, 1.7f);
            }

            float textLeft = 12f;
            float textWidth = Width - 24f;
            float nameTop = imageRect.Bottom + 12f;
            using (StringFormat format = new StringFormat())
            {
                format.Trimming = StringTrimming.EllipsisWord;
                format.FormatFlags = 0;
                using (SolidBrush brush = new SolidBrush(isOut ? Theme.Muted : Theme.Ink))
                    g.DrawString(Product.Description, Theme.Bold(10f), brush, new RectangleF(textLeft, nameTop, textWidth, 38), format);
            }

            float priceTop = nameTop + 40;
            string priceText = Money.Format(Price, CurrencySymbol);
            Theme.Text(g, priceText, Theme.Bold(12.5f), isOut ? Theme.Muted : Theme.Brand, new RectangleF(textLeft, priceTop, textWidth, 22), StringAlignment.Near, StringAlignment.Center, false, true);
            if (!string.IsNullOrEmpty(Product.Unit))
            {
                float priceWidth = g.MeasureString(priceText, Theme.Bold(12.5f)).Width;
                Theme.Text(g, "/ " + Product.Unit, Theme.Font(8.5f), Theme.Muted, new RectangleF(textLeft + priceWidth + 4, priceTop, textWidth - priceWidth - 4, 22), StringAlignment.Near, StringAlignment.Center, false, true);
            }

            float barcodeTop = Height - 54f;
            _barcodeRect = new RectangleF(8, barcodeTop, Width - 16, 46);
            using (GraphicsPath barcodeBack = Theme.RoundRect(_barcodeRect, 8f))
            using (SolidBrush backBrush = new SolidBrush(Theme.SurfaceSoft)) g.FillPath(backBrush, barcodeBack);
            Theme.DrawIcon(g, IconKind.Barcode, new RectangleF(_barcodeRect.Right - 24, _barcodeRect.Y + 4, 14, 14), Theme.MutedLight, 1.3f);
            if (!string.IsNullOrEmpty(Product.Barcode))
            {
                Barcode128.Draw(g, Product.Barcode, new RectangleF(_barcodeRect.X + 8, _barcodeRect.Y + 6, _barcodeRect.Width - 42, 24), Theme.Alpha(Theme.Ink, 190));
                Theme.Text(g, Product.Barcode, Theme.Font(7.5f), Theme.Muted, new RectangleF(_barcodeRect.X + 8, _barcodeRect.Y + 31, _barcodeRect.Width - 16, 14), StringAlignment.Center, StringAlignment.Center, false, true);
            }
        }

        private void DrawStockBadge(Graphics g, RectangleF imageRect)
        {
            if (Product == null) return;
            string label;
            Color back;
            Color text;
            if (IsOutOfStock)
            {
                label = "Out of stock";
                back = Theme.RedSoft;
                text = Theme.Red;
            }
            else if (Product.Qty <= 0d)
            {
                label = Quantity.WithUnit(Product.Qty, Product.Unit);
                back = Theme.RedSoft;
                text = Theme.Red;
            }
            else if (IsLowStock)
            {
                label = Quantity.Format(Product.Qty) + " left";
                back = Theme.AmberSoft;
                text = Theme.Amber;
            }
            else
            {
                label = Quantity.WithUnit(Product.Qty, Product.Unit);
                back = Color.FromArgb(238, 255, 255, 255);
                text = Theme.InkSoft;
            }

            SizeF size = g.MeasureString(label, Theme.Bold(8f));
            RectangleF badge = new RectangleF(imageRect.X + 8, imageRect.Y + 8, size.Width + 16, 22);
            using (SolidBrush brush = new SolidBrush(back)) Theme.FillRound(g, brush, badge, 11f);
            Theme.Text(g, label, Theme.Bold(8f), text, badge, StringAlignment.Center, StringAlignment.Center, false, true);
        }

        public void SetPhoto(Image image)
        {
            Photo = image;
            Invalidate();
        }
    }
}
