using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>Create or rename a product category and choose its chip colour.</summary>
    public sealed class CategoryEditDialog : ModalForm
    {
        private readonly Repo _repo;
        private readonly Shop _shop;
        private readonly Category _original;
        private readonly TextField _name;
        private readonly Panel _swatch;
        private readonly Label _error;
        private string _color = "#FF5A2A";

        public Category Category { get; private set; }

        public CategoryEditDialog(Repo repo, Shop shop, Category category)
            : base(category == null ? "New category" : "Edit category",
                   "Categories group products on the register and in reports.", 500, 360)
        {
            ConfirmOnCancel = true;
            CancelConfirmMessage = "Discard this category change?";
            _repo = repo;
            _shop = shop;
            _original = category;
            _color = category == null || string.IsNullOrEmpty(category.Color) ? "#FF5A2A" : category.Color;

            Label nameLabel = MakeLabel("Category name", 8.8f, Theme.Muted, false);
            nameLabel.Name = "nameLabel";
            Body.Controls.Add(nameLabel);
            _name = new TextField();
            _name.Text = category == null ? "" : category.Name;
            _name.Placeholder = "e.g. Rice & Curry";
            _name.Height = 44;
            _name.Inner.Font = Theme.Font(10.5f);
            Body.Controls.Add(_name);

            Label colorLabel = MakeLabel("Chip colour", 8.8f, Theme.Muted, false);
            colorLabel.Name = "colorLabel";
            Body.Controls.Add(colorLabel);
            _swatch = new Panel();
            _swatch.BackColor = Color.White;
            _swatch.Cursor = Cursors.Hand;
            _swatch.Paint += PaintSwatch;
            _swatch.Click += delegate { PickColor(); };
            Body.Controls.Add(_swatch);

            _error = MakeLabel("", 8.7f, Theme.Red, false);
            _error.Name = "errorLabel";
            Body.Controls.Add(_error);

            AddFooterButton("Cancel", ButtonVariant.Outline, 100, delegate { RequestCancel("Discard this category change?"); }, null);
            AddFooterButton("Save category", ButtonVariant.Primary, 150, delegate { Save(); }, IconKind.Check);
            Shown += delegate { LayoutBody(); };
        }

        private void LayoutBody()
        {
            int left = 26;
            int width = Body.Width - 52;
            Control nameLabel = FindControl("nameLabel");
            if (nameLabel != null) nameLabel.SetBounds(left, 8, width, 18);
            _name.SetBounds(left, 26, width, 44);
            Control colorLabel = FindControl("colorLabel");
            if (colorLabel != null) colorLabel.SetBounds(left, 86, width, 18);
            _swatch.SetBounds(left, 104, 130, 42);
            _error.SetBounds(left, 158, width, 50);
        }

        private void PaintSwatch(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            Color color = Theme.GetColorSafe(_color);
            RectangleF rect = new RectangleF(0.5f, 0.5f, _swatch.Width - 1f, _swatch.Height - 1f);
            using (GraphicsPath path = Theme.RoundRect(rect, 10f))
            using (SolidBrush fill = new SolidBrush(color)) g.FillPath(fill, path);
            Theme.Text(g, _color.ToUpperInvariant(), Theme.Bold(9f), Color.White,
                new RectangleF(12, 0, _swatch.Width - 24, _swatch.Height), StringAlignment.Near, StringAlignment.Center, false, true);
        }

        private void PickColor()
        {
            using (ColorDialog dialog = new ColorDialog())
            {
                dialog.Color = Theme.GetColorSafe(_color);
                dialog.FullOpen = true;
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                _color = string.Format("#{0:X2}{1:X2}{2:X2}", dialog.Color.R, dialog.Color.G, dialog.Color.B);
                _swatch.Invalidate();
            }
        }

        private void Save()
        {
            string name = _name.Text.Trim();
            if (name.Length == 0)
            {
                _error.Text = "Category name is required.";
                return;
            }
            try
            {
                Category = _repo.SaveCategory(_shop.Id, _original == null ? 0 : _original.Id, name, _color);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception exception)
            {
                _error.Text = exception.Message;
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
    }
}
