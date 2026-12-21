using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>Shop profile, receipt text, charges and stock settings.</summary>
    public sealed class SettingsDialog : ModalForm
    {
        private readonly Repo _repo;
        private readonly Shop _working;
        private TextField _name;
        private TextField _address;
        private TextField _phone;
        private TextField _header;
        private TextField _footer;
        private TextField _currency;
        private TextField _vat;
        private TextField _service;
        private TextField _quota;
        private ToggleSwitch _negative;
        private ToggleSwitch _darkTheme;
        private PictureBox _logoPreview;
        private FlatButton _uploadLogo;
        private FlatButton _removeLogo;
        private Label _error;

        public Shop Shop { get { return _working; } }

        public SettingsDialog(Repo repo, Shop shop, User user)
            : base("Shop settings", "Profile, receipt text, charges and stock", 650, 920)
        {
            ConfirmOnCancel = true;
            CancelConfirmMessage = "Discard unsaved shop settings?";
            _repo = repo;
            _working = new Shop();
            CopyShop(shop, _working);

            AddSection("Shop profile", 4);
            _name = AddField("Shop name", 30, null);
            _name.Text = _working.Name;
            _address = AddField("Address", 102, null);
            _address.Text = _working.Address;
            _phone = AddField("Phone", 174, null);
            _phone.Text = _working.Phone;

            AddSection("Receipt", 252);
            _header = AddField("Receipt header", 278, null);
            _header.Text = _working.ReceiptHeader;
            _footer = AddField("Receipt footer", 350, null);
            _footer.Text = _working.ReceiptFooter;

            Label currencyLabel = MakeLabel("Currency", 8.6f, Theme.Muted, false);
            Body.Controls.Add(currencyLabel);
            currencyLabel.Name = "currencyLabel";
            _currency = new TextField();
            _currency.Height = 44;
            _currency.Text = _working.CurrencySymbol;
            Body.Controls.Add(_currency);

            Label vatLabel = MakeLabel("VAT %", 8.6f, Theme.Muted, false);
            Body.Controls.Add(vatLabel);
            vatLabel.Name = "vatLabel";
            _vat = new TextField();
            _vat.Height = 44;
            _vat.RightAlign = true;
            _vat.Text = _working.VatPercent.ToString("0.##", CultureInfo.InvariantCulture);
            Body.Controls.Add(_vat);

            Label serviceLabel = MakeLabel("Service charge %", 8.6f, Theme.Muted, false);
            Body.Controls.Add(serviceLabel);
            serviceLabel.Name = "serviceLabel";
            _service = new TextField();
            _service.Height = 44;
            _service.RightAlign = true;
            _service.Text = _working.ServiceChargePercent.ToString("0.##", CultureInfo.InvariantCulture);
            Body.Controls.Add(_service);

            Label quotaLabel = MakeLabel("Daily bill quota", 8.6f, Theme.Muted, false);
            Body.Controls.Add(quotaLabel);
            quotaLabel.Name = "quotaLabel";
            _quota = new TextField();
            _quota.Height = 44;
            _quota.RightAlign = true;
            _quota.Text = _working.DailyBillQuota.ToString(CultureInfo.InvariantCulture);
            Body.Controls.Add(_quota);

            AddSection("Stock", 500);
            _negative = new ToggleSwitch();
            _negative.Checked = _working.AllowNegativeStock;
            Body.Controls.Add(_negative);
            Label negativeLabel = MakeLabel("Allow selling items with zero or negative stock", 9f, Theme.InkSoft, false);
            Body.Controls.Add(negativeLabel);
            negativeLabel.Name = "negativeLabel";

            _darkTheme = new ToggleSwitch();
            _darkTheme.Checked = Theme.IsDark;
            _darkTheme.Name = "darkTheme";
            Body.Controls.Add(_darkTheme);
            Label themeLabel = MakeLabel("Dark theme (restart to apply)", 9f, Theme.InkSoft, false);
            themeLabel.Name = "themeLabel";
            Body.Controls.Add(themeLabel);

            Label logoLabel = MakeLabel("Shop logo", 8.8f, Theme.Muted, false);
            Body.Controls.Add(logoLabel);
            logoLabel.Name = "logoLabel";
            _logoPreview = new PictureBox();
            _logoPreview.SizeMode = PictureBoxSizeMode.Zoom;
            _logoPreview.BackColor = Theme.SurfaceSoft;
            _logoPreview.BorderStyle = BorderStyle.FixedSingle;
            _logoPreview.Name = "logoPreview";
            Body.Controls.Add(_logoPreview);
            _uploadLogo = new FlatButton();
            _uploadLogo.Text = "Upload logo";
            _uploadLogo.Variant = ButtonVariant.Outline;
            _uploadLogo.Icon = IconKind.Upload;
            _uploadLogo.IconSize = 15;
            _uploadLogo.Font = Theme.Bold(8.8f);
            _uploadLogo.Name = "uploadLogo";
            _uploadLogo.Click += delegate { UploadLogo(); };
            Body.Controls.Add(_uploadLogo);
            _removeLogo = new FlatButton();
            _removeLogo.Text = "Remove";
            _removeLogo.Variant = ButtonVariant.Ghost;
            _removeLogo.IconSize = 15;
            _removeLogo.Font = Theme.Bold(8.8f);
            _removeLogo.Name = "removeLogo";
            _removeLogo.Click += delegate
            {
                _working.ImagePath = "";
                UpdateLogoPreview();
            };
            Body.Controls.Add(_removeLogo);
            UpdateLogoPreview();

            FlatButton promptPay = new FlatButton();
            promptPay.Text = "PromptPay settings";
            promptPay.Variant = ButtonVariant.Outline;
            promptPay.Icon = IconKind.Qr;
            promptPay.IconSize = 15;
            promptPay.Font = Theme.Bold(8.8f);
            promptPay.Size = new Size(190, 36);
            promptPay.Name = "promptPay";
            promptPay.Click += delegate
            {
                using (PromptPaySettingsDialog dialog = new PromptPaySettingsDialog(_repo, _working))
                {
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        _working.PromptPayId = dialog.ShopPromptPayId;
                        _working.PromptPayName = dialog.ShopPromptPayName;
                    }
                }
            };
            Body.Controls.Add(promptPay);

            Label dataLabel = MakeLabel("Data folder", 8.6f, Theme.Muted, false);
            Body.Controls.Add(dataLabel);
            dataLabel.Name = "dataLabel";
            Label dataPath = MakeLabel(AppEnv.DataDir, 8.8f, Theme.InkSoft, false);
            Body.Controls.Add(dataPath);
            dataPath.Name = "dataPath";
            dataPath.AutoEllipsis = true;

            FlatButton openFolder = new FlatButton();
            openFolder.Text = "Open folder";
            openFolder.Variant = ButtonVariant.Ghost;
            openFolder.Icon = IconKind.Folder;
            openFolder.IconSize = 15;
            openFolder.Font = Theme.Bold(8.5f);
            openFolder.Size = new Size(128, 34);
            openFolder.Click += delegate
            {
                try { System.Diagnostics.Process.Start("explorer.exe", AppEnv.DataDir); } catch (Exception) { }
            };
            Body.Controls.Add(openFolder);
            openFolder.Name = "openFolder";

            _error = MakeLabel("", 8.8f, Theme.Red, true);
            Body.Controls.Add(_error);
            _error.Name = "error";

            Label versionLabel = MakeLabel("Version " + Application.ProductVersion, 8.8f, Theme.Muted, false);
            versionLabel.Name = "versionLabel";
            versionLabel.Width = 200;
            versionLabel.Height = 24;
            Footer.Controls.Add(versionLabel);
            versionLabel.Location = new Point(26, (Footer.Height - versionLabel.Height) / 2);

            AddFooterButton("Cancel", ButtonVariant.Outline, 104, delegate { RequestCancel("Discard unsaved shop settings?"); }, null);
            AddFooterButton("Save settings", ButtonVariant.Primary, 160, delegate { Save(); }, IconKind.Check);
            Body.Resize += delegate { LayoutBody(); };
            Shown += delegate { LayoutBody(); };
        }

        private void CopyShop(Shop from, Shop to)
        {
            to.Id = from.Id;
            to.Code = from.Code;
            to.Name = from.Name;
            to.Address = from.Address;
            to.Phone = from.Phone;
            to.Email = from.Email;
            to.ReceiptHeader = from.ReceiptHeader;
            to.ReceiptFooter = from.ReceiptFooter;
            to.CurrencySymbol = from.CurrencySymbol;
            to.AllowNegativeStock = from.AllowNegativeStock;
            to.VatPercent = from.VatPercent;
            to.ServiceChargePercent = from.ServiceChargePercent;
            to.DailyBillQuota = from.DailyBillQuota;
            to.PromptPayId = from.PromptPayId;
            to.PromptPayName = from.PromptPayName;
            to.ImagePath = from.ImagePath;
        }

        private void AddSection(string title, int y)
        {
            Label label = MakeLabel(title, 10.5f, Theme.Ink, true);
            Body.Controls.Add(label);
            label.Name = "section-" + y;
            label.Tag = y;
        }

        private TextField AddField(string label, int y, string placeholder)
        {
            Label caption = MakeLabel(label, 8.6f, Theme.Muted, false);
            caption.Name = "label-" + y;
            Body.Controls.Add(caption);
            TextField field = new TextField();
            field.Height = 44;
            field.Placeholder = placeholder ?? "";
            Body.Controls.Add(field);
            field.Name = "field-" + y;
            return field;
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
            int row = 8;
            sectionAt("section-4", left, ref row, width);
            labelAt("label-30", left, row, width); _name.SetBounds(left, row + 18, width, 44); row += 64;
            labelAt("label-102", left, row, width); _address.SetBounds(left, row + 18, width, 44); row += 64;
            labelAt("label-174", left, row, width); _phone.SetBounds(left, row + 18, width, 44); row += 70;
            sectionAt("section-252", left, ref row, width);
            labelAt("label-278", left, row, width); _header.SetBounds(left, row + 18, width, 44); row += 64;
            labelAt("label-350", left, row, width); _footer.SetBounds(left, row + 18, width, 44); row += 64;

            int third = (width - 20) / 3;
            _currency.SetBounds(left, row + 18, third, 44);
            _vat.SetBounds(left + third + 10, row + 18, third, 44);
            _service.SetBounds(left + (third + 10) * 2, row + 18, width - (third + 10) * 2, 44);
            labelAt("currencyLabel", left, row, third); labelAt("vatLabel", left + third + 10, row, third); labelAt("serviceLabel", left + (third + 10) * 2, row, third);
            row += 68;
            labelAt("quotaLabel", left, row, 220);
            _quota.SetBounds(left, row + 18, 180, 44);
            row += 68;

            sectionAt("section-500", left, ref row, width);
            _negative.SetBounds(left, row + 2, 44, 24);
            labelAt("negativeLabel", left + 56, row - 2, width - 56, 30);
            row += 38;

            _darkTheme.SetBounds(left, row + 2, 44, 24);
            labelAt("themeLabel", left + 56, row - 2, width - 56, 30);
            row += 38;

            labelAt("logoLabel", left, row, 220);
            row += 20;
            _logoPreview.SetBounds(left, row, 64, 64);
            _uploadLogo.SetBounds(left + 74, row, 140, 34);
            _removeLogo.SetBounds(left + 222, row, 110, 34);
            row += 74;

            Control promptPay = FindControl("promptPay");
            if (promptPay != null) { promptPay.SetBounds(left, row, 190, 36); row += 44; }

            labelAt("dataLabel", left, row, width);
            labelAt("dataPath", left, row + 18, width - 150, 22);
            Control openFolder = FindControl("openFolder");
            if (openFolder != null) openFolder.SetBounds(left + width - 128, row + 12, 128, 34);
            _error.SetBounds(left, Body.Height - 24, width, 20);
        }

        private void sectionAt(string name, int left, ref int y, int width)
        {
            Control control = FindControl(name);
            if (control != null) control.SetBounds(left, y, width, 22);
            y += 26;
        }

        private void labelAt(string name, int left, int y, int width)
        {
            Control control = FindControl(name);
            if (control != null) control.SetBounds(left, y, width, 18);
        }

        private void labelAt(string name, int left, int y, int width, int height)
        {
            Control control = FindControl(name);
            if (control != null) control.SetBounds(left, y, width, height);
        }

        private Control FindControl(string name)
        {
            foreach (Control control in Body.Controls)
            {
                if (control.Name == name) return control;
            }
            return null;
        }

        private void Save()
        {
            string name = _name.Text.Trim();
            if (name.Length == 0)
            {
                _error.Text = "Shop name is required.";
                return;
            }
            double vat;
            double service;
            if (!TryPercent(_vat.Text, out vat))
            {
                _error.Text = "VAT must be a number between 0 and 100.";
                return;
            }
            if (!TryPercent(_service.Text, out service))
            {
                _error.Text = "Service charge must be a number between 0 and 100.";
                return;
            }
            int quota;
            if (!int.TryParse(_quota.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out quota) || quota < 1)
            {
                _error.Text = "Daily bill quota must be a whole number of at least 1.";
                return;
            }
            _working.Name = name;
            _working.Address = _address.Text.Trim();
            _working.Phone = _phone.Text.Trim();
            _working.ReceiptHeader = _header.Text.Trim();
            _working.ReceiptFooter = _footer.Text.Trim();
            _working.CurrencySymbol = _currency.Text.Trim().Length == 0 ? "฿" : _currency.Text.Trim();
            _working.VatPercent = vat;
            _working.ServiceChargePercent = service;
            _working.DailyBillQuota = quota;
            _working.AllowNegativeStock = _negative.Checked;
            bool themeChanged = _darkTheme.Checked != Theme.IsDark;
            try
            {
                _repo.SaveShop(_working);
                Theme.SavePreference(_darkTheme.Checked);
                _error.Text = "";
                bool restart = false;
                if (themeChanged)
                {
                    restart = MessageBox.Show(this, "Restart PowerPOS to apply the new theme?",
                        "Theme changed", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button1) == DialogResult.Yes;
                }
                DialogResult = DialogResult.OK;
                Close();
                if (restart)
                {
                    Application.Restart();
                    Application.Exit();
                }
            }
            catch (DataException exception)
            {
                _error.Text = exception.Message;
            }
        }

        private void UpdateLogoPreview()
        {
            if (_logoPreview == null) return;
            if (_logoPreview.Image != null)
            {
                _logoPreview.Image.Dispose();
                _logoPreview.Image = null;
            }
            if (string.IsNullOrEmpty(_working.ImagePath)) return;
            try
            {
                _logoPreview.Image = ImageStore.LoadThumbnail(_working.ImagePath, 120);
            }
            catch (Exception) { }
        }

        private void UploadLogo()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Choose shop logo";
                dialog.Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files|*.*";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string target = Path.Combine(AppEnv.DataDir, "shop-logo.png");
                    ImageStore.SavePng(dialog.FileName, target, 800);
                    _working.ImagePath = target;
                    UpdateLogoPreview();
                }
                catch (Exception exception)
                {
                    MessageBox.Show(this, "The logo could not be loaded: " + exception.Message, "PowerPOS win",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private static bool TryPercent(string text, out double value)
        {
            value = 0d;
            string cleaned = (text ?? "").Replace("%", "").Trim();
            if (!double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;
            if (value < 0d || value > 100d) return false;
            value = Money.Round2(value);
            return true;
        }
    }
}
