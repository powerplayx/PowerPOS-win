using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>Searchable product list for administrators and managers.</summary>
    public sealed class ProductManagerDialog : ModalForm
    {
        private readonly Repo _repo;
        private readonly Shop _shop;
        private readonly User _user;
        private readonly List<Product> _products = new List<Product>();
        private TextField _search;
        private ListView _list;
        private Label _empty;
        private Label _count;

        public bool Changed { get; private set; }

        public ProductManagerDialog(Repo repo, Shop shop, User user)
            : base("Products", "Add, search, review and edit product data.", 780, 620)
        {
            _repo = repo;
            _shop = shop;
            _user = user;

            _search = new TextField();
            _search.Icon = IconKind.Search;
            _search.Placeholder = "Search by description or barcode…";
            _search.ShowClear = true;
            _search.Height = 44;
            _search.Inner.Font = Theme.Font(10f);
            _search.Inner.TextChanged += delegate { ApplyFilter(); };
            Body.Controls.Add(_search);

            _list = new ListView();
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.MultiSelect = true;
            _list.CheckBoxes = true;
            _list.HideSelection = false;
            _list.BackColor = Theme.Surface;
            _list.ForeColor = Theme.Ink;
            _list.Font = Theme.Font(9.2f);
            _list.BorderStyle = BorderStyle.None;
            _list.Columns.Add("Product", 300);
            _list.Columns.Add("Barcode", 130);
            _list.Columns.Add("Price 1", 110, HorizontalAlignment.Right);
            _list.Columns.Add("Stock", 100, HorizontalAlignment.Right);
            _list.DoubleClick += delegate { EditSelected(); };
            Body.Controls.Add(_list);

            _empty = MakeLabel("No products match this search.", 10f, Theme.Muted, false);
            _empty.TextAlign = ContentAlignment.MiddleCenter;
            _empty.Visible = false;
            Body.Controls.Add(_empty);

            _count = MakeLabel("", 8.6f, Theme.Muted, false);
            Body.Controls.Add(_count);

            AddFooterButton("Close", ButtonVariant.Outline, 92, delegate { Close(); }, null);
            AddFooterButton("Delete selected", ButtonVariant.Danger, 150, delegate { DeleteSelected(); }, IconKind.Trash);
            AddFooterButton("Add product", ButtonVariant.Primary, 130, delegate { AddProduct(); }, IconKind.Plus);
            AddFooterButton("Edit selected product", ButtonVariant.Outline, 190, delegate { EditSelected(); }, IconKind.Edit);
            Shown += delegate
            {
                LayoutBody();
                LoadProducts();
            };
        }

        private void LayoutBody()
        {
            int left = 24;
            int width = Body.Width - 48;
            _search.SetBounds(left, 4, width, 44);
            _list.SetBounds(left, 58, width, Body.Height - 92);
            _empty.SetBounds(left, 58, width, Body.Height - 92);
            _count.SetBounds(left, Body.Height - 28, width, 20);
        }

        private void LoadProducts()
        {
            _products.Clear();
            _products.AddRange(_repo.GetProducts(_shop.Id));
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string query = (_search == null ? "" : _search.Text.Trim()).ToLowerInvariant();
            _list.BeginUpdate();
            _list.Items.Clear();
            int shown = 0;
            foreach (Product product in _products)
            {
                if (query.Length > 0 &&
                    product.Description.ToLowerInvariant().IndexOf(query, StringComparison.Ordinal) < 0 &&
                    product.Barcode.ToLowerInvariant().IndexOf(query, StringComparison.Ordinal) < 0) continue;
                ListViewItem item = new ListViewItem(product.Description);
                item.SubItems.Add(product.Barcode);
                item.SubItems.Add(Money.Format(product.Price1, _shop.CurrencySymbol));
                item.SubItems.Add(Quantity.WithUnit(product.Qty, product.Unit));
                item.Tag = product;
                _list.Items.Add(item);
                shown++;
            }
            _list.EndUpdate();
            _empty.Visible = shown == 0;
            if (_empty.Visible) _empty.BringToFront();
            _count.Text = shown + " of " + _products.Count + " product" + (_products.Count == 1 ? "" : "s");
            if (_list.Items.Count > 0) _list.Items[0].Selected = true;
        }

        private void AddProduct()
        {
            using (ProductEditDialog dialog = new ProductEditDialog(_repo, _shop, _user, null))
            {
                if (ModalHost.Show(FindForm(), dialog) != DialogResult.OK || dialog.Updated == null) return;
                Changed = true;
                LoadProducts();
                Product updated = dialog.Updated;
                foreach (ListViewItem item in _list.Items)
                {
                    Product product = item.Tag as Product;
                    if (product != null && product.Id == updated.Id)
                    {
                        item.Selected = true;
                        item.EnsureVisible();
                        break;
                    }
                }
            }
        }

        private void EditSelected()
        {
            if (_list.SelectedItems.Count == 0) return;
            Product product = _list.SelectedItems[0].Tag as Product;
            if (product == null) return;
            using (ProductEditDialog dialog = new ProductEditDialog(_repo, _shop, _user, product))
            {
                if (ModalHost.Show(FindForm(), dialog) != DialogResult.OK) return;
                if (!dialog.Deleted && dialog.Updated == null) return;
                Changed = true;
                _list.SelectedItems.Clear();
                LoadProducts();
            }
        }

        private void DeleteSelected()
        {
            List<long> ids = new List<long>();
            foreach (ListViewItem item in _list.CheckedItems)
            {
                Product product = item.Tag as Product;
                if (product != null) ids.Add(product.Id);
            }
            if (ids.Count == 0)
            {
                MessageBox.Show(FindForm(), "Check at least one product in the list first.", "Delete products",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            DialogResult confirm = MessageBox.Show(FindForm(),
                "Delete " + ids.Count + " selected product" + (ids.Count == 1 ? "" : "s") + "?\n\n" +
                "They will disappear from the register. Sales history is kept, and their stored photos will be " +
                "deleted from disk to save space (shared photos are kept).",
                "Delete products", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (confirm != DialogResult.Yes) return;
            try
            {
                ProductDeleteResult result = _repo.DeleteProducts(_shop.Id, ids);
                Changed = true;
                LoadProducts();
                MessageBox.Show(FindForm(),
                    result.ProductsDeleted + " product" + (result.ProductsDeleted == 1 ? "" : "s") + " deleted.\n" +
                    result.ImagesDeleted + " photo" + (result.ImagesDeleted == 1 ? "" : "s") + " removed (" +
                    FormatBytes(result.BytesFreed) + " freed).",
                    "Products deleted", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception exception)
            {
                MessageBox.Show(FindForm(), exception.Message, "Delete products", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024d).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " KB";
            return (bytes / 1024d / 1024d).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB";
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
    }
}
