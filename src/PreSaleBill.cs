using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>A customer pre-sale bill: items and totals, but not a paid receipt.</summary>
    public sealed class PreSaleBill
    {
        public Shop Shop;
        public User User;
        public List<CartLine> Lines = new List<CartLine>();
        public double Discount;
        public OrderTotals Totals;
        public DateTime CreatedAt = DateTime.Now;
        public int PriceTier = 1;
    }

    public static class PreSaleBillRenderer
    {
        public static float Measure(PreSaleBill bill)
        {
            float height = 238f;
            height += bill.Lines.Count * 42f;
            height += 164f;
            if (NeedsQr(bill)) height += 230f;
            return height;
        }

        public static float Draw(Graphics g, float left, float top, float width, PreSaleBill bill)
        {
            Theme.SetQuality(g);
            Color ink = Color.FromArgb(17, 17, 17);
            Color muted = Color.FromArgb(102, 102, 102);
            float y = top;

            bool hasLogo = bill.Shop != null && !string.IsNullOrEmpty(bill.Shop.ImagePath) && File.Exists(bill.Shop.ImagePath);
            float logoWidth = hasLogo ? 150f : 30f;
            float logoHeight = hasLogo ? 46f : 30f;
            RectangleF logoRect = new RectangleF(left + (width - logoWidth) / 2f, y, logoWidth, logoHeight);
            if (!DrawLogo(g, logoRect, bill.Shop == null ? "" : bill.Shop.ImagePath))
            {
                RectangleF brand = new RectangleF(left + (width - 30f) / 2f, y, 30f, 30f);
                Theme.DrawLogo(g, brand, false);
                logoHeight = 30f;
            }
            y += logoHeight + 8f;

            Theme.Text(g, Safe(bill.Shop == null ? "" : bill.Shop.Name), Theme.Bold(12.5f), ink,
                new RectangleF(left, y, width, 22), StringAlignment.Center, StringAlignment.Center, false, true);
            y += 22f;
            if (bill.Shop != null && !string.IsNullOrEmpty(bill.Shop.Address))
            {
                Theme.Text(g, bill.Shop.Address, Theme.Font(8f), muted, new RectangleF(left, y, width, 15),
                    StringAlignment.Center, StringAlignment.Center, false, true);
                y += 15f;
            }
            if (bill.Shop != null && !string.IsNullOrEmpty(bill.Shop.Phone))
            {
                Theme.Text(g, "Tel " + bill.Shop.Phone, Theme.Font(8f), muted, new RectangleF(left, y, width, 15),
                    StringAlignment.Center, StringAlignment.Center, false, true);
                y += 15f;
            }
            y += 4f;
            Theme.Text(g, "PRE-SALE BILL", Theme.Bold(11f), Theme.BrandDeep,
                new RectangleF(left, y, width, 20), StringAlignment.Center, StringAlignment.Center, false, true);
            y += 18f;
            Theme.Text(g, "Customer copy  ·  not a receipt", Theme.Font(8f), muted,
                new RectangleF(left, y, width, 14), StringAlignment.Center, StringAlignment.Center, false, false);
            y += 16f;
            y = Dashed(g, left, y, width, muted);

            y = Meta(g, left, y, width, "Date", bill.CreatedAt.ToString("MMM d, yyyy · HH:mm", CultureInfo.InvariantCulture), ink, muted);
            y = Meta(g, left, y, width, "Served by", bill.User == null ? "Staff" : bill.User.FullName, ink, muted);
            y = Meta(g, left, y, width, "Price level", "Price " + bill.PriceTier, ink, muted);
            y = Meta(g, left, y, width, "Items", Quantity.Format(CartMath.Quantity(bill.Lines)), ink, muted);
            y += 3f;
            y = Dashed(g, left, y, width, muted);

            for (int i = 0; i < bill.Lines.Count; i++)
            {
                CartLine line = bill.Lines[i];
                Theme.Text(g, Fit(line.Name, Theme.Bold(9f), width - 92f), Theme.Bold(9f), ink,
                    new RectangleF(left, y, width - 92f, 18), StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, Money.Format(line.Price * line.Qty, Currency(bill)), Theme.Bold(9f), ink,
                    new RectangleF(left + width - 92f, y, 92f, 18), StringAlignment.Far, StringAlignment.Center, false, true);
                y += 19f;
                Theme.Text(g, Quantity.WithUnit(line.Qty, line.Unit) + " × " + Money.Format(line.Price, Currency(bill)),
                    Theme.Font(8f), muted, new RectangleF(left, y, width, 15), StringAlignment.Near, StringAlignment.Center, false, true);
                y += 22f;
            }

            y = Dashed(g, left, y, width, muted);
            y = Total(g, left, y, width, "Subtotal", Money.Format(bill.Totals.Subtotal, Currency(bill)), ink, muted);
            if (bill.Totals.Discount > 0)
                y = Total(g, left, y, width, "Discount", "-" + Money.Format(bill.Totals.Discount, Currency(bill)), ink, muted);
            if (bill.Totals.ServiceCharge > 0)
                y = Total(g, left, y, width, "Service charge", Money.Format(bill.Totals.ServiceCharge, Currency(bill)), ink, muted);
            if (bill.Totals.VatAmount > 0)
                y = Total(g, left, y, width, "VAT", Money.Format(bill.Totals.VatAmount, Currency(bill)), ink, muted);
            y += 3f;
            Theme.Text(g, "TOTAL", Theme.Bold(12f), ink, new RectangleF(left, y, width / 2f, 24),
                StringAlignment.Near, StringAlignment.Center, false, false);
            Theme.Text(g, Money.Format(bill.Totals.Total, Currency(bill)), Theme.Bold(14f), ink,
                new RectangleF(left + width / 2f, y, width / 2f, 24), StringAlignment.Far, StringAlignment.Center, false, true);
            y += 28f;
            y = Dashed(g, left, y, width, muted);
            Theme.Text(g, "Please pay at the counter.", Theme.Bold(9f), ink,
                new RectangleF(left, y, width, 18), StringAlignment.Center, StringAlignment.Center, false, true);
            y += 18f;
            Theme.Text(g, "Keep this bill for your order.", Theme.Font(8f), muted,
                new RectangleF(left, y, width, 14), StringAlignment.Center, StringAlignment.Center, false, false);
            y += 18f;

            if (NeedsQr(bill))
            {
                y = Dashed(g, left, y, width, muted);
                PromptPayAccount account = PromptPay.Parse(bill.Shop.PromptPayId);
                Bitmap qr = null;
                try { qr = PromptPay.CreateQr(PromptPay.BuildPayload(bill.Shop.PromptPayId, bill.Totals.Total), 5); }
                catch (Exception) { qr = null; }
                float qrSize = 136f;
                if (qr != null)
                {
                    g.DrawImage(qr, new RectangleF(left + (width - qrSize) / 2f, y, qrSize, qrSize));
                    qr.Dispose();
                    y += qrSize + 5f;
                }
                Theme.Text(g, "PromptPay  ·  scan to pay", Theme.Bold(9f), ink,
                    new RectangleF(left, y, width, 18), StringAlignment.Center, StringAlignment.Center, false, false);
                y += 16f;
                if (account != null)
                {
                    Theme.Text(g, account.Display, Theme.Font(8f), muted,
                        new RectangleF(left, y, width, 14), StringAlignment.Center, StringAlignment.Center, false, false);
                    y += 13f;
                }
                if (bill.Shop != null && !string.IsNullOrEmpty(bill.Shop.PromptPayName))
                {
                    Theme.Text(g, bill.Shop.PromptPayName, Theme.Font(8f), muted,
                        new RectangleF(left, y, width, 14), StringAlignment.Center, StringAlignment.Center, false, false);
                    y += 13f;
                }
            }
            return y + 12f;
        }

        public static void Print(Form owner, PreSaleBill bill)
        {
            PrintDocument document = new PrintDocument();
            document.DocumentName = "PowerPOS pre-sale bill";
            float height = Measure(bill);
            document.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
            document.DefaultPageSettings.PaperSize = new PaperSize("80mm pre-sale bill", 315,
                Math.Max(400, (int)(height / 96f * 100f) + 60));
            document.PrintPage += delegate(object sender, PrintPageEventArgs e)
            {
                e.Graphics.PageUnit = GraphicsUnit.Display;
                e.Graphics.Clear(Color.White);
                float paperWidth = Math.Min(315f, e.PageBounds.Width);
                float contentWidth = paperWidth * 0.88f - 20f;
                float scale = contentWidth / 280f;
                if (scale <= 0f) scale = 1f;
                GraphicsState state = e.Graphics.Save();
                e.Graphics.TranslateTransform(4f, 16f);
                e.Graphics.ScaleTransform(scale, scale);
                Draw(e.Graphics, 0, 0, 280, bill);
                e.Graphics.Restore(state);
                e.HasMorePages = false;
            };
            using (PrintDialog dialog = new PrintDialog())
            {
                dialog.Document = document;
                dialog.UseEXDialog = true;
                if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                try { document.Print(); }
                catch (Exception exception)
                {
                    MessageBox.Show(owner, "The bill could not be printed: " + exception.Message, "PowerPOS win",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private static bool NeedsQr(PreSaleBill bill)
        {
            return bill != null && bill.Shop != null && bill.Totals != null && bill.Totals.Total > 0d
                && PromptPay.Parse(bill.Shop.PromptPayId) != null;
        }

        private static bool DrawLogo(Graphics g, RectangleF bounds, string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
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

        private static float Meta(Graphics g, float left, float y, float width, string label, string value, Color ink, Color muted)
        {
            Theme.Text(g, label, Theme.Font(8.2f), muted, new RectangleF(left, y, width * 0.34f, 16),
                StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.Text(g, value, Theme.Bold(8.2f), ink, new RectangleF(left + width * 0.34f, y, width * 0.66f, 16),
                StringAlignment.Far, StringAlignment.Center, false, true);
            return y + 18f;
        }

        private static float Total(Graphics g, float left, float y, float width, string label, string value, Color ink, Color muted)
        {
            Theme.Text(g, label, Theme.Font(8.7f), muted, new RectangleF(left, y, width * 0.6f, 17),
                StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.Text(g, value, Theme.Bold(8.7f), ink, new RectangleF(left + width * 0.6f, y, width * 0.4f, 17),
                StringAlignment.Far, StringAlignment.Center, false, true);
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

        private static string Fit(string value, Font font, float width)
        {
            string text = Safe(value);
            using (Bitmap bitmap = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                if (g.MeasureString(text, font).Width <= width) return text;
                string ellipsis = "...";
                while (text.Length > 1 && g.MeasureString(text + ellipsis, font).Width > width)
                    text = text.Substring(0, text.Length - 1);
                return text.Trim() + ellipsis;
            }
        }

        private static string Currency(PreSaleBill bill)
        {
            return bill.Shop == null || string.IsNullOrEmpty(bill.Shop.CurrencySymbol) ? "฿" : bill.Shop.CurrencySymbol;
        }

        private static string Safe(string value) { return value == null ? "" : value; }
    }
}
