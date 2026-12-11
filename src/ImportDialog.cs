using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>
    /// Bulk product photo import using the PHP app's filename convention:
    /// barcode_description_qty_[unit_]price1_price2_price3.jpg
    /// A folder import maps each sub-folder to a category.
    /// </summary>
    public sealed class ImportDialog : ModalForm
    {
        private readonly Repo _repo;
        private readonly Shop _shop;
        private readonly User _user;
        private readonly List<Category> _categories = new List<Category>();
        private readonly List<ImportEntry> _entries = new List<ImportEntry>();
        private readonly List<ImportRow> _rows = new List<ImportRow>();

        private DropdownField _categoryField;
        private ToggleSwitch _updateStock;
        private Panel _dropZone;
        private Panel _list;
        private Label _countLabel;
        private Label _statusLabel;
        private FlatButton _importButton;
        private FlatButton _filesButton;
        private FlatButton _folderButton;

        public bool Imported { get; private set; }

        private sealed class ImportEntry
        {
            public string Path;
            public ParsedImage Parsed;
            public string FolderCategory = "";
            public ImportOutcome Outcome;
        }

        public ImportDialog(Repo repo, Shop shop, User user)
            : base("Import product photos", "barcode_description_qty_unit_price1_price2_price3.jpg  ·  folders become categories", 900, 720)
        {
            _repo = repo;
            _shop = shop;
            _user = user;
            AllowDrop = true;
            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;

            foreach (Category category in _repo.GetCategories(_shop.Id)) _categories.Add(category);

            BuildUi();
            Body.Resize += delegate { LayoutBody(); };
            Shown += delegate { LayoutBody(); };
        }

        private void BuildUi()
        {
            Label categoryLabel = MakeLabel("Category for selected files", 8.8f, Theme.Muted, false);
            Body.Controls.Add(categoryLabel);
            categoryLabel.Name = "categoryLabel";

            _categoryField = new DropdownField();
            _categoryField.AccessibleName = "Category";
            _categoryField.AccessibleRole = AccessibleRole.ComboBox;
            RefreshCategoryField();
            Body.Controls.Add(_categoryField);

            _updateStock = new ToggleSwitch();
            _updateStock.Checked = true;
            Body.Controls.Add(_updateStock);
            Label stockLabel = MakeLabel("Set stock qty from the filename", 9f, Theme.InkSoft, false);
            Body.Controls.Add(stockLabel);
            stockLabel.Name = "stockLabel";

            _filesButton = new FlatButton();
            _filesButton.Text = "Add JPG files";
            _filesButton.Variant = ButtonVariant.Outline;
            _filesButton.Icon = IconKind.Upload;
            _filesButton.IconSize = 16;
            _filesButton.Font = Theme.Bold(9f);
            _filesButton.Size = new Size(150, 40);
            _filesButton.Click += delegate { AddFiles(); };
            Body.Controls.Add(_filesButton);

            _folderButton = new FlatButton();
            _folderButton.Text = "Import a folder…";
            _folderButton.Variant = ButtonVariant.Outline;
            _folderButton.Icon = IconKind.Folder;
            _folderButton.IconSize = 16;
            _folderButton.Font = Theme.Bold(9f);
            _folderButton.Size = new Size(168, 40);
            _folderButton.Click += delegate { AddFolder(); };
            Body.Controls.Add(_folderButton);

            _countLabel = MakeLabel("", 8.8f, Theme.Muted, false);
            _countLabel.TextAlign = ContentAlignment.MiddleRight;
            Body.Controls.Add(_countLabel);

            _dropZone = new Panel();
            _dropZone.AllowDrop = true;
            _dropZone.BackColor = Theme.Surface;
            _dropZone.Paint += PaintDropZone;
            _dropZone.Cursor = Cursors.Hand;
            _dropZone.Click += delegate { AddFiles(); };
            _dropZone.DragEnter += OnDragEnter;
            _dropZone.DragDrop += OnDragDrop;
            Body.Controls.Add(_dropZone);

            Label listLabel = MakeLabel("Files", 9f, Theme.Ink, true);
            Body.Controls.Add(listLabel);
            listLabel.Name = "listLabel";

            _list = new Panel();
            _list.BackColor = Theme.Surface;
            _list.AutoScroll = true;
            Body.Controls.Add(_list);

            _statusLabel = MakeLabel("Choose JPG files or drop a folder. Filenames drive barcode, stock and prices.", 8.8f, Theme.Muted, false);
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            Body.Controls.Add(_statusLabel);

            _importButton = AddFooterButton("Import", ButtonVariant.Primary, 150, delegate { RunImport(); }, IconKind.Upload);
            AddFooterButton("Close", ButtonVariant.Outline, 104, delegate { DialogResult = Imported ? DialogResult.OK : DialogResult.Cancel; Close(); }, null);
            _importButton.Enabled = false;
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

        private void LayoutBody()
        {
            int left = 26;
            int width = Body.Width - 52;
            Control categoryLabel = FindControl("categoryLabel");
            Control stockLabel = FindControl("stockLabel");
            Control listLabel = FindControl("listLabel");
            if (categoryLabel != null) categoryLabel.SetBounds(left, 6, 240, 18);
            _categoryField.SetBounds(left, 24, 270, 42);
            _updateStock.SetBounds(left + 300, 28, 44, 24);
            if (stockLabel != null) stockLabel.SetBounds(left + 352, 26, 260, 28);

            _filesButton.SetBounds(left, 72, 150, 40);
            _folderButton.SetBounds(left + 160, 72, 168, 40);
            _countLabel.SetBounds(left + 340, 78, width - 340, 28);

            _dropZone.SetBounds(left, 124, width, 84);
            if (listLabel != null) listLabel.SetBounds(left, 220, width, 18);
            int listTop = 242;
            int statusHeight = 22;
            int listHeight = Math.Max(120, Body.Height - listTop - statusHeight - 10);
            _list.SetBounds(left, listTop, width, listHeight);
            _statusLabel.SetBounds(left, listTop + listHeight + 4, width, statusHeight);
            LayoutRows();
        }

        private Control FindControl(string name)
        {
            foreach (Control control in Body.Controls)
            {
                if (control.Name == name) return control;
            }
            return null;
        }

        private void PaintDropZone(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.SetQuality(g);
            RectangleF rect = new RectangleF(1f, 1f, _dropZone.Width - 2f, _dropZone.Height - 2f);
            using (GraphicsPath path = Theme.RoundRect(rect, 12f))
            using (Pen pen = new Pen(Theme.LineStrong, 1.4f))
            {
                pen.DashStyle = DashStyle.Dash;
                pen.DashPattern = new float[] { 5f, 4f };
                g.DrawPath(pen, path);
            }
            using (SolidBrush circle = new SolidBrush(Theme.BrandFaint)) g.FillEllipse(circle, 18, 20, 44, 44);
            Theme.DrawIcon(g, IconKind.Upload, new RectangleF(32, 34, 16, 16), Theme.Brand, 1.8f);
            Theme.Text(g, "Drop JPG photos or a folder here", Theme.Bold(10f), Theme.Ink, new RectangleF(76, 22, _dropZone.Width - 100, 20), StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.Text(g, "barcode_description_qty_unit_price1_price2_price3.jpg  ·  use spaces in the description, not underscores", Theme.Font(8.5f), Theme.Muted, new RectangleF(76, 44, _dropZone.Width - 100, 20), StringAlignment.Near, StringAlignment.Center, false, true);
        }

        // ----------------------------------------------------------- entries ---

        private void AddFiles()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Multiselect = true;
                dialog.Filter = "JPEG images (*.jpg;*.jpeg)|*.jpg;*.jpeg";
                dialog.Title = "Choose product photos";
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                foreach (string file in dialog.FileNames) AddFileEntry(file, "");
                RefreshRows();
            }
        }

        private void AddFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Choose a folder of product photos. Each sub-folder becomes a category.";
                dialog.ShowNewFolderButton = false;
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                AddFolderEntries(dialog.SelectedPath);
                RefreshRows();
            }
        }

        private void AddFolderEntries(string path)
        {
            string[] files = Directory.GetFiles(path, "*.jpg");
            foreach (string file in files) AddFileEntry(file, Path.GetFileName(path));
            string[] jpegs = Directory.GetFiles(path, "*.jpeg");
            foreach (string file in jpegs) AddFileEntry(file, Path.GetFileName(path));
            foreach (string directory in Directory.GetDirectories(path))
            {
                string name = Path.GetFileName(directory);
                foreach (string file in Directory.GetFiles(directory, "*.jpg")) AddFileEntry(file, name);
                foreach (string file in Directory.GetFiles(directory, "*.jpeg")) AddFileEntry(file, name);
            }
        }

        private void AddFileEntry(string path, string folderCategory)
        {
            if (_entries.Count >= 300) return;
            ImportEntry entry = new ImportEntry();
            entry.Path = path;
            entry.Parsed = ImageParser.Parse(Path.GetFileName(path));
            entry.FolderCategory = folderCategory ?? "";
            _entries.Add(entry);
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            string[] paths = e.Data != null ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
            if (paths == null) return;
            foreach (string path in paths)
            {
                if (Directory.Exists(path)) AddFolderEntries(path);
                else if (File.Exists(path) && (path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)))
                    AddFileEntry(path, "");
            }
            RefreshRows();
        }

        private void RefreshRows()
        {
            foreach (ImportRow row in _rows)
            {
                _list.Controls.Remove(row);
                row.Dispose();
            }
            _rows.Clear();
            foreach (ImportEntry entry in _entries)
            {
                ImportRow row = new ImportRow();
                row.Entry = entry;
                row.Width = Math.Max(200, _list.ClientSize.Width - 22);
                _list.Controls.Add(row);
                _rows.Add(row);
            }
            LayoutRows();
            UpdateStatus();
        }

        private void LayoutRows()
        {
            int width = Math.Max(200, _list.ClientSize.Width - 22);
            int y = 2;
            foreach (ImportRow row in _rows)
            {
                row.SetBounds(4, y, width, 62);
                y += 66;
            }
            _list.AutoScrollMinSize = new Size(0, Math.Max(0, y));
        }

        private void UpdateStatus()
        {
            int valid = 0;
            int invalid = 0;
            int done = 0;
            foreach (ImportEntry entry in _entries)
            {
                if (entry.Parsed.Ok) valid++; else invalid++;
                if (entry.Outcome != null && entry.Outcome.Ok) done++;
            }
            _countLabel.Text = _entries.Count + " file" + (_entries.Count == 1 ? "" : "s") + "  ·  " + valid + " ready" + (invalid > 0 ? "  ·  " + invalid + " invalid" : "");
            if (done > 0) _statusLabel.Text = done + " imported. Review the status on each row.";
            _importButton.Enabled = valid > 0;
        }

        private void RunImport()
        {
            if (_entries.Count == 0) return;
            if (_user == null || !_user.CanImport)
            {
                MessageBox.Show(FindForm(), "Your account is not allowed to import products.", "Import", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Category selected = SelectedCategory();
            if (selected == null && _categories.Count == 0)
            {
                selected = _repo.EnsureCategory(_shop.Id, "Imported", "#FF5A2A");
                _categories.Add(selected);
                RefreshCategoryField();
                _categoryField.SelectItem(selected.Name);
            }
            if (selected == null && _entries.Exists(e => e.FolderCategory.Length == 0))
            {
                MessageBox.Show(FindForm(), "Choose a category before importing files.", "Import", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int added = 0;
            int updated = 0;
            int failed = 0;
            int processed = 0;
            Cursor = Cursors.WaitCursor;
            try
            {
                foreach (ImportEntry entry in _entries)
                {
                    entry.Outcome = null;
                    if (!entry.Parsed.Ok) continue;
                    Category category = selected;
                    if (entry.FolderCategory.Length > 0)
                    {
                        category = _repo.EnsureCategory(_shop.Id, DisplayName(entry.FolderCategory), "#FF5A2A");
                        if (!CategoryExists(category.Name))
                        {
                            _categories.Add(category);
                            RefreshCategoryField();
                        }
                    }
                    if (category == null) { failed++; continue; }
                    ImportOutcome outcome = _repo.ImportPhoto(_shop, category, entry.Path, _updateStock.Checked, _user.Id);
                    entry.Outcome = outcome;
                    if (outcome.Ok) { if (outcome.Updated) updated++; else added++; }
                    else failed++;
                    processed++;
                    if (processed % 4 == 0) Application.DoEvents();
                }
                Imported = Imported || (added + updated) > 0;
            }
            catch (Exception exception)
            {
                MessageBox.Show(FindForm(), "Import stopped: " + exception.Message, "Import", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
            RefreshRows();
            _importButton.Text = "Import again";
            _statusLabel.Text = added + " added  ·  " + updated + " updated  ·  " + failed + " failed";
            _statusLabel.ForeColor = failed > 0 ? Theme.Amber : Theme.Green;
        }

        private bool CategoryExists(string name)
        {
            foreach (Category category in _categories)
            {
                if (string.Equals(category.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private Category SelectedCategory()
        {
            string name = _categoryField.SelectedItem;
            foreach (Category category in _categories)
            {
                if (string.Equals(category.Name, name, StringComparison.OrdinalIgnoreCase)) return category;
            }
            return null;
        }

        private void RefreshCategoryField()
        {
            List<string> names = new List<string>();
            foreach (Category category in _categories) names.Add(category.Name);
            _categoryField.SetItems(names);
        }

        private static readonly Dictionary<string, string> FolderNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "1-dish", "Dish" }, { "desserts", "Desserts" }, { "drinks", "Drinks" },
            { "noodles", "Noodles" }, { "rice-curry", "Rice & Curry" }, { "specials", "Specials" },
            { "uncategorized", "Uncategorised" }
        };

        private static string DisplayName(string folder)
        {
            if (FolderNames.ContainsKey(folder)) return FolderNames[folder];
            string text = folder.Replace('-', ' ').Replace('_', ' ').Trim();
            return text.Length == 0 ? "Imported" : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text.ToLowerInvariant());
        }

        private sealed class ImportRow : Control
        {
            public ImportEntry Entry;
            private bool _hover;

            public ImportRow()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Theme.SetQuality(g);
                if (Entry == null) return;
                bool ok = Entry.Parsed.Ok;
                ImportOutcome outcome = Entry.Outcome;
                RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (GraphicsPath path = Theme.RoundRect(rect, 10f))
                {
                    using (SolidBrush brush = new SolidBrush(_hover ? Theme.SurfaceSoft : Theme.Surface)) g.FillPath(brush, path);
                    using (Pen pen = new Pen(Theme.Line, 1f)) g.DrawPath(pen, path);
                }
                Color dot = outcome != null ? (outcome.Ok ? Theme.Green : Theme.Red) : (ok ? Theme.Blue : Theme.Red);
                using (SolidBrush brush = new SolidBrush(dot)) g.FillEllipse(brush, 14, Height / 2f - 4, 8, 8);
                string name = Path.GetFileName(Entry.Path);
                Theme.Text(g, name, Theme.Bold(9.2f), Theme.Ink, new RectangleF(30, 8, Width - 220, 18), StringAlignment.Near, StringAlignment.Center, false, true);

                string meta;
                if (ok)
                {
                    ParsedImage parsed = Entry.Parsed;
                    meta = parsed.Barcode + "  ·  " + parsed.Description + "  ·  " + Quantity.WithUnit(parsed.Qty, parsed.Unit) + "  ·  " + Money.Format(parsed.Price1, "฿") + " / " + Money.Format(parsed.Price2, "฿") + " / " + Money.Format(parsed.Price3, "฿");
                }
                else
                {
                    meta = Entry.Parsed.Error;
                }
                Theme.Text(g, meta, Theme.Font(8.2f), ok ? Theme.Muted : Theme.Red, new RectangleF(30, 28, Width - 220, 16), StringAlignment.Near, StringAlignment.Center, false, true);

                if (Entry.FolderCategory.Length > 0)
                {
                    Theme.Text(g, "Category: " + DisplayName(Entry.FolderCategory), Theme.Font(7.8f), Theme.MutedLight, new RectangleF(30, 44, Width - 220, 14), StringAlignment.Near, StringAlignment.Center, false, true);
                }

                string status;
                Color statusColor;
                if (outcome != null)
                {
                    status = outcome.Ok ? (outcome.Updated ? "Updated" : "Added") : "Failed";
                    statusColor = outcome.Ok ? Theme.Green : Theme.Red;
                }
                else
                {
                    status = ok ? "Ready" : "Invalid";
                    statusColor = ok ? Theme.Blue : Theme.Red;
                }
                if (outcome != null && !outcome.Ok && outcome.Message.Length > 0) status = "Failed";
                Theme.Text(g, status, Theme.Bold(8.5f), statusColor, new RectangleF(Width - 150, 8, 132, 18), StringAlignment.Far, StringAlignment.Center, false, true);
                if (outcome != null && !outcome.Ok)
                {
                    Theme.Text(g, outcome.Message, Theme.Font(7.5f), Theme.Red, new RectangleF(Width - 300, 28, 282, 16), StringAlignment.Far, StringAlignment.Center, false, true);
                }
            }
        }
    }
}
