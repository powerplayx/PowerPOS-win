using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>Renders a thermal-style receipt preview and prints / saves a copy.</summary>
    public sealed class ReceiptDialog : ModalForm
    {
        private readonly Repo _repo;
        private readonly SaleResult _sale;
        private readonly Panel _scroll;
        private readonly ReceiptPaper _paper;
        private readonly DropdownField _paperChoice;
        private bool _a4;

        public ReceiptDialog(Repo repo, SaleResult sale)
            : base("Receipt", "Print on an 80 mm thermal printer or as an A4 sheet · save a text copy", 500, 800)
        {
            _repo = repo;
            _sale = sale;

            _scroll = new Panel();
            _scroll.BackColor = Theme.BgDeep;
            _scroll.AutoScroll = true;
            Body.Controls.Add(_scroll);

            _paper = new ReceiptPaper();
            _paper.Sale = sale;
            _scroll.Controls.Add(_paper);

            Label paperLabel = new Label();
            paperLabel.Text = "Paper";
            paperLabel.AutoSize = false;
            paperLabel.BackColor = Color.Transparent;
            paperLabel.ForeColor = Theme.Muted;
            paperLabel.Font = Theme.Font(7.8f);
            paperLabel.TextAlign = ContentAlignment.MiddleLeft;
            Footer.Controls.Add(paperLabel);
            paperLabel.Name = "paperLabel";

            _paperChoice = new DropdownField();
            _paperChoice.AccessibleName = "Receipt paper";
            _paperChoice.SetItems(new System.Collections.Generic.List<string> { "80 mm thermal", "A4 sheet" });
            _a4 = ReceiptPaperStyle.A4;
            _paperChoice.SelectItem(_a4 ? "A4 sheet" : "80 mm thermal");
            _paperChoice.SelectionChanged += delegate
            {
                _a4 = _paperChoice.SelectedIndex == 1;
                ReceiptPaperStyle.A4 = _a4;
                _paper.A4 = _a4;
                LayoutBody();
            };
            AddFooterLeft(_paperChoice, 170);
            _paper.A4 = _a4;

            AddFooterButton("Close", ButtonVariant.Outline, 100, delegate { DialogResult = DialogResult.OK; Close(); }, null);
            AddFooterButton("Save copy", ButtonVariant.Outline, 128, delegate { SaveCopy(); }, IconKind.Receipt);
            AddFooterButton("Print", ButtonVariant.Primary, 120, delegate { PrintReceipt(); }, IconKind.Printer);
            Body.Resize += delegate { LayoutBody(); };
            Shown += delegate
            {
                paperLabel.SetBounds(26, 8, 120, 14);
                _paperChoice.SetBounds(26, 24, 170, 34);
                LayoutBody();
            };
        }

        private void LayoutBody()
        {
            _scroll.SetBounds(0, 0, Body.Width, Body.Height);
            if (_a4)
            {
                int width = Math.Min(560, Math.Max(320, Body.Width - 80));
                int height = (int)Math.Ceiling(width * 1169f / 827f);
                _paper.SetBounds(Math.Max(12, (_scroll.ClientSize.Width - width) / 2), 16, width, height);
                _scroll.AutoScrollMinSize = new Size(0, height + 36);
                return;
            }
            int paperWidth = 322;
            int thermalHeight = (int)Math.Ceiling(ReceiptRenderer.Measure(_sale, paperWidth - 36)) + 40;
            _paper.SetBounds(Math.Max(12, (_scroll.ClientSize.Width - paperWidth - 24) / 2), 16, paperWidth, Math.Max(300, thermalHeight));
            _scroll.AutoScrollMinSize = new Size(0, _paper.Height + 36);
        }

        private void SaveCopy()
        {
            try
            {
                Directory.CreateDirectory(AppEnv.ExportDir);
                string path = Path.Combine(AppEnv.ExportDir, "receipt-" + SafeName(_sale.ReceiptNo) + ".txt");
                File.WriteAllText(path, _a4 ? ReceiptRenderer.BuildTextA4(_sale) : ReceiptRenderer.BuildText(_sale), new UTF8Encoding(true));
                DialogResult open = MessageBox.Show(FindForm(), "Receipt saved to:\n" + path + "\n\nOpen the folder?", "PowerPOS win",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (open == DialogResult.Yes)
                {
                    try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\""); } catch (Exception) { }
                }
            }
            catch (Exception exception)
            {
                MessageBox.Show(FindForm(), "The receipt could not be saved: " + exception.Message, "PowerPOS win",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string SafeName(string value)
        {
            StringBuilder builder = new StringBuilder();
            foreach (char character in value ?? "") builder.Append(char.IsLetterOrDigit(character) || character == '-' || character == '_' ? character : '-');
            return builder.ToString();
        }

        private void PrintReceipt()
        {
            PrintDocument document = new PrintDocument();
            document.DocumentName = "Receipt " + _sale.ReceiptNo;
            document.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
            if (_a4)
            {
                A4ReceiptRenderer renderer = new A4ReceiptRenderer(_sale);
                document.DefaultPageSettings.PaperSize = new PaperSize("A4", 827, 1169);
                document.PrintPage += delegate(object sender, PrintPageEventArgs e)
                {
                    e.Graphics.PageUnit = GraphicsUnit.Display;
                    e.Graphics.Clear(Color.White);
                    float scale = Math.Min(e.PageBounds.Width / 827f, e.PageBounds.Height / 1169f);
                    if (scale <= 0f) scale = 1f;
                    GraphicsState state = e.Graphics.Save();
                    e.Graphics.TranslateTransform((e.PageBounds.Width - 827f * scale) / 2f, 0f);
                    e.Graphics.ScaleTransform(scale, scale);
                    renderer.Draw(e.Graphics, new RectangleF(0, 0, 827, 1169));
                    e.Graphics.Restore(state);
                    e.HasMorePages = renderer.More;
                };
            }
            else
            {
                float height = ReceiptRenderer.Measure(_sale, 260);
                document.DefaultPageSettings.PaperSize = new PaperSize("80mm receipt", 315, Math.Max(400, (int)(height / 96f * 100f) + 60));
                document.PrintPage += delegate(object sender, PrintPageEventArgs e)
                {
                    // Print in 1/100-inch units (the units used by PageBounds/MarginBounds),
                    // not printer device pixels. The receipt is designed on a 280-unit,
                    // 96-DPI canvas, so scale it to the same 88% of paper width as the preview.
                    e.Graphics.PageUnit = GraphicsUnit.Display;
                    e.Graphics.Clear(Color.White);
                    float paperWidth = Math.Min(315f, e.PageBounds.Width);
                    // Compress the width so both edges stay inside the printable area:
                    // 0.3 cm narrower than the original 88%, plus 0.2 cm for the
                    // printer's right-side margin.
                    float contentWidth = paperWidth * 0.88f - 20f;
                    float scale = contentWidth / 280f;
                    if (scale <= 0f) scale = 1f;
                    // Start 1 mm inside the printable edge so sub-millimetre driver
                    // margins cannot clip the left edge of the receipt.
                    float left = 4f;
                    GraphicsState state = e.Graphics.Save();
                    e.Graphics.TranslateTransform(left, 16f);
                    e.Graphics.ScaleTransform(scale, scale);
                    ReceiptRenderer.Draw(e.Graphics, 0, 0, 280, _sale);
                    e.Graphics.Restore(state);
                    e.HasMorePages = false;
                };
            }
            using (PrintDialog dialog = new PrintDialog())
            {
                dialog.Document = document;
                dialog.UseEXDialog = true;
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    document.Print();
                }
                catch (Exception exception)
                {
                    MessageBox.Show(FindForm(), "The receipt could not be printed: " + exception.Message, "PowerPOS win",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private sealed class ReceiptPaper : Control
        {
            public SaleResult Sale;
            public bool A4;

            public ReceiptPaper()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Width < 40 || Height < 40) return;
                Graphics g = e.Graphics;
                Theme.SetQuality(g);
                g.Clear(Theme.BgDeep);
                RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                Theme.Shadow(g, new RectangleF(4, 4, Width - 8, Height - 8), 10f, 4, 22);
                using (GraphicsPath path = Theme.RoundRect(card, 10f))
                {
                    using (SolidBrush brush = new SolidBrush(Color.White)) g.FillPath(brush, path);
                }
                if (A4)
                {
                    float scale = Width / 827f;
                    if (scale <= 0f) return;
                    GraphicsState state = g.Save();
                    g.ScaleTransform(scale, scale);
                    new A4ReceiptRenderer(Sale).Draw(g, new RectangleF(0, 0, 827, 1169));
                    g.Restore(state);
                    return;
                }
                ReceiptRenderer.Draw(g, 18, 18, Width - 36, Sale);
            }
        }
    }

    /// <summary>Shared receipt drawing and plain-text export.</summary>
    public static class ReceiptRenderer
    {
        public static string PaymentLabel(string method)
        {
            switch ((method ?? "cash").ToLowerInvariant())
            {
                case "card": return "Card";
                case "qr": return "QR / transfer";
                case "transfer": return "Bank transfer";
                case "other": return "Other";
                default: return "Cash";
            }
        }

        public static float Measure(SaleResult sale, float width)
        {
            float height = 236f;
            for (int i = 0; i < sale.LineNames.Count; i++) height += 42f;
            height += 140f;
            if (!string.IsNullOrEmpty(sale.Note)) height += 34f;
            height += 76f;
            if (NeedsPromptPayQr(sale)) height += 240f;
            if (!string.IsNullOrEmpty(sale.ShopImagePath) && File.Exists(sale.ShopImagePath)) height += 18f;
            return height;
        }

        public static bool NeedsPromptPayQr(SaleResult sale)
        {
            if (sale == null || sale.Total <= 0d) return false;
            string method = (sale.PaymentMethod ?? "").ToLowerInvariant();
            if (method != "qr" && method != "transfer") return false;
            return PromptPay.Parse(sale.PromptPayId) != null;
        }

        public static float Draw(Graphics g, float left, float top, float width, SaleResult sale)
        {
            Theme.SetQuality(g);
            Color ink = Theme.Hex("#111111");
            Color muted = Theme.Hex("#666666");
            float y = top;
            float logoSize = 30f;
            bool hasShopLogo = !string.IsNullOrEmpty(sale.ShopImagePath) && File.Exists(sale.ShopImagePath);
            float logoWidth = hasShopLogo ? 150f : logoSize;
            float logoHeight = hasShopLogo ? 46f : logoSize;
            RectangleF logoRect = new RectangleF(left + (width - logoWidth) / 2f, y, logoWidth, logoHeight);
            if (!DrawShopLogo(g, logoRect, sale.ShopImagePath))
            {
                RectangleF brandRect = new RectangleF(left + (width - logoSize) / 2f, y, logoSize, logoSize);
                Theme.DrawLogo(g, brandRect, false);
                logoHeight = logoSize;
            }
            y += logoHeight + 8f;

            Theme.Text(g, sale.ShopName, Theme.Bold(12.5f), ink, new RectangleF(left, y, width, 22), StringAlignment.Center, StringAlignment.Center, false, true);
            y += 22f;
            if (!string.IsNullOrEmpty(sale.ReceiptHeader) && sale.ReceiptHeader != sale.ShopName)
            {
                Theme.Text(g, sale.ReceiptHeader, Theme.Font(8.5f), ink, new RectangleF(left, y, width, 16), StringAlignment.Center, StringAlignment.Center, false, true);
                y += 16f;
            }
            if (!string.IsNullOrEmpty(sale.ShopAddress))
            {
                Theme.Text(g, sale.ShopAddress, Theme.Font(8f), muted, new RectangleF(left, y, width, 16), StringAlignment.Center, StringAlignment.Center, false, true);
                y += 15f;
            }
            if (!string.IsNullOrEmpty(sale.ShopPhone))
            {
                Theme.Text(g, "Tel " + sale.ShopPhone, Theme.Font(8f), muted, new RectangleF(left, y, width, 16), StringAlignment.Center, StringAlignment.Center, false, true);
                y += 15f;
            }
            y += 6f;
            y = Dashed(g, left, y, width, muted);

            y = MetaRow(g, left, y, width, "Receipt", sale.ReceiptNo, ink, muted);
            y = MetaRow(g, left, y, width, "Date", sale.CreatedAt.ToString("MMM d, yyyy · HH:mm"), ink, muted);
            y = MetaRow(g, left, y, width, "Served by", string.IsNullOrEmpty(sale.CashierName) ? "Team member" : sale.CashierName, ink, muted);
            y = MetaRow(g, left, y, width, "Payment", PaymentLabel(sale.PaymentMethod), ink, muted);
            y = MetaRow(g, left, y, width, "Price level", "Price " + sale.PriceTier, ink, muted);
            y += 4f;
            y = Dashed(g, left, y, width, muted);

            for (int i = 0; i < sale.LineNames.Count; i++)
            {
                string name = sale.LineNames[i];
                Theme.Text(g, name, Theme.Bold(9f), ink, new RectangleF(left, y, width - 92, 18), StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, Money.Format(sale.LineTotals[i], Sym(sale)), Theme.Bold(9f), ink, new RectangleF(left + width - 92, y, 92, 18), StringAlignment.Far, StringAlignment.Center, false, true);
                y += 19f;
                string detail = Quantity.WithUnit(sale.LineQtys[i], sale.LineUnits[i]) + " × " + Money.Format(sale.LinePrices[i], Sym(sale));
                Theme.Text(g, detail, Theme.Font(8f), muted, new RectangleF(left, y, width, 15), StringAlignment.Near, StringAlignment.Center, false, true);
                y += 22f;
            }

            y = Dashed(g, left, y, width, muted);
            y = TotalRow(g, left, y, width, "Subtotal", Money.Format(sale.Subtotal, Sym(sale)), ink, muted, false);
            if (sale.Discount > 0d) y = TotalRow(g, left, y, width, "Discount", "−" + Money.Format(sale.Discount, Sym(sale)), ink, muted, false);
            if (sale.ServiceCharge > 0d) y = TotalRow(g, left, y, width, "Service charge", Money.Format(sale.ServiceCharge, Sym(sale)), ink, muted, false);
            if (sale.VatAmount > 0d) y = TotalRow(g, left, y, width, "VAT", Money.Format(sale.VatAmount, Sym(sale)), ink, muted, false);
            y += 3f;
            Theme.Text(g, "Total", Theme.Bold(12f), ink, new RectangleF(left, y, width / 2f, 24), StringAlignment.Near, StringAlignment.Center, false, false);
            Theme.Text(g, Money.Format(sale.Total, Sym(sale)), Theme.Bold(13f), ink, new RectangleF(left + width / 2f, y, width / 2f, 24), StringAlignment.Far, StringAlignment.Center, false, true);
            y += 28f;

            y = TotalRow(g, left, y, width, "Paid (" + PaymentLabel(sale.PaymentMethod) + ")", Money.Format(sale.Paid, Sym(sale)), ink, muted, false);
            y = TotalRow(g, left, y, width, "Change", Money.Format(sale.Change, Sym(sale)), ink, muted, false);
            if (!string.IsNullOrEmpty(sale.Note))
            {
                y += 4f;
                Theme.Text(g, "Note: " + sale.Note, Theme.Font(8.5f), muted, new RectangleF(left, y, width, 18), StringAlignment.Near, StringAlignment.Center, false, true);
                y += 22f;
            }
            y += 8f;
            y = Dashed(g, left, y, width, muted);
            string footer = string.IsNullOrEmpty(sale.ReceiptFooter) ? "Thank you for shopping with us." : sale.ReceiptFooter;
            Theme.Text(g, footer, Theme.Bold(9f), ink, new RectangleF(left, y, width, 18), StringAlignment.Center, StringAlignment.Center, false, true);
            y += 20f;
            Theme.Text(g, "Powered by PowerPOS win", Theme.Font(7.5f), muted, new RectangleF(left, y, width, 14), StringAlignment.Center, StringAlignment.Center, false, false);
            y += 14f;

            if (NeedsPromptPayQr(sale))
            {
                y += 4f;
                y = Dashed(g, left, y, width, muted);
                PromptPayAccount account = PromptPay.Parse(sale.PromptPayId);
                string payload = PromptPay.BuildPayload(sale.PromptPayId, sale.Total);
                Bitmap qr = null;
                try { qr = PromptPay.CreateQr(payload, 5); }
                catch (Exception) { qr = null; }
                float qrSize = 140f;
                if (qr != null)
                {
                    g.DrawImage(qr, new RectangleF(left + (width - qrSize) / 2f, y, qrSize, qrSize));
                    qr.Dispose();
                    y += qrSize + 6f;
                }
                Theme.Text(g, "PromptPay  ·  scan to pay", Theme.Bold(9f), ink, new RectangleF(left, y, width, 18), StringAlignment.Center, StringAlignment.Center, false, false);
                y += 17f;
                if (account != null)
                {
                    Theme.Text(g, account.Display, Theme.Font(8f), muted, new RectangleF(left, y, width, 15), StringAlignment.Center, StringAlignment.Center, false, false);
                    y += 14f;
                }
                if (!string.IsNullOrEmpty(sale.PromptPayName))
                {
                    Theme.Text(g, sale.PromptPayName, Theme.Font(8f), muted, new RectangleF(left, y, width, 15), StringAlignment.Center, StringAlignment.Center, false, false);
                    y += 14f;
                }
            }
            return y + 14f;
        }

        public static string Sym(SaleResult sale)
        {
            return string.IsNullOrEmpty(sale.CurrencySymbol) ? "฿" : sale.CurrencySymbol;
        }

        public static bool DrawShopLogo(Graphics g, RectangleF bounds, string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            Bitmap logo = null;
            try { logo = ImageStore.LoadThumbnail(path, 160); }
            catch (Exception) { logo = null; }
            if (logo == null) return false;
            float scale = Math.Min(bounds.Width / logo.Width, bounds.Height / logo.Height);
            float width = logo.Width * scale;
            float height = logo.Height * scale;
            g.DrawImage(logo, bounds.X + (bounds.Width - width) / 2f, bounds.Y + (bounds.Height - height) / 2f, width, height);
            logo.Dispose();
            return true;
        }

        private static float MetaRow(Graphics g, float left, float y, float width, string label, string value, Color ink, Color muted)
        {
            Theme.Text(g, label, Theme.Font(8.2f), muted, new RectangleF(left, y, width * 0.34f, 16), StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.Text(g, value, Theme.Bold(8.2f), ink, new RectangleF(left + width * 0.34f, y, width * 0.66f, 16), StringAlignment.Far, StringAlignment.Center, false, true);
            return y + 18f;
        }

        private static float TotalRow(Graphics g, float left, float y, float width, string label, string value, Color ink, Color muted, bool bold)
        {
            Theme.Text(g, label, Theme.Font(8.7f), muted, new RectangleF(left, y, width * 0.6f, 17), StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.Text(g, value, Theme.Bold(8.7f), ink, new RectangleF(left + width * 0.6f, y, width * 0.4f, 17), StringAlignment.Far, StringAlignment.Center, false, true);
            return y + 19f;
        }

        private static float Dashed(Graphics g, float left, float y, float width, Color color)
        {
            using (Pen pen = new Pen(color, 1f))
            {
                pen.DashStyle = DashStyle.Dash;
                pen.DashPattern = new float[] { 2f, 2f };
                g.DrawLine(pen, left, y, left + width, y);
            }
            return y + 10f;
        }

        public static string BuildText(SaleResult sale)
        {
            const int width = 40;
            StringBuilder builder = new StringBuilder();
            Action<string> center = delegate(string text)
            {
                string clean = text ?? "";
                if (clean.Length >= width) { builder.AppendLine(clean); return; }
                int left = (width - clean.Length) / 2;
                builder.AppendLine(new string(' ', left) + clean);
            };
            builder.AppendLine(new string('=', width));
            center(sale.ShopName);
            if (!string.IsNullOrEmpty(sale.ShopAddress)) center(sale.ShopAddress);
            if (!string.IsNullOrEmpty(sale.ShopPhone)) center("Tel " + sale.ShopPhone);
            builder.AppendLine(new string('-', width));
            builder.AppendLine("Receipt   " + sale.ReceiptNo);
            builder.AppendLine("Date      " + sale.CreatedAt.ToString("yyyy-MM-dd HH:mm"));
            builder.AppendLine("Served by " + (string.IsNullOrEmpty(sale.CashierName) ? "Team member" : sale.CashierName));
            builder.AppendLine("Payment   " + PaymentLabel(sale.PaymentMethod));
            builder.AppendLine(new string('-', width));
            for (int i = 0; i < sale.LineNames.Count; i++)
            {
                builder.AppendLine(sale.LineNames[i]);
                string left = "  " + Quantity.WithUnit(sale.LineQtys[i], sale.LineUnits[i]) + " x " + Money.Format(sale.LinePrices[i], Sym(sale));
                string right = Money.Format(sale.LineTotals[i], Sym(sale));
                builder.AppendLine(Pad(left, right, width));
            }
            builder.AppendLine(new string('-', width));
            builder.AppendLine(Pad("Subtotal", Money.Format(sale.Subtotal, Sym(sale)), width));
            if (sale.Discount > 0d) builder.AppendLine(Pad("Discount", "-" + Money.Format(sale.Discount, Sym(sale)), width));
            if (sale.ServiceCharge > 0d) builder.AppendLine(Pad("Service charge", Money.Format(sale.ServiceCharge, Sym(sale)), width));
            if (sale.VatAmount > 0d) builder.AppendLine(Pad("VAT", Money.Format(sale.VatAmount, Sym(sale)), width));
            builder.AppendLine(Pad("TOTAL", Money.Format(sale.Total, Sym(sale)), width));
            builder.AppendLine(Pad("Paid", Money.Format(sale.Paid, Sym(sale)), width));
            builder.AppendLine(Pad("Change", Money.Format(sale.Change, Sym(sale)), width));
            if (!string.IsNullOrEmpty(sale.Note)) builder.AppendLine("Note: " + sale.Note);
            builder.AppendLine(new string('-', width));
            center(string.IsNullOrEmpty(sale.ReceiptFooter) ? "Thank you for shopping with us." : sale.ReceiptFooter);
            center("Powered by PowerPOS win");
            builder.AppendLine(new string('=', width));
            return builder.ToString();
        }

        /// <summary>Wider plain-text copy that matches the A4 layout.</summary>
        public static string BuildTextA4(SaleResult sale)
        {
            const int width = 80;
            StringBuilder builder = new StringBuilder();
            Action<string> center = delegate(string text)
            {
                string clean = text ?? "";
                if (clean.Length >= width) { builder.AppendLine(clean); return; }
                builder.AppendLine(new string(' ', (width - clean.Length) / 2) + clean);
            };
            Action<string, string> twoColumns = delegate(string left, string right)
            {
                string first = left ?? "";
                if (first.Length > 39) first = first.Substring(0, 39);
                builder.AppendLine(first.PadRight(40) + (right ?? ""));
            };
            builder.AppendLine(new string('=', width));
            center(sale.ShopName.ToUpperInvariant());
            if (!string.IsNullOrEmpty(sale.ShopAddress)) center(sale.ShopAddress);
            if (!string.IsNullOrEmpty(sale.ShopPhone)) center("Tel " + sale.ShopPhone);
            builder.AppendLine(new string('-', width));
            twoColumns("Receipt   " + sale.ReceiptNo, "Date   " + sale.CreatedAt.ToString("yyyy-MM-dd HH:mm"));
            twoColumns("Served by " + (string.IsNullOrEmpty(sale.CashierName) ? "Team member" : sale.CashierName),
                "Payment   " + PaymentLabel(sale.PaymentMethod) + "   Price " + sale.PriceTier);
            builder.AppendLine(new string('-', width));
            builder.AppendLine("Item".PadRight(40) + "Qty".PadLeft(8) + "Unit price".PadLeft(14) + "Amount".PadLeft(18));
            builder.AppendLine(new string('-', width));
            for (int i = 0; i < sale.LineNames.Count; i++)
            {
                string name = sale.LineNames[i] ?? "";
                if (name.Length > 38) name = name.Substring(0, 38);
                builder.AppendLine(name.PadRight(40) + Quantity.Format(sale.LineQtys[i]).PadLeft(8) +
                    Money.Format(sale.LinePrices[i], Sym(sale)).PadLeft(14) + Money.Format(sale.LineTotals[i], Sym(sale)).PadLeft(18));
            }
            builder.AppendLine(new string('-', width));
            builder.AppendLine(Pad("Subtotal", Money.Format(sale.Subtotal, Sym(sale)), width));
            if (sale.Discount > 0d) builder.AppendLine(Pad("Discount", "-" + Money.Format(sale.Discount, Sym(sale)), width));
            if (sale.ServiceCharge > 0d) builder.AppendLine(Pad("Service charge", Money.Format(sale.ServiceCharge, Sym(sale)), width));
            if (sale.VatAmount > 0d) builder.AppendLine(Pad("VAT", Money.Format(sale.VatAmount, Sym(sale)), width));
            builder.AppendLine(Pad("TOTAL", Money.Format(sale.Total, Sym(sale)), width));
            builder.AppendLine(Pad("Paid", Money.Format(sale.Paid, Sym(sale)), width));
            builder.AppendLine(Pad("Change", Money.Format(sale.Change, Sym(sale)), width));
            if (!string.IsNullOrEmpty(sale.Note)) builder.AppendLine("Note: " + sale.Note);
            builder.AppendLine(new string('-', width));
            center(string.IsNullOrEmpty(sale.ReceiptFooter) ? "Thank you for shopping with us." : sale.ReceiptFooter);
            center("Powered by PowerPOS win");
            builder.AppendLine(new string('=', width));
            return builder.ToString();
        }

        private static string Pad(string left, string right, int width)
        {
            string text = left ?? "";
            string value = right ?? "";
            int spaces = width - text.Length - value.Length;
            if (spaces < 1) spaces = 1;
            return text + new string(' ', spaces) + value;
        }
    }

    /// <summary>Remembers the receipt paper choice (80 mm thermal or A4).</summary>
    public static class ReceiptPaperStyle
    {
        private static bool? _a4;

        public static bool A4
        {
            get
            {
                if (!_a4.HasValue) _a4 = Load();
                return _a4.Value;
            }
            set
            {
                if (_a4.HasValue && _a4.Value == value) return;
                _a4 = value;
                Save(value);
            }
        }

        public static void Reset() { _a4 = null; }

        private static bool Load()
        {
            try
            {
                string path = Path.Combine(AppEnv.DataDir, "receipt-paper.txt");
                return File.Exists(path) && File.ReadAllText(path).Trim().Equals("a4", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }

        private static void Save(bool a4)
        {
            try
            {
                AppEnv.Initialize();
                File.WriteAllText(Path.Combine(AppEnv.DataDir, "receipt-paper.txt"), a4 ? "a4" : "80mm");
            }
            catch (Exception) { }
        }
    }

    /// <summary>A4 invoice-style receipt. Uses 1/100-inch units (827 x 1169) and paginates long bills.</summary>
    public sealed class A4ReceiptRenderer
    {
        private readonly SaleResult _sale;
        private int _nextLine;

        public A4ReceiptRenderer(SaleResult sale) { _sale = sale; }

        public bool More { get; private set; }

        public void Draw(Graphics g, RectangleF page)
        {
            Theme.SetQuality(g);
            Color ink = Theme.Hex("#111111");
            Color muted = Theme.Hex("#5B5B5B");
            Color rule = Theme.Hex("#C8C8C8");
            float left = page.X + 55f;
            float width = page.Width - 110f;
            float top = page.Y + 52f;
            float bottom = page.Y + page.Height - 55f;
            string sym = ReceiptRenderer.Sym(_sale);

            // Header: logo + shop on the left, receipt block on the right.
            bool hasLogo = ReceiptRenderer.DrawShopLogo(g, new RectangleF(left, top, 130f, 60f), _sale.ShopImagePath);
            if (!hasLogo) Theme.DrawLogo(g, new RectangleF(left, top + 4f, 40f, 40f), false);
            float shopLeft = hasLogo ? left + 145f : left + 56f;
            float rightBlock = 300f;
            float shopWidth = Math.Max(140f, left + width - rightBlock - 12f - shopLeft);
            Theme.Text(g, _sale.ShopName, Theme.Bold(16f), ink, new RectangleF(shopLeft, top, shopWidth, 24f), StringAlignment.Near, StringAlignment.Center, false, true);
            float y = top + 26f;
            if (!string.IsNullOrEmpty(_sale.ShopAddress))
            {
                Theme.Text(g, _sale.ShopAddress, Theme.Font(8.5f), muted, new RectangleF(shopLeft, y, shopWidth, 15f), StringAlignment.Near, StringAlignment.Center, false, true);
                y += 15f;
            }
            if (!string.IsNullOrEmpty(_sale.ShopPhone))
            {
                Theme.Text(g, "Tel " + _sale.ShopPhone, Theme.Font(8.5f), muted, new RectangleF(shopLeft, y, shopWidth, 15f), StringAlignment.Near, StringAlignment.Center, false, true);
                y += 15f;
            }
            Theme.Text(g, "RECEIPT", Theme.Bold(20f), ink, new RectangleF(left + width - rightBlock, top, rightBlock, 24f), StringAlignment.Far, StringAlignment.Center, false, false);
            Theme.Text(g, _sale.ReceiptNo, Theme.Bold(10f), ink, new RectangleF(left + width - rightBlock, top + 28f, rightBlock, 16f), StringAlignment.Far, StringAlignment.Center, false, true);
            Theme.Text(g, _sale.CreatedAt.ToString("MMM d, yyyy · HH:mm"), Theme.Font(9f), muted, new RectangleF(left + width - rightBlock, top + 46f, rightBlock, 15f), StringAlignment.Far, StringAlignment.Center, false, true);

            float headerBottom = Math.Max(y, top + 62f) + 10f;
            Divider(g, left, headerBottom, width, rule);
            y = headerBottom + 14f;

            string crew = string.IsNullOrEmpty(_sale.CashierName) ? "Team member" : _sale.CashierName;
            string meta = "Served by " + crew + "   ·   Payment " + ReceiptRenderer.PaymentLabel(_sale.PaymentMethod) + "   ·   Price level " + _sale.PriceTier;
            Theme.Text(g, meta, Theme.Font(9f), muted, new RectangleF(left, y, width, 16f), StringAlignment.Near, StringAlignment.Center, false, true);
            y += 24f;

            // Table header.
            Theme.Text(g, "ITEM", Theme.Bold(8f), muted, new RectangleF(left, y, width - 305f, 14f), StringAlignment.Near, StringAlignment.Center, false, false);
            Theme.Text(g, "QTY", Theme.Bold(8f), muted, new RectangleF(left + width - 300f, y, 60f, 14f), StringAlignment.Far, StringAlignment.Center, false, false);
            Theme.Text(g, "UNIT PRICE", Theme.Bold(8f), muted, new RectangleF(left + width - 235f, y, 115f, 14f), StringAlignment.Far, StringAlignment.Center, false, false);
            Theme.Text(g, "AMOUNT", Theme.Bold(8f), muted, new RectangleF(left + width - 115f, y, 115f, 14f), StringAlignment.Far, StringAlignment.Center, false, false);
            y += 16f;
            Divider(g, left, y, width, rule);
            y += 6f;

            float rowHeight = 26f;
            while (_nextLine < _sale.LineNames.Count && y + rowHeight <= bottom - 250f)
            {
                int index = _nextLine;
                Theme.Text(g, _sale.LineNames[index], Theme.Font(9.5f), ink, new RectangleF(left, y, width - 305f, rowHeight), StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, Quantity.Format(_sale.LineQtys[index]), Theme.Font(9.5f), ink, new RectangleF(left + width - 300f, y, 60f, rowHeight), StringAlignment.Far, StringAlignment.Center, false, true);
                Theme.Text(g, Money.Format(_sale.LinePrices[index], sym), Theme.Font(9.5f), ink, new RectangleF(left + width - 235f, y, 115f, rowHeight), StringAlignment.Far, StringAlignment.Center, false, true);
                Theme.Text(g, Money.Format(_sale.LineTotals[index], sym), Theme.Bold(9.5f), ink, new RectangleF(left + width - 115f, y, 115f, rowHeight), StringAlignment.Far, StringAlignment.Center, false, true);
                y += rowHeight;
                using (Pen pen = new Pen(Theme.Hex("#EDEDED"), 0.6f)) g.DrawLine(pen, left, y, left + width, y);
                _nextLine++;
            }

            More = _nextLine < _sale.LineNames.Count;
            if (More)
            {
                Theme.Text(g, "Continued on the next page…", Theme.Font(8.5f), muted, new RectangleF(left, bottom - 30f, width, 16f), StringAlignment.Center, StringAlignment.Center, false, false);
                return;
            }

            // Totals block.
            float tw = 320f;
            float tx = left + width - tw;
            y = Math.Max(y + 16f, bottom - 330f);
            y = TotalLine(g, tx, y, tw, "Subtotal", Money.Format(_sale.Subtotal, sym), ink, muted);
            if (_sale.Discount > 0d) y = TotalLine(g, tx, y, tw, "Discount", "−" + Money.Format(_sale.Discount, sym), ink, muted);
            if (_sale.ServiceCharge > 0d) y = TotalLine(g, tx, y, tw, "Service charge", Money.Format(_sale.ServiceCharge, sym), ink, muted);
            if (_sale.VatAmount > 0d) y = TotalLine(g, tx, y, tw, "VAT", Money.Format(_sale.VatAmount, sym), ink, muted);
            y += 4f;
            Divider(g, tx, y, tw, rule);
            y += 8f;
            Theme.Text(g, "TOTAL", Theme.Bold(12f), ink, new RectangleF(tx, y, tw / 2f, 26f), StringAlignment.Near, StringAlignment.Center, false, false);
            Theme.Text(g, Money.Format(_sale.Total, sym), Theme.Bold(14f), ink, new RectangleF(tx + tw / 2f, y, tw / 2f, 26f), StringAlignment.Far, StringAlignment.Center, false, true);
            y += 30f;
            y = TotalLine(g, tx, y, tw, "Paid (" + ReceiptRenderer.PaymentLabel(_sale.PaymentMethod) + ")", Money.Format(_sale.Paid, sym), ink, muted);
            y = TotalLine(g, tx, y, tw, "Change", Money.Format(_sale.Change, sym), ink, muted);

            if (!string.IsNullOrEmpty(_sale.Note))
            {
                Theme.Text(g, "Note: " + _sale.Note, Theme.Font(8.5f), muted, new RectangleF(left, y + 4f, width - tw - 10f, 16f), StringAlignment.Near, StringAlignment.Center, false, true);
            }

            float footerY = bottom - 44f;
            if (ReceiptRenderer.NeedsPromptPayQr(_sale))
            {
                PromptPayAccount account = PromptPay.Parse(_sale.PromptPayId);
                string payload = PromptPay.BuildPayload(_sale.PromptPayId, _sale.Total);
                Bitmap qr = null;
                try { qr = PromptPay.CreateQr(payload, 4); } catch (Exception) { qr = null; }
                float qrSize = 120f;
                float qrLeft = left + (width - qrSize) / 2f;
                float qrTop = footerY - qrSize - 46f;
                if (qr != null)
                {
                    g.DrawImage(qr, new RectangleF(qrLeft, qrTop, qrSize, qrSize));
                    qr.Dispose();
                }
                Theme.Text(g, "PromptPay  ·  scan to pay", Theme.Bold(9f), ink, new RectangleF(left, qrTop + qrSize + 2f, width, 16f), StringAlignment.Center, StringAlignment.Center, false, false);
                if (account != null)
                    Theme.Text(g, account.Display, Theme.Font(8f), muted, new RectangleF(left, qrTop + qrSize + 18f, width, 14f), StringAlignment.Center, StringAlignment.Center, false, false);
            }

            Divider(g, left, footerY - 8f, width, rule);
            string footer = string.IsNullOrEmpty(_sale.ReceiptFooter) ? "Thank you for shopping with us." : _sale.ReceiptFooter;
            Theme.Text(g, footer, Theme.Bold(9.5f), ink, new RectangleF(left, footerY, width, 18f), StringAlignment.Center, StringAlignment.Center, false, true);
            Theme.Text(g, "Powered by PowerPOS win", Theme.Font(8f), muted, new RectangleF(left, footerY + 20f, width, 14f), StringAlignment.Center, StringAlignment.Center, false, false);
        }

        private static void Divider(Graphics g, float left, float y, float width, Color color)
        {
            using (Pen pen = new Pen(color, 0.8f)) g.DrawLine(pen, left, y, left + width, y);
        }

        private static float TotalLine(Graphics g, float left, float y, float width, string label, string value, Color ink, Color muted)
        {
            Theme.Text(g, label, Theme.Font(9.5f), muted, new RectangleF(left, y, width * 0.6f, 18f), StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.Text(g, value, Theme.Bold(9.5f), ink, new RectangleF(left + width * 0.6f, y, width * 0.4f, 18f), StringAlignment.Far, StringAlignment.Center, false, true);
            return y + 20f;
        }
    }
}
