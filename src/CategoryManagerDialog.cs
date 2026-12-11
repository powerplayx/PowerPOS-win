using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>Category list with add, rename/recolour and delete.</summary>
    public sealed class CategoryManagerDialog : ModalForm
    {
        private readonly Repo _repo;
        private readonly Shop _shop;
        private readonly User _user;
        private readonly List<Category> _categories = new List<Category>();
        private ListView _list;
        private Label _empty;

        public bool Changed { get; private set; }

        public CategoryManagerDialog(Repo repo, Shop shop, User user)
            : base("Product categories", "Organise products; deleting a category also removes its stored product photos.", 720, 580)
        {
            _repo = repo;
            _shop = shop;
            _user = user;

            _list = new ListView();
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.MultiSelect = false;
            _list.HideSelection = false;
            _list.BackColor = Theme.Surface;
            _list.ForeColor = Theme.Ink;
            _list.Font = Theme.Font(9.4f);
            _list.BorderStyle = BorderStyle.None;
            _list.Columns.Add("Category", 360);
            _list.Columns.Add("Products", 110, HorizontalAlignment.Right);
            _list.Columns.Add("Colour", 120);
            _list.DoubleClick += delegate { EditSelected(); };
            Body.Controls.Add(_list);

            _empty = MakeLabel("No categories yet. Add the first category to organise the register.", 10f, Theme.Muted, false);
            _empty.TextAlign = ContentAlignment.MiddleCenter;
            _empty.Visible = false;
            Body.Controls.Add(_empty);

            AddFooterButton("Close", ButtonVariant.Outline, 92, delegate { DialogResult = DialogResult.OK; Close(); }, null);
            AddFooterButton("Delete", ButtonVariant.Danger, 100, delegate { DeleteSelected(); }, IconKind.Trash);
            AddFooterButton("Edit", ButtonVariant.Outline, 100, delegate { EditSelected(); }, IconKind.Edit);
            AddFooterButton("Add category", ButtonVariant.Primary, 140, delegate { AddCategory(); }, IconKind.Plus);

            Shown += delegate { LayoutBody(); LoadCategories(); };
        }

        private void LayoutBody()
        {
            int left = 24;
            int width = Body.Width - 48;
            _list.SetBounds(left, 4, width, Body.Height - 12);
            _empty.SetBounds(left, 4, width, Body.Height - 12);
        }

        private void LoadCategories()
        {
            _categories.Clear();
            _categories.AddRange(_repo.GetCategories(_shop.Id));
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (Category category in _categories)
            {
                ListViewItem item = new ListViewItem(category.Name);
                item.SubItems.Add(category.ProductCount.ToString(CultureInfo.InvariantCulture));
                item.SubItems.Add(category.Color.ToUpperInvariant());
                item.Tag = category;
                _list.Items.Add(item);
            }
            _list.EndUpdate();
            _empty.Visible = _categories.Count == 0;
            if (_empty.Visible) _empty.BringToFront();
            if (_list.Items.Count > 0) _list.Items[0].Selected = true;
        }

        private void AddCategory()
        {
            using (CategoryEditDialog dialog = new CategoryEditDialog(_repo, _shop, null))
            {
                if (ModalHost.Show(FindForm(), dialog) != DialogResult.OK) return;
                Changed = true;
                LoadCategories();
            }
        }

        private void EditSelected()
        {
            if (_list.SelectedItems.Count == 0) return;
            Category category = _list.SelectedItems[0].Tag as Category;
            if (category == null) return;
            using (CategoryEditDialog dialog = new CategoryEditDialog(_repo, _shop, category))
            {
                if (ModalHost.Show(FindForm(), dialog) != DialogResult.OK) return;
                Changed = true;
                LoadCategories();
            }
        }

        private void DeleteSelected()
        {
            if (_list.SelectedItems.Count == 0) return;
            Category category = _list.SelectedItems[0].Tag as Category;
            if (category == null) return;
            string warning = "Delete category \"" + category.Name + "\"?\n\n" +
                category.ProductCount + " product" + (category.ProductCount == 1 ? "" : "s") +
                " in this category will be permanently deleted.\n\n" +
                "Their stored product photos will also be deleted from disk to save space. " +
                "Sales history is kept.";
            DialogResult confirm = MessageBox.Show(FindForm(), warning, "Delete category",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (confirm != DialogResult.Yes) return;
            try
            {
                CategoryDeleteResult result = _repo.DeleteCategory(_shop.Id, category.Id);
                Changed = true;
                LoadCategories();
                string message = "Category and products deleted.\n\n" + result.ProductsDeleted + " product" +
                    (result.ProductsDeleted == 1 ? "" : "s") + " deleted.\n" +
                    result.ImagesDeleted + " photo" + (result.ImagesDeleted == 1 ? "" : "s") +
                    " deleted (" + FormatBytes(result.BytesFreed) + " freed).";
                if (result.ImagesKeptShared > 0)
                    message += "\n" + result.ImagesKeptShared + " shared photo(s) were kept.";
                MessageBox.Show(FindForm(), message, "Category deleted", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception exception)
            {
                MessageBox.Show(FindForm(), exception.Message, "Delete category", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024d).ToString("0.0", CultureInfo.InvariantCulture) + " KB";
            return (bytes / 1024d / 1024d).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }

        private Label MakeLabel(string text, float size, Color color, bool bold)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = false;
            label.BackColor = Color.Transparent;
            label.ForeColor = color;
            label.Font = bold ? Theme.Bold(size) : Theme.Font(size);
            label.TextAlign = ContentAlignment.MiddleCenter;
            return label;
        }
    }
}
