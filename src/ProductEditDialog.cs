using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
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

        private PhotoPreview _photoPreview;
        private Label _photoHint;
        private FlatButton _photoButton;
        private FlatButton _removePhotoButton;
        private string _pendingPhotoPath;
        private bool _removePhoto;

        public Product Updated { get; private set; }
        public bool Deleted { get; private set; }

        public ProductEditDialog(Repo repo, Shop shop, User user, Product product)
            : base(product == null ? "Add product" : "Edit product",
                   product == null ? "Create a product for this shop." : "Update the product details and photo used by the register and receipts.",
                   900, 620)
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

            BuildPhotoPanel();

            AddFooterButton("Cancel", ButtonVariant.Outline, 110, delegate { RequestCancel("Discard product changes?"); }, null);
            if (product != null)
            {
                AddFooterButton("Delete", ButtonVariant.Danger, 100, delegate { DeleteProduct(); }, IconKind.Trash);
            }
            AddFooterButton(product == null ? "Add product" : "Save changes", ButtonVariant.Primary, 150,
                delegate { SaveProduct(); }, IconKind.Check);
            Shown += delegate { LayoutBody(); };
            UpdatePhotoUi();
        }

        private void BuildPhotoPanel()
        {
            Label photoLabel = MakeLabel("Product photo", 8.8f, Theme.Muted, false);
            photoLabel.Name = "ProductPhotoLabel";
            Body.Controls.Add(photoLabel);

            _photoPreview = new PhotoPreview();
            _photoPreview.AccessibleName = "Product photo";
            _photoPreview.AccessibleRole = AccessibleRole.Graphic;
            _photoPreview.Click += delegate { ChoosePhoto(); };
            Body.Controls.Add(_photoPreview);

            _photoHint = MakeLabel("", 8.2f, Theme.Muted, false);
            _photoHint.Name = "ProductPhotoHint";
            Body.Controls.Add(_photoHint);

            _photoButton = new FlatButton();
            _photoButton.Variant = ButtonVariant.Outline;
            _photoButton.Icon = IconKind.Upload;
            _photoButton.IconSize = 16;
            _photoButton.Font = Theme.Bold(9f);
            _photoButton.Click += delegate { ChoosePhoto(); };
            Body.Controls.Add(_photoButton);

            _removePhotoButton = new FlatButton();
            _removePhotoButton.Text = "Remove photo";
            _removePhotoButton.Variant = ButtonVariant.Danger;
            _removePhotoButton.Icon = IconKind.Trash;
            _removePhotoButton.IconSize = 16;
            _removePhotoButton.Font = Theme.Bold(9f);
            _removePhotoButton.Click += delegate { ClearPhoto(); };
            Body.Controls.Add(_removePhotoButton);
        }

        private void LayoutBody()
        {
            int left = 26;
            int photoLeft = left + 600;
            int photoWidth = Math.Max(220, Body.Width - left - photoLeft);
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
            _error.SetBounds(left, 300, photoLeft - left - 24, 60);

            Control photoLabel = FindControl("ProductPhotoLabel");
            if (photoLabel != null) photoLabel.SetBounds(photoLeft, 6, photoWidth, 18);
            _photoPreview.SetBounds(photoLeft, 26, photoWidth, 216);
            _photoHint.SetBounds(photoLeft, 250, photoWidth, 40);
            _photoButton.SetBounds(photoLeft, 322, photoWidth, 42);
            _removePhotoButton.SetBounds(photoLeft, 372, photoWidth, 38);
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

        // ------------------------------------------------------------ photo ----

        private void ChoosePhoto()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Choose product photo";
                dialog.Filter = "JPEG images (*.jpg;*.jpeg)|*.jpg;*.jpeg|Images (*.png;*.bmp;*.gif)|*.png;*.bmp;*.gif|All files (*.*)|*.*";
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                Bitmap probe = ImageStore.LoadThumbnail(dialog.FileName, 420);
                if (probe == null)
                {
                    ShowError("That file is not a readable image.");
                    return;
                }
                probe.Dispose();
                _pendingPhotoPath = dialog.FileName;
                _removePhoto = false;
                ShowError("");
                UpdatePhotoUi();
            }
        }

        private void ClearPhoto()
        {
            bool stored = _original != null && !string.IsNullOrEmpty(_original.ImagePath);
            if (stored)
            {
                DialogResult confirm = MessageBox.Show(FindForm(),
                    "Remove this product photo?\n\nThe stored photo is deleted from disk unless another product uses the same file.",
                    "Remove photo", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (confirm != DialogResult.Yes) return;
            }
            _pendingPhotoPath = null;
            _removePhoto = stored;
            UpdatePhotoUi();
        }

        private void UpdatePhotoUi()
        {
            bool hasPending = !string.IsNullOrEmpty(_pendingPhotoPath);
            bool hasStored = _original != null && !string.IsNullOrEmpty(_original.ImagePath) && !_removePhoto;
            string source = hasPending
                ? _pendingPhotoPath
                : (hasStored ? AppEnv.ResolveImage(_original.ImagePath) : "");
            Bitmap preview = source.Length > 0 ? ImageStore.LoadThumbnail(source, 420) : null;
            _photoPreview.SetImage(preview);

            bool hasPhoto = hasPending || hasStored;
            _photoButton.Text = hasPhoto ? "Replace photo" : "Upload photo";
            _removePhotoButton.Visible = hasPhoto;
            _photoHint.Text = hasStored
                ? "Replacing it deletes the old file unless another product shares it."
                : "JPG, PNG or BMP. Saved as a clean JPEG up to 1600 px.";
        }

        // ------------------------------------------------------------- save ----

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
        {
            string description = _description.Text.Trim();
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

            string photoSource = string.IsNullOrEmpty(_pendingPhotoPath) ? null : _pendingPhotoPath;
            try
            {
                Updated = _original == null
                    ? _repo.CreateProduct(update, _user.Id, photoSource)
                    : _repo.UpdateProduct(update, _shop.AllowNegativeStock, _user.Id, photoSource, _removePhoto);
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

        /// <summary>Rounded photo frame that shows the current, chosen or missing photo.</summary>
        private sealed class PhotoPreview : Control
        {
            private Bitmap _image;
            private bool _hover;

            public PhotoPreview()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
            }

            public void SetImage(Bitmap image)
            {
                if (ReferenceEquals(_image, image)) return;
                if (_image != null) _image.Dispose();
                _image = image;
                Invalidate();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && _image != null)
                {
                    _image.Dispose();
                    _image = null;
                }
                base.Dispose(disposing);
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Theme.SetQuality(g);
                RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (GraphicsPath path = Theme.RoundRect(rect, 12f))
                {
                    using (SolidBrush brush = new SolidBrush(_hover ? Theme.SurfaceSoft : Theme.SurfaceTint)) g.FillPath(brush, path);
                    if (_image != null)
                    {
                        GraphicsState state = g.Save();
                        g.SetClip(path, CombineMode.Intersect);
                        RectangleF frame = RectangleF.Inflate(rect, -8f, -8f);
                        g.DrawImage(_image, Fit(_image.Size, frame));
                        g.Restore(state);
                    }
                    using (Pen pen = new Pen(_hover ? Theme.LineStrong : Theme.Line, 1.2f)) g.DrawPath(pen, path);
                }
                if (_image != null) return;

                float centerX = rect.X + rect.Width / 2f;
                using (SolidBrush circle = new SolidBrush(Theme.BrandFaint)) g.FillEllipse(circle, centerX - 22f, 62f, 44f, 44f);
                Theme.DrawIcon(g, IconKind.Upload, new RectangleF(centerX - 9f, 75f, 18f, 18f), Theme.Brand, 1.8f);
                Theme.Text(g, "No photo yet", Theme.Bold(9.5f), Theme.Ink,
                    new RectangleF(rect.X + 10f, 118f, rect.Width - 20f, 20f), StringAlignment.Center, StringAlignment.Center, false, true);
                Theme.Text(g, "Click to upload a JPG", Theme.Font(8.2f), Theme.Muted,
                    new RectangleF(rect.X + 10f, 138f, rect.Width - 20f, 18f), StringAlignment.Center, StringAlignment.Center, false, true);
            }

            private static RectangleF Fit(Size size, RectangleF bounds)
            {
                if (size.Width <= 0 || size.Height <= 0) return bounds;
                double scale = Math.Min(bounds.Width / size.Width, bounds.Height / size.Height);
                float width = (float)(size.Width * scale);
                float height = (float)(size.Height * scale);
                return new RectangleF(bounds.X + (bounds.Width - width) / 2f, bounds.Y + (bounds.Height - height) / 2f, width, height);
            }
        }
    }
}
