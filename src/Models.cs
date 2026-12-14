using System;
using System.Collections.Generic;

namespace PowerPosWin
{
    public sealed class Shop
    {
        public long Id;
        public string Code = "POWERPOS";
        public string Name = "PowerPOS Shop";
        public string Address = "";
        public string Phone = "";
        public string Email = "";
        public string ReceiptHeader = "";
        public string ReceiptFooter = "";
        public string CurrencySymbol = "฿";
        public bool AllowNegativeStock;
        public double VatPercent;
        public double ServiceChargePercent;
        public int DailyBillQuota = 1000;
        public string PromptPayId = "";
        public string PromptPayName = "";
        public string ImagePath = "";
    }

    public sealed class Category
    {
        public long Id;
        public long ShopId;
        public string Name = "";
        public string Slug = "";
        public string Color = "#FF5A2A";
        public int SortOrder;
        public int ProductCount;
    }

    public sealed class CategoryDeleteResult
    {
        public int ProductsDeleted;
        public int ImagesDeleted;
        public long BytesFreed;
        public int ImagesKeptShared;
    }

    public sealed class ProductDeleteResult
    {
        public int ProductsDeleted;
        public int ImagesDeleted;
        public long BytesFreed;
        public int ImagesKeptShared;
    }

    public sealed class Product
    {
        public long Id;
        public long ShopId;
        public long? CategoryId;
        public string Barcode = "";
        public string Description = "";
        public double Qty;
        public string Unit = "";
        public double LowStockLevel = 5;
        public double Price1;
        public double Price2;
        public double Price3;
        public double Cost;
        public string ImagePath = "";
        public string ImageFilename = "";
        public string CategoryName = "";
        public string CategoryColor = "#9AA0A8";
        public bool Active = true;

        public double PriceForTier(int tier)
        {
            if (tier == 2) return Price2;
            if (tier == 3) return Price3;
            return Price1;
        }
    }

    public sealed class User
    {
        public long Id;
        public string Username = "";
        public string FullName = "";
        public string Role = "cashier";
        public int PriceTier = 1;
        public bool Active = true;

