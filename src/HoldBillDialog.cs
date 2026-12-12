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

    /// <summary>Large, scannable barcode for handheld scanners.</summary>
    public sealed class BarcodeDialog : ModalForm
    {
        public BarcodeDialog(Product product)
            : base("Scan barcode", "Enlarged screen barcode for handheld scanners.", 480, 360)
        {
            BarcodePreview preview = new BarcodePreview();
            preview.Product = product;
            Body.Controls.Add(preview);
            Body.Resize += delegate { preview.SetBounds(26, 10, Body.Width - 52, 200); };
            AddFooterButton("Done", ButtonVariant.SuccessSoft, 120, delegate { DialogResult = DialogResult.OK; Close(); }, IconKind.Check);
            Shown += delegate { preview.SetBounds(26, 10, Body.Width - 52, 200); };
        }

        private sealed class BarcodePreview : Control
        {
            public Product Product;

            public BarcodePreview()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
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
                Theme.Text(g, Product.Description, Theme.Bold(10.5f), Theme.Ink, new RectangleF(16, 12, Width - 32, 20), StringAlignment.Near, StringAlignment.Center, false, true);
                Barcode128.Draw(g, Product.Barcode, new RectangleF(30, 44, Width - 60, 108), Theme.Ink);
                Theme.Text(g, Product.Barcode, Theme.Bold(12f), Theme.InkSoft, new RectangleF(16, 156, Width - 32, 22), StringAlignment.Center, StringAlignment.Center, false, false);
                Theme.Text(g, "Code 128  ·  hold the scanner 10–20 cm from the screen and aim at the bars.", Theme.Font(8.5f), Theme.Muted, new RectangleF(16, 178, Width - 32, 18), StringAlignment.Center, StringAlignment.Center, false, true);
            }
        }
    }
}
