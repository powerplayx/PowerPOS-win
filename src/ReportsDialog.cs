using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>Operational summary over a selected date range.</summary>
    public sealed class ReportsDialog : ModalForm
    {
        private readonly Repo _repo;
        private readonly Shop _shop;
        private readonly User _user;
        private readonly DropdownField _range;
        private readonly Label _rangeLabel;
        private readonly Panel _scroll;
        private readonly ReportCanvas _canvas;

        public ReportsDialog(Repo repo, Shop shop, User user)
            : base("Reports", "Sales, payment and stock summary for your shop.", 1000, 720)
        {
            _repo = repo;
            _shop = shop;
            _user = user;

            Label periodLabel = MakeLabel("Period", 8.8f, Theme.Muted, false);
            periodLabel.Name = "periodLabel";
            Body.Controls.Add(periodLabel);
            _range = new DropdownField();
            _range.AccessibleName = "Report period";
            _range.SetItems(new string[] { "Today", "Last 7 days", "Last 30 days", "This month" });
            _range.SelectionChanged += delegate { LoadReport(); };
            Body.Controls.Add(_range);

            _rangeLabel = MakeLabel("", 9.5f, Theme.InkSoft, true);
            _rangeLabel.Name = "rangeLabel";
            Body.Controls.Add(_rangeLabel);

            _scroll = new Panel();
            _scroll.BackColor = Theme.Bg;
            _scroll.AutoScroll = true;
            _scroll.BorderStyle = BorderStyle.None;
            Body.Controls.Add(_scroll);

            _canvas = new ReportCanvas();
            _canvas.Shop = _shop;
            _scroll.Controls.Add(_canvas);

            AddFooterButton("Close", ButtonVariant.Outline, 100, delegate { DialogResult = DialogResult.OK; Close(); }, null);
            AddFooterButton("Export CSV", ButtonVariant.Outline, 132, delegate { ExportCsv(); }, IconKind.Upload);

            Shown += delegate
            {
                LayoutBody();
                LoadReport();
            };
            Body.Resize += delegate { LayoutBody(); };
        }

        private void LayoutBody()
        {
            int left = 26;
            int width = Body.Width - 52;
            Control label = FindControl("periodLabel");
            if (label != null) label.SetBounds(left, 6, 80, 18);
            _range.SetBounds(left, 24, 190, 40);
            _rangeLabel.SetBounds(left + 204, 24, width - 204, 40);
            _scroll.SetBounds(left, 76, width, Body.Height - 84);
            _canvas.Width = Math.Max(600, _scroll.ClientSize.Width - 22);
            LayoutCanvas();
        }

        private void LayoutCanvas()
        {
            if (_canvas == null || _scroll == null) return;
            _canvas.Left = 0;
            _canvas.Top = 0;
            _canvas.Width = Math.Max(600, _scroll.ClientSize.Width - 24);
            _canvas.Height = Math.Max(300, (int)Math.Ceiling(_canvas.MeasuredHeight));
            _scroll.AutoScrollMinSize = new Size(0, _canvas.Height + 12);
        }

        private void LoadReport()
        {
            DateTime from, to;
            Period(out from, out to);
            ShopReport data = _repo.GetReport(_shop.Id, from, to);
            _canvas.Report = data;
            _rangeLabel.Text = from.ToString("d MMM yyyy", CultureInfo.InvariantCulture) + "  –  " +
                               to.AddDays(-1).ToString("d MMM yyyy", CultureInfo.InvariantCulture);
            _canvas.Invalidate();
            LayoutCanvas();
        }

        private void Period(out DateTime from, out DateTime to)
        {
            DateTime today = DateTime.Today;
            to = today.AddDays(1);
            switch (_range.SelectedIndex)
            {
                case 1:
                    from = today.AddDays(-6);
                    break;
                case 2:
                    from = today.AddDays(-29);
                    break;
                case 3:
                    from = new DateTime(today.Year, today.Month, 1);
                    break;
                default:
                    from = today;
                    break;
            }
        }

        private void ExportCsv()
        {
            try
            {
                ShopReport report = _canvas.Report;
                if (report == null) return;
                StringBuilder csv = new StringBuilder();
                csv.AppendLine("PowerPOS report");
                csv.AppendLine("Period," + Escape(report.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) + " to " +
                               Escape(report.To.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
                csv.AppendLine("Currency," + Escape(_shop.CurrencySymbol));
                csv.AppendLine();
                csv.AppendLine("SUMMARY");
                csv.AppendLine("Revenue,Bills,Items sold,Average bill,Subtotal,Discounts,Service charge,VAT,Stock value,Pending bills");
                csv.AppendLine(string.Join(",", new string[]
                {
                    report.Total.ToString("0.00", CultureInfo.InvariantCulture), report.BillCount.ToString(),
                    report.ItemCount.ToString("0.###", CultureInfo.InvariantCulture), report.AverageBill.ToString("0.00", CultureInfo.InvariantCulture),
                    report.Subtotal.ToString("0.00", CultureInfo.InvariantCulture), report.Discount.ToString("0.00", CultureInfo.InvariantCulture),
                    report.ServiceCharge.ToString("0.00", CultureInfo.InvariantCulture), report.VatAmount.ToString("0.00", CultureInfo.InvariantCulture),
                    report.StockValue.ToString("0.00", CultureInfo.InvariantCulture), report.PendingCount.ToString()
                }));
                csv.AppendLine();
                csv.AppendLine("PAYMENT MIX");
                csv.AppendLine("Method,Bills,Total");
                foreach (ReportPayment payment in report.Payments)
                    csv.AppendLine(Escape(PaymentLabel(payment.Method)) + "," + payment.BillCount + "," +
                                   payment.Total.ToString("0.00", CultureInfo.InvariantCulture));
                csv.AppendLine();
                csv.AppendLine("TOP PRODUCTS");
                csv.AppendLine("Product,Quantity,Revenue");
                foreach (ReportProduct product in report.TopProducts)
                    csv.AppendLine(Escape(product.Description) + "," + product.Quantity.ToString("0.###", CultureInfo.InvariantCulture) + "," +
                                   product.Revenue.ToString("0.00", CultureInfo.InvariantCulture));
                csv.AppendLine();
                csv.AppendLine("DAILY SALES");
                csv.AppendLine("Date,Bills,Total");
                foreach (ReportDay day in report.Days)
                    csv.AppendLine(Escape(day.Day) + "," + day.BillCount + "," + day.Total.ToString("0.00", CultureInfo.InvariantCulture));
                csv.AppendLine();
                csv.AppendLine("LOW STOCK");
                csv.AppendLine("Product,On hand,Low-stock level,Unit");
                foreach (ReportLowStock item in report.LowStock)
                    csv.AppendLine(Escape(item.Description) + "," + item.Quantity.ToString("0.###", CultureInfo.InvariantCulture) + "," +
                                   item.LowStockLevel.ToString("0.###", CultureInfo.InvariantCulture) + "," + Escape(item.Unit));

                string path = Path.Combine(AppEnv.ExportDir, "report-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
                File.WriteAllText(path, csv.ToString(), new UTF8Encoding(true));
                MessageBox.Show(FindForm(), "Report exported to:\n" + path, "Reports", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception exception)
            {
                MessageBox.Show(FindForm(), "The report could not be exported: " + exception.Message, "Reports",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string Escape(string value)
        {
            string text = value == null ? "" : value;
            if (text.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) < 0) return text;
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        private static string PaymentLabel(string method)
        {
            switch ((method ?? "").ToLowerInvariant())
            {
                case "cash": return "Cash";
                case "card": return "Card";
                case "qr": return "QR / transfer";
                case "transfer": return "Bank transfer";
                default: return string.IsNullOrEmpty(method) ? "Other" : method;
            }
        }

        private Control FindControl(string name)
        {
            foreach (Control control in Body.Controls) if (control.Name == name) return control;
            return null;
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

        private sealed class ReportCanvas : Control
        {
            private const float DailyChartHeight = 228f;
            public ShopReport Report;
            public Shop Shop;
            public float MeasuredHeight { get { return Measure(); } }

            public ReportCanvas()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
                BackColor = Theme.Bg;
            }

            private float Measure()
            {
                if (Report == null) return 420f;
                return 548f + 42f + DailyChartHeight + Report.Payments.Count * 26f + Report.TopProducts.Count * 26f +
                       Report.Days.Count * 26f + Report.LowStock.Count * 26f;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Theme.SetQuality(g);
                g.Clear(Theme.Bg);
                if (Report == null || Shop == null) return;

                float left = 18f;
                float rightPad = 18f;
                float width = Width - left - rightPad;
                float y = 8f;
                string currency = Shop.CurrencySymbol;

                Theme.Text(g, "Shop summary", Theme.Bold(16f), Theme.Ink, new RectangleF(left, y, width, 28),
                    StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, "Completed sales only · generated " + DateTime.Now.ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture),
                    Theme.Font(9f), Theme.Muted, new RectangleF(left, y + 26, width, 18), StringAlignment.Near, StringAlignment.Center, false, false);
                y += 54f;

                float gap = 12f;
                float cardWidth = (width - gap * 3f) / 4f;
                DrawCard(g, left, y, cardWidth, "Revenue", Money.Format(Report.Total, currency), "Completed sales", Theme.Green);
                DrawCard(g, left + cardWidth + gap, y, cardWidth, "Bills", Report.BillCount.ToString(), "Receipts issued", Theme.Brand);
                DrawCard(g, left + (cardWidth + gap) * 2f, y, cardWidth, "Items sold", Quantity.Format(Report.ItemCount), "Units / portions", Theme.Blue);
                DrawCard(g, left + (cardWidth + gap) * 3f, y, cardWidth, "Average bill", Money.Format(Report.AverageBill, currency), "Revenue per bill", Theme.Amber);
                y += 108f;

                DrawDailyRevenueChart(g, left, ref y, width, Report, currency);

                DrawSection(g, ref y, "Sales totals");
                DrawLine(g, left, ref y, width, "Subtotal", Money.Format(Report.Subtotal, currency));
                DrawLine(g, left, ref y, width, "Discounts", "−" + Money.Format(Report.Discount, currency));
                DrawLine(g, left, ref y, width, "Service charge", Money.Format(Report.ServiceCharge, currency));
                DrawLine(g, left, ref y, width, "VAT", Money.Format(Report.VatAmount, currency));
                DrawLine(g, left, ref y, width, "Total collected", Money.Format(Report.Total, currency));
                DrawLine(g, left, ref y, width, "Stock value on hand", Money.Format(Report.StockValue, currency));
                DrawLine(g, left, ref y, width, "Pending bills", Report.PendingCount.ToString());
                DrawLine(g, left, ref y, width, "Active products", Report.ProductCount.ToString());

                DrawSection(g, ref y, "Payment mix");
                if (Report.Payments.Count == 0) Empty(g, left, ref y, width);
                foreach (ReportPayment payment in Report.Payments)
                {
                    DrawColumns(g, left, ref y, width, PaymentLabel(payment.Method), payment.BillCount + " bill" + (payment.BillCount == 1 ? "" : "s"),
                        Money.Format(payment.Total, currency), Theme.Ink, Theme.InkSoft);
                }

                DrawSection(g, ref y, "Top products");
                if (Report.TopProducts.Count == 0) Empty(g, left, ref y, width);
                foreach (ReportProduct product in Report.TopProducts)
                {
                    DrawColumns(g, left, ref y, width, product.Description, Quantity.Format(product.Quantity) + " sold",
                        Money.Format(product.Revenue, currency), Theme.Ink, Theme.InkSoft);
                }

                DrawSection(g, ref y, "Daily sales");
                if (Report.Days.Count == 0) Empty(g, left, ref y, width);
                foreach (ReportDay day in Report.Days)
                {
                    string label;
                    DateTime parsed;
                    label = DateTime.TryParseExact(day.Day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed)
                        ? parsed.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) : day.Day;
                    DrawColumns(g, left, ref y, width, label, day.BillCount + " bill" + (day.BillCount == 1 ? "" : "s"),
                        Money.Format(day.Total, currency), Theme.Ink, Theme.InkSoft);
                }

                DrawSection(g, ref y, "Low stock");
                if (Report.LowStock.Count == 0) Empty(g, left, ref y, width);
                foreach (ReportLowStock item in Report.LowStock)
                {
                    DrawColumns(g, left, ref y, width, item.Description,
                        Quantity.WithUnit(item.Quantity, item.Unit) + " on hand",
                        "Low level " + Quantity.Format(item.LowStockLevel), Theme.Ink, Theme.InkSoft);
                }
            }

            private static void DrawCard(Graphics g, float left, float top, float width, string label, string value, string hint, Color accent)
            {
                RectangleF rect = new RectangleF(left, top, width, 94f);
                using (GraphicsPath path = Theme.RoundRect(rect, 12f))
                using (SolidBrush fill = new SolidBrush(Theme.Surface))
                using (Pen pen = new Pen(Theme.Line, 1f))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(pen, path);
                }
                using (SolidBrush dot = new SolidBrush(accent)) g.FillEllipse(dot, left + 14, top + 16, 8, 8);
                Theme.Text(g, label, Theme.Font(8.5f), Theme.Muted, new RectangleF(left + 28, top + 10, width - 40, 18),
                    StringAlignment.Near, StringAlignment.Center, false, true);
                float valueSize = 16f;
                Font valueFont = Theme.Bold(valueSize);
                while (valueSize > 9.5f && g.MeasureString(value, valueFont).Width > width - 28f)
                {
                    valueSize -= 0.5f;
                    valueFont = Theme.Bold(valueSize);
                }
                Theme.Text(g, value, valueFont, Theme.Ink, new RectangleF(left + 14, top + 30, width - 28, 28),
                    StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, hint, Theme.Font(8f), Theme.Muted, new RectangleF(left + 14, top + 62, width - 28, 16),
                    StringAlignment.Near, StringAlignment.Center, false, false);
            }

            private static void DrawDailyRevenueChart(Graphics g, float left, ref float y, float width, ShopReport report, string currency)
            {
                DrawSection(g, ref y, "Daily revenue comparison");

                RectangleF card = new RectangleF(left, y, width, DailyChartHeight);
                using (GraphicsPath path = Theme.RoundRect(card, 12f))
                using (SolidBrush fill = new SolidBrush(Theme.Surface))
                using (Pen pen = new Pen(Theme.Line, 1f))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(pen, path);
                }

                List<DailyPoint> days = BuildDailySeries(report);
                double max = 0d;
                double total = 0d;
                int best = 0;
                for (int i = 0; i < days.Count; i++)
                {
                    total += days[i].Total;
                    if (days[i].Total > max)
                    {
                        max = days[i].Total;
                        best = i;
                    }
                }
                if (days.Count == 0 || max <= 0d)
                {
                    Theme.Text(g, "No sales for this period.", Theme.Font(9.5f), Theme.Muted,
                        new RectangleF(left + 16f, y + (DailyChartHeight - 22f) / 2f, width - 32f, 22f),
                        StringAlignment.Center, StringAlignment.Center, false, true);
                    y += DailyChartHeight;
                    return;
                }

                float innerLeft = left + 16f;
                float innerRight = left + width - 16f;
                float innerWidth = innerRight - innerLeft;
                float plotLeft = innerLeft + 52f;
                float plotRight = innerRight;
                float plotTop = y + 48f;
                float plotBottom = y + DailyChartHeight - 28f;
                float plotHeight = plotBottom - plotTop;

                Theme.Text(g, "Peak " + days[best].Day.ToString("d MMM", CultureInfo.InvariantCulture) + "  ·  " +
                    ShortMoney(max, currency), Theme.Bold(8.8f), Theme.InkSoft,
                    new RectangleF(innerLeft, y + 10f, innerWidth * 0.56f, 18f),
                    StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, "Average " + ShortMoney(total / days.Count, currency) + " / day",
                    Theme.Font(8.5f), Theme.Muted,
                    new RectangleF(innerLeft + innerWidth * 0.50f, y + 10f, innerWidth * 0.50f, 18f),
                    StringAlignment.Far, StringAlignment.Center, false, true);

                for (int step = 0; step <= 2; step++)
                {
                    float ratio = step / 2f;
                    float lineY = plotBottom - plotHeight * ratio;
                    using (Pen grid = new Pen(step == 0 ? Theme.LineStrong : Theme.Alpha(Theme.Line, 150), 1f))
                        g.DrawLine(grid, plotLeft, lineY, plotRight, lineY);
                    Theme.Text(g, step == 0 ? "0" : ShortMoney(max * ratio, currency), Theme.Font(7.5f), Theme.Muted,
                        new RectangleF(left + 8f, lineY - 8f, 54f, 16f),
                        StringAlignment.Far, StringAlignment.Center, false, false);
                }

                float slot = (plotRight - plotLeft) / days.Count;
                float barWidth = Math.Max(3f, Math.Min(30f, slot * 0.64f));
                using (SolidBrush normalBrush = new SolidBrush(Theme.Alpha(Theme.Blue, Theme.IsDark ? 215 : 195)))
                using (SolidBrush peakBrush = new SolidBrush(Theme.Brand))
                {
                    for (int i = 0; i < days.Count; i++)
                    {
                        if (days[i].Total <= 0d) continue;
                        float barHeight = Math.Max(2f, (float)(days[i].Total / max * plotHeight));
                        float x = plotLeft + slot * i + (slot - barWidth) / 2f;
                        RectangleF bar = new RectangleF(x, plotBottom - barHeight, barWidth, barHeight);
                        using (GraphicsPath path = Theme.RoundTop(bar, Math.Min(4f, barWidth / 2f)))
                            g.FillPath(i == best ? peakBrush : normalBrush, path);
                    }
                }

                bool labelAll = days.Count <= 7;
                for (int i = 0; i < days.Count; i++)
                {
                    if ((!labelAll && i != best) || days[i].Total <= 0d) continue;
                    float barHeight = Math.Max(2f, (float)(days[i].Total / max * plotHeight));
                    float centerX = plotLeft + slot * i + slot / 2f;
                    float labelWidth = labelAll ? Math.Max(44f, slot - 4f) : 90f;
                    float labelLeft = Math.Max(plotLeft, Math.Min(centerX - labelWidth / 2f, plotRight - labelWidth));
                    Theme.Text(g, ShortMoney(days[i].Total, currency),
                        i == best ? Theme.Bold(7.8f) : Theme.Font(7.5f),
                        i == best ? Theme.Brand : Theme.Muted,
                        new RectangleF(labelLeft, plotBottom - barHeight - 16f, labelWidth, 14f),
                        StringAlignment.Center, StringAlignment.Center, false, false);
                }

                for (int i = 0; i < days.Count; i++)
                {
                    string label = days.Count <= 7
                        ? days[i].Day.ToString("ddd d", CultureInfo.InvariantCulture)
                        : days[i].Day.Day.ToString(CultureInfo.InvariantCulture);
                    Theme.Text(g, label, Theme.Font(7.4f), i == best ? Theme.Brand : Theme.Muted,
                        new RectangleF(plotLeft + slot * i, plotBottom + 6f, slot, 16f),
                        StringAlignment.Center, StringAlignment.Center, false, false);
                }

                y += DailyChartHeight;
            }

            private static List<DailyPoint> BuildDailySeries(ShopReport report)
            {
                Dictionary<string, ReportDay> byDay = new Dictionary<string, ReportDay>();
                foreach (ReportDay day in report.Days) byDay[day.Day] = day;
                List<DailyPoint> points = new List<DailyPoint>();
                DateTime last = report.To.Date.AddDays(-1);
                for (DateTime day = report.From.Date; day <= last; day = day.AddDays(1))
                {
                    ReportDay found;
                    DailyPoint point = new DailyPoint();
                    point.Day = day;
                    point.Total = byDay.TryGetValue(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), out found)
                        ? found.Total : 0d;
                    points.Add(point);
                }
                return points;
            }

            private static string ShortMoney(double value, string symbol)
            {
                double absolute = Math.Abs(value);
                if (absolute >= 1000000d)
                    return symbol + (value / 1000000d).ToString("0.0", CultureInfo.InvariantCulture) + "M";
                if (absolute >= 1000d)
                    return symbol + (value / 1000d).ToString("0.0", CultureInfo.InvariantCulture) + "K";
                return symbol + value.ToString("0", CultureInfo.InvariantCulture);
            }

            private sealed class DailyPoint
            {
                public DateTime Day;
                public double Total;
            }

            private static void DrawSection(Graphics g, ref float y, string title)
            {
                y += 14f;
                Theme.Text(g, title, Theme.Bold(11.5f), Theme.Ink, new RectangleF(18, y, 500, 22),
                    StringAlignment.Near, StringAlignment.Center, false, true);
                y += 28f;
                using (Pen pen = new Pen(Theme.Line, 1f)) g.DrawLine(pen, 18, y - 4, 100, y - 4);
            }

            private static void DrawLine(Graphics g, float left, ref float y, float width, string label, string value)
            {
                Theme.Text(g, label, Theme.Font(9f), Theme.Muted, new RectangleF(left, y, width * .7f, 20),
                    StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, value, Theme.Bold(9.5f), Theme.Ink, new RectangleF(left + width * .7f, y, width * .3f, 20),
                    StringAlignment.Far, StringAlignment.Center, false, true);
                y += 23f;
            }

            private static void DrawColumns(Graphics g, float left, ref float y, float width, string first, string second, string third, Color ink, Color muted)
            {
                Theme.Text(g, first, Theme.Font(9f), ink, new RectangleF(left, y, width * .52f, 20),
                    StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, second, Theme.Font(8.7f), muted, new RectangleF(left + width * .52f, y, width * .22f, 20),
                    StringAlignment.Far, StringAlignment.Center, false, true);
                Theme.Text(g, third, Theme.Bold(9f), ink, new RectangleF(left + width * .75f, y, width * .25f, 20),
                    StringAlignment.Far, StringAlignment.Center, false, true);
                y += 24f;
                using (Pen pen = new Pen(Theme.Line, .6f)) g.DrawLine(pen, left, y - 4, left + width, y - 4);
            }

            private static void Empty(Graphics g, float left, ref float y, float width)
            {
                Theme.Text(g, "No data for this period.", Theme.Font(9f), Theme.Muted, new RectangleF(left, y, width, 20),
                    StringAlignment.Near, StringAlignment.Center, false, false);
                y += 24f;
            }
        }
    }
}
