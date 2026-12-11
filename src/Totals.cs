using System;
using System.Globalization;

namespace PowerPosWin
{
    public sealed class OrderTotals
    {
        public double Subtotal;
        public double Discount;
        public double ServiceCharge;
        public double VatAmount;
        public double Total;
        public double Net { get { return Subtotal - Discount; } }
    }

    public static class Money
    {
        public const string DefaultSymbol = "฿";

        public static double Round2(double value)
        {
            return Math.Round(value, 2, MidpointRounding.AwayFromZero);
        }

        public static double Round3(double value)
        {
            return Math.Round(value, 3, MidpointRounding.AwayFromZero);
        }

        public static string Format(double value, string symbol)
        {
            string prefix = symbol == null ? DefaultSymbol : symbol;
            return prefix + value.ToString("N2", CultureInfo.InvariantCulture);
        }

        public static string Value(double value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        public static bool TryParse(string text, out double value)
        {
            value = 0d;
            if (text == null) return false;
            string cleaned = text.Trim().Replace(",", "").Replace("฿", "").Replace(" ", "");
            if (cleaned.Length == 0)
            {
                value = 0d;
                return true;
            }
            if (!double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;
            if (double.IsNaN(value) || double.IsInfinity(value)) return false;
            value = Round2(Math.Max(0d, value));
            return true;
        }
    }

    public static class Quantity
    {
        /// <summary>Matches the PHP format_qty(): whole numbers plain, otherwise up to 3 decimals.</summary>
        public static string Format(double value)
        {
            if (Math.Abs(value - Math.Round(value)) < 0.0005)
            {
                return value.ToString("N0", CultureInfo.InvariantCulture);
            }
            string text = value.ToString("N3", CultureInfo.InvariantCulture);
            text = text.TrimEnd('0').TrimEnd('.');
            return text;
        }

        public static string WithUnit(double value, string unit)
        {
            string text = Format(value);
            if (string.IsNullOrEmpty(unit) || unit.Trim().Length == 0) return text;
            return text + " " + unit.Trim();
        }
    }

    public static class CartMath
    {
        /// <summary>
        /// Mirrors the register totals: discount first, then service charge on
        /// the net amount, then VAT on net + service.
        /// </summary>
        public static OrderTotals Compute(double subtotal, double discount, double servicePercent, double vatPercent)
        {
            OrderTotals totals = new OrderTotals();
            totals.Subtotal = Money.Round2(Math.Max(0d, subtotal));
            totals.Discount = Money.Round2(Math.Min(Math.Max(0d, discount), totals.Subtotal));
            double net = Money.Round2(totals.Subtotal - totals.Discount);
            totals.ServiceCharge = Money.Round2(net * Math.Max(0d, servicePercent) / 100d);
            totals.VatAmount = Money.Round2((net + totals.ServiceCharge) * Math.Max(0d, vatPercent) / 100d);
            totals.Total = Money.Round2(net + totals.ServiceCharge + totals.VatAmount);
            return totals;
        }

        public static double Subtotal(System.Collections.Generic.IEnumerable<CartLine> lines)
        {
            double subtotal = 0d;
            foreach (CartLine line in lines) subtotal += line.LineTotal;
            return Money.Round2(subtotal);
        }

        public static double Quantity(System.Collections.Generic.IEnumerable<CartLine> lines)
        {
            double count = 0d;
            foreach (CartLine line in lines) count += line.Qty;
            return count;
        }
    }
}
