using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>Edit an existing product without leaving the register.</summary>
    public sealed class ProductEditDialog : ModalForm
    {
        private readonly Repo _repo;
        private readonly Shop _shop;
        private readonly User _user;
        private readonly Product _original;
        private readonly List<Category> _categories = new List<Category>();

        private TextField _description;
        private TextField _barcode;
        private TextField _unit;
        private TextField _stock;
        private TextField _lowStock;
        private TextField _price1;
        private TextField _price2;
        private TextField _price3;
        private TextField _cost;
        private DropdownField _category;
        private Label _error;

        public Product Updated { get; private set; }
        public bool Deleted { get; private set; }

        public ProductEditDialog(Repo repo, Shop shop, User user, Product product)
            : base(product == null ? "Add product" : "Edit product",
                   product == null ? "Create a product for this shop." : "Update the product details used by the register and receipts.",
                   640, 560)
        {
            ConfirmOnCancel = true;
            CancelConfirmMessage = "Discard product changes?";
            _repo = repo;
            _shop = shop;
            _user = user;
            _original = product;
            Product seed = product ?? new Product { ShopId = shop.Id, LowStockLevel = 5d };
            _categories.AddRange(repo.GetCategories(shop.Id));

            _description = Field("Description", seed.Description, false, 330);
            _barcode = Field("Barcode", seed.Barcode, false, 188);
            Label categoryLabel = MakeLabel("Category", 8.8f, Theme.Muted, false);
            categoryLabel.Name = "CategoryLabel";
            Body.Controls.Add(categoryLabel);
            _category = new DropdownField();
            _category.AccessibleName = "Category";
            Body.Controls.Add(_category);
            List<string> names = new List<string>();
            names.Add("Uncategorised");
            foreach (Category category in _categories) names.Add(category.Name);
            _category.SetItems(names);
            if (seed.CategoryId.HasValue)
            {
                foreach (Category category in _categories)
                {
                    if (category.Id == seed.CategoryId.Value) { _category.SelectItem(category.Name); break; }
                }
            }
            _unit = Field("Unit", seed.Unit, false, 120);
            _stock = Field("Stock qty", Quantity.Format(seed.Qty), false, 132);
            _lowStock = Field("Low stock", Quantity.Format(seed.LowStockLevel), false, 132);
            _price1 = Field("Price 1", Money.Value(seed.Price1), false, 124);
            _price2 = Field("Price 2", Money.Value(seed.Price2), false, 124);
            _price3 = Field("Price 3", Money.Value(seed.Price3), false, 124);
            _cost = Field("Cost", Money.Value(seed.Cost), false, 124);

            _error = MakeLabel("", 8.6f, Theme.Red, false);
            _error.Name = "errorLabel";
            Body.Controls.Add(_error);

            AddFooterButton("Cancel", ButtonVariant.Outline, 110, delegate { RequestCancel("Discard product changes?"); }, null);
            if (product != null)
            {
                AddFooterButton("Delete", ButtonVariant.Danger, 100, delegate { DeleteProduct(); }, IconKind.Trash);
            }
            AddFooterButton(product == null ? "Add product" : "Save changes", ButtonVariant.Primary, 150,
                delegate { SaveProduct(); }, IconKind.Check);
            Shown += delegate { LayoutBody(); };
        }

        private void LayoutBody()
        {
            int left = 26;
            int width = Body.Width - 52;
            LayoutField("Description", _description, left, 6, 330);
            LayoutField("Barcode", _barcode, left + 350, 6, 188);

            Control categoryLabel = FindControl("CategoryLabel");
            if (categoryLabel != null) categoryLabel.SetBounds(left, 80, 250, 18);
            _category.SetBounds(left, 98, 250, 42);
            LayoutField("Unit", _unit, left + 270, 80, 120);
            LayoutField("Low stock", _lowStock, left + 410, 80, 132);

            LayoutField("Stock qty", _stock, left, 154, 132);
            LayoutField("Price 1", _price1, left + 148, 154, 124);
            LayoutField("Price 2", _price2, left + 288, 154, 124);
            LayoutField("Price 3", _price3, left + 428, 154, 124);

            LayoutField("Cost", _cost, left, 228, 132);
            _error.SetBounds(left, 300, width, 34);
        }

        private TextField Field(string name, string value, bool numeric, int width)
        {
            Label label = MakeLabel(name, 8.8f, Theme.Muted, false);
            label.Name = name + "Label";
            Body.Controls.Add(label);
            TextField field = new TextField();
            field.Text = value ?? "";
            field.Height = 42;
            field.Inner.Font = Theme.Font(10f);
            Body.Controls.Add(field);
            return field;
        }

        private void LayoutField(string name, TextField field, int left, int top, int width)
        {
            Control label = FindControl(name + "Label");
            if (label != null) label.SetBounds(left, top, width, 18);
            field.SetBounds(left, top + 18, width, 42);
        }

        private Control FindControl(string name)
        {
            foreach (Control control in Body.Controls)
            {
                if (control.Name == name) return control;
            }
            return null;
        }

        private void DeleteProduct()
        {
            if (_original == null) return;
            DialogResult confirm = MessageBox.Show(FindForm(),
                "Delete \"" + _original.Description + "\"?\n\n" +
                "The product will disappear from the register. Sales history is kept, and its stored photo " +
                "will be deleted from disk to save space.",
                "Delete product", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (confirm != DialogResult.Yes) return;
            try
            {
                _repo.DeleteProducts(_shop.Id, new long[] { _original.Id });
                Deleted = true;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception exception)
            {
                _error.Text = exception.Message;
            }
        }

        private void SaveProduct()
        {            string description = _description.Text.Trim();
            if (description.Length == 0)
            {
                ShowError("Description is required.");
                return;
            }
            double stock;
            if (!TryQuantity(_stock.Text, out stock))
            {
                ShowError("Enter a valid stock quantity.");
                return;
            }
            if (stock < 0d && !_shop.AllowNegativeStock)
            {
                ShowError("Stock cannot be negative for this shop.");
                return;
            }
            double low;
            if (!TryQuantity(_lowStock.Text, out low) || low < 0d)
            {
                ShowError("Enter a valid low-stock level.");
                return;
            }
            double price1, price2, price3, cost;
            if (!Money.TryParse(_price1.Text, out price1) || !Money.TryParse(_price2.Text, out price2) ||
                !Money.TryParse(_price3.Text, out price3) || !Money.TryParse(_cost.Text, out cost))
            {
                ShowError("Enter valid prices and cost.");
                return;
            }

            Product update = new Product();
            update.Id = _original == null ? 0 : _original.Id;
            update.ShopId = _shop.Id;
            update.ImagePath = _original == null ? "" : _original.ImagePath;
            update.ImageFilename = _original == null ? "" : _original.ImageFilename;
            update.Description = description;
            update.Barcode = _barcode.Text.Trim();
            update.Unit = _unit.Text.Trim();
            update.Qty = stock;
            update.LowStockLevel = low;
            update.Price1 = price1;
            update.Price2 = price2;
            update.Price3 = price3;
            update.Cost = cost;
            update.CategoryId = _category.SelectedIndex <= 0 ? (long?)null : _categories[_category.SelectedIndex - 1].Id;

            try
            {
                Updated = _original == null
                    ? _repo.CreateProduct(update, _user.Id)
                    : _repo.UpdateProduct(update, _shop.AllowNegativeStock, _user.Id);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception exception)
            {
                ShowError(exception.Message);
            }
        }

        private bool TryQuantity(string text, out double value)
        {
            value = 0d;
            string cleaned = (text ?? "").Trim().Replace(",", "");
            if (cleaned.Length == 0) return false;
            return double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private void ShowError(string message)
        {
            _error.Text = message;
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