        public bool IsAdmin { get { return string.Equals(Role, "administrator", StringComparison.OrdinalIgnoreCase); } }
        public bool IsManager { get { return string.Equals(Role, "manager", StringComparison.OrdinalIgnoreCase); } }
        public bool CanManage { get { return IsAdmin || IsManager; } }
        public bool CanDiscount { get { return IsAdmin || IsManager; } }
        public bool CanImport { get { return IsAdmin || IsManager; } }
        public bool CanDeletePending { get { return IsAdmin || IsManager; } }
        public string Initials
        {
            get
            {
                string[] parts = FullName.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) return "?";
                if (parts.Length == 1) return parts[0].Substring(0, 1).ToUpperInvariant();
                return (parts[0].Substring(0, 1) + parts[parts.Length - 1].Substring(0, 1)).ToUpperInvariant();
            }
        }
        public string RoleLabel
        {
            get
            {
                if (IsAdmin) return "Administrator";
                if (IsManager) return "Manager";
                return "Cashier";
            }
        }
    }

    public sealed class CartLine
    {
        public string LineId;
        public long ProductId;
        public string Name = "";
        public string Unit = "";
        public string ImagePath = "";
        public string Barcode = "";
        public double Price;
        public double Qty = 1;
        public double Stock;
        public bool Locked;
        public DateTime OrderedAt;

        public double LineTotal { get { return Money.Round2(Price * Qty); } }
        public string Key { get { return ProductId.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + (Locked ? "L" : "A"); } }
    }

    public sealed class PendingItem
    {
        public string LineId = "";
        public long ProductId;
        public double Qty;
        public DateTime OrderedAt;
    }

    public sealed class PendingBill
    {
        public long Id;
        public long ShopId;
        public long UserId;
        public string CashierName = "Staff";
        public DateTime OrderStartedAt;
        public DateTime CreatedAt;
        public int PriceTier = 1;
        public double Discount;
        public string Note = "";
        public double ItemCount;
        public double Total;
        public List<PendingItem> Items = new List<PendingItem>();
    }

    public sealed class SaleRequest
    {
        public long ShopId;
        public long UserId;
        public int PriceTier = 1;
        public List<CartLine> Items = new List<CartLine>();
        public double Discount;
        public double Paid;
        public string PaymentMethod = "cash";
        public string Note = "";
        public string CustomerEmail = "";
    }

    public sealed class SoldItem
    {
        public long ProductId;
        public double Qty;
        public double RemainingQty;
    }

    public sealed class SaleResult
    {
        public long SaleId;
        public string ReceiptNo = "";
        public double Subtotal;
        public double Discount;
        public double ServiceCharge;
        public double VatAmount;
        public double Total;
        public double Paid;
        public double Change;
        public string PaymentMethod = "cash";
        public int PriceTier = 1;
        public string CurrencySymbol = "฿";
        public string Note = "";
        public string CustomerEmail = "";
        public DateTime CreatedAt;
        public string CashierName = "";
        public string ShopName = "";
        public string ShopAddress = "";
        public string ShopPhone = "";
        public string ReceiptHeader = "";
        public string ReceiptFooter = "";
        public string ShopImagePath = "";
        public string PromptPayId = "";
        public string PromptPayName = "";
        public List<PendingItem> Lines = new List<PendingItem>();
        public List<string> LineNames = new List<string>();
        public List<string> LineUnits = new List<string>();
        public List<double> LinePrices = new List<double>();
        public List<double> LineQtys = new List<double>();
        public List<double> LineTotals = new List<double>();
        public List<string> LineBarcodes = new List<string>();
        public List<SoldItem> SoldItems = new List<SoldItem>();
    }

    public sealed class SaleSummary
    {
        public long Id;
        public string ReceiptNo = "";
        public DateTime CreatedAt;
        public int ItemCount;
        public double Subtotal;
        public double Discount;
        public double Total;
        public double Paid;
        public string PaymentMethod = "cash";
        public string Status = "completed";
        public string Note = "";
        public string CashierName = "";
    }

    public sealed class ImportOutcome
    {
        public string File = "";
        public bool Ok;
        public bool Updated;
        public string Message = "";
    }

    public sealed class DayStats
    {
        public int BillCount;
        public double Revenue;
        public int ProductCount;
        public int PendingCount;
    }

    public sealed class ReportPayment
    {
        public string Method = "";
        public int BillCount;
        public double Total;
    }

    public sealed class ReportProduct
    {
        public string Description = "";
        public double Quantity;
        public double Revenue;
    }

    public sealed class ReportDay
    {
        public string Day = "";
        public int BillCount;
        public double Total;
    }

    public sealed class ReportLowStock
    {
        public string Description = "";
        public string Unit = "";
        public double Quantity;
        public double LowStockLevel;
    }

    public sealed class ShopReport
    {
        public DateTime From;
        public DateTime To;
        public int BillCount;
        public double ItemCount;
        public double Subtotal;
        public double Discount;
        public double ServiceCharge;
        public double VatAmount;
        public double Total;
        public double Paid;
        public double AverageBill;
        public double StockValue;
        public int ProductCount;
        public int PendingCount;
        public readonly List<ReportPayment> Payments = new List<ReportPayment>();
        public readonly List<ReportProduct> TopProducts = new List<ReportProduct>();
        public readonly List<ReportDay> Days = new List<ReportDay>();
        public readonly List<ReportLowStock> LowStock = new List<ReportLowStock>();
    }

    public enum SyncEngine
    {
        MariaDb,
        PostgreSql
    }

    /// <summary>Connection details for the online database used by the upgrade sync.</summary>
    public sealed class SyncSettings
    {
        public SyncEngine Engine = SyncEngine.MariaDb;
        public string Host = "";
        public int Port;
        public string Database = "";
        public string User = "";
        public string Password = "";
        public bool RememberPassword;
        public string WebUploadUrl = "";
        public string WebUploadKey = "";
        public bool UploadImages;

        public int EffectivePort { get { return Port > 0 ? Port : DefaultPort; } }

        public int DefaultPort { get { return Engine == SyncEngine.PostgreSql ? 5432 : 3306; } }

        public SyncSettings Copy()
        {
            SyncSettings copy = new SyncSettings();
            copy.Engine = Engine;
            copy.Host = Host;
            copy.Port = Port;
            copy.Database = Database;
            copy.User = User;
            copy.Password = Password;
            copy.RememberPassword = RememberPassword;
            copy.WebUploadUrl = WebUploadUrl;
            copy.WebUploadKey = WebUploadKey;
            copy.UploadImages = UploadImages;
            return copy;
        }
    }

    public sealed class SyncResult
    {
        public bool Ok;
        public string Message = "";
        public string ServerVersion = "";
        public int Products;
        public int Categories;
        public int Sales;
        public int SaleItems;
    }

    public sealed class SaleExport
    {
        public string ReceiptNo = "";
        public string CreatedAt = "";
        public int PriceTier = 1;
        public double Subtotal;
        public double Discount;
        public double ServiceCharge;
        public double VatAmount;
        public double Total;
        public double Paid;
        public double Change;
        public string PaymentMethod = "cash";
        public string Note = "";
        public string CashierName = "";
        public readonly List<SaleLineExport> Lines = new List<SaleLineExport>();
    }

    public sealed class SaleLineExport
    {
        public string Barcode = "";
        public string Description = "";
        public string Unit = "";
        public double Qty;
        public double UnitPrice;
        public double LineTotal;
    }
}
