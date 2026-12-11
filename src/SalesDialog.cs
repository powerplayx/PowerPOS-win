using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>Today's totals and recent sales, with receipt reprint and CSV export.</summary>
    public sealed class SalesDialog : ModalForm
    {
        private readonly Repo _repo;
        private readonly Shop _shop;
        private readonly User _user;
        private readonly Panel _list;
        private readonly Panel _empty;
        private readonly List<SaleRow> _rows = new List<SaleRow>();
        private readonly DayStats _stats;

        public SalesDialog(Repo repo, Shop shop, User user)
            : base("Sales", "Today's activity and recent receipts", 920, 680)
        {
            _repo = repo;
            _shop = shop;
            _user = user;
            _stats = _repo.GetDayStats(_shop.Id);

            StatCard revenue = new StatCard();
            revenue.Label = "Today's revenue";
            revenue.Value = Money.Format(_stats.Revenue, _shop.CurrencySymbol);
            revenue.Hint = "Completed sales";
            revenue.Icon = IconKind.Trend;
            revenue.Accent = Theme.Green;
            Body.Controls.Add(revenue);

            StatCard bills = new StatCard();
            bills.Label = "Bills today";
            bills.Value = _stats.BillCount.ToString();
            bills.Hint = "Receipts issued";
            bills.Icon = IconKind.Receipt;
            bills.Accent = Theme.Brand;
            Body.Controls.Add(bills);

            StatCard pending = new StatCard();
            pending.Label = "Held bills";
            pending.Value = _stats.PendingCount.ToString();
            pending.Hint = "Waiting to resume";
            pending.Icon = IconKind.Clock;
            pending.Accent = Theme.Amber;
            Body.Controls.Add(pending);

            Label listLabel = new Label();
            listLabel.AutoSize = false;
            listLabel.BackColor = Color.Transparent;
            listLabel.ForeColor = Theme.Ink;
            listLabel.Font = Theme.Bold(9.5f);
            listLabel.TextAlign = ContentAlignment.MiddleLeft;
            listLabel.Text = "Recent sales";
            Body.Controls.Add(listLabel);
            listLabel.Name = "listLabel";

            _list = new Panel();
            _list.BackColor = Theme.Surface;
            _list.AutoScroll = true;
            Body.Controls.Add(_list);

            _empty = new Panel();
            _empty.BackColor = Theme.Surface;
            _empty.Paint += PaintEmpty;
            Body.Controls.Add(_empty);

            AddFooterButton("Close", ButtonVariant.Outline, 100, delegate { DialogResult = DialogResult.OK; Close(); }, null);
            AddFooterButton("Export CSV", ButtonVariant.Outline, 132, delegate { ExportCsv(); }, IconKind.Upload);

            LoadSales();
            Body.Resize += delegate { LayoutBody(); };
            Shown += delegate { LayoutBody(); };
        }

        private void LoadSales()
        {
            foreach (SaleRow row in _rows) { _list.Controls.Remove(row); row.Dispose(); }
            _rows.Clear();
            List<SaleSummary> sales = _repo.GetRecentSales(_shop.Id, 50);
            _empty.Visible = sales.Count == 0;
            if (sales.Count == 0)
            {
                _empty.BringToFront();
                _empty.Invalidate();
                return;
            }
            foreach (SaleSummary sale in sales)
            {
                SaleRow row = new SaleRow();
                row.Sale = sale;
                row.CurrencySymbol = _shop.CurrencySymbol;
                row.OpenRequested += delegate(object sender, EventArgs e) { OpenReceipt(((SaleRow)sender).Sale); };
                _list.Controls.Add(row);
                _rows.Add(row);
            }
        }

        private void LayoutBody()
        {
            int left = 26;
            int width = Body.Width - 52;
            int cardWidth = (width - 24) / 3;
            int index = 0;
            foreach (Control control in Body.Controls)
            {
                if (control is StatCard)
                {
                    control.SetBounds(left + index * (cardWidth + 12), 6, cardWidth, 84);
                    index++;
                }
            }
            Control listLabel = null;
            foreach (Control control in Body.Controls) if (control.Name == "listLabel") listLabel = control;
            if (listLabel != null) listLabel.SetBounds(left, 104, width, 18);
            int listTop = 126;
            _list.SetBounds(left, listTop, width, Body.Height - listTop - 6);
            _empty.SetBounds(left, listTop, width, Body.Height - listTop - 6);
            LayoutRows();
        }

        private void LayoutRows()
        {
            int width = Math.Max(240, _list.ClientSize.Width - 22);
            int y = 2;
            foreach (SaleRow row in _rows)
            {
                row.SetBounds(4, y, width, 68);
                y += 74;
            }
            _list.AutoScrollMinSize = new Size(0, Math.Max(0, y));
        }

        private void OpenReceipt(SaleSummary summary)
        {
            if (summary == null) return;
            SaleResult sale = _repo.GetSale(summary.Id);
            if (sale == null)
            {
                MessageBox.Show(FindForm(), "That sale could not be loaded.", "Sales", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            using (ReceiptDialog dialog = new ReceiptDialog(_repo, sale))
            {
                ModalHost.Show(FindForm(), dialog);
            }
        }

        private void ExportCsv()
        {
            try
            {
                List<SaleSummary> sales = _repo.GetRecentSales(_shop.Id, 1000);
                StringBuilder builder = new StringBuilder();
                builder.AppendLine("receipt,date,cashier,payment,items,total,paid,status");
                foreach (SaleSummary sale in sales)
                {
                    builder.Append(Escape(sale.ReceiptNo)).Append(',');
                    builder.Append(Escape(sale.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"))).Append(',');
                    builder.Append(Escape(sale.CashierName)).Append(',');
                    builder.Append(Escape(sale.PaymentMethod)).Append(',');
                    builder.Append(sale.ItemCount.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(',');
                    builder.Append(sale.Total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',');
                    builder.Append(sale.Paid.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',');
                    builder.AppendLine(Escape(sale.Status));
                }
                string path = Path.Combine(AppEnv.ExportDir, "sales-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
                File.WriteAllText(path, builder.ToString(), new UTF8Encoding(true));
                MessageBox.Show(FindForm(), "Sales exported to:\n" + path, "PowerPOS win", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception exception)
            {
                MessageBox.Show(FindForm(), "The export failed: " + exception.Message, "PowerPOS win", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string Escape(string value)
        {
            string text = value ?? "";
            if (text.IndexOfAny(new char[] { ',', '"', '\n', '\r' }) < 0) return text;
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        private void PaintEmpty(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            float centerX = _empty.Width / 2f;
            using (SolidBrush circle = new SolidBrush(Theme.SurfaceTint)) g.FillEllipse(circle, centerX - 38, 80, 76, 76);
            Theme.DrawIcon(g, IconKind.Receipt, new RectangleF(centerX - 21, 97, 42, 42), Theme.MutedLight, 1.6f);
            Theme.Text(g, "No sales yet", Theme.Bold(13f), Theme.Ink, new RectangleF(20, 176, _empty.Width - 40, 26), StringAlignment.Center, StringAlignment.Center, false, true);
            Theme.Text(g, "Complete a sale from the register and it will appear here.", Theme.Font(9.5f), Theme.Muted, new RectangleF(60, 206, _empty.Width - 120, 40), StringAlignment.Center, StringAlignment.Near, true, false);
        }

        private sealed class StatCard : Control
        {
            public string Label = "";
            public string Value = "";
            public string Hint = "";
            public IconKind Icon = IconKind.Receipt;
            public Color Accent = Theme.Brand;

            public StatCard()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Theme.SetQuality(g);
                RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (GraphicsPath path = Theme.RoundRect(rect, 12f))
                {
                    using (SolidBrush brush = new SolidBrush(Theme.SurfaceSoft)) g.FillPath(brush, path);
                    using (Pen pen = new Pen(Theme.Line, 1f)) g.DrawPath(pen, path);
                }
                using (SolidBrush circle = new SolidBrush(Theme.Alpha(Accent, 26))) g.FillEllipse(circle, Width - 58, 16, 40, 40);
                Theme.DrawIcon(g, Icon, new RectangleF(Width - 48, 26, 20, 20), Accent, 1.7f);
                Theme.Text(g, Label, Theme.Font(8.8f), Theme.Muted, new RectangleF(16, 10, Width - 80, 18), StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, Value, Theme.Bold(17f), Theme.Ink, new RectangleF(16, 30, Width - 80, 30), StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, Hint, Theme.Font(8f), Theme.MutedLight, new RectangleF(16, 62, Width - 32, 14), StringAlignment.Near, StringAlignment.Center, false, true);
            }
        }

        private sealed class SaleRow : Control
        {
            public SaleSummary Sale;
            public string CurrencySymbol = "฿";
            public event EventHandler OpenRequested;
            private bool _hover;

            public SaleRow()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnClick(EventArgs e) { if (OpenRequested != null) OpenRequested(this, EventArgs.Empty); base.OnClick(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Theme.SetQuality(g);
                if (Sale == null) return;
                RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (GraphicsPath path = Theme.RoundRect(rect, 10f))
                {
                    using (SolidBrush brush = new SolidBrush(_hover ? Theme.SurfaceSoft : Theme.Surface)) g.FillPath(brush, path);
                    using (Pen pen = new Pen(_hover ? Theme.LineStrong : Theme.Line, 1f)) g.DrawPath(pen, path);
                }
                Theme.DrawIcon(g, IconKind.Receipt, new RectangleF(14, 22, 24, 24), Theme.Muted, 1.5f);
                Theme.Text(g, Sale.ReceiptNo, Theme.Bold(9.5f), Theme.Ink, new RectangleF(48, 12, Width - 300, 20), StringAlignment.Near, StringAlignment.Center, false, true);
                string meta = Sale.CreatedAt.ToString("MMM d · HH:mm") + "  ·  " + (string.IsNullOrEmpty(Sale.CashierName) ? "Staff" : Sale.CashierName) + "  ·  " + ReceiptRenderer.PaymentLabel(Sale.PaymentMethod);
                Theme.Text(g, meta, Theme.Font(8.5f), Theme.Muted, new RectangleF(48, 34, Width - 300, 18), StringAlignment.Near, StringAlignment.Center, false, true);
                string items = Sale.ItemCount + " item" + (Sale.ItemCount == 1 ? "" : "s");
                Theme.Text(g, items, Theme.Font(8.5f), Theme.InkSoft, new RectangleF(Width - 250, 12, 100, 20), StringAlignment.Far, StringAlignment.Center, false, true);
                Theme.Text(g, Money.Format(Sale.Total, CurrencySymbol), Theme.Bold(11.5f), Theme.Ink, new RectangleF(Width - 142, 34, 128, 22), StringAlignment.Far, StringAlignment.Center, false, true);
            }
        }
    }
}
