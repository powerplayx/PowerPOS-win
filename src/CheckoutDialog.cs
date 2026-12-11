using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>Take payment: method, cash received, change, note and complete sale.</summary>
    public sealed class CheckoutDialog : ModalForm
    {
        private readonly Repo _repo;
        private readonly Shop _shop;
        private readonly User _user;
        private readonly List<CartLine> _lines = new List<CartLine>();
        private readonly Dictionary<long, Group> _groups = new Dictionary<long, Group>();
        private readonly OrderTotals _totals;
        private readonly int _tier;

        private TotalCard _totalCard;
        private OrderSummary _summary;
        private Panel _methodRow;
        private FlatButton _cashButton;
        private FlatButton _cardButton;
        private FlatButton _qrButton;
        private Panel _cashPanel;
        private TextField _paid;
        private TextField _note;
        private Label _error;
        private Label _noteLabel;
        private string _method = "cash";
        private readonly double _discount;
        private ChangeBox _change;
        private bool _cancelConfirmed;

        public SaleResult Sale { get; private set; }

        private sealed class Group
        {
            public string Name;
            public string Unit;
            public double Qty;
            public double Total;
        }

        public CheckoutDialog(Repo repo, Shop shop, User user, List<CartLine> lines, double discount, string note, int tier)
            : base("Take payment", "Complete the sale and print a receipt.", 660, 812)
        {
            _repo = repo;
            _shop = shop;
            _user = user;
            _tier = tier < 1 || tier > 3 ? 1 : tier;
            _discount = discount;
            foreach (CartLine line in lines)
            {
                CartLine copy = new CartLine();
                copy.LineId = line.LineId;
                copy.ProductId = line.ProductId;
                copy.Name = line.Name;
                copy.Unit = line.Unit;
                copy.Price = line.Price;
                copy.Qty = line.Qty;
                _lines.Add(copy);
                Group group;
                if (!_groups.TryGetValue(line.ProductId, out group))
                {
                    group = new Group();
                    group.Name = line.Name;
                    group.Unit = line.Unit;
                    _groups[line.ProductId] = group;
                }
                group.Qty += line.Qty;
                group.Total += line.Price * line.Qty;
            }
            _totals = CartMath.Compute(CartMath.Subtotal(_lines), discount, _shop.ServiceChargePercent, _shop.VatPercent);
            BuildUi(note);
            Shown += delegate
            {
                LayoutBody();
                _paid.Focus();
                _paid.SelectAll();
            };
        }

        private void BuildUi(string note)
        {
            _totalCard = new TotalCard();
            _totalCard.Total = _totals.Total;
            _totalCard.LineCount = _lines.Count;
            _totalCard.ItemCount = CartMath.Quantity(_lines);
            _totalCard.CurrencySymbol = _shop.CurrencySymbol;
            Body.Controls.Add(_totalCard);

            _summary = new OrderSummary();
            _summary.Groups = _groups;
            _summary.CurrencySymbol = _shop.CurrencySymbol;
            Body.Controls.Add(_summary);

            _methodRow = new Panel();
            _methodRow.BackColor = Theme.Surface;
            Body.Controls.Add(_methodRow);

            _cashButton = MakeMethod("Cash", IconKind.Banknote);
            _cashButton.Click += delegate { SelectMethod("cash"); };
            _cardButton = MakeMethod("Card", IconKind.Card);
            _cardButton.Click += delegate { SelectMethod("card"); };
            _qrButton = MakeMethod("QR / transfer", IconKind.Qr);
            _qrButton.Click += delegate { SelectMethod("qr"); ShowPromptPay(); };
            _methodRow.Controls.Add(_cashButton);
            _methodRow.Controls.Add(_cardButton);
            _methodRow.Controls.Add(_qrButton);

            _cashPanel = new Panel();
            _cashPanel.BackColor = Theme.Surface;
            _cashPanel.Paint += PaintCash;
            Body.Controls.Add(_cashPanel);

            _paid = new TextField();
            _paid.RightAlign = true;
            _paid.Placeholder = "0.00";
            _paid.Height = 46;
            _paid.Icon = IconKind.Banknote;
            _paid.Inner.Font = Theme.Bold(12f);
            _paid.Text = Money.Value(_totals.Total);
            _paid.Inner.TextChanged += delegate { UpdateChange(); };
            _cashPanel.Controls.Add(_paid);

            string[] quick = new string[] { "Exact", "+100", "+500", "+1000" };
            double[] values = new double[] { _totals.Total, 100d, 500d, 1000d };
            for (int i = 0; i < quick.Length; i++)
            {
                double delta = values[i];
                bool exact = i == 0;
                FlatButton button = new FlatButton();
                button.Text = quick[i];
                button.Variant = ButtonVariant.Outline;
                button.Font = Theme.Font(9f);
                button.Size = new Size(78, 34);
                button.Click += delegate
                {
                    double current;
                    Money.TryParse(_paid.Text, out current);
                    double next = exact ? _totals.Total : Math.Ceiling((current + delta) / 100d) * 100d;
                    _paid.Text = Money.Value(next);
                };
                _cashPanel.Controls.Add(button);
                _quick.Add(button);
            }

            _change = new ChangeBox();
            _change.CurrencySymbol = _shop.CurrencySymbol;
            _cashPanel.Controls.Add(_change);

            _noteLabel = new Label();
            _noteLabel.AutoSize = false;
            _noteLabel.BackColor = Color.Transparent;
            _noteLabel.ForeColor = Theme.InkSoft;
            _noteLabel.Font = Theme.Bold(9f);
            _noteLabel.TextAlign = ContentAlignment.MiddleLeft;
            _noteLabel.Text = "Note  (optional)";
            Body.Controls.Add(_noteLabel);

            _note = new TextField();
            _note.Icon = IconKind.Tag;
            _note.Placeholder = "Table number, customer name…";
            _note.Height = 44;
            _note.Inner.MaxLength = 255;
            _note.Text = note ?? "";
            Body.Controls.Add(_note);

            _error = new Label();
            _error.AutoSize = false;
            _error.BackColor = Color.Transparent;
            _error.ForeColor = Theme.Red;
            _error.Font = Theme.Bold(9f);
            _error.TextAlign = ContentAlignment.MiddleLeft;
            Body.Controls.Add(_error);

            AddFooterButton("Cancel", ButtonVariant.Outline, 110, delegate { CancelSale(); }, null);
            AddFooterButton("Order more", ButtonVariant.Outline, 116, delegate { OrderMore(); }, IconKind.Plus);
            AddFooterButton("Print bill", ButtonVariant.Outline, 126, delegate { PrintPreSaleBill(); }, IconKind.Printer);
            AddFooterButton("Complete sale", ButtonVariant.Primary, 172, delegate { Complete(); }, IconKind.Check);

            Body.Resize += delegate { LayoutBody(); };
            SelectMethod("cash");
        }

        private readonly List<FlatButton> _quick = new List<FlatButton>();

        private FlatButton MakeMethod(string label, IconKind icon)
        {
            FlatButton button = new FlatButton();
            button.Text = label;
            button.Variant = ButtonVariant.Outline;
            button.Icon = icon;
            button.IconSize = 17;
            button.Font = Theme.Bold(9.5f);
            button.Height = 52;
            return button;
        }

        private void ShowPromptPay()
        {
            using (PromptPayQrDialog dialog = new PromptPayQrDialog(_shop, _totals.Total))
            {
                dialog.ShowDialog(FindForm());
            }
        }

        private void PrintPreSaleBill()
        {
            PreSaleBill bill = new PreSaleBill();
            bill.Shop = _shop;
            bill.User = _user;
            bill.Lines = _lines;
            bill.Discount = _totals.Discount;
            bill.Totals = _totals;
            bill.PriceTier = _tier;
            bill.CreatedAt = DateTime.Now;
            PreSaleBillRenderer.Print(FindForm(), bill);
        }
        private void LayoutBody()
        {
            int width = Body.Width - 52;
            int left = 26;
            int y = 8;
            _totalCard.SetBounds(left, y, width, 86);
            y += 94;
            _summary.SetBounds(left, y, width, 138);
            y += 148;
            _methodRow.SetBounds(left, y, width, 52);
            int methodWidth = (width - 16) / 3;
            _cashButton.SetBounds(0, 0, methodWidth, 52);
            _cardButton.SetBounds(methodWidth + 8, 0, methodWidth, 52);
            _qrButton.SetBounds((methodWidth + 8) * 2, 0, width - (methodWidth + 8) * 2, 52);
            y += 64;

            _cashPanel.SetBounds(left, y, width, 154);
            _paid.SetBounds(width - 232, 26, 232, 46);
            int quickX = 0;
            foreach (FlatButton button in _quick)
            {
                button.SetBounds(quickX, 84, 78, 34);
                quickX += 84;
            }
            _change.SetBounds(width - 232, 84, 232, 56);

            y += 164;
            _noteLabel.SetBounds(left, y, width, 18);
            _note.SetBounds(left, y + 20, width, 44);
            y += 72;
            _error.SetBounds(left, y, width, 22);
        }

        private void SelectMethod(string method)
        {
            _method = method;
            SetSelected(_cashButton, method == "cash");
            SetSelected(_cardButton, method == "card");
            SetSelected(_qrButton, method == "qr" || method == "transfer");
            bool cash = method == "cash";
            _cashPanel.Visible = cash;
            _noteLabel.Visible = true;
            _note.Visible = true;
            if (!cash)
            {
                _paid.Text = Money.Value(_totals.Total);
            }
            LayoutBody();
            UpdateChange();
        }

        private static void SetSelected(FlatButton button, bool selected)
        {
            button.Variant = selected ? ButtonVariant.Primary : ButtonVariant.Outline;
            button.Invalidate();
        }

        private void UpdateChange()
        {
            double paid;
            if (!Money.TryParse(_paid.Text, out paid)) paid = 0d;
            _change.Paid = paid;
            _change.Due = _totals.Total;
            _change.Invalidate();
        }

        private void PaintCash(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            Theme.Text(g, "Cash received", Theme.Font(9f), Theme.Muted, new RectangleF(0, 4, 200, 20), StringAlignment.Near, StringAlignment.Center, false, false);
            Theme.Text(g, "Quick cash", Theme.Font(8.5f), Theme.Muted, new RectangleF(0, 62, 200, 18), StringAlignment.Near, StringAlignment.Center, false, false);
        }

        private void Complete()
        {
            double paid;
            if (_method == "cash")
            {
                if (!Money.TryParse(_paid.Text, out paid))
                {
                    ShowError("Enter the cash amount received.");
                    return;
                }
            }
            else
            {
                paid = _totals.Total;
            }
            if (_method == "cash" && paid + 0.0001 < _totals.Total)
            {
                ShowError("The amount received is less than the total due.");
                return;
            }

            SaleRequest request = new SaleRequest();
            request.ShopId = _shop.Id;
            request.UserId = _user.Id;
            request.PriceTier = _tier;
            request.Items = _lines;
            request.Discount = _totals.Discount;
            request.Paid = paid;
            request.PaymentMethod = _method;
            request.Note = _note.Text.Trim();
            try
            {
                Sale = _repo.Checkout(request, _shop);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (DataException exception)
            {
                ShowError(exception.Message);
            }
        }

        private void OrderMore()
        {
            _cancelConfirmed = true;
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private void CancelSale()
        {
            if (!ConfirmCancelSale()) return;
            _cancelConfirmed = true;
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private bool ConfirmCancelSale()
        {
            DialogResult result = MessageBox.Show(this,
                "Cancel this sale?\n\nThe current order will stay in the cart.",
                "PowerPOS win", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            return result == DialogResult.Yes;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_cancelConfirmed && DialogResult != DialogResult.OK && e.CloseReason == CloseReason.UserClosing)
            {
                if (!ConfirmCancelSale())
                {
                    e.Cancel = true;
                    DialogResult = DialogResult.None;
                    return;
                }
                _cancelConfirmed = true;
            }
            base.OnFormClosing(e);
        }

        private void ShowError(string message)
        {
            _error.Text = message;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                Complete();
                return;
            }
            base.OnKeyDown(e);
        }

        private sealed class TotalCard : Control
        {
            public double Total;
            public int LineCount;
            public double ItemCount;
            public string CurrencySymbol = "฿";

            public TotalCard()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Theme.SetQuality(g);
                RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (GraphicsPath path = Theme.RoundRect(rect, 14f))
                {
                    using (SolidBrush brush = new SolidBrush(Theme.BrandFaint)) g.FillPath(brush, path);
                    using (Pen pen = new Pen(Color.FromArgb(255, 255, 226, 214), 1f)) g.DrawPath(pen, path);
                }
                Theme.Text(g, "Amount due", Theme.Font(9.5f), Theme.BrandDeep, new RectangleF(20, 12, 200, 20), StringAlignment.Near, StringAlignment.Center, false, false);
                Theme.Text(g, CurrencySymbol + Total.ToString("N2", System.Globalization.CultureInfo.InvariantCulture), Theme.Bold(26f), Theme.Ink, new RectangleF(18, 32, Width - 36, 42), StringAlignment.Near, StringAlignment.Center, false, true);
                Theme.Text(g, LineCount + " line" + (LineCount == 1 ? "" : "s") + " · " + Quantity.Format(ItemCount) + " items", Theme.Font(8.5f), Theme.Muted, new RectangleF(20, 72, Width - 40, 12), StringAlignment.Near, StringAlignment.Center, false, true);
            }
        }

        private sealed class OrderSummary : Control
        {
            public Dictionary<long, Group> Groups;
            public string CurrencySymbol = "฿";

            public OrderSummary()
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
                Theme.Text(g, "Order summary", Theme.Bold(9f), Theme.InkSoft, new RectangleF(14, 8, Width - 28, 18), StringAlignment.Near, StringAlignment.Center, false, false);
                if (Groups == null) return;
                float y = 32;
                int index = 0;
                foreach (Group group in Groups.Values)
                {
                    if (index >= 4) break;
                    Theme.Text(g, Quantity.Format(group.Qty) + "×", Theme.Bold(9f), Theme.BrandDeep, new RectangleF(14, y, 38, 20), StringAlignment.Near, StringAlignment.Center, false, false);
                    string name = group.Name + (string.IsNullOrEmpty(group.Unit) ? "" : "  / " + group.Unit);
                    Theme.Text(g, name, Theme.Font(9f), Theme.Ink, new RectangleF(54, y, Width - 190, 20), StringAlignment.Near, StringAlignment.Center, false, true);
                    Theme.Text(g, Money.Format(group.Total, CurrencySymbol), Theme.Bold(9f), Theme.InkSoft, new RectangleF(Width - 138, y, 124, 20), StringAlignment.Far, StringAlignment.Center, false, true);
                    y += 25;
                    index++;
                }
                if (Groups.Count > 4)
                {
                    Theme.Text(g, "+" + (Groups.Count - 4) + " more line(s)", Theme.Font(8.2f), Theme.Muted, new RectangleF(54, y, Width - 70, 16), StringAlignment.Near, StringAlignment.Center, false, true);
                }
            }
        }

        private sealed class ChangeBox : Control
        {
            public double Due;
            public double Paid;
            public string CurrencySymbol = "฿";

            public ChangeBox()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Theme.Surface;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Theme.SetQuality(g);
                RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                double change = Money.Round2(Math.Max(0d, Paid - Due));
                Color back = change > 0d ? Theme.GreenSoft : Theme.SurfaceTint;
                Color text = change > 0d ? Theme.Green : Theme.InkSoft;
                using (GraphicsPath path = Theme.RoundRect(rect, 10f))
                {
                    using (SolidBrush brush = new SolidBrush(back)) g.FillPath(brush, path);
                }
                Theme.Text(g, "Change", Theme.Font(8.5f), Theme.Muted, new RectangleF(12, 6, 100, 16), StringAlignment.Near, StringAlignment.Center, false, false);
                Theme.Text(g, Money.Format(change, CurrencySymbol), Theme.Bold(14f), text, new RectangleF(10, 22, Width - 20, 26), StringAlignment.Near, StringAlignment.Center, false, true);
            }
        }
    }
}
