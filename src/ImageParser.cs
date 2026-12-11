using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PowerPosWin
{
    /// <summary>
    /// Parser for the PowerPOS photo import convention:
    ///   barcode_description_qty_[unit_]price1_price2_price3.jpg
    /// The description is one underscore-free field; use spaces inside it.
    /// The unit may be an empty field or omitted entirely (6 or 7 fields).
    /// </summary>
    public sealed class ParsedImage
    {
        public bool Ok;
        public string Error = "";
        public string Filename = "";
        public string Barcode = "";
        public string Description = "";
        public double Qty;
        public string Unit = "";
        public double Price1;
        public double Price2;
        public double Price3;
        public string Base = "";
    }

    public static class ImageParser
    {
        private static readonly Regex ExtensionPattern = new Regex(@"^(.+)\.(jpe?g)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex BarcodePattern = new Regex(@"^[A-Za-z0-9][A-Za-z0-9.\-]{0,63}$", RegexOptions.CultureInvariant);
        private static readonly Regex WhitespacePattern = new Regex(@"\s+", RegexOptions.CultureInvariant);

        public static ParsedImage Parse(string filename)
        {
            ParsedImage result = new ParsedImage();
            result.Filename = filename ?? "";
            if (string.IsNullOrEmpty(filename))
            {
                result.Error = "The filename is empty.";
                return result;
            }

            string cleaned = filename.Trim().Replace('\\', '/');
            int slash = cleaned.LastIndexOf('/');
            if (slash >= 0) cleaned = cleaned.Substring(slash + 1);
            if (cleaned.Length == 0 || cleaned[0] == '.')
            {
                result.Error = "The filename is empty or starts with a dot.";
                return result;
            }

            Match extensionMatch = ExtensionPattern.Match(cleaned);
            if (!extensionMatch.Success)
            {
                result.Error = "Only .jpg or .jpeg files are accepted.";
                return result;
            }

            string baseName = extensionMatch.Groups[1].Value.Trim();
            string[] parts = baseName.Split('_');
            int fieldCount = parts.Length;
            if (fieldCount != 6 && fieldCount != 7)
            {
                result.Error = "Filename must have 6 or 7 underscore-separated fields: barcode_description_qty_[unit_]price1_price2_price3.jpg. Use spaces, not underscores, inside the description.";
                return result;
            }

            string barcode = parts[0].Trim();
            string description = WhitespacePattern.Replace(parts[1], " ").Trim();
            string qtyRaw = parts[2];
            string unit = "";
            string p1;
            string p2;
            string p3;
            if (fieldCount == 6)
            {
                p1 = parts[3];
                p2 = parts[4];
                p3 = parts[5];
            }
            else
            {
                unit = parts[3].Trim();
                p1 = parts[4];
                p2 = parts[5];
                p3 = parts[6];
            }

            if (!BarcodePattern.IsMatch(barcode))
            {
                result.Error = "The barcode must be 1-64 characters using letters, numbers, dots or dashes.";
                return result;
            }
            if (description.Length == 0)
            {
                result.Error = "The description part of the filename is empty.";
                return result;
            }
            if (description.Length > 190)
            {
                result.Error = "The description is longer than 190 characters.";
                return result;
            }
            if (unit.Length > 32)
            {
                result.Error = "The unit part must be 32 characters or fewer.";
                return result;
            }

            double qty;
            if (!TryParseNumber(qtyRaw, out qty) || qty < -99999999d || qty > 99999999d)
            {
                result.Error = "Quantity must be a number between -99,999,999 and 99,999,999.";
                return result;
            }

            double price1;
            double price2;
            double price3;
            if (!TryParsePrice(p1, out price1))
            {
                result.Error = "Price 1 must be a non-negative number.";
                return result;
            }
            if (!TryParsePrice(p2, out price2))
            {
                result.Error = "Price 2 must be a non-negative number.";
                return result;
            }
            if (!TryParsePrice(p3, out price3))
            {
                result.Error = "Price 3 must be a non-negative number.";
                return result;
            }

            if (baseName.IndexOf('/') >= 0 || baseName.IndexOf('\\') >= 0)
            {
                result.Error = "The filename contains invalid path characters.";
                return result;
            }

            result.Ok = true;
            result.Barcode = barcode;
            result.Description = description;
            result.Qty = Money.Round3(qty);
            result.Unit = unit;
            result.Price1 = Money.Round2(price1);
            result.Price2 = Money.Round2(price2);
            result.Price3 = Money.Round2(price3);
            result.Base = baseName;
            return result;
        }

        /// <summary>Build the canonical description-only image name used in the store.</summary>
        public static string CanonicalFilename(string description)
        {
            string safe = description == null ? "" : description.Trim();
            foreach (char invalid in System.IO.Path.GetInvalidFileNameChars()) safe = safe.Replace(invalid, ' ');
            safe = Regex.Replace(safe, @"\s+", " ").Trim().Trim('.');
            if (safe.Length == 0) safe = "product";
            if (safe.Length > 120) safe = safe.Substring(0, 120).Trim();
            return safe + ".jpg";
        }

        public static bool TryParseNumber(string value, out double parsed)
        {
            parsed = 0d;
            if (value == null) return false;
            string cleaned = value.Trim().Replace(",", "").Replace(" ", "");
            if (cleaned.Length == 0) return false;
            return double.TryParse(cleaned, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out parsed);
        }

        private static bool TryParsePrice(string raw, out double price)
        {
            if (!TryParseNumber(raw, out price)) return false;
            if (price < 0d || price > 99999999.99d) return false;
            price = Money.Round2(price);
            return true;
        }
    }
}
