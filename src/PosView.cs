using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>The register: product catalog on the left, current order on the right.</summary>
    public sealed class PosView : UserControl
    {
        private readonly Repo _repo;
        private readonly Shop _shop;
        private readonly User _user;

        private readonly List<Product> _products = new List<Product>();
        private readonly List<Category> _categories = new List<Category>();
        private readonly List<PendingBill> _pending = new List<PendingBill>();
        private readonly List<CartLine> _cart = new List<CartLine>();
        private readonly Dictionary<long, Product> _productMap = new Dictionary<long, Product>();
        private readonly Dictionary<long, Bitmap> _photos = new Dictionary<long, Bitmap>();
        private readonly List<CartRow> _rows = new List<CartRow>();
        private readonly List<ChipButton> _chips = new List<ChipButton>();
        private readonly List<PendingChip> _railChips = new List<PendingChip>();

        private Panel _catalog;
        private Panel _cartPanel;
        private Panel _cartHead;
        private Panel _cartFoot;
        private Panel _noteStrip;
        private Panel _chipsHost;
        private Panel _rail;
        private Panel _cartScroll;
        private Panel _cartEmpty;
        private Label _metaLabel;
        private Label _noteText;
        private TextField _search;
        private TextField _discountField;
        private FlatButton _pendingBtn;
        private FlatButton _holdBtn;
        private FlatButton _chargeBtn;
        private FlatButton _printBillBtn;
        private FlatButton _viewAllBtn;
        private FlatButton _tierBtn;
        private FlatButton _manageBtn;
        private IconButton _clearBtn;
        private ProductGrid _grid;
        private EmptyOverlay _empty;

        private int _tier = 1;
        private bool _allowNegative;
        private long _categoryFilter;
        private string _searchText = "";
        private double _discount;
        private string _cartNote = "";
        private long _cartRunNumber;

        public Action<string, ToastKind> Notify;
        public event EventHandler DataChanged;

        public PosView(Repo repo, Shop shop, User user)
        {
            _repo = repo;
            _shop = shop;
            _user = user;
            _tier = user.PriceTier < 1 || user.PriceTier > 3 ? 1 : user.PriceTier;
            _allowNegative = shop.AllowNegativeStock;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            DoubleBuffered = true;
            BuildUi();
            LoadCatalog();
            RefreshPending();
        }

        public int PendingCount { get { return _pending.Count; } }
        public Shop Shop { get { return _shop; } }
        public User User { get { return _user; } }
        public string CartNote { get { return _cartNote == null ? "" : _cartNote; } }

        // ------------------------------------------------------------------ UI --

        private void BuildUi()
        {
            _catalog = new Panel();
            _catalog.BackColor = Theme.Bg;
            Controls.Add(_catalog);

            _cartPanel = new Panel();
            _cartPanel.BackColor = Theme.Surface;
            _cartPanel.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.Line, 1f)) e.Graphics.DrawLine(pen, 0.5f, 0, 0.5f, _cartPanel.Height);
            };
            Controls.Add(_cartPanel);

            _metaLabel = new Label();
            _metaLabel.AutoSize = false;
            _metaLabel.BackColor = Color.Transparent;
            _metaLabel.ForeColor = Theme.Muted;
            _metaLabel.Font = Theme.Font(9.5f);
            _metaLabel.TextAlign = ContentAlignment.MiddleLeft;
            _catalog.Controls.Add(_metaLabel);

            _tierBtn = new FlatButton();
            _tierBtn.Variant = ButtonVariant.Outline;
            _tierBtn.Icon = IconKind.Eye;
            _tierBtn.IconSize = 15;
            _tierBtn.Size = new Size(188, 32);
            _tierBtn.Font = Theme.Font(9f);
            _tierBtn.Visible = _user.CanManage;
            _tierBtn.Click += delegate { CycleTier(); };
            _catalog.Controls.Add(_tierBtn);

            _manageBtn = new FlatButton();
            _manageBtn.Text = "Manage products";
            _manageBtn.Variant = ButtonVariant.Soft;
            _manageBtn.Icon = IconKind.Edit;
            _manageBtn.IconSize = 14;
            _manageBtn.Size = new Size(148, 32);
            _manageBtn.Font = Theme.Bold(8.7f);
            _manageBtn.Visible = _user.CanManage;
            _manageBtn.Click += delegate { OpenProductManager(); };
            _catalog.Controls.Add(_manageBtn);

            _search = new TextField();
            _search.Icon = IconKind.Search;
            _search.Placeholder = "Search or scan a barcode…";
            _search.ShowClear = true;
            _search.Height = 48;
            _search.Inner.Font = Theme.Font(11f);
            _search.Inner.TextChanged += delegate
            {
                _searchText = _search.Text.Trim();
                ApplyFilter();
            };
            _search.Inner.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    HandleScan(_search.Text.Trim());
                }
            };
            _catalog.Controls.Add(_search);

            _chipsHost = new Panel();
            _chipsHost.BackColor = Theme.Bg;
            _catalog.Controls.Add(_chipsHost);

            _grid = new ProductGrid();
            _grid.AddRequested += delegate(object sender, EventArgs e) { AddProduct(((ProductCard)sender).Product); };
            _grid.BarcodeRequested += delegate(object sender, EventArgs e) { ShowBarcode(((ProductCard)sender).Product); };
            _grid.EditRequested += delegate(object sender, EventArgs e) { EditProduct(((ProductCard)sender).Product); };
            _catalog.Controls.Add(_grid);

            _empty = new EmptyOverlay();
            _empty.Visible = false;
            _catalog.Controls.Add(_empty);
            _empty.BringToFront();

            BuildCart();
            LayoutAll();
        }

        private void BuildCart()
        {
            _cartHead = new Panel();
            _cartHead.BackColor = Theme.Surface;
            _cartHead.Paint += PaintCartHead;
            _cartPanel.Controls.Add(_cartHead);

            _pendingBtn = new FlatButton();
            _pendingBtn.Variant = ButtonVariant.Soft;
            _pendingBtn.Icon = IconKind.Clock;
            _pendingBtn.IconSize = 16;
            _pendingBtn.Font = Theme.Bold(9f);
            _pendingBtn.Size = new Size(126, 36);
            _pendingBtn.Click += delegate { OpenPendingBills(); };
            _cartHead.Controls.Add(_pendingBtn);

            _clearBtn = new IconButton();
            _clearBtn.Icon = IconKind.Trash;
            _clearBtn.Size = new Size(34, 34);
            _clearBtn.IconColor = Theme.Muted;
            _clearBtn.Click += delegate { ClearCart(true); };
            _cartHead.Controls.Add(_clearBtn);

            _noteStrip = new Panel();
            _noteStrip.BackColor = Theme.Surface;
            _noteStrip.Visible = false;
            _noteStrip.Paint += PaintNoteStrip;
            _cartPanel.Controls.Add(_noteStrip);
            _noteText = new Label();
            _noteText.AutoSize = false;
            _noteText.BackColor = Color.Transparent;
            _noteText.ForeColor = Theme.BrandDeep;
            _noteText.Font = Theme.Bold(9f);
            _noteText.TextAlign = ContentAlignment.MiddleLeft;
            _noteStrip.Controls.Add(_noteText);

            _cartScroll = new Panel();
            _cartScroll.BackColor = Theme.Surface;
            _cartScroll.AutoScroll = true;
            _cartPanel.Controls.Add(_cartScroll);

            _cartEmpty = new Panel();
            _cartEmpty.BackColor = Theme.Surface;
            _cartEmpty.Paint += PaintCartEmpty;
            _cartPanel.Controls.Add(_cartEmpty);

            _cartFoot = new Panel();
            _cartFoot.BackColor = Theme.Surface;
            _cartFoot.Paint += PaintCartFoot;
            _cartPanel.Controls.Add(_cartFoot);

            _discountField = new TextField();
            _discountField.Placeholder = "0.00";
            _discountField.RightAlign = true;
            _discountField.Height = 40;
            _discountField.Icon = IconKind.Tag;
            _discountField.Inner.Font = Theme.Font(10f);
            _discountField.TextChanged += delegate
            {
                double value;
                Money.TryParse(_discountField.Text, out value);
                _discount = value;
                UpdateTotals();
            };
            _discountField.Visible = _user.CanDiscount;
            _cartFoot.Controls.Add(_discountField);

            _printBillBtn = new FlatButton();
            _printBillBtn.Text = "Print bill";
            _printBillBtn.Variant = ButtonVariant.Purple;
            _printBillBtn.Icon = IconKind.Printer;
            _printBillBtn.IconSize = 14;
            _printBillBtn.Font = Theme.Bold(8.5f);
            _printBillBtn.Size = new Size(112, 30);
            _printBillBtn.Click += delegate { PrintPreSaleBill(); };
            _cartFoot.Controls.Add(_printBillBtn);

            _holdBtn = new FlatButton();
            _holdBtn.Text = "Hold";
            _holdBtn.Variant = ButtonVariant.Blue;
            _holdBtn.Icon = IconKind.Clock;
            _holdBtn.IconSize = 16;
            _holdBtn.Font = Theme.Bold(9.5f);
            _holdBtn.Click += delegate { HoldCurrentBill(); };
            _cartFoot.Controls.Add(_holdBtn);

            _chargeBtn = new FlatButton();
            _chargeBtn.Text = "Charge";
            _chargeBtn.Variant = ButtonVariant.Primary;
            _chargeBtn.Icon = IconKind.Banknote;
            _chargeBtn.IconSize = 18;
            _chargeBtn.Font = Theme.Bold(10.5f);
            _chargeBtn.Click += delegate { OpenCheckout(); };
            _cartFoot.Controls.Add(_chargeBtn);

            _rail = new Panel();
            _rail.BackColor = Theme.Bg;
            _rail.Paint += PaintRail;
            _catalog.Controls.Add(_rail);

            _viewAllBtn = new FlatButton();
            _viewAllBtn.Text = "View all";
            _viewAllBtn.Variant = ButtonVariant.Ghost;
            _viewAllBtn.Icon = IconKind.ChevronRight;
            _viewAllBtn.IconSize = 14;
            _viewAllBtn.Font = Theme.Bold(8.5f);
            _viewAllBtn.Size = new Size(92, 30);
            _viewAllBtn.Click += delegate { OpenPendingBills(); };
            _rail.Controls.Add(_viewAllBtn);
        }

        private void PaintRail(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            RectangleF rect = new RectangleF(0.5f, 0.5f, _rail.Width - 1f, _rail.Height - 1f);
            using (GraphicsPath path = Theme.RoundRect(rect, 14f))
            {
                using (SolidBrush brush = new SolidBrush(Theme.Surface)) g.FillPath(brush, path);
                using (Pen pen = new Pen(Theme.Line, 1f)) g.DrawPath(pen, path);
            }
            Theme.DrawIcon(g, IconKind.Clock, new RectangleF(18, 20, 18, 18), Theme.Brand, 1.8f);
            Theme.Text(g, "Pending", Theme.Bold(10f), Theme.Ink, new RectangleF(42, 18, 110, 20), StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.Text(g, _pending.Count + " held bill" + (_pending.Count == 1 ? "" : "s"), Theme.Font(8.5f), Theme.Muted, new RectangleF(18, 46, 160, 18), StringAlignment.Near, StringAlignment.Center, false, true);
        }

        private void PaintCartHead(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            Theme.DrawIcon(g, IconKind.Cart, new RectangleF(22, 20, 20, 20), Theme.Brand, 1.8f);
            Theme.Text(g, "Current order", Theme.Bold(12.5f), Theme.Ink, new RectangleF(50, 18, _cartHead.Width - 220, 22), StringAlignment.Near, StringAlignment.Center, false, true);
            int lines = _cart.Count;
            double qty = CartMath.Quantity(_cart);
            string count = lines == 0 ? "No items yet" : lines + " order line" + (lines == 1 ? "" : "s") + " · " + Quantity.Format(qty) + " item" + (Math.Abs(qty - 1d) < 0.0005 ? "" : "s");
            Theme.Text(g, count, Theme.Font(8.8f), Theme.Muted, new RectangleF(22, 43, _cartHead.Width - 220, 18), StringAlignment.Near, StringAlignment.Center, false, true);
            using (Pen pen = new Pen(Theme.Line, 1f)) g.DrawLine(pen, 20, _cartHead.Height - 1, _cartHead.Width - 20, _cartHead.Height - 1);
        }

        private void PaintNoteStrip(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            RectangleF rect = new RectangleF(0, 0, _noteStrip.Width, _noteStrip.Height);
            using (GraphicsPath path = Theme.RoundRect(new RectangleF(0, 0, rect.Width, rect.Height - 6), 9f))
            using (SolidBrush brush = new SolidBrush(Theme.BrandFaint)) g.FillPath(brush, path);
            Theme.DrawIcon(g, IconKind.Tag, new RectangleF(12, 9, 13, 13), Theme.Brand, 1.5f);
            Theme.Text(g, "Note", Theme.Bold(8f), Theme.Muted, new RectangleF(30, 5, 40, 20), StringAlignment.Near, StringAlignment.Center, false, false);
        }

        private void PaintCartEmpty(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            float centerX = _cartEmpty.Width / 2f;
            using (SolidBrush circle = new SolidBrush(Theme.SurfaceTint)) g.FillEllipse(circle, centerX - 31, 28, 62, 62);
            Theme.DrawIcon(g, IconKind.Cart, new RectangleF(centerX - 17, 42, 34, 34), Theme.MutedLight, 1.5f);
            Theme.Text(g, "Your order is empty", Theme.Bold(11.5f), Theme.Ink, new RectangleF(20, 104, _cartEmpty.Width - 40, 24), StringAlignment.Center, StringAlignment.Center, false, true);
            Theme.Text(g, "Double-click a product picture to add it, or use the + button.", Theme.Font(9f), Theme.Muted, new RectangleF(36, 130, _cartEmpty.Width - 72, 40), StringAlignment.Center, StringAlignment.Near, true, false);
        }

        private void PaintCartFoot(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            using (Pen pen = new Pen(Theme.Line, 1f)) g.DrawLine(pen, 20, 0.5f, _cartFoot.Width - 20, 0.5f);
            OrderTotals totals = ComputeTotals();
            int rowCount = 1;
            if (totals.Discount > 0d) rowCount++;
            if (totals.ServiceCharge > 0d) rowCount++;
            if (totals.VatAmount > 0d) rowCount++;
            int buttonsTop = _cartFoot.Height - 64;
            float totalTop = buttonsTop - 50;
            float rowHeight = 22f;
            float rowsBottom = totalTop - 10f;
            float rowY = rowsBottom - rowCount * rowHeight;
            if (_user.CanDiscount && rowY < 58f) rowY = 58f;

            DrawSummaryRow(g, "Subtotal", Money.Format(totals.Subtotal, _shop.CurrencySymbol), rowY);
            rowY += rowHeight;
            if (totals.Discount > 0d)
            {
                DrawSummaryRow(g, "Discount", "−" + Money.Format(totals.Discount, _shop.CurrencySymbol), rowY);
                rowY += rowHeight;
            }
            if (totals.ServiceCharge > 0d)
            {
                DrawSummaryRow(g, "Service charge  (" + _shop.ServiceChargePercent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "%)", Money.Format(totals.ServiceCharge, _shop.CurrencySymbol), rowY);
                rowY += rowHeight;
            }
            if (totals.VatAmount > 0d)
            {
                DrawSummaryRow(g, "VAT  (" + _shop.VatPercent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "%)", Money.Format(totals.VatAmount, _shop.CurrencySymbol), rowY);
                rowY += rowHeight;
            }

            using (Pen pen = new Pen(Theme.Line, 1f)) g.DrawLine(pen, 20, totalTop - 8, _cartFoot.Width - 20, totalTop - 8);
            Theme.Text(g, "Total", Theme.Bold(11.5f), Theme.Ink, new RectangleF(22, totalTop, 100, 26), StringAlignment.Near, StringAlignment.Center, false, false);
            Theme.Text(g, Money.Format(totals.Total, _shop.CurrencySymbol), Theme.Bold(19f), Theme.Ink, new RectangleF(120, totalTop - 4, _cartFoot.Width - 146, 34), StringAlignment.Far, StringAlignment.Center, false, true);

            if (_user.CanDiscount)
            {
                Theme.Text(g, "Discount", Theme.Font(9f), Theme.Muted, new RectangleF(22, 16, 120, 22), StringAlignment.Near, StringAlignment.Center, false, false);
            }
        }

        private void DrawSummaryRow(Graphics g, string label, string value, float y)
        {
            Theme.Text(g, label, Theme.Font(9f), Theme.Muted, new RectangleF(22, y, _cartFoot.Width - 150, 22), StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.Text(g, value, Theme.Bold(9.5f), Theme.InkSoft, new RectangleF(_cartFoot.Width - 240, y, 218, 22), StringAlignment.Far, StringAlignment.Center, false, true);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutAll();
        }

        private void LayoutAll()
        {
            if (_cartPanel == null) return;
            int cartWidth = ClientSize.Width >= 1480 ? 424 : 400;
            _catalog.SetBounds(0, 0, Math.Max(0, ClientSize.Width - cartWidth), ClientSize.Height);
            _cartPanel.SetBounds(ClientSize.Width - cartWidth, 0, cartWidth, ClientSize.Height);
            LayoutCatalog();
            LayoutCart();
        }

        private void LayoutCatalog()
        {
            int padLeft = 26;
            int padRight = 22;
            int width = Math.Max(200, _catalog.Width - padLeft - padRight);
            int y = 20;
            bool railVisible = _pending.Count > 0;
            _rail.Visible = railVisible;
            if (railVisible)
            {
                _rail.SetBounds(padLeft, y, width, 88);
                LayoutRail();
                y += 100;
            }
            int tierX = padLeft + width - _tierBtn.Width;
            _tierBtn.Location = new Point(tierX, y - 4);
            _manageBtn.Location = new Point(tierX - 158, y - 4);
            _metaLabel.SetBounds(padLeft, y, Math.Max(80, width - 348), 22);
            y += 28;
            _search.SetBounds(padLeft, y, width, 48);
            y += 60;
            _chipsHost.SetBounds(padLeft, y, width, 36);
            LayoutChips(width);
            y += _chipsHost.Height + 14;
            int gridHeight = Math.Max(100, _catalog.Height - y - 12);
            _grid.SetBounds(padLeft, y, width, gridHeight);
            _empty.SetBounds(padLeft, y, width, gridHeight);
        }

        private void LayoutRail()
        {
            int available = _rail.Width - 178 - 16 - (_viewAllBtn.Visible ? _viewAllBtn.Width + 8 : 0);
            int count = _railChips.Count;
            if (count == 0) return;
            int shown = count;
            while (shown > 1 && (available - (shown - 1) * 10) / shown < 150) shown--;
            int chipWidth = Math.Max(120, (available - (shown - 1) * 10) / Math.Max(1, shown));
            int x = 178;
            for (int i = 0; i < _railChips.Count; i++)
            {
                PendingChip chip = _railChips[i];
                chip.Visible = i < shown;
                chip.SetBounds(x, 11, chipWidth, 66);
                x += chipWidth + 10;
            }
            _viewAllBtn.Location = new Point(_rail.Width - 16 - _viewAllBtn.Width, 29);
        }

        private void LayoutChips(int width)
        {
            int x = 0;
            int row = 0;
            int rows = 1;
            foreach (ChipButton chip in _chips)
            {
                chip.UpdateWidth();
                if (x > 0 && x + chip.Width > width)
                {
                    x = 0;
                    row++;
                }
                chip.Location = new Point(x, row * 42);
                x += chip.Width + 8;
                rows = row + 1;
            }
            _chipsHost.Height = rows * 42;
        }

        private void LayoutCart()
        {
            int headHeight = 78;
            int footHeight = 300;
            _cartHead.SetBounds(0, 0, _cartPanel.Width, headHeight);
            _pendingBtn.Location = new Point(_cartPanel.Width - 20 - _pendingBtn.Width, 21);
            _clearBtn.Location = new Point(_cartPanel.Width - 20 - _pendingBtn.Width - 40, 22);
            _clearBtn.Visible = _user.CanManage && _cart.Count > 0;

            int noteHeight = 0;
            bool hasNote = _cartNote.Trim().Length > 0;
            _noteStrip.Visible = hasNote;
            if (hasNote)
            {
                noteHeight = 40;
                _noteStrip.SetBounds(16, headHeight + 2, _cartPanel.Width - 32, 34);
                _noteText.SetBounds(74, 0, _noteStrip.Width - 84, 30);
                _noteText.Text = _cartNote;
            }

            int scrollTop = headHeight + (hasNote ? noteHeight + 2 : 8);
            int scrollHeight = Math.Max(80, _cartPanel.Height - scrollTop - footHeight - 8);
            _cartScroll.SetBounds(0, scrollTop, _cartPanel.Width, scrollHeight);
            _cartEmpty.SetBounds(16, scrollTop, _cartPanel.Width - 32, scrollHeight);
            _cartEmpty.Visible = _cart.Count == 0;
            _cartEmpty.BringToFront();

            _cartFoot.SetBounds(0, _cartPanel.Height - footHeight, _cartPanel.Width, footHeight);
            _discountField.SetBounds(_cartFoot.Width - 20 - 132, 10, 132, 40);
            _printBillBtn.SetBounds(22, 46, 112, 30);
            _printBillBtn.Visible = _cart.Count > 0;
            _holdBtn.SetBounds(20, footHeight - 64, 118, 50);
            _chargeBtn.SetBounds(20 + 118 + 10, footHeight - 64, _cartFoot.Width - 20 - 118 - 10 - 20, 50);
            LayoutCartRows();
        }

        private void LayoutCartRows()
        {
            if (_cartScroll == null) return;
            int available = _cartScroll.ClientSize.Width - 22;
            if (_cart.Count > 0 && _cartScroll.VerticalScroll.Visible) available -= 4;
            available = Math.Max(200, available);
            int y = 4;
            foreach (CartRow row in _rows)
            {
                row.SetBounds(8, y, available, 94);
                y += 100;
            }
            _cartScroll.AutoScrollMinSize = new Size(0, Math.Max(0, y));
        }

        private void LoadCatalog()
        {
            _products.Clear();
            _products.AddRange(_repo.GetProducts(_shop.Id));
            _categories.Clear();
            _categories.AddRange(_repo.GetCategories(_shop.Id));
            _productMap.Clear();
            foreach (Product product in _products) _productMap[product.Id] = product;

            foreach (ChipButton chip in _chips) chip.Dispose();
            _chips.Clear();
            _chipsHost.Controls.Clear();

            ChipButton all = new ChipButton();
            all.Text = "All items";
            all.Count = _products.Count;
            all.DotColor = Theme.Brand;
            all.IsActive = true;
            all.Click += CategoryChipClick;
            all.Tag = 0L;
            _chips.Add(all);
            _chipsHost.Controls.Add(all);

            foreach (Category category in _categories)
            {
                if (category.ProductCount <= 0) continue;
                ChipButton chip = new ChipButton();
                chip.Text = category.Name;
                chip.Count = category.ProductCount;
                chip.DotColor = Theme.GetColorSafe(category.Color);
                chip.Tag = category.Id;
                chip.Click += CategoryChipClick;
                _chips.Add(chip);
                _chipsHost.Controls.Add(chip);
            }

            int uncategorised = 0;
            foreach (Product product in _products) if (!product.CategoryId.HasValue) uncategorised++;
            if (uncategorised > 0)
            {
                ChipButton chip = new ChipButton();
                chip.Text = "Uncategorised";
                chip.Count = uncategorised;
                chip.DotColor = Theme.MutedLight;
                chip.Tag = -1L;
                chip.Click += CategoryChipClick;
                _chips.Add(chip);
                _chipsHost.Controls.Add(chip);
            }

            DisposePhotos();
            List<ProductCard> cards = new List<ProductCard>();
            foreach (Product product in _products)
            {
                ProductCard card = new ProductCard();
                card.Product = product;
                card.AccessibleName = product.Description;
                card.AccessibleDescription = "Product card. Click the barcode strip to show the product code.";
                card.Tier = _tier;
                card.AllowNegativeStock = _allowNegative;
                card.CurrencySymbol = _shop.CurrencySymbol;
                card.CanEdit = _user.CanManage;
                card.SetPhoto(PhotoFor(product));
                cards.Add(card);
            }
            _grid.SetCards(cards);
            _metaLabel.Text = _products.Count + " product" + (_products.Count == 1 ? "" : "s") + "  ·  Selling at Price " + _tier;
            _tierBtn.Text = "View price: Price " + _tier;
            ApplyFilter();
            LayoutAll();
            RebuildCartRows();
        }

        private void EditProduct(Product product)
        {
            if (!_user.CanManage || product == null) return;
            using (ProductEditDialog dialog = new ProductEditDialog(_repo, _shop, _user, product))
            {
                if (ModalHost.Show(FindForm(), dialog) != DialogResult.OK) return;
                if (dialog.Deleted)
                {
                    for (int i = _cart.Count - 1; i >= 0; i--)
                    {
                        if (_cart[i].ProductId == product.Id) _cart.RemoveAt(i);
                    }
                    LoadCatalog();
                    RebuildCartRows();
                    UpdateTotals();
                    if (Notify != null) Notify("Product deleted.", ToastKind.Success);
                    return;
                }
                if (dialog.Updated == null) return;
                Product updated = dialog.Updated;
                foreach (CartLine line in _cart)
                {
                    if (line.ProductId != updated.Id) continue;
                    line.Name = updated.Description;
                    line.Unit = updated.Unit;
                    line.Price = updated.PriceForTier(_tier);
                }
                LoadCatalog();
                RebuildCartRows();
                UpdateTotals();
                if (Notify != null) Notify("Product updated.", ToastKind.Success);
            }
        }

        private void OpenProductManager()
        {
            if (!_user.CanManage) return;
            using (ProductManagerDialog dialog = new ProductManagerDialog(_repo, _shop, _user))
            {
                ModalHost.Show(FindForm(), dialog);
                if (!dialog.Changed) return;
                foreach (CartLine line in _cart)
                {
                    Product product = _repo.GetProduct(line.ProductId);
                    if (product == null) continue;
                    line.Name = product.Description;
                    line.Unit = product.Unit;
                    line.Price = product.PriceForTier(_tier);
                }
                LoadCatalog();
                RebuildCartRows();
                UpdateTotals();
                if (Notify != null) Notify("Product data updated.", ToastKind.Success);
            }
        }

        private Bitmap PhotoFor(Product product)
        {
            if (product == null || string.IsNullOrEmpty(product.ImagePath)) return null;
            Bitmap photo;
            if (_photos.TryGetValue(product.Id, out photo)) return photo;
            Bitmap loaded = ImageStore.LoadThumbnail(AppEnv.ResolveImage(product.ImagePath), 420);
            _photos[product.Id] = loaded;
            return loaded;
        }

        private void DisposePhotos()
        {
            foreach (Bitmap bitmap in _photos.Values)
            {
                if (bitmap != null) bitmap.Dispose();
            }
            _photos.Clear();
        }

        public void RefreshAll()
        {
            LoadCatalog();
            RefreshPending();
        }

        private void RefreshPending()
        {
            _pending.Clear();
            _pending.AddRange(_repo.GetPendingBills(_shop.Id));
            _pendingBtn.Text = "Pending · " + _pending.Count;
            foreach (PendingChip chip in _railChips) chip.Dispose();
            _railChips.Clear();
            _rail.Controls.Clear();
            _rail.Controls.Add(_viewAllBtn);
            int shown = Math.Min(3, _pending.Count);
            for (int i = 0; i < shown; i++)
            {
                PendingChip chip = new PendingChip();
                chip.Bill = _pending[i];
                chip.CurrencySymbol = _shop.CurrencySymbol;
                chip.Click += delegate(object sender, EventArgs e) { ResumeFromChip(((PendingChip)sender).Bill); };
                _railChips.Add(chip);
                _rail.Controls.Add(chip);
            }
            _viewAllBtn.Visible = _pending.Count > 3;
            LayoutAll();
            if (DataChanged != null) DataChanged(this, EventArgs.Empty);
        }

        private void CategoryChipClick(object sender, EventArgs e)
        {
            ChipButton chip = (ChipButton)sender;
            _categoryFilter = (long)chip.Tag;
            foreach (ChipButton item in _chips) item.IsActive = item == chip;
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            if (_grid == null) return;
            string query = _searchText.ToLowerInvariant();
            int visible = 0;
            foreach (ProductCard card in _grid.Cards)
            {
                Product product = card.Product;
                bool categoryMatch = _categoryFilter == 0
                    || (_categoryFilter == -1 && !product.CategoryId.HasValue)
                    || (_categoryFilter > 0 && product.CategoryId == _categoryFilter);
                bool searchMatch = query.Length == 0
                    || product.Description.ToLowerInvariant().Contains(query)
                    || product.Barcode.ToLowerInvariant().Contains(query);
                card.Visible = categoryMatch && searchMatch;
                if (card.Visible) visible++;
            }
            _grid.Relayout();
            _empty.Visible = _products.Count == 0 || visible == 0;
            if (_empty.Visible)
            {
                _empty.Title = _products.Count == 0 ? "This shop is waiting for products" : "No matching products";
                _empty.Message = _products.Count == 0
                    ? "Import product photos to open the register. Use barcode_description_qty_unit_price1_price2_price3.jpg."
                    : "Try another search, scan a different barcode, or switch category.";
                _empty.BringToFront();
                _empty.Invalidate();
            }
        }

        // ------------------------------------------------------------- cart ----

        private void AddProduct(Product product)
        {
            if (product == null) return;
            if (!_allowNegative && product.Qty <= 0d)
            {
                Notify(product.Description + " is out of stock.", ToastKind.Error);
                return;
            }
            if (!_allowNegative)
            {
                double inCart = 0d;
                foreach (CartLine line in _cart)
                {
                    if (line.ProductId == product.Id && !line.Locked) inCart += line.Qty;
                }
                if (inCart + 1d > Math.Floor(product.Qty))
                {
                    Notify("Only " + Quantity.WithUnit(product.Qty, product.Unit) + " of " + product.Description + " available.", ToastKind.Error);
                    return;
                }
            }

            CartLine existing = null;
            foreach (CartLine line in _cart)
            {
                if (line.ProductId == product.Id && !line.Locked) { existing = line; break; }
            }
            if (existing != null)
            {
                existing.Qty = Money.Round3(existing.Qty + 1d);
            }
            else
            {
                CartLine line = new CartLine();
                line.LineId = "line-" + Guid.NewGuid().ToString("N").Substring(0, 12);
                line.ProductId = product.Id;
                line.Name = product.Description;
                line.Unit = product.Unit;
                line.Barcode = product.Barcode;
                line.ImagePath = product.ImagePath;
                line.Price = product.PriceForTier(_tier);
                line.Qty = 1d;
                line.Stock = product.Qty;
                line.OrderedAt = DateTime.Now;
                _cart.Add(line);
            }
            if (_cartNote.Trim().Length == 0)
            {
                _cartNote = StartBillNote();
            }
            RebuildCartRows();
            if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            _search.Text = "";
            _search.Focus();
        }

        private void ChangeQuantity(CartLine line, double quantity)
        {
            if (line == null || line.Locked) return;
            if (quantity <= 0d)
            {
                if (!_user.CanManage)
                {
                    Notify("Only an Administrator or Manager can remove items.", ToastKind.Error);
                    RebuildCartRows();
                    return;
                }
                if (!ConfirmRemoveLine(line)) { RebuildCartRows(); return; }
                _cart.Remove(line);
                RebuildCartRows();
                return;
            }
            if (!_allowNegative && quantity > line.Stock)
            {
                Notify("Only " + Quantity.WithUnit(line.Stock, line.Unit) + " of " + line.Name + " available.", ToastKind.Error);
                RebuildCartRows();
                return;
            }
            line.Qty = Money.Round3(quantity);
            RebuildCartRows();
        }

        private void RemoveLine(CartLine line)
        {
            if (line == null) return;
            if (!_user.CanManage)
            {
                Notify("Only an Administrator or Manager can remove items.", ToastKind.Error);
                return;
            }
            if (!ConfirmRemoveLine(line)) return;
            _cart.Remove(line);
            RebuildCartRows();
        }

        private bool ConfirmRemoveLine(CartLine line)
        {
            if (line == null) return false;
            DialogResult result = MessageBox.Show(FindForm(),
                "Remove \"" + line.Name + "\" from the order?", "Remove item",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            return result == DialogResult.Yes;
        }

        private void RebuildCartRows()
        {
            if (_cartScroll == null) return;
            foreach (CartRow row in _rows)
            {
                _cartScroll.Controls.Remove(row);
                row.Dispose();
            }
            _rows.Clear();
            foreach (CartLine line in _cart)
            {
                CartRow row = new CartRow();
                row.Line = line;
                row.CurrencySymbol = _shop.CurrencySymbol;
                row.CanDeleteLocked = _user.CanDeletePending;
                row.Photo = PhotoFor(_productMap.ContainsKey(line.ProductId) ? _productMap[line.ProductId] : null);
                row.RemoveRequested += delegate(object sender, EventArgs e) { RemoveLine(((CartRow)sender).Line); };
                row.QuantityChanged += delegate(object sender, QuantityEventArgs e) { ChangeQuantity(((CartRow)sender).Line, e.Quantity); };
                row.CanDelete = _user.CanManage;
                _cartScroll.Controls.Add(row);
                _rows.Add(row);
                row.Sync();
            }
            LayoutCart();
            UpdateTotals();
            _clearBtn.Visible = _user.CanManage && _cart.Count > 0;
            _cartEmpty.Visible = _cart.Count == 0;
            if (_cartEmpty.Visible) _cartEmpty.BringToFront();
            _cartHead.Invalidate();
        }

        private OrderTotals ComputeTotals()
        {
            double subtotal = CartMath.Subtotal(_cart);
            double discount = Math.Min(_discount, subtotal);
            return CartMath.Compute(subtotal, discount, _shop.ServiceChargePercent, _shop.VatPercent);
        }

        private void UpdateTotals()
        {
            OrderTotals totals = ComputeTotals();
            _chargeBtn.Text = "Charge  " + Money.Format(totals.Total, _shop.CurrencySymbol);
            bool enable = _cart.Count > 0 && totals.Subtotal > 0d;
            _chargeBtn.Enabled = enable;
            _holdBtn.Enabled = _cart.Count > 0;
            _printBillBtn.Enabled = _cart.Count > 0;
            _cartFoot.Invalidate();
            _cartHead.Invalidate();
        }

        private void PrintPreSaleBill()
        {
            if (_cart.Count == 0) return;
            OrderTotals totals = ComputeTotals();
            PreSaleBill bill = new PreSaleBill();
            bill.Shop = _shop;
            bill.User = _user;
            bill.Lines = _cart;
            bill.Discount = _discount;
            bill.Totals = totals;
            bill.PriceTier = _tier;
            bill.CreatedAt = DateTime.Now;
            PreSaleBillRenderer.Print(FindForm(), bill);
        }

        /// <summary>Reserve a fresh running number for the bill note, e.g. "Bill #12".</summary>
        private string StartBillNote()
        {
            _cartRunNumber = _repo.NextBillRun(_shop.Id);
            return "Bill #" + _cartRunNumber.ToString();
        }

        private void ClearCart(bool confirm)
        {
            if (_cart.Count == 0) return;
            if (!_user.CanManage)
            {
                Notify("Only an Administrator or Manager can clear the order.", ToastKind.Error);
                return;
            }
            if (confirm)
            {
                DialogResult result = MessageBox.Show(FindForm(), "Clear the current order?", "PowerPOS win",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (result != DialogResult.Yes) return;
            }
            _cart.Clear();
            _discount = 0d;
            _cartNote = "";
            _cartRunNumber = 0;
            _discountField.Text = "";
            RebuildCartRows();
            if (DataChanged != null) DataChanged(this, EventArgs.Empty);
        }

        private void CycleTier()
        {
            _tier++;
            if (_tier > 3) _tier = 1;
            foreach (ProductCard card in _grid.Cards) card.Tier = _tier;
            foreach (CartLine line in _cart)
            {
                if (line.Locked) continue;
                Product product;
                if (_productMap.TryGetValue(line.ProductId, out product)) line.Price = product.PriceForTier(_tier);
            }
            _metaLabel.Text = _products.Count + " product" + (_products.Count == 1 ? "" : "s") + "  ·  Selling at Price " + _tier;
            _tierBtn.Text = "View price: Price " + _tier;
            RebuildCartRows();
            _grid.Invalidate(true);
        }

        // ------------------------------------------------------------ actions --

        private void HandleScan(string query)
        {
            if (query.Length == 0) return;
            string lower = query.ToLowerInvariant();
            Product exact = null;
            foreach (Product product in _products)
            {
                if (product.Barcode.ToLowerInvariant() == lower) { exact = product; break; }
            }
            if (exact != null)
            {
                AddProduct(exact);
                return;
            }
            List<ProductCard> visible = new List<ProductCard>();
            foreach (ProductCard card in _grid.Cards) if (card.Visible) visible.Add(card);
            if (visible.Count == 1)
            {
                AddProduct(visible[0].Product);
                return;
            }
            Notify("No product matches \"" + query + "\".", ToastKind.Error);
            _search.SelectAll();
        }

        public void FocusSearch()
        {
            _search.Focus();
            _search.SelectAll();
        }

        private void ShowBarcode(Product product)
        {
            if (product == null) return;
            using (BarcodeDialog dialog = new BarcodeDialog(product))
            {
                ModalHost.Show(FindForm(), dialog);
            }
        }

        public void OpenPendingBills()
        {
            using (PendingBillsDialog dialog = new PendingBillsDialog(_repo, _shop, _user))
            {
                if (ModalHost.Show(FindForm(), dialog) != DialogResult.OK || dialog.ResumedBill == null) return;
                PendingBill bill = dialog.ResumedBill;
                if (_cart.Count > 0)
                {
                    DialogResult confirm = MessageBox.Show(FindForm(),
                        "Hold the current order separately before resuming this bill?", "Resume pending bill",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (confirm != DialogResult.Yes) return;
                    try
                    {
                        _repo.HoldBill(_shop.Id, _user.Id, _tier, _cart, _discount, _cartNote.Length > 0 ? _cartNote : "Held before resuming", DateTime.Now);
                    }
                    catch (DataException exception)
                    {
                        Notify(exception.Message, ToastKind.Error);
                        return;
                    }
                    _cart.Clear();
                    _cartNote = "";
                    _cartRunNumber = 0;
                    _discount = 0d;
                    _discountField.Text = "";
                }
                try
                {
                    PendingBill taken = _repo.TakePendingBill(_shop.Id, bill.Id);
                    ApplyResumedBill(taken);
                }
                catch (DataException exception)
                {
                    Notify(exception.Message, ToastKind.Error);
                    RefreshPending();
                }
            }
        }

        private void ResumeFromChip(PendingBill bill)
        {
            if (bill == null) return;
            if (_cart.Count > 0)
            {
                DialogResult confirm = MessageBox.Show(FindForm(),
                    "Hold the current order separately before resuming this bill?", "Resume pending bill",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;
                try
                {
                    _repo.HoldBill(_shop.Id, _user.Id, _tier, _cart, _discount, _cartNote.Length > 0 ? _cartNote : "Held before resuming", DateTime.Now);
                }
                catch (DataException exception)
                {
                    Notify(exception.Message, ToastKind.Error);
                    return;
                }
                _cart.Clear();
                _cartNote = "";
                _cartRunNumber = 0;
                _discount = 0d;
                _discountField.Text = "";
            }
            try
            {
                PendingBill taken = _repo.TakePendingBill(_shop.Id, bill.Id);
                ApplyResumedBill(taken);
            }
            catch (DataException exception)
            {
                Notify(exception.Message, ToastKind.Error);
            }
        }

        private void ApplyResumedBill(PendingBill bill)
        {
            if (bill == null) return;
            List<CartLine> lines = new List<CartLine>();
            foreach (PendingItem item in bill.Items)
            {
                Product product;
                if (!_productMap.TryGetValue(item.ProductId, out product))
                {
                    Notify("A product on this bill is not available. It was removed from the bill list; add the product again.", ToastKind.Error);
                    RefreshPending();
                    return;
                }
                CartLine line = new CartLine();
                line.LineId = item.LineId.Length > 0 ? item.LineId : "line-" + Guid.NewGuid().ToString("N").Substring(0, 12);
                line.ProductId = product.Id;
                line.Name = product.Description;
                line.Unit = product.Unit;
                line.Barcode = product.Barcode;
                line.ImagePath = product.ImagePath;
                line.Price = product.PriceForTier(_tier);
                line.Qty = item.Qty;
                line.Stock = product.Qty;
                line.Locked = true;
                line.OrderedAt = item.OrderedAt;
                lines.Add(line);
            }
            _cart.Clear();
            _cart.AddRange(lines);
            _cartNote = bill.Note == null ? "" : bill.Note.Trim();
            _cartRunNumber = 0;
            if (_cartNote.Length == 0) _cartNote = StartBillNote();
            _discount = bill.Discount;
            _discountField.Text = bill.Discount > 0d ? Money.Value(bill.Discount) : "";
            RebuildCartRows();
            RefreshPending();
            Notify("Pending bill resumed.", ToastKind.Success);
        }

        public void HoldCurrentBill()
        {
            if (_cart.Count == 0) return;
            using (HoldBillDialog dialog = new HoldBillDialog(_cartNote, _cart.Count, ComputeTotals().Total, _shop.CurrencySymbol))
            {
                if (ModalHost.Show(FindForm(), dialog) != DialogResult.OK) return;
                try
                {
                    OrderTotals totals = ComputeTotals();
                    string note = (dialog.Note ?? "").Trim();
                    if (note.Length == 0)
                    {
                        // A blank short note still gets a running bill number.
                        note = _cartRunNumber > 0 ? "Bill #" + _cartRunNumber.ToString() : StartBillNote();
                    }
                    _repo.HoldBill(_shop.Id, _user.Id, _tier, _cart, totals.Discount, note, DateTime.Now);
                    _cart.Clear();
                    _discount = 0d;
                    _cartNote = "";
                    _cartRunNumber = 0;
                    _discountField.Text = "";
                    RebuildCartRows();
                    RefreshPending();
                    Notify("Bill held. Resume it from Pending bills.", ToastKind.Success);
                }
                catch (DataException exception)
                {
                    Notify(exception.Message, ToastKind.Error);
                }
            }
        }

        public void OpenCheckout()
        {
            if (_cart.Count == 0) return;
            OrderTotals totals = ComputeTotals();
            if (totals.Subtotal <= 0d)
            {
                Notify("Add items before taking payment.", ToastKind.Error);
                return;
            }
            using (CheckoutDialog dialog = new CheckoutDialog(_repo, _shop, _user, _cart, _discount, _cartNote, _tier))
            {
                if (ModalHost.Show(FindForm(), dialog) != DialogResult.OK || dialog.Sale == null) return;
                SaleResult sale = dialog.Sale;
                _cart.Clear();
                _discount = 0d;
                _cartNote = "";
                _cartRunNumber = 0;
                _discountField.Text = "";
                RebuildCartRows();
                LoadCatalog();
                RefreshPending();
                Notify("Sale " + sale.ReceiptNo + " completed.", ToastKind.Success);
                using (ReceiptDialog receipt = new ReceiptDialog(_repo, sale))
                {
                    ModalHost.Show(FindForm(), receipt);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposePhotos();
            base.Dispose(disposing);
        }

        // ------------------------------------------------------------ helper ---

        private sealed class EmptyOverlay : Panel
        {
            public string Title = "";
            public string Message = "";
            private FlatButton _import;

            public EmptyOverlay()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Theme.Bg;
            }

            public void AttachImport(FlatButton button)
            {
                _import = button;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Theme.SetQuality(g);
                float centerX = Width / 2f;
                using (SolidBrush circle = new SolidBrush(Theme.Surface)) g.FillEllipse(circle, centerX - 40, 70, 80, 80);
                Theme.DrawIcon(g, IconKind.Package, new RectangleF(centerX - 22, 88, 44, 44), Theme.MutedLight, 1.5f);
                Theme.Text(g, Title, Theme.Bold(13f), Theme.Ink, new RectangleF(20, 168, Width - 40, 26), StringAlignment.Center, StringAlignment.Center, false, true);
                Theme.Text(g, Message, Theme.Font(9.5f), Theme.Muted, new RectangleF(60, 198, Width - 120, 60), StringAlignment.Center, StringAlignment.Near, true, false);
            }
        }
    }

    /// <summary>Compact pending-bill card used by the filmstrip.</summary>
    public sealed class PendingChip : Control
    {
        public PendingBill Bill;
        public string CurrencySymbol = "฿";
        private bool _hover;

        public PendingChip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(188, 66);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            if (Bill == null) return;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Theme.RoundRect(rect, 10f))
            {
                using (SolidBrush brush = new SolidBrush(_hover ? Theme.BrandSoft : Theme.SurfaceSoft)) g.FillPath(brush, path);
                using (Pen pen = new Pen(_hover ? Theme.Brand : Theme.Line, 1f)) g.DrawPath(pen, path);
            }
            string note = Bill.Note.Length > 0 ? Bill.Note : "Held bill #" + Bill.Id;
            Theme.Text(g, note, Theme.Bold(9f), Theme.Ink, new RectangleF(12, 9, Width - 24, 18), StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.Text(g, DiningLabel(Bill.OrderStartedAt) + " · " + Bill.CashierName, Theme.Font(7.8f), Theme.Muted, new RectangleF(12, 28, Width - 24, 14), StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.Text(g, Money.Format(Bill.Total, CurrencySymbol), Theme.Bold(9.5f), Theme.BrandDeep, new RectangleF(12, 46, Width - 24, 16), StringAlignment.Near, StringAlignment.Center, false, true);
        }

        public static string DiningLabel(DateTime started)
        {
            TimeSpan span = DateTime.Now - started;
            if (span.TotalMinutes < 1) return "Just now";
            if (span.TotalMinutes < 60) return (int)span.TotalMinutes + " min";
            if (span.TotalHours < 24) return (int)span.TotalHours + "h " + span.Minutes + "m";
            return (int)span.TotalDays + "d " + span.Hours + "h";
        }
    }
}
