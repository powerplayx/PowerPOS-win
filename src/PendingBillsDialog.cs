using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>List of held bills: resume to continue, or delete.</summary>
    public sealed class PendingBillsDialog : ModalForm
    {
        private readonly Repo _repo;
        private readonly Shop _shop;
        private readonly User _user;
        private readonly Panel _list;
        private readonly Panel _empty;
        private readonly Dictionary<long, string> _productNames = new Dictionary<long, string>();
        private readonly List<PendingBillRow> _rows = new List<PendingBillRow>();

        public PendingBill ResumedBill { get; private set; }

        public PendingBillsDialog(Repo repo, Shop shop, User user)
            : base("Pending bills", "Held orders at " + shop.Name + " · resume one to continue.", 860, 660)
        {
            _repo = repo;
            _shop = shop;
            _user = user;

            foreach (Product product in _repo.GetProducts(_shop.Id)) _productNames[product.Id] = product.Description;

            _list = new Panel();
            _list.BackColor = Theme.Surface;
            _list.AutoScroll = true;
            Body.Controls.Add(_list);

            _empty = new Panel();
            _empty.BackColor = Theme.Surface;
            _empty.Paint += PaintEmpty;
            Body.Controls.Add(_empty);

            AddFooterButton("Done", ButtonVariant.Outline, 110, delegate { DialogResult = DialogResult.Cancel; Close(); }, IconKind.Check);
            Body.Resize += delegate { LayoutBody(); };
            Shown += delegate { LayoutBody(); };
            LoadBills();
        }

        private void LayoutBody()
        {
            _list.SetBounds(24, 8, Body.Width - 48, Body.Height - 16);
            _empty.SetBounds(24, 8, Body.Width - 48, Body.Height - 16);
            LayoutRows();
        }

        private void LoadBills()
        {
            foreach (PendingBillRow row in _rows)
            {
                _list.Controls.Remove(row);
                row.Dispose();
            }
            _rows.Clear();
            List<PendingBill> bills = _repo.GetPendingBills(_shop.Id);
            if (bills.Count == 0)
            {
                _empty.Visible = true;
                _empty.BringToFront();
                _empty.Invalidate();
                return;
            }
            _empty.Visible = false;
            foreach (PendingBill bill in bills)
            {
                PendingBillRow row = new PendingBillRow();
                row.Bill = bill;
                row.CurrencySymbol = _shop.CurrencySymbol;
                row.ProductNames = _productNames;
                row.CanDelete = _user.CanDeletePending;
                row.ResumeRequested += delegate(object sender, EventArgs e) { Resume(((PendingBillRow)sender).Bill); };
                row.DeleteRequested += delegate(object sender, EventArgs e) { Delete(((PendingBillRow)sender).Bill); };
                _list.Controls.Add(row);
                _rows.Add(row);
            }
            LayoutRows();
        }

        private void LayoutRows()
        {
            int width = Math.Max(300, _list.ClientSize.Width - 22);
            int y = 4;
            foreach (PendingBillRow row in _rows)
            {
                row.SetBounds(6, y, width, 108);
                y += 116;
            }
            _list.AutoScrollMinSize = new Size(0, Math.Max(0, y));
        }

        private void Resume(PendingBill bill)
        {
            if (bill == null) return;
            List<long> ids = new List<long>();
            foreach (PendingItem item in bill.Items) ids.Add(item.ProductId);
            foreach (long id in ids)
            {
                Product product = _repo.GetProduct(id);
                if (product == null || !product.Active)
                {
                    MessageBox.Show(FindForm(), "A product on this bill is no longer available. Add the product again or delete the bill.",
                        "Pending bill", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            ResumedBill = bill;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void Delete(PendingBill bill)
        {
            if (!_user.CanDeletePending)
            {
                MessageBox.Show(FindForm(), "Only an Administrator or Manager can delete a held bill.", "Pending bill",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            DialogResult confirm = MessageBox.Show(FindForm(), "Delete this pending bill? This cannot be undone.",
                "Delete pending bill", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (confirm != DialogResult.Yes) return;
            try
            {
                _repo.DeletePendingBill(_shop.Id, bill.Id);
                LoadBills();
            }
            catch (DataException exception)
            {
                MessageBox.Show(FindForm(), exception.Message, "Pending bill", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PaintEmpty(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            float centerX = _empty.Width / 2f;
            using (SolidBrush circle = new SolidBrush(Theme.SurfaceTint)) g.FillEllipse(circle, centerX - 38, 90, 76, 76);
            Theme.DrawIcon(g, IconKind.Clock, new RectangleF(centerX - 21, 107, 42, 42), Theme.MutedLight, 1.6f);
            Theme.Text(g, "No pending bills", Theme.Bold(13f), Theme.Ink, new RectangleF(20, 186, _empty.Width - 40, 26), StringAlignment.Center, StringAlignment.Center, false, true);
            Theme.Text(g, "Hold an order from the register and it will appear here with its short note.", Theme.Font(9.5f), Theme.Muted, new RectangleF(60, 216, _empty.Width - 120, 44), StringAlignment.Center, StringAlignment.Near, true, false);
        }
    }

    public sealed class PendingBillRow : Control
    {
        public PendingBill Bill;
        public string CurrencySymbol = "฿";
        public Dictionary<long, string> ProductNames = new Dictionary<long, string>();
        public bool CanDelete;
        public event EventHandler ResumeRequested;
        public event EventHandler DeleteRequested;

        private readonly FlatButton _resume;
        private readonly IconButton _delete;
        private bool _hover;

        public PendingBillRow()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            _resume = new FlatButton();
            _resume.Text = "Resume";
            _resume.Variant = ButtonVariant.Soft;
            _resume.Icon = IconKind.ChevronRight;
            _resume.IconSize = 14;
            _resume.Font = Theme.Bold(9f);
            _resume.Size = new Size(96, 34);
            _resume.Click += delegate { if (ResumeRequested != null) ResumeRequested(this, EventArgs.Empty); };
            Controls.Add(_resume);

            _delete = new IconButton();
            _delete.Icon = IconKind.Trash;
            _delete.Size = new Size(32, 32);
            _delete.IconColor = Theme.Muted;
            _delete.Click += delegate { if (DeleteRequested != null) DeleteRequested(this, EventArgs.Empty); };
            Controls.Add(_delete);

            DoubleClick += delegate { if (ResumeRequested != null) ResumeRequested(this, EventArgs.Empty); };
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _resume.Location = new Point(Width - 146, 52);
            _delete.Location = new Point(Width - 42, 53);
            _delete.Visible = CanDelete;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            if (Bill == null) return;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Theme.RoundRect(rect, 12f))
            {
                using (SolidBrush brush = new SolidBrush(_hover ? Theme.SurfaceSoft : Theme.Surface)) g.FillPath(brush, path);
                using (Pen pen = new Pen(_hover ? Theme.LineStrong : Theme.Line, 1f)) g.DrawPath(pen, path);
            }
            string note = Bill.Note.Length > 0 ? Bill.Note : "Held bill #" + Bill.Id;
            Theme.Text(g, note, Theme.Bold(11f), Theme.Ink, new RectangleF(18, 12, Width - 170, 22), StringAlignment.Near, StringAlignment.Center, false, true);
            string summary = Summary();
            Theme.Text(g, summary, Theme.Font(8.8f), Theme.InkSoft, new RectangleF(18, 38, Width - 170, 20), StringAlignment.Near, StringAlignment.Center, false, true);
            string meta = Bill.CashierName + "  ·  Dining " + PendingChip.DiningLabel(Bill.OrderStartedAt) + "  ·  " + Quantity.Format(Bill.ItemCount) + " items";
            Theme.Text(g, meta, Theme.Font(8.5f), Theme.Muted, new RectangleF(18, 62, Width - 170, 18), StringAlignment.Near, StringAlignment.Center, false, true);
            string floor = Bill.CreatedAt.ToString("MMM d · HH:mm");
            Theme.Text(g, "Held " + floor, Theme.Font(8.2f), Theme.MutedLight, new RectangleF(18, 82, Width - 170, 16), StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.Text(g, Money.Format(Bill.Total, CurrencySymbol), Theme.Bold(13f), Theme.BrandDeep, new RectangleF(Width - 250, 12, 228, 24), StringAlignment.Far, StringAlignment.Center, false, true);
        }

        private string Summary()
        {
            Dictionary<string, double> groups = new Dictionary<string, double>();
            List<string> order = new List<string>();
            foreach (PendingItem item in Bill.Items)
            {
                string name;
                if (!ProductNames.TryGetValue(item.ProductId, out name)) name = "Product #" + item.ProductId;
                if (!groups.ContainsKey(name)) { groups[name] = 0d; order.Add(name); }
                groups[name] += item.Qty;
            }
            List<string> parts = new List<string>();
            int index = 0;
            foreach (string name in order)
            {
                if (index >= 3) { parts.Add("…"); break; }
                parts.Add(Quantity.Format(groups[name]) + "× " + name);
                index++;
            }
            if (parts.Count == 0) return "No items";
            return string.Join("  ·  ", parts.ToArray());
        }
    }
}
