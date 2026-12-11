using System;
using System.Drawing;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>PromptPay phone / national ID / e-wallet configuration.</summary>
    public sealed class PromptPaySettingsDialog : ModalForm
    {
        private readonly Repo _repo;
        private readonly Shop _shop;
        private TextField _id;
        private TextField _name;
        private Label _hint;
        private Label _error;

        public string ShopPromptPayId { get { return _shop == null ? "" : _shop.PromptPayId; } }
        public string ShopPromptPayName { get { return _shop == null ? "" : _shop.PromptPayName; } }

        public PromptPaySettingsDialog(Repo repo, Shop shop)
            : base("PromptPay settings", "Phone, national ID or e-wallet used to generate the bill QR", 580, 440)
        {
            ConfirmOnCancel = true;
            CancelConfirmMessage = "Discard PromptPay changes?";
            _repo = repo;
            _shop = shop;

            Label intro = MakeLabel(
                "Enter the PromptPay account that receives payment. The register builds an EMVCo QR with the exact bill total when QR / transfer is selected.",
                9f, Theme.Muted, false);
            Body.Controls.Add(intro);
            intro.Name = "intro";

            Label idLabel = MakeLabel("PromptPay phone / national ID / e-wallet", 8.8f, Theme.Muted, false);
            Body.Controls.Add(idLabel);
            idLabel.Name = "idLabel";
            _id = new TextField();
            _id.Height = 46;
            _id.Placeholder = "0812345678";
            _id.Text = shop.PromptPayId ?? "";
            _id.Inner.MaxLength = 32;
            _id.Inner.TextChanged += delegate { UpdateHint(); };
            Body.Controls.Add(_id);

            Label nameLabel = MakeLabel("Account name (optional)", 8.8f, Theme.Muted, false);
            Body.Controls.Add(nameLabel);
            nameLabel.Name = "nameLabel";
            _name = new TextField();
            _name.Height = 46;
            _name.Placeholder = "Shop or account holder";
            _name.Text = shop.PromptPayName ?? "";
            _name.Inner.MaxLength = 120;
            Body.Controls.Add(_name);

            _hint = MakeLabel("", 8.6f, Theme.InkSoft, false);
            _hint.AutoEllipsis = true;
            Body.Controls.Add(_hint);
            _hint.Name = "hint";

            _error = MakeLabel("", 8.8f, Theme.Red, true);
            Body.Controls.Add(_error);
            _error.Name = "error";

            AddFooterButton("Cancel", ButtonVariant.Outline, 104, delegate { RequestCancel("Discard PromptPay changes?"); }, null);
            AddFooterButton("Save PromptPay", ButtonVariant.Primary, 168, delegate { Save(); }, IconKind.Check);
            Body.Resize += delegate { LayoutBody(); };
            Shown += delegate { LayoutBody(); UpdateHint(); _id.Focus(); };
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
            Control intro = FindControl("intro");
            if (intro != null) intro.SetBounds(left, 8, width, 42);
            Control idLabel = FindControl("idLabel");
            if (idLabel != null) idLabel.SetBounds(left, 62, width, 18);
            _id.SetBounds(left, 82, width, 46);
            Control nameLabel = FindControl("nameLabel");
            if (nameLabel != null) nameLabel.SetBounds(left, 140, width, 18);
            _name.SetBounds(left, 160, width, 46);
            _hint.SetBounds(left, 216, width, 36);
            _error.SetBounds(left, Body.Height - 26, width, 20);
        }

        private Control FindControl(string name)
        {
            foreach (Control control in Body.Controls)
            {
                if (control.Name == name) return control;
            }
            return null;
        }

        private void UpdateHint()
        {
            PromptPayAccount account = PromptPay.Parse(_id.Text);
            if (_id.Text.Trim().Length == 0)
            {
                _hint.Text = "Leave blank to disable PromptPay QR at checkout.";
                _hint.ForeColor = Theme.Muted;
                return;
            }
            if (account == null)
            {
                _hint.Text = "Use a 10-digit phone, 13-digit national ID, or 15-digit e-wallet ID.";
                _hint.ForeColor = Theme.Red;
                return;
            }
            _hint.Text = "QR will use " + account.Display + " (" + account.Type.Replace('_', ' ') + ").";
            _hint.ForeColor = Theme.Green;
        }

        private void Save()
        {
            string raw = _id.Text.Trim();
            if (raw.Length > 0 && PromptPay.Parse(raw) == null)
            {
                _error.Text = "Enter a valid PromptPay phone, national ID or e-wallet ID.";
                return;
            }
            string name = _name.Text.Trim();
            if (name.Length > 120)
            {
                _error.Text = "Account name must be 120 characters or fewer.";
                return;
            }
            _shop.PromptPayId = raw;
            _shop.PromptPayName = name;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
