using System;
using System.Drawing;
using System.Globalization;
using System.Text;
using QRCoder;

namespace PowerPosWin
{
    public sealed class PromptPayAccount
    {
        public string Type = "";
        public string Subtag = "";
        public string Value = "";
        public string Display = "";
    }

    /// <summary>PromptPay payload builder and QR renderer (EMVCo / Thai QR).</summary>
    public static class PromptPay
    {
        public static PromptPayAccount Parse(string raw)
        {
            string digits = "";
            foreach (char c in (raw ?? ""))
            {
                if (char.IsDigit(c)) digits += c;
            }
            if (digits.Length == 0) return null;
            if (digits.Length == 13 && digits.StartsWith("0066"))
            {
                return Account("phone", "01", digits, "0" + digits.Substring(4));
            }
            if (digits.Length == 10 && digits[0] == '0')
            {
                return Account("phone", "01", "0066" + digits.Substring(1), digits);
            }
            if (digits.Length == 11 && digits.StartsWith("66"))
            {
                return Account("phone", "01", "00" + digits, "0" + digits.Substring(2));
            }
            if (digits.Length == 13)
            {
                return Account("national_id", "02", digits, digits);
            }
            if (digits.Length == 15)
            {
                return Account("e_wallet", "03", digits, digits);
            }
            return null;
        }

        private static PromptPayAccount Account(string type, string subtag, string value, string display)
        {
            PromptPayAccount account = new PromptPayAccount();
            account.Type = type;
            account.Subtag = subtag;
            account.Value = value;
            account.Display = display;
            return account;
        }

        public static string BuildPayload(string rawAccount, double amount)
        {
            PromptPayAccount account = Parse(rawAccount);
            amount = Money.Round2(amount);
            if (account == null || amount <= 0d || amount > 9999999.99d) return null;

            string merchant = Tlv("00", "A000000677010111") + Tlv(account.Subtag, account.Value);
            string payload = Tlv("00", "01")
                + Tlv("01", "11")
                + Tlv("29", merchant)
                + Tlv("53", "764")
                + Tlv("54", amount.ToString("0.00", CultureInfo.InvariantCulture))
                + Tlv("58", "TH");
            return payload + "6304" + Crc16(payload + "6304");
        }

        public static Bitmap CreateQr(string payload, int pixelsPerModule)
        {
            if (string.IsNullOrEmpty(payload)) return null;
            using (QRCodeGenerator generator = new QRCodeGenerator())
            using (QRCodeData data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M))
            using (QRCode code = new QRCode(data))
            {
                return code.GetGraphic(pixelsPerModule);
            }
        }

        /// <summary>
        /// Render a QR code that fits inside a square of maxPixels, using a whole
        /// number of screen pixels per module so the modules stay sharp.
        /// </summary>
        public static Bitmap CreateQrFitted(string payload, int maxPixels)
        {
            if (string.IsNullOrEmpty(payload)) return null;
            if (maxPixels < 40) maxPixels = 40;
            using (QRCodeGenerator generator = new QRCodeGenerator())
            using (QRCodeData data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M))
            using (QRCode code = new QRCode(data))
            {
                int modules = Math.Max(1, data.ModuleMatrix.Count);
                int pixelsPerModule = Math.Max(2, maxPixels / modules);
                return code.GetGraphic(pixelsPerModule);
            }
        }

        private static string Tlv(string tag, string value)
        {
            string text = value ?? "";
            return tag + text.Length.ToString("00", CultureInfo.InvariantCulture) + text;
        }

        public static string Crc16(string value)
        {
            int crc = 0xFFFF;
            byte[] bytes = Encoding.UTF8.GetBytes(value ?? "");
            for (int i = 0; i < bytes.Length; i++)
            {
                crc ^= bytes[i] << 8;
                for (int bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 0x8000) != 0 ? ((crc << 1) ^ 0x1021) : (crc << 1);
                    crc &= 0xFFFF;
                }
            }
            return crc.ToString("X4", CultureInfo.InvariantCulture);
        }
    }
}
