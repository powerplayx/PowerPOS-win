using System;
using System.Drawing;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>PromptPay QR for the exact bill total.</summary>
    public sealed class PromptPayQrDialog : ModalForm
    {
        private readonly Shop _shop;
        private readonly double _total;
        private PictureBox _qr;
        private Label _amount;
        private Label _name;
        private Label _account;
        private Label _status;
        private Bitmap _bitmap;

        public PromptPayQrDialog(Shop shop, double total)
            : base("PromptPay QR", "Scan with a Thai banking app to pay this bill", 520, 700)
        {
            _shop = shop;
            _total = total;

            _amount = MakeLabel("PromptPay  ·  " + Money.Format(total, shop.CurrencySymbol), 13f, Theme.BrandDeep, true);
            Body.Controls.Add(_amount);
            _amount.Name = "amount";
            _amount.TextAlign = ContentAlignment.MiddleCenter;

            _qr = new PictureBox();
            _qr.BackColor = Color.White;
            _qr.SizeMode = PictureBoxSizeMode.Zoom;
            _qr.BorderStyle = BorderStyle.FixedSingle;
            Body.Controls.Add(_qr);

            _name = MakeLabel("", 11f, Theme.Ink, true);
            Body.Controls.Add(_name);
            _name.Name = "name";
            _name.TextAlign = ContentAlignment.MiddleCenter;

            _account = MakeLabel("", 9f, Theme.Muted, false);
            Body.Controls.Add(_account);
            _account.Name = "account";
            _account.TextAlign = ContentAlignment.MiddleCenter;

            _status = MakeLabel("", 8.8f, Theme.Muted, false);
            Body.Controls.Add(_status);
            _status.Name = "status";
            _status.TextAlign = ContentAlignment.MiddleCenter;

            AddFooterButton("Close", ButtonVariant.Primary, 120, delegate { DialogResult = DialogResult.OK; Close(); }, null);
            Body.Resize += delegate { LayoutBody(); };
            Shown += delegate { LayoutBody(); };
            BuildQr();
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

        private void LayoutBody()
        {
            int left = 26;
            int width = Body.Width - 52;
            _amount.SetBounds(left, 8, width, 28);
            int size = Math.Min(330, Math.Min(width - 20, Body.Height - 260));
            if (size < 180) size = 180;
            _qr.SetBounds((Body.Width - size) / 2, 44, size, size);
            int y = 44 + size + 10;
            _name.SetBounds(left, y, width, 22);
            _account.SetBounds(left, y + 24, width, 20);
            _status.SetBounds(left, y + 48, width, 36);
        }

        private void BuildQr()
        {
            PromptPayAccount account = PromptPay.Parse(_shop.PromptPayId);
            if (account == null)
            {
                _qr.Visible = false;
                _name.Text = "PromptPay is not configured";
                _account.Text = "Open Shop settings → PromptPay settings.";
                _status.Text = "Enter a PromptPay phone, national ID or e-wallet ID.";
                return;
            }
            string payload = PromptPay.BuildPayload(_shop.PromptPayId, _total);
            if (payload == null)
            {
                _qr.Visible = false;
                _name.Text = "PromptPay QR cannot be created";
                _account.Text = "";
                _status.Text = "The bill total must be greater than zero.";
                return;
            }
            try
            {
                _bitmap = PromptPay.CreateQr(payload, 7);
                _qr.Image = _bitmap;
                _qr.Visible = true;
                _name.Text = string.IsNullOrEmpty(_shop.PromptPayName) ? "PromptPay" : _shop.PromptPayName;
                _account.Text = "PromptPay  ·  " + account.Display;
                _status.Text = "Open your banking app and scan this QR.\nThe amount is already filled in.";
            }
            catch (Exception exception)
            {
                _qr.Visible = false;
                _name.Text = "QR could not be generated";
                _account.Text = "";
                _status.Text = exception.Message;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _bitmap != null)
            {
                _bitmap.Dispose();
                _bitmap = null;
            }
            base.Dispose(disposing);
        }
    }
}
