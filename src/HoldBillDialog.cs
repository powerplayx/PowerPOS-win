using System;
using System.Drawing;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>Asks for the short note that is stored with a held bill.</summary>
    public sealed class HoldBillDialog : ModalForm
    {
        private readonly TextField _note;
        private readonly Label _counter;
        private readonly Label _summary;
        private readonly Label _caption;
        private readonly Label _help;
        public string Note { get; private set; }

        public HoldBillDialog(string initialNote, int lineCount, double total, string currency)
            : base("Hold this bill", "Add a short note so you can find the right order when the customer returns.", 500, 392)
        {
            ConfirmOnCancel = true;
            CancelConfirmMessage = "Discard this held-order note?";
            Note = "";

            _summary = new Label();
            _summary.AutoSize = false;
            _summary.BackColor = Color.Transparent;
            _summary.ForeColor = Theme.InkSoft;
            _summary.Font = Theme.Bold(9.5f);
            _summary.TextAlign = ContentAlignment.MiddleLeft;
            _summary.Text = lineCount + " line" + (lineCount == 1 ? "" : "s") + "  ·  " + Money.Format(total, currency);
            Body.Controls.Add(_summary);

            _caption = new Label();
            _caption.AutoSize = false;
            _caption.BackColor = Color.Transparent;
            _caption.ForeColor = Theme.Ink;
            _caption.Font = Theme.Bold(9.5f);
            _caption.TextAlign = ContentAlignment.MiddleLeft;
            _caption.Text = "Short note  (optional)";
            Body.Controls.Add(_caption);

            _note = new TextField();
            _note.Icon = IconKind.Tag;
            _note.Placeholder = "Table 5 · John · red car…";
            _note.Height = 46;
            _note.Inner.MaxLength = 80;
            _note.Text = initialNote ?? "";
            _note.Inner.TextChanged += delegate { UpdateCounter(); };
            _note.Inner.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    Accept();
                }
            };
            Body.Controls.Add(_note);

            _counter = new Label();
            _counter.AutoSize = false;
            _counter.BackColor = Color.Transparent;
            _counter.ForeColor = Theme.Muted;
            _counter.Font = Theme.Font(8.5f);
            _counter.TextAlign = ContentAlignment.MiddleRight;
            Body.Controls.Add(_counter);

            _help = new Label();
            _help.AutoSize = false;
            _help.BackColor = Color.Transparent;
            _help.ForeColor = Theme.Muted;
            _help.Font = Theme.Font(8.8f);
            _help.TextAlign = ContentAlignment.TopLeft;
            _help.Text = "The note appears on the pending filmstrip and bill list. Examples: table number, customer name or a quick reminder.";
            Body.Controls.Add(_help);

            Body.Resize += delegate { LayoutBody(); };

            AddFooterButton("Cancel", ButtonVariant.Danger, 96, delegate { RequestCancel("Discard this held-order note?"); }, null);
            AddFooterButton("Order more", ButtonVariant.Blue, 118, delegate { CloseWithoutCancelConfirm(); }, IconKind.Plus);
            AddFooterButton("Hold bill", ButtonVariant.Blue, 140, delegate { Accept(); }, IconKind.Clock);
            Shown += delegate
            {
                LayoutBody();
                _note.Focus();
                _note.SelectAll();
            };
            UpdateCounter();
        }

        private void LayoutBody()
        {
            int width = Body.Width - 52;
            _summary.SetBounds(26, 6, width, 20);
            _caption.SetBounds(26, 36, width, 18);
            _note.SetBounds(26, 56, width, 46);
            _counter.SetBounds(Body.Width - 26 - 80, 104, 80, 18);
            _help.SetBounds(26, 124, width, 44);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_note != null) LayoutBody();
        }

        private void UpdateCounter()
        {
            if (_counter == null) return;
            _counter.Text = _note.Text.Length + " / 80";
            _counter.ForeColor = _note.Text.Length >= 80 ? Theme.Amber : Theme.Muted;
        }

        private void Accept()
        {
            Note = _note.Text.Trim();
            if (Note.Length > 80) Note = Note.Substring(0, 80);
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    /// <summary>
    /// Large, scannable product code for handheld scanners. The code can be shown
    /// as Code 128 bars or as a QR code, and the choice is remembered.
    /// </summary>
    public sealed class BarcodeDialog : ModalForm
    {
        private readonly BarcodePreview _preview;
        private readonly ChipButton _barcodeChip;
        private readonly ChipButton _qrChip;

        public BarcodeDialog(Product product)
            : base("Scan product code", "Show the product code as Code 128 bars or as a QR code.", 500, 450)
        {
            _preview = new BarcodePreview();
            _preview.Product = product;
            _preview.ShowQr = ScanDisplay.ShowQr;
            Body.Controls.Add(_preview);

            _barcodeChip = new ChipButton();
            _barcodeChip.Text = "Barcode";
            _barcodeChip.AccessibleName = "Show Code 128 barcode";
            _barcodeChip.DotColor = Theme.Brand;
            _barcodeChip.Width = 112;
            _barcodeChip.Height = 34;
            _barcodeChip.IsActive = !ScanDisplay.ShowQr;
            _barcodeChip.Click += delegate { SelectMode(false); };
            Body.Controls.Add(_barcodeChip);

            _qrChip = new ChipButton();
            _qrChip.Text = "QR code";
            _qrChip.AccessibleName = "Show QR code";
            _qrChip.DotColor = Theme.Purple;
            _qrChip.Width = 112;
            _qrChip.Height = 34;
            _qrChip.IsActive = ScanDisplay.ShowQr;
            _qrChip.Click += delegate { SelectMode(true); };
            Body.Controls.Add(_qrChip);

            AddFooterButton("Done", ButtonVariant.SuccessSoft, 120, delegate { DialogResult = DialogResult.OK; Close(); }, IconKind.Check);
            Body.Resize += delegate { LayoutBody(); };
            Shown += delegate { LayoutBody(); };
        }

        private void SelectMode(bool showQr)
        {
            ScanDisplay.ShowQr = showQr;
            _preview.ShowQr = showQr;
            _barcodeChip.IsActive = !showQr;
            _qrChip.IsActive = showQr;
        }

        private void LayoutBody()
        {
            _barcodeChip.SetBounds(26, 4, 112, 34);
            _qrChip.SetBounds(146, 4, 112, 34);
            _preview.SetBounds(26, 44, Body.Width - 52, Body.Height - 56);
        }

        private sealed class BarcodePreview : Control
        {
            public Product Product;
            private bool _showQr;
            private Bitmap _qr;

            public BarcodePreview()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }

            public bool ShowQr
            {
                get { return _showQr; }
                set
                {
                    if (_showQr == value) return;
                    _showQr = value;
                    DisposeQr();
                    Invalidate();
                }
            }

            private Bitmap Qr()
            {
                if (_qr != null) return _qr;
                if (Product == null) return null;
                _qr = PromptPay.CreateQrFitted(Product.Barcode, 168);
                return _qr;
            }

            private void DisposeQr()
            {
                if (_qr != null)
                {
                    _qr.Dispose();
                    _qr = null;
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeQr();
                base.Dispose(disposing);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Product == null) return;
                Graphics g = e.Graphics;
                Theme.SetQuality(g);
                RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (System.Drawing.Drawing2D.GraphicsPath path = Theme.RoundRect(card, 14f))
                {
                    using (SolidBrush brush = new SolidBrush(Theme.Surface)) g.FillPath(brush, path);
                    using (Pen pen = new Pen(Theme.Line, 1f)) g.DrawPath(pen, path);
                }
                Theme.Text(g, Product.Description, Theme.Bold(10.5f), Theme.Ink, new RectangleF(16, 8, Width - 32, 20), StringAlignment.Near, StringAlignment.Center, false, true);

                if (string.IsNullOrEmpty(Product.Barcode))
                {
                    Theme.Text(g, "This product has no barcode to display.", Theme.Font(10f), Theme.Muted,
                        new RectangleF(16, 60, Width - 32, 24), StringAlignment.Center, StringAlignment.Center, false, true);
                    return;
                }

                if (_showQr) DrawQr(g);
                else DrawBars(g);
            }

            private void DrawBars(Graphics g)
            {
                Barcode128.Draw(g, Product.Barcode, new RectangleF(30, 36, Width - 60, 104), Theme.Ink);
                Theme.Text(g, Product.Barcode, Theme.Bold(12f), Theme.InkSoft, new RectangleF(16, 148, Width - 32, 22), StringAlignment.Center, StringAlignment.Center, false, false);
                Theme.Text(g, "Code 128  ·  hold the scanner 10–20 cm from the screen and aim at the bars.", Theme.Font(8.5f), Theme.Muted, new RectangleF(16, 176, Width - 32, 18), StringAlignment.Center, StringAlignment.Center, false, true);
            }

            private void DrawQr(Graphics g)
            {
                Bitmap qr = Qr();
                float size = Math.Min(Math.Min(Width - 80f, Height - 96f), 168f);
                if (size < 60f) size = 60f;
                float left = (Width - size) / 2f;
                if (qr != null)
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.DrawImage(qr, new RectangleF(left, 32, size, size));
                }
                Theme.Text(g, Product.Barcode, Theme.Bold(12f), Theme.InkSoft,
                    new RectangleF(16, 32 + size + 6, Width - 32, 22), StringAlignment.Center, StringAlignment.Center, false, true);
                Theme.Text(g, "QR code  ·  scan with a phone or 2D scanner, 10–20 cm from the screen.", Theme.Font(8.5f), Theme.Muted,
                    new RectangleF(16, 32 + size + 32, Width - 32, 18), StringAlignment.Center, StringAlignment.Center, false, true);
            }
        }
    }
}
