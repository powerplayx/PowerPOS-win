using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace PowerPosWin
{
    /// <summary>First-run setup: shop, demo users and an optional seeded menu.</summary>
    public static class Bootstrap
    {
        public static Repo Initialize(bool withSeed)
        {
            AppEnv.Initialize();
            Db db = new Db(AppEnv.DbPath);
            Repo repo = new Repo(db);
            repo.Initialize();

            Shop shop = repo.GetShop();
            if (shop == null)
            {
                repo.CreateShop("POWERPOS", "PowerPOS Demo Shop", "128 Sukhumvit Road, Bangkok 10110");
                shop = repo.GetShop();
                shop.VatPercent = 7d;
                shop.ServiceChargePercent = 0d;
                shop.CurrencySymbol = "฿";
                shop.ReceiptHeader = "PowerPOS Demo Shop";
                shop.ReceiptFooter = "Thank you for your visit!";
                shop.DailyBillQuota = 1000;
                repo.SaveShop(shop);
            }

            if (repo.CountUsers() == 0)
            {
                repo.CreateUser("admin", "admin123", "Alex Morgan", "administrator", 1);
                repo.CreateUser("manager", "manager123", "Morgan Lee", "manager", 1);
                repo.CreateUser("cashier", "cashier123", "Nina Cash", "cashier", 1);
            }

            if (withSeed && repo.CountProducts(shop.Id) == 0) SeedMenu(repo, shop);
            return repo;
        }

        private static readonly Dictionary<string, string> SeedNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "1-dish", "Dish" },
            { "desserts", "Desserts" },
            { "drinks", "Drinks" },
            { "noodles", "Noodles" },
            { "rice-curry", "Rice & Curry" },
            { "specials", "Specials" },
            { "uncategorized", "Uncategorised" }
        };

        private static void SeedMenu(Repo repo, Shop shop)
        {
            if (!Directory.Exists(AppEnv.SeedDir)) return;
            User admin = repo.GetUser(1);
            long userId = admin != null ? admin.Id : 1;
            string[] colors = new string[] { "#FF5A2A", "#B97808", "#2D62B7", "#12856F", "#C73F44", "#7B4FB0", "#9AA0A8" };
            string[] folders = Directory.GetDirectories(AppEnv.SeedDir);
            Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
            int colorIndex = 0;
            int counter = 0;
            foreach (string folder in folders)
            {
                string rawName = Path.GetFileName(folder);
                string display = SeedNames.ContainsKey(rawName) ? SeedNames[rawName] : Prettify(rawName);
                Category category = repo.EnsureCategory(shop.Id, display, colors[colorIndex % colors.Length]);
                colorIndex++;
                string[] files = Directory.GetFiles(folder, "*.jpg");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (string file in files)
                {
                    repo.ImportPhoto(shop, category, file, true, userId);
                    counter++;
                }
            }

            // The shared sample photos carry negative test quantities. Give the
            // demo menu a healthy starting stock so the register is usable.
            List<Product> products = repo.GetProducts(shop.Id);
            int position = 0;
            foreach (Product product in products)
            {
                if (product.Qty <= 0d)
                {
                    double stock = 12d + (position * 7) % 28;
                    repo.SetStock(shop.Id, product.Id, stock, userId, "Demo starting stock");
                }
                position++;
            }
        }

        private static string Prettify(string slug)
        {
            string text = slug.Replace('-', ' ').Replace('_', ' ').Trim();
            if (text.Length == 0) return "Items";
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text.ToLowerInvariant());
        }
    }
}
