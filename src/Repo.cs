using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PowerPosWin
{
    public static class PasswordHasher
    {
        public static string Hash(string password)
        {
            byte[] salt = new byte[16];
            using (RNGCryptoServiceProvider random = new RNGCryptoServiceProvider()) random.GetBytes(salt);
            byte[] hash;
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(password ?? "", salt, 12000)) hash = kdf.GetBytes(32);
            return "pbkdf2$12000$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
        }

        public static bool Verify(string password, string stored)
        {
            if (string.IsNullOrEmpty(stored)) return false;
            string[] parts = stored.Split('$');
            if (parts.Length != 4 || parts[0] != "pbkdf2") return false;
            int iterations;
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out iterations)) return false;
            byte[] salt;
            byte[] expected;
            try
            {
                salt = Convert.FromBase64String(parts[2]);
                expected = Convert.FromBase64String(parts[3]);
            }
            catch (FormatException) { return false; }

            byte[] actual;
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(password ?? "", salt, iterations)) actual = kdf.GetBytes(expected.Length);
            if (actual.Length != expected.Length) return false;
            int difference = 0;
            for (int i = 0; i < actual.Length; i++) difference |= actual[i] ^ expected[i];
            return difference == 0;
        }
    }

    public sealed class Repo
    {
        private readonly Db _db;

        public Repo(Db db)
        {
            _db = db;
        }

        public Db Database { get { return _db; } }

        public const string Schema = @"
CREATE TABLE IF NOT EXISTS shops (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  code TEXT NOT NULL UNIQUE,
  name TEXT NOT NULL,
  address TEXT NOT NULL DEFAULT '',
  phone TEXT NOT NULL DEFAULT '',
  email TEXT NOT NULL DEFAULT '',
  receipt_header TEXT NOT NULL DEFAULT '',
  receipt_footer TEXT NOT NULL DEFAULT '',
  currency_symbol TEXT NOT NULL DEFAULT '฿',
  active INTEGER NOT NULL DEFAULT 1,
  allow_negative_stock INTEGER NOT NULL DEFAULT 0,
  vat_percent REAL NOT NULL DEFAULT 0,
  service_charge_percent REAL NOT NULL DEFAULT 0,
  daily_bill_quota INTEGER NOT NULL DEFAULT 1000,
  image_path TEXT NOT NULL DEFAULT '',
  promptpay_id TEXT NOT NULL DEFAULT '',
  promptpay_name TEXT NOT NULL DEFAULT '',
  created_at TEXT NOT NULL,
  updated_at TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS categories (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  shop_id INTEGER NOT NULL REFERENCES shops(id) ON DELETE CASCADE,
  name TEXT NOT NULL,
  slug TEXT NOT NULL,
  color TEXT NOT NULL DEFAULT '#FF5A2A',
  sort_order INTEGER NOT NULL DEFAULT 0,
  active INTEGER NOT NULL DEFAULT 1,
  created_at TEXT NOT NULL,
  updated_at TEXT NOT NULL,
  UNIQUE(shop_id, slug)
);
CREATE TABLE IF NOT EXISTS users (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  username TEXT NOT NULL UNIQUE,
  password_hash TEXT NOT NULL,
  full_name TEXT NOT NULL,
  role TEXT NOT NULL DEFAULT 'cashier',
  price_tier INTEGER NOT NULL DEFAULT 1,
  active INTEGER NOT NULL DEFAULT 1,
  last_login_at TEXT,
  created_at TEXT NOT NULL,
  updated_at TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS products (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  shop_id INTEGER NOT NULL REFERENCES shops(id) ON DELETE CASCADE,
  category_id INTEGER REFERENCES categories(id) ON DELETE SET NULL,
  barcode TEXT NOT NULL,
  description TEXT NOT NULL,
  qty REAL NOT NULL DEFAULT 0,
  unit TEXT NOT NULL DEFAULT '',
  low_stock_level REAL NOT NULL DEFAULT 5,
  price1 REAL NOT NULL DEFAULT 0,
  price2 REAL NOT NULL DEFAULT 0,
  price3 REAL NOT NULL DEFAULT 0,
  cost REAL NOT NULL DEFAULT 0,
  image_path TEXT NOT NULL DEFAULT '',
  image_filename TEXT NOT NULL DEFAULT '',
  active INTEGER NOT NULL DEFAULT 1,
  created_at TEXT NOT NULL,
  updated_at TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS sales (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  shop_id INTEGER NOT NULL REFERENCES shops(id),
  user_id INTEGER REFERENCES users(id) ON DELETE SET NULL,
  receipt_no TEXT NOT NULL UNIQUE,
  price_tier INTEGER NOT NULL DEFAULT 1,
  subtotal REAL NOT NULL DEFAULT 0,
  discount REAL NOT NULL DEFAULT 0,
  service_charge REAL NOT NULL DEFAULT 0,
  vat_amount REAL NOT NULL DEFAULT 0,
  service_charge_percent REAL NOT NULL DEFAULT 0,
  vat_percent REAL NOT NULL DEFAULT 0,
  total REAL NOT NULL DEFAULT 0,
  paid REAL NOT NULL DEFAULT 0,
  change_amount REAL NOT NULL DEFAULT 0,
  payment_method TEXT NOT NULL DEFAULT 'cash',
  status TEXT NOT NULL DEFAULT 'completed',
  note TEXT NOT NULL DEFAULT '',
  customer_email TEXT NOT NULL DEFAULT '',
  created_at TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS sale_items (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  sale_id INTEGER NOT NULL REFERENCES sales(id) ON DELETE CASCADE,
  product_id INTEGER,
  barcode TEXT NOT NULL DEFAULT '',
  description TEXT NOT NULL DEFAULT '',
  unit TEXT NOT NULL DEFAULT '',
  qty REAL NOT NULL DEFAULT 0,
  unit_price REAL NOT NULL DEFAULT 0,
  line_total REAL NOT NULL DEFAULT 0
);
CREATE TABLE IF NOT EXISTS stock_movements (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  shop_id INTEGER NOT NULL,
  product_id INTEGER NOT NULL,
  user_id INTEGER,
  type TEXT NOT NULL,
  qty_change REAL NOT NULL,
  qty_after REAL NOT NULL,
  reference TEXT NOT NULL DEFAULT '',
  note TEXT NOT NULL DEFAULT '',
  created_at TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS sale_counters (
  shop_id INTEGER NOT NULL,
  sale_date TEXT NOT NULL,
  last_number INTEGER NOT NULL DEFAULT 0,
  PRIMARY KEY (shop_id, sale_date)
);
CREATE TABLE IF NOT EXISTS bill_runs (
  shop_id INTEGER PRIMARY KEY,
  last_number INTEGER NOT NULL DEFAULT 0,
  updated_at TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS pending_bills (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  shop_id INTEGER NOT NULL REFERENCES shops(id) ON DELETE CASCADE,
  user_id INTEGER NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  order_started_at TEXT NOT NULL,
  price_tier INTEGER NOT NULL DEFAULT 1,
  discount REAL NOT NULL DEFAULT 0,
  note TEXT NOT NULL DEFAULT '',
  customer_email TEXT NOT NULL DEFAULT '',
  item_count REAL NOT NULL DEFAULT 0,
  total REAL NOT NULL DEFAULT 0,
  items_json TEXT NOT NULL,
  created_at TEXT NOT NULL,
  updated_at TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS app_meta (
  key TEXT PRIMARY KEY,
  value TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS idx_products_shop_barcode ON products(shop_id, barcode);
CREATE INDEX IF NOT EXISTS idx_products_shop_category ON products(shop_id, category_id);
CREATE INDEX IF NOT EXISTS idx_sales_shop_date ON sales(shop_id, created_at);
CREATE INDEX IF NOT EXISTS idx_sale_items_sale ON sale_items(sale_id);
CREATE INDEX IF NOT EXISTS idx_pending_shop ON pending_bills(shop_id, created_at);
CREATE INDEX IF NOT EXISTS idx_stock_product ON stock_movements(product_id, created_at);
";

        public void Initialize()
        {
            _db.Exec(Schema);
            EnsureColumn("shops", "promptpay_id", "TEXT NOT NULL DEFAULT ''");
            EnsureColumn("shops", "promptpay_name", "TEXT NOT NULL DEFAULT ''");
            _db.Execute("INSERT OR IGNORE INTO app_meta (key, value) VALUES ('schema_version', '1')");
        }

        private void EnsureColumn(string table, string column, string definition)
        {
            bool found = false;
            foreach (Row row in _db.Query("PRAGMA table_info(" + table + ")"))
            {
                if (string.Equals(row.Str("name"), column, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }
            if (!found) _db.Exec("ALTER TABLE " + table + " ADD COLUMN " + column + " " + definition);
        }

        // ------------------------------------------------------------ shop ----

        public Shop GetShop()
        {
            Row row = _db.QueryOne("SELECT * FROM shops ORDER BY id LIMIT 1");
            if (row == null) return null;
            return MapShop(row);
        }

        public Shop GetShop(long id)
        {
            Row row = _db.QueryOne("SELECT * FROM shops WHERE id = ?", id);
            return row == null ? null : MapShop(row);
        }

        public long CreateShop(string code, string name, string address)
        {
            string now = Now();
            _db.Execute(@"INSERT INTO shops (code, name, address, receipt_header, receipt_footer, created_at, updated_at)
                          VALUES (?, ?, ?, ?, ?, ?, ?)",
                code, name, address, name, "Thank you for your visit!", now, now);
            return _db.LastInsertRowId;
        }

        public void SaveShop(Shop shop)
        {
            _db.Execute(@"UPDATE shops SET name = ?, address = ?, phone = ?, email = ?, receipt_header = ?,
                          receipt_footer = ?, currency_symbol = ?, allow_negative_stock = ?, vat_percent = ?,
                          service_charge_percent = ?, daily_bill_quota = ?, image_path = ?, promptpay_id = ?, promptpay_name = ?,
                          updated_at = ? WHERE id = ?",
                shop.Name, shop.Address, shop.Phone, shop.Email, shop.ReceiptHeader, shop.ReceiptFooter,
                shop.CurrencySymbol, shop.AllowNegativeStock ? 1 : 0, shop.VatPercent, shop.ServiceChargePercent,
                shop.DailyBillQuota, shop.ImagePath, shop.PromptPayId, shop.PromptPayName, Now(), shop.Id);
        }

        // ------------------------------------------------------------ users ----

        public int CountUsers()
        {
            return (int)_db.ScalarLong("SELECT COUNT(*) FROM users");
        }

        public long CreateUser(string username, string password, string fullName, string role, int tier)
        {
            string now = Now();
            _db.Execute(@"INSERT INTO users (username, password_hash, full_name, role, price_tier, created_at, updated_at)
                          VALUES (?, ?, ?, ?, ?, ?, ?)",
                username, PasswordHasher.Hash(password), fullName, role, tier, now, now);
            return _db.LastInsertRowId;
        }

        public User Authenticate(string username, string password)
        {
            Row row = _db.QueryOne("SELECT * FROM users WHERE username = ? COLLATE NOCASE AND active = 1", (username ?? "").Trim());
            if (row == null) return null;
            if (!PasswordHasher.Verify(password, row.Str("password_hash"))) return null;
            _db.Execute("UPDATE users SET last_login_at = ? WHERE id = ?", Now(), row.Int("id"));
            return MapUser(row);
        }

        public User GetUser(long id)
        {
            Row row = _db.QueryOne("SELECT * FROM users WHERE id = ?", id);
            return row == null ? null : MapUser(row);
        }

        // ------------------------------------------------------- categories ----

        public List<Category> GetCategories(long shopId)
        {
            List<Row> rows = _db.Query(@"SELECT c.*, (SELECT COUNT(*) FROM products p WHERE p.category_id = c.id AND p.active = 1) AS product_count
                                         FROM categories c WHERE c.shop_id = ? AND c.active = 1
                                         ORDER BY c.sort_order ASC, c.name ASC", shopId);
            List<Category> list = new List<Category>();
            foreach (Row row in rows)
            {
                Category category = new Category();
                category.Id = row.Int("id");
                category.ShopId = row.Int("shop_id");
                category.Name = row.Str("name");
                category.Slug = row.Str("slug");
                category.Color = row.Str("color");
                category.SortOrder = (int)row.Int("sort_order");
                category.ProductCount = (int)row.Int("product_count");
                list.Add(category);
            }
            return list;
        }

        public Category EnsureCategory(long shopId, string name, string color)
        {
            string clean = (name ?? "").Trim();
            if (clean.Length == 0) clean = "Uncategorized";
            Row existing = _db.QueryOne("SELECT * FROM categories WHERE shop_id = ? AND lower(name) = lower(?)", shopId, clean);
            if (existing != null)
            {
                Category found = new Category();
                found.Id = existing.Int("id");
                found.Name = existing.Str("name");
                found.Slug = existing.Str("slug");
                found.Color = existing.Str("color");
                found.SortOrder = (int)existing.Int("sort_order");
                return found;
            }
            string slug = Slugify(clean);
            string baseSlug = slug;
            int suffix = 2;
            while (_db.ScalarLong("SELECT COUNT(*) FROM categories WHERE shop_id = ? AND slug = ?", shopId, slug) > 0)
            {
                slug = baseSlug + "-" + suffix.ToString(CultureInfo.InvariantCulture);
                suffix++;
            }
            int order = (int)_db.ScalarLong("SELECT COALESCE(MAX(sort_order), 0) + 1 FROM categories WHERE shop_id = ?", shopId);
            string now = Now();
            _db.Execute(@"INSERT INTO categories (shop_id, name, slug, color, sort_order, created_at, updated_at)
                          VALUES (?, ?, ?, ?, ?, ?, ?)",
                shopId, clean, slug, string.IsNullOrEmpty(color) ? "#FF5A2A" : color, order, now, now);
            Category created = new Category();
            created.Id = _db.LastInsertRowId;
            created.Name = clean;
            created.Slug = slug;
            created.Color = string.IsNullOrEmpty(color) ? "#FF5A2A" : color;
            created.SortOrder = order;
            return created;
        }

        public void SetCategoryColor(long categoryId, string color)
        {
            _db.Execute("UPDATE categories SET color = ?, updated_at = ? WHERE id = ?", color, Now(), categoryId);
        }

        public Category GetCategory(long categoryId)
        {
            Row row = _db.QueryOne(@"SELECT c.*, (SELECT COUNT(*) FROM products p WHERE p.category_id = c.id AND p.active = 1) AS product_count
                                     FROM categories c WHERE c.id = ?", categoryId);
            if (row == null) return null;
            Category category = new Category();
            category.Id = row.Int("id");
            category.ShopId = row.Int("shop_id");
            category.Name = row.Str("name");
            category.Slug = row.Str("slug");
            category.Color = row.Str("color");
            category.SortOrder = (int)row.Int("sort_order");
            category.ProductCount = (int)row.Int("product_count");
            return category;
        }

        public Category SaveCategory(long shopId, long categoryId, string name, string color)
        {
            string clean = (name ?? "").Trim();
            if (clean.Length == 0) throw new DataException("Category name is required.");
            if (clean.Length > 80) throw new DataException("Category name is too long.");
            long duplicate = _db.ScalarLong("SELECT COUNT(*) FROM categories WHERE shop_id = ? AND lower(name) = lower(?) AND id <> ?",
                shopId, clean, categoryId);
            if (duplicate > 0) throw new DataException("Another category already uses this name.");
            string safeColor = string.IsNullOrEmpty(color) ? "#FF5A2A" : color;
            string now = Now();
            if (categoryId == 0)
            {
                string slug = Slugify(clean);
                long baseOrder = _db.ScalarLong("SELECT COALESCE(MAX(sort_order), 0) FROM categories WHERE shop_id = ?", shopId);
                _db.Execute(@"INSERT INTO categories (shop_id, name, slug, color, sort_order, active, created_at, updated_at)
                              VALUES (?, ?, ?, ?, ?, 1, ?, ?)",
                    shopId, clean, slug, safeColor, (int)baseOrder + 10, now, now);
                categoryId = _db.LastInsertRowId;
            }
            else
            {
                Category existing = GetCategory(categoryId);
                if (existing == null || existing.ShopId != shopId) throw new DataException("Category not found.");
                _db.Execute("UPDATE categories SET name = ?, color = ?, updated_at = ? WHERE id = ? AND shop_id = ?",
                    clean, safeColor, now, categoryId, shopId);
            }
            return GetCategory(categoryId);
        }

        /// <summary>
        /// Delete a category and every active product inside it, removing their
        /// stored product photos when the file is not shared by another product.
        /// Sales history stays intact because products are deactivated, not erased.
        /// </summary>
        public CategoryDeleteResult DeleteCategory(long shopId, long categoryId)
        {
            Category category = GetCategory(categoryId);
            if (category == null || category.ShopId != shopId) throw new DataException("Category not found.");
            Shop shop = GetShop(shopId);
            CategoryDeleteResult result = new CategoryDeleteResult();
            string now = Now();
            List<Row> products = _db.Query("SELECT id, image_path, qty, barcode FROM products WHERE shop_id = ? AND category_id = ? AND active = 1", shopId, categoryId);
            string storeRoot = Path.GetFullPath(AppEnv.StoreDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            foreach (Row product in products)
            {
                string imagePath = product.Str("image_path");
                if (!string.IsNullOrEmpty(imagePath))
                {
                    string full = "";
                    try { full = Path.GetFullPath(AppEnv.ResolveImage(imagePath)); }
                    catch (Exception) { full = ""; }
                    bool insideStore = full.Length > 0 &&
                        full.StartsWith(storeRoot, StringComparison.OrdinalIgnoreCase);
                    if (insideStore && File.Exists(full))
                    {
                        long shared = _db.ScalarLong(@"SELECT COUNT(*) FROM products
                                                       WHERE image_path = ? AND id <> ?
                                                       AND active = 1
                                                       AND (category_id IS NULL OR category_id <> ?)",
                            imagePath, product.Int("id"), categoryId);
                        if (shared == 0)
                        {
                            try
                            {
                                long length = new FileInfo(full).Length;
                                File.Delete(full);
                                result.ImagesDeleted++;
                                result.BytesFreed += length;
                            }
                            catch (Exception) { }
                        }
                        else
                        {
                            result.ImagesKeptShared++;
                        }
                    }
                }
                _db.Execute(@"UPDATE products SET active = 0, image_path = '', image_filename = '', updated_at = ?
                              WHERE id = ? AND shop_id = ?", now, product.Int("id"), shopId);
                double qty = product.Num("qty");
                if (Math.Abs(qty) > 0.0005)
                {
                    _db.Execute(@"INSERT INTO stock_movements (shop_id, product_id, user_id, type, qty_change, qty_after, reference, note, created_at)
                                  VALUES (?, ?, NULL, 'adjustment', ?, 0, ?, 'Category deleted', ?)",
                        shopId, product.Int("id"), -qty, product.Str("barcode"), now);
                }
                result.ProductsDeleted++;
            }
            _db.Execute("DELETE FROM categories WHERE id = ? AND shop_id = ?", categoryId, shopId);
            if (shop != null)
            {
                string categoryDir = Path.Combine(AppEnv.StoreDir, Slugify(shop.Code), Slugify(category.Slug));
                try
                {
                    if (Directory.Exists(categoryDir) && Directory.GetFiles(categoryDir).Length == 0 &&
                        Directory.GetDirectories(categoryDir).Length == 0)
                        Directory.Delete(categoryDir);
                }
                catch (Exception) { }
            }
            return result;
        }

        // --------------------------------------------------------- products ----

        public List<Product> GetProducts(long shopId)
        {
            List<Row> rows = _db.Query(@"SELECT p.*, c.name AS category_name, c.color AS category_color, c.sort_order AS category_sort
                                         FROM products p LEFT JOIN categories c ON c.id = p.category_id
                                         WHERE p.shop_id = ? AND p.active = 1
                                         ORDER BY COALESCE(c.sort_order, 9999) ASC, p.description COLLATE NOCASE ASC", shopId);
            List<Product> list = new List<Product>();
            foreach (Row row in rows) list.Add(MapProduct(row));
            return list;
        }

        public Product GetProduct(long id)
        {
            Row row = _db.QueryOne("SELECT p.*, c.name AS category_name, c.color AS category_color FROM products p LEFT JOIN categories c ON c.id = p.category_id WHERE p.id = ?", id);
            return row == null ? null : MapProduct(row);
        }

        public int CountProducts(long shopId)
        {
            return (int)_db.ScalarLong("SELECT COUNT(*) FROM products WHERE shop_id = ? AND active = 1", shopId);
        }

        public int CountPending(long shopId)
        {
            return (int)_db.ScalarLong("SELECT COUNT(*) FROM pending_bills WHERE shop_id = ?", shopId);
        }

        // ------------------------------------------------------------- hold ----

        public PendingBill HoldBill(long shopId, long userId, int tier, List<CartLine> lines, double discount, string note, DateTime orderStartedAt)
        {
            if (lines == null || lines.Count == 0) throw new DataException("Add at least one product before holding the bill.");
            if (lines.Count > 100) throw new DataException("A bill can hold at most 100 lines.");
            if (CountPending(shopId) >= 50) throw new DataException("You have 50 pending bills. Resume or delete one first.");

            Dictionary<long, Product> products = new Dictionary<long, Product>();
            foreach (CartLine line in lines)
            {
                if (!products.ContainsKey(line.ProductId)) products[line.ProductId] = GetProduct(line.ProductId);
                if (products[line.ProductId] == null || products[line.ProductId].ShopId != shopId)
                    throw new DataException("One of the products is no longer available in this shop.");
            }

            double subtotal = 0d;
            double itemCount = 0d;
            List<Dictionary<string, object>> stored = new List<Dictionary<string, object>>();
            foreach (CartLine line in lines)
            {
                double qty = Money.Round3(line.Qty);
                if (qty == 0d) continue;
                Product product = products[line.ProductId];
                double price = product.PriceForTier(tier);
                subtotal += price * qty;
                itemCount += qty;
                Dictionary<string, object> item = new Dictionary<string, object>();
                item["line_id"] = string.IsNullOrEmpty(line.LineId) ? "line-" + Guid.NewGuid().ToString("N").Substring(0, 12) : line.LineId;
                item["product_id"] = product.Id;
                item["qty"] = qty;
                item["ordered_at"] = ToUnix(line.OrderedAt == DateTime.MinValue ? DateTime.Now : line.OrderedAt);
                stored.Add(item);
            }
            if (stored.Count == 0) throw new DataException("The bill does not contain any valid products.");
            subtotal = Money.Round2(subtotal);
            double appliedDiscount = Money.Round2(Math.Min(Math.Max(0d, discount), subtotal));
            string shortNote = (note ?? "").Trim();
            if (shortNote.Length > 80) shortNote = shortNote.Substring(0, 80);

            DateTime started = orderStartedAt;
            if (started < DateTime.Now.AddHours(-24)) started = DateTime.Now.AddHours(-24);
            if (started > DateTime.Now.AddMinutes(1)) started = DateTime.Now;

            string now = Now();
            _db.Execute(@"INSERT INTO pending_bills
                (shop_id, user_id, order_started_at, price_tier, discount, note, customer_email, item_count, total, items_json, created_at, updated_at)
                VALUES (?, ?, ?, ?, ?, ?, '', ?, ?, ?, ?, ?)",
                shopId, userId, Format(started), tier, appliedDiscount, shortNote, itemCount,
                Money.Round2(subtotal - appliedDiscount), Json.Encode(stored), now, now);

            PendingBill bill = new PendingBill();
            bill.Id = _db.LastInsertRowId;
            bill.ShopId = shopId;
            bill.UserId = userId;
            bill.OrderStartedAt = started;
            bill.CreatedAt = DateTime.Now;
            bill.PriceTier = tier;
            bill.Discount = appliedDiscount;
            bill.Note = shortNote;
            bill.ItemCount = itemCount;
            bill.Total = Money.Round2(subtotal - appliedDiscount);
            foreach (Dictionary<string, object> map in stored)
            {
                PendingItem item = new PendingItem();
                item.LineId = Json.Str(map, "line_id", "");
                item.ProductId = Json.Long(map, "product_id", 0);
                item.Qty = Json.Num(map, "qty", 0);
                item.OrderedAt = FromUnix(Json.Long(map, "ordered_at", 0));
                bill.Items.Add(item);
            }
            return bill;
        }

        public List<PendingBill> GetPendingBills(long shopId)
        {
            List<Row> rows = _db.Query(@"SELECT pb.*, u.full_name AS cashier_name FROM pending_bills pb
                                         LEFT JOIN users u ON u.id = pb.user_id
                                         WHERE pb.shop_id = ? ORDER BY pb.created_at DESC, pb.id DESC", shopId);
            List<PendingBill> bills = new List<PendingBill>();
            foreach (Row row in rows) bills.Add(MapPending(row));
            return bills;
        }

        public PendingBill GetPendingBill(long shopId, long id)
        {
            Row row = _db.QueryOne(@"SELECT pb.*, u.full_name AS cashier_name FROM pending_bills pb
                                     LEFT JOIN users u ON u.id = pb.user_id WHERE pb.id = ? AND pb.shop_id = ?", id, shopId);
            return row == null ? null : MapPending(row);
        }

        /// <summary>Removes and returns a held bill atomically (resume).</summary>
        public PendingBill TakePendingBill(long shopId, long id)
        {
            PendingBill bill = null;
            _db.Transaction(delegate
            {
                bill = GetPendingBill(shopId, id);
                if (bill == null) throw new DataException("That pending bill was not found.");
                _db.Execute("DELETE FROM pending_bills WHERE id = ? AND shop_id = ?", id, shopId);
            });
            return bill;
        }

        public void DeletePendingBill(long shopId, long id)
        {
            int changed = _db.Execute("DELETE FROM pending_bills WHERE id = ? AND shop_id = ?", id, shopId);
            if (changed < 1) throw new DataException("That pending bill was not found.");
        }

        // --------------------------------------------------------- checkout ----

        public SaleResult Checkout(SaleRequest request, Shop shop)
        {
            if (request.Items == null || request.Items.Count == 0) throw new DataException("Add at least one product to the order.");
            if (request.Items.Count > 100) throw new DataException("A sale can contain at most 100 lines.");

            Shop live = GetShop(shop != null ? shop.Id : request.ShopId) ?? shop;
            if (live == null) throw new DataException("This shop is not available.");

            string today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            int billsToday = (int)_db.ScalarLong("SELECT COUNT(*) FROM sales WHERE shop_id = ? AND substr(created_at, 1, 10) = ?", live.Id, today);
            if (live.DailyBillQuota > 0 && billsToday >= live.DailyBillQuota)
                throw new DataException("The daily bill quota for this shop has been reached (" + live.DailyBillQuota + " bills today).");

            int tier = request.PriceTier < 1 || request.PriceTier > 3 ? 1 : request.PriceTier;
            string method = (request.PaymentMethod ?? "cash").Trim().ToLowerInvariant();
            if (method != "cash" && method != "card" && method != "qr" && method != "transfer" && method != "other")
                throw new DataException("Choose a valid payment method.");

            SaleResult result = new SaleResult();
            double subtotal = 0d;
            List<Product> products = new List<Product>();
            List<double> quantities = new List<double>();
            List<double> prices = new List<double>();

            foreach (CartLine line in request.Items)
            {
                double qty = Money.Round3(line.Qty);
                if (qty <= 0d) throw new DataException("A quantity correction cannot be larger than the original quantity.");
                Product product = GetProduct(line.ProductId);
                if (product == null || !product.Active || product.ShopId != live.Id)
                    throw new DataException("One of the products is no longer available. Refresh the register and try again.");
                if (!live.AllowNegativeStock && qty > product.Qty + 0.0005)
                {
                    throw new DataException("Only " + Quantity.WithUnit(product.Qty, product.Unit) + " of \"" + product.Description + "\" remain in stock.");
                }
                double price = Money.Round2(product.PriceForTier(tier));
                subtotal += Money.Round2(price * qty);
                products.Add(product);
                quantities.Add(qty);
                prices.Add(price);
            }
            subtotal = Money.Round2(subtotal);
            double discount = Money.Round2(Math.Max(0d, request.Discount));
            if (discount > subtotal) throw new DataException("The discount cannot be greater than the subtotal.");

            OrderTotals totals = CartMath.Compute(subtotal, discount, live.ServiceChargePercent, live.VatPercent);
            double paid = method == "cash" ? Money.Round2(Math.Max(0d, request.Paid)) : totals.Total;
            if (paid < totals.Total) throw new DataException("The amount received is less than the total due.");

            string note = (request.Note ?? "").Trim();
            if (note.Length > 255) note = note.Substring(0, 255);
            string email = (request.CustomerEmail ?? "").Trim();
            if (email.Length > 0 && !IsEmail(email)) throw new DataException("Enter a valid email address for the receipt, or leave it blank.");

            _db.Transaction(delegate
            {
                string now = Now();
                string prefix = ReceiptPrefix(live.Code);
                string datePart = DateTime.Now.ToString("yyMMdd", CultureInfo.InvariantCulture);
                _db.Execute(@"INSERT INTO sale_counters (shop_id, sale_date, last_number) VALUES (?, ?, 1)
                              ON CONFLICT(shop_id, sale_date) DO UPDATE SET last_number = last_number + 1", live.Id, today);
                long sequence = _db.ScalarLong("SELECT last_number FROM sale_counters WHERE shop_id = ? AND sale_date = ?", live.Id, today);
                string receiptNo = prefix + "-" + datePart + "-" + sequence.ToString("0000", CultureInfo.InvariantCulture);

                _db.Execute(@"INSERT INTO sales
                    (shop_id, user_id, receipt_no, price_tier, subtotal, discount, service_charge, vat_amount,
                     service_charge_percent, vat_percent, total, paid, change_amount, payment_method, status, note, customer_email, created_at)
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'completed', ?, ?, ?)",
                    live.Id, request.UserId, receiptNo, tier, totals.Subtotal, totals.Discount, totals.ServiceCharge,
                    totals.VatAmount, live.ServiceChargePercent, live.VatPercent, totals.Total, paid,
                    Money.Round2(paid - totals.Total), method, note, email, now);
                long saleId = _db.LastInsertRowId;

                for (int i = 0; i < products.Count; i++)
                {
                    Product product = products[i];
                    double qty = quantities[i];
                    double price = prices[i];
                    double lineTotal = Money.Round2(price * qty);
                    _db.Execute(@"INSERT INTO sale_items (sale_id, product_id, barcode, description, unit, qty, unit_price, line_total)
                                  VALUES (?, ?, ?, ?, ?, ?, ?, ?)",
                        saleId, product.Id, product.Barcode, product.Description, product.Unit, qty, price, lineTotal);
                    double newQty = Money.Round3(product.Qty - qty);
                    _db.Execute("UPDATE products SET qty = ?, updated_at = ? WHERE id = ?", newQty, now, product.Id);
                    _db.Execute(@"INSERT INTO stock_movements (shop_id, product_id, user_id, type, qty_change, qty_after, reference, note, created_at)
                                  VALUES (?, ?, ?, 'sale', ?, ?, ?, ?, ?)",
                        live.Id, product.Id, request.UserId, -qty, newQty, receiptNo, "Sold at Price " + tier.ToString(CultureInfo.InvariantCulture), now);
                    SoldItem sold = new SoldItem();
                    sold.ProductId = product.Id;
                    sold.Qty = qty;
                    sold.RemainingQty = newQty;
                    result.SoldItems.Add(sold);

                    result.Lines.Add(new PendingItem { ProductId = product.Id, Qty = qty });
                    result.LineNames.Add(product.Description);
                    result.LineUnits.Add(product.Unit);
                    result.LinePrices.Add(price);
                    result.LineQtys.Add(qty);
                    result.LineTotals.Add(lineTotal);
                    result.LineBarcodes.Add(product.Barcode);
                }

                result.SaleId = saleId;
                result.ReceiptNo = receiptNo;
                result.Subtotal = totals.Subtotal;
                result.Discount = totals.Discount;
                result.ServiceCharge = totals.ServiceCharge;
                result.VatAmount = totals.VatAmount;
                result.Total = totals.Total;
                result.Paid = paid;
                result.Change = Money.Round2(paid - totals.Total);
                result.PaymentMethod = method;
                result.PriceTier = tier;
                result.Note = note;
                result.CustomerEmail = email;
                result.CreatedAt = DateTime.Now;
            });

            User cashier = GetUser(request.UserId);
            result.CashierName = cashier != null ? cashier.FullName : "Staff";
            result.ShopName = live.Name;
            result.ShopAddress = live.Address;
            result.ShopPhone = live.Phone;
            result.ReceiptHeader = live.ReceiptHeader;
            result.ReceiptFooter = live.ReceiptFooter;
            result.ShopImagePath = live.ImagePath;
            result.PromptPayId = live.PromptPayId;
            result.PromptPayName = live.PromptPayName;
            result.CurrencySymbol = live.CurrencySymbol;
            return result;
        }

        public SaleResult GetSale(long saleId)
        {
            Row sale = _db.QueryOne(@"SELECT s.*, u.full_name AS cashier_name FROM sales s LEFT JOIN users u ON u.id = s.user_id WHERE s.id = ?", saleId);
            if (sale == null) return null;
            SaleResult result = new SaleResult();
            result.SaleId = sale.Int("id");
            result.ReceiptNo = sale.Str("receipt_no");
            result.Subtotal = sale.Num("subtotal");
            result.Discount = sale.Num("discount");
            result.ServiceCharge = sale.Num("service_charge");
            result.VatAmount = sale.Num("vat_amount");
            result.Total = sale.Num("total");
            result.Paid = sale.Num("paid");
            result.Change = sale.Num("change_amount");
            result.PaymentMethod = sale.Str("payment_method");
            result.PriceTier = (int)sale.Int("price_tier");
            result.Note = sale.Str("note");
            result.CustomerEmail = sale.Str("customer_email");
            result.CreatedAt = sale.Date("created_at");
            result.CashierName = sale.Str("cashier_name");
            Shop shop = GetShop(sale.Int("shop_id"));
            if (shop != null)
            {
                result.ShopName = shop.Name;
                result.ShopAddress = shop.Address;
                result.ShopPhone = shop.Phone;
                result.ReceiptHeader = shop.ReceiptHeader;
                result.ReceiptFooter = shop.ReceiptFooter;
                result.ShopImagePath = shop.ImagePath;
                result.PromptPayId = shop.PromptPayId;
                result.PromptPayName = shop.PromptPayName;
                result.CurrencySymbol = shop.CurrencySymbol;
            }
            List<Row> items = _db.Query("SELECT * FROM sale_items WHERE sale_id = ? ORDER BY id", saleId);
            foreach (Row item in items)
            {
                result.LineNames.Add(item.Str("description"));
                result.LineUnits.Add(item.Str("unit"));
                result.LinePrices.Add(item.Num("unit_price"));
                result.LineQtys.Add(item.Num("qty"));
                result.LineTotals.Add(item.Num("line_total"));
                result.LineBarcodes.Add(item.Str("barcode"));
            }
            return result;
        }

        /// <summary>All sales with their line items, used by the online sync.</summary>
        public List<SaleExport> GetSalesForSync(long shopId)
        {
            List<SaleExport> sales = new List<SaleExport>();
            Dictionary<long, SaleExport> byId = new Dictionary<long, SaleExport>();
            foreach (Row row in _db.Query(@"SELECT s.*, COALESCE(u.full_name, '') AS cashier_name
                                            FROM sales s LEFT JOIN users u ON u.id = s.user_id
                                            WHERE s.shop_id = ? ORDER BY s.id", shopId))
            {
                SaleExport sale = new SaleExport();
                sale.ReceiptNo = row.Str("receipt_no");
                sale.CreatedAt = row.Str("created_at");
                sale.PriceTier = (int)row.Int("price_tier");
                sale.Subtotal = row.Num("subtotal");
                sale.Discount = row.Num("discount");
                sale.ServiceCharge = row.Num("service_charge");
                sale.VatAmount = row.Num("vat_amount");
                sale.Total = row.Num("total");
                sale.Paid = row.Num("paid");
                sale.Change = row.Num("change_amount");
                sale.PaymentMethod = row.Str("payment_method");
                sale.Note = row.Str("note");
                sale.CashierName = row.Str("cashier_name");
                sales.Add(sale);
                byId[row.Int("id")] = sale;
            }
            foreach (Row row in _db.Query(@"SELECT si.sale_id, si.barcode, si.description, si.unit, si.qty, si.unit_price, si.line_total
                                            FROM sale_items si JOIN sales s ON s.id = si.sale_id
                                            WHERE s.shop_id = ? ORDER BY si.sale_id, si.id", shopId))
            {
                SaleExport sale;
                if (!byId.TryGetValue(row.Int("sale_id"), out sale)) continue;
                SaleLineExport line = new SaleLineExport();
                line.Barcode = row.Str("barcode");
                line.Description = row.Str("description");
                line.Unit = row.Str("unit");
                line.Qty = row.Num("qty");
                line.UnitPrice = row.Num("unit_price");
                line.LineTotal = row.Num("line_total");
                sale.Lines.Add(line);
            }
            return sales;
        }

        public List<SaleSummary> GetRecentSales(long shopId, int limit)
        {
            List<Row> rows = _db.Query(@"SELECT s.*, u.full_name AS cashier_name,
                                         (SELECT COALESCE(SUM(si.qty), 0) FROM sale_items si WHERE si.sale_id = s.id) AS item_count
                                         FROM sales s LEFT JOIN users u ON u.id = s.user_id
                                         WHERE s.shop_id = ? ORDER BY s.id DESC LIMIT ?", shopId, limit);
            List<SaleSummary> list = new List<SaleSummary>();
            foreach (Row row in rows)
            {
                SaleSummary sale = new SaleSummary();
                sale.Id = row.Int("id");
                sale.ReceiptNo = row.Str("receipt_no");
                sale.CreatedAt = row.Date("created_at");
                sale.Subtotal = row.Num("subtotal");
                sale.Discount = row.Num("discount");
                sale.Total = row.Num("total");
                sale.Paid = row.Num("paid");
                sale.PaymentMethod = row.Str("payment_method");
                sale.Status = row.Str("status");
                sale.Note = row.Str("note");
                sale.CashierName = row.Str("cashier_name");
                sale.ItemCount = (int)row.Num("item_count");
                list.Add(sale);
            }
            return list;
        }

        public ShopReport GetReport(long shopId, DateTime from, DateTime toExclusive)
        {
            ShopReport report = new ShopReport();
            report.From = from.Date;
            report.To = toExclusive.Date;
            string start = from.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            string end = toExclusive.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            Row summary = _db.QueryOne(@"SELECT COUNT(*) AS bills, COALESCE(SUM(subtotal), 0) AS subtotal,
                                                COALESCE(SUM(discount), 0) AS discount, COALESCE(SUM(service_charge), 0) AS service,
                                                COALESCE(SUM(vat_amount), 0) AS vat, COALESCE(SUM(total), 0) AS total,
                                                COALESCE(SUM(paid), 0) AS paid
                                         FROM sales WHERE shop_id = ? AND status = 'completed'
                                         AND created_at >= ? AND created_at < ?", shopId, start, end);
            if (summary != null)
            {
                report.BillCount = (int)summary.Int("bills");
                report.Subtotal = summary.Num("subtotal");
                report.Discount = summary.Num("discount");
                report.ServiceCharge = summary.Num("service");
                report.VatAmount = summary.Num("vat");
                report.Total = summary.Num("total");
                report.Paid = summary.Num("paid");
                report.AverageBill = report.BillCount == 0 ? 0d : report.Total / report.BillCount;
            }
            report.ItemCount = _db.ScalarDouble(@"SELECT COALESCE(SUM(si.qty), 0) FROM sale_items si
                                                 JOIN sales s ON s.id = si.sale_id
                                                 WHERE s.shop_id = ? AND s.status = 'completed'
                                                 AND s.created_at >= ? AND s.created_at < ?", shopId, start, end);
            report.ProductCount = CountProducts(shopId);
            report.PendingCount = CountPending(shopId);
            report.StockValue = _db.ScalarDouble("SELECT COALESCE(SUM(qty * cost), 0) FROM products WHERE shop_id = ? AND active = 1", shopId);

            foreach (Row row in _db.Query(@"SELECT payment_method, COUNT(*) AS bills, COALESCE(SUM(total), 0) AS total
                                            FROM sales WHERE shop_id = ? AND status = 'completed'
                                            AND created_at >= ? AND created_at < ?
                                            GROUP BY payment_method ORDER BY total DESC", shopId, start, end))
            {
                report.Payments.Add(new ReportPayment
                {
                    Method = row.Str("payment_method"),
                    BillCount = (int)row.Int("bills"),
                    Total = row.Num("total")
                });
            }
            foreach (Row row in _db.Query(@"SELECT si.description, COALESCE(SUM(si.qty), 0) AS qty,
                                                   COALESCE(SUM(si.line_total), 0) AS revenue
                                            FROM sale_items si JOIN sales s ON s.id = si.sale_id
                                            WHERE s.shop_id = ? AND s.status = 'completed'
                                            AND s.created_at >= ? AND s.created_at < ?
                                            GROUP BY si.description ORDER BY revenue DESC LIMIT 10", shopId, start, end))
            {
                report.TopProducts.Add(new ReportProduct
                {
                    Description = row.Str("description"),
                    Quantity = row.Num("qty"),
                    Revenue = row.Num("revenue")
                });
            }
            foreach (Row row in _db.Query(@"SELECT substr(created_at, 1, 10) AS day, COUNT(*) AS bills,
                                                   COALESCE(SUM(total), 0) AS total
                                            FROM sales WHERE shop_id = ? AND status = 'completed'
                                            AND created_at >= ? AND created_at < ?
                                            GROUP BY day ORDER BY day ASC", shopId, start, end))
            {
                report.Days.Add(new ReportDay
                {
                    Day = row.Str("day"),
                    BillCount = (int)row.Int("bills"),
                    Total = row.Num("total")
                });
            }
            foreach (Row row in _db.Query(@"SELECT description, unit, qty, low_stock_level FROM products
                                            WHERE shop_id = ? AND active = 1 AND qty <= low_stock_level
                                            ORDER BY qty ASC, description COLLATE NOCASE ASC LIMIT 20", shopId))
            {
                report.LowStock.Add(new ReportLowStock
                {
                    Description = row.Str("description"),
                    Unit = row.Str("unit"),
                    Quantity = row.Num("qty"),
                    LowStockLevel = row.Num("low_stock_level")
                });
            }
            return report;
        }

        public long NextBillNumber(long shopId)
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            long sequence = _db.ScalarLong(
                "SELECT COALESCE(last_number, 0) + 1 FROM sale_counters WHERE shop_id = ? AND sale_date = ?",
                shopId, today);
            return sequence <= 0 ? 1 : sequence;
        }

        /// <summary>
        /// Reserve the next running bill number used for the short note of a new
        /// order. Unlike <see cref="NextBillNumber"/> this always advances the
        /// counter, so every held bill with a blank note gets its own number.
        /// </summary>
        public long NextBillRun(long shopId)
        {
            string now = Now();
            int updated = _db.Execute("UPDATE bill_runs SET last_number = last_number + 1, updated_at = ? WHERE shop_id = ?",
                now, shopId);
            if (updated == 0)
            {
                try
                {
                    _db.Execute("INSERT INTO bill_runs (shop_id, last_number, updated_at) VALUES (?, 1, ?)", shopId, now);
                    return 1;
                }
                catch (DataException)
                {
                    // Another writer created the row first; increment it instead.
                    _db.Execute("UPDATE bill_runs SET last_number = last_number + 1, updated_at = ? WHERE shop_id = ?", now, shopId);
                }
            }
            return _db.ScalarLong("SELECT last_number FROM bill_runs WHERE shop_id = ?", shopId);
        }

        public DayStats GetDayStats(long shopId)
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            DayStats stats = new DayStats();
            Row row = _db.QueryOne(@"SELECT COUNT(*) AS bills, COALESCE(SUM(total), 0) AS revenue FROM sales
                                     WHERE shop_id = ? AND substr(created_at, 1, 10) = ?", shopId, today);
            if (row != null)
            {
                stats.BillCount = (int)row.Int("bills");
                stats.Revenue = row.Num("revenue");
            }
            stats.ProductCount = CountProducts(shopId);
            stats.PendingCount = CountPending(shopId);
            return stats;
        }

        // ----------------------------------------------------------- import ----

        /// <summary>
        /// Import one photo using the PowerPOS naming convention. The image is
        /// re-encoded into the local store so the database stays portable.
        /// </summary>
        public ImportOutcome ImportPhoto(Shop shop, Category category, string sourcePath, bool updateStock, long userId)
        {
            ImportOutcome outcome = new ImportOutcome();
            outcome.File = Path.GetFileName(sourcePath);
            ParsedImage parsed = ImageParser.Parse(outcome.File);
            if (!parsed.Ok)
            {
                outcome.Ok = false;
                outcome.Message = parsed.Error;
                return outcome;
            }

            string relativeDir = "store/" + Slugify(shop.Code) + "/" + Slugify(category.Slug);
            string targetDirectory = Path.Combine(AppEnv.DataDir, relativeDir.Replace('/', Path.DirectorySeparatorChar));
            string targetFile = Path.Combine(targetDirectory, ImageParser.CanonicalFilename(parsed.Description));
            string relativePath = relativeDir + "/" + Path.GetFileName(targetFile);

            try
            {
                ImageStore.SaveJpeg(sourcePath, targetFile, 1600, 88);
            }
            catch (Exception exception)
            {
                outcome.Ok = false;
                outcome.Message = "The image could not be read: " + exception.Message;
                return outcome;
            }

            Product existing = null;
            Row row = _db.QueryOne("SELECT * FROM products WHERE shop_id = ? AND barcode = ? AND description = ? LIMIT 1",
                shop.Id, parsed.Barcode, parsed.Description);
            if (row != null) existing = MapProduct(row);

            string now = Now();
            if (existing != null)
            {
                double newQty = updateStock ? parsed.Qty : existing.Qty;
                _db.Execute(@"UPDATE products SET category_id = ?, description = ?, qty = ?, unit = ?, price1 = ?, price2 = ?, price3 = ?,
                              image_path = ?, image_filename = ?, active = 1, updated_at = ? WHERE id = ?",
                    category.Id, parsed.Description, newQty, parsed.Unit, parsed.Price1, parsed.Price2, parsed.Price3,
                    relativePath, Path.GetFileName(targetFile), now, existing.Id);
                if (Math.Abs(newQty - existing.Qty) > 0.0005)
                {
                    _db.Execute(@"INSERT INTO stock_movements (shop_id, product_id, user_id, type, qty_change, qty_after, reference, note, created_at)
                                  VALUES (?, ?, ?, 'import', ?, ?, ?, ?, ?)",
                        shop.Id, existing.Id, userId, newQty - existing.Qty, newQty, parsed.Barcode, "Stock set from imported filename", now);
                }
                outcome.Ok = true;
                outcome.Updated = true;
                outcome.Message = "Updated " + parsed.Description;
            }
            else
            {
                _db.Execute(@"INSERT INTO products (shop_id, category_id, barcode, description, qty, unit, low_stock_level,
                              price1, price2, price3, cost, image_path, image_filename, active, created_at, updated_at)
                              VALUES (?, ?, ?, ?, ?, ?, 5, ?, ?, ?, 0, ?, ?, 1, ?, ?)",
                    shop.Id, category.Id, parsed.Barcode, parsed.Description, parsed.Qty, parsed.Unit,
                    parsed.Price1, parsed.Price2, parsed.Price3, relativePath, Path.GetFileName(targetFile), now, now);
                long productId = _db.LastInsertRowId;
                _db.Execute(@"INSERT INTO stock_movements (shop_id, product_id, user_id, type, qty_change, qty_after, reference, note, created_at)
                              VALUES (?, ?, ?, 'import', ?, ?, ?, ?, ?)",
                    shop.Id, productId, userId, parsed.Qty, parsed.Qty, parsed.Barcode, "Created from imported filename", now);
                outcome.Ok = true;
                outcome.Updated = false;
                outcome.Message = "Added " + parsed.Description;
            }
            return outcome;
        }

        /// <summary>
        /// Remove products from the active catalogue, keep sales history, and delete
        /// their stored photos when the file is not shared by another active product.
        /// </summary>
        public ProductDeleteResult DeleteProducts(long shopId, IList<long> productIds)
        {
            if (productIds == null || productIds.Count == 0) throw new DataException("Select at least one product.");
            ProductDeleteResult result = new ProductDeleteResult();
            string now = Now();
            string storeRoot = Path.GetFullPath(AppEnv.StoreDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            foreach (long productId in productIds)
            {
                Product product = GetProduct(productId);
                if (product == null || product.ShopId != shopId || !product.Active) continue;
                if (!string.IsNullOrEmpty(product.ImagePath))
                {
                    string full = "";
                    try { full = Path.GetFullPath(AppEnv.ResolveImage(product.ImagePath)); }
                    catch (Exception) { full = ""; }
                    if (full.Length > 0 && full.StartsWith(storeRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                    {
                        long shared = _db.ScalarLong("SELECT COUNT(*) FROM products WHERE image_path = ? AND id <> ? AND active = 1",
                            product.ImagePath, product.Id);
                        if (shared == 0)
                        {
                            try
                            {
                                long length = new FileInfo(full).Length;
                                File.Delete(full);
                                result.ImagesDeleted++;
                                result.BytesFreed += length;
                            }
                            catch (Exception) { }
                        }
                        else
                        {
                            result.ImagesKeptShared++;
                        }
                    }
                }
                _db.Execute(@"UPDATE products SET active = 0, image_path = '', image_filename = '', updated_at = ?
                              WHERE id = ? AND shop_id = ?", now, product.Id, shopId);
                if (Math.Abs(product.Qty) > 0.0005)
                {
                    _db.Execute(@"INSERT INTO stock_movements (shop_id, product_id, user_id, type, qty_change, qty_after, reference, note, created_at)
                                  VALUES (?, ?, NULL, 'adjustment', ?, 0, ?, 'Product deleted', ?)",
                        shopId, product.Id, -product.Qty, product.Barcode, now);
                }
                result.ProductsDeleted++;
            }
            if (result.ProductsDeleted == 0) throw new DataException("No matching products were found.");
            return result;
        }

        /// <summary>
        /// Create a product manually from the product editor. A photo chosen in the
        /// editor is copied into the store in the same step, and the copy is removed
        /// again if the database write fails so no orphan file is left behind.
        /// </summary>
        public Product CreateProduct(Product product, long userId, string photoSourcePath = null)
        {
            string description = (product.Description ?? "").Trim();
            if (description.Length == 0) throw new DataException("Product description is required.");
            string barcode = (product.Barcode ?? "").Trim();
            if (barcode.Length > 0)
            {
                long duplicate = _db.ScalarLong(
                    "SELECT COUNT(*) FROM products WHERE shop_id = ? AND barcode = ? AND active = 1",
                    product.ShopId, barcode);
                if (duplicate > 0) throw new DataException("Another product already uses this barcode.");
            }
            if (product.CategoryId.HasValue)
            {
                Category category = GetCategory(product.CategoryId.Value);
                if (category == null || category.ShopId != product.ShopId)
                    throw new DataException("Category not found.");
            }
            double qty = Money.Round3(product.Qty);
            string now = Now();
            string imagePath = "";
            if (!string.IsNullOrEmpty(photoSourcePath))
            {
                imagePath = StoreProductPhoto(product.ShopId, product.CategoryId, description, 0, photoSourcePath);
            }
            try
            {
                _db.Execute(@"INSERT INTO products (shop_id, category_id, barcode, description, qty, unit, low_stock_level,
                              price1, price2, price3, cost, image_path, image_filename, active, created_at, updated_at)
                              VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 1, ?, ?)",
                    product.ShopId, product.CategoryId, barcode, description, qty, (product.Unit ?? "").Trim(),
                    Money.Round3(Math.Max(0d, product.LowStockLevel)), Money.Round2(Math.Max(0d, product.Price1)),
                    Money.Round2(Math.Max(0d, product.Price2)), Money.Round2(Math.Max(0d, product.Price3)),
                    Money.Round2(Math.Max(0d, product.Cost)), imagePath, Path.GetFileName(imagePath), now, now);
            }
            catch (Exception)
            {
                if (imagePath.Length > 0) DeleteProductPhoto(0, imagePath);
                throw;
            }
            long productId = _db.LastInsertRowId;
            if (Math.Abs(qty) > 0.0005)
            {
                _db.Execute(@"INSERT INTO stock_movements (shop_id, product_id, user_id, type, qty_change, qty_after, reference, note, created_at)
                              VALUES (?, ?, ?, 'opening', ?, ?, ?, ?, ?)",
                    product.ShopId, productId, userId, qty, qty, barcode, "Manual product", now);
            }
            return GetProduct(productId);
        }

        /// <summary>
        /// Update editable product fields and record a stock movement when the quantity
        /// changes. Pass a source photo to replace the stored picture, or removePhoto to
        /// delete it; the old file is deleted once nothing else uses it.
        /// </summary>
        public Product UpdateProduct(Product product, bool allowNegativeStock, long userId,
            string photoSourcePath = null, bool removePhoto = false)
        {
            Product existing = GetProduct(product.Id);
            if (existing == null) throw new DataException("Product not found.");
            string description = (product.Description ?? "").Trim();
            if (description.Length == 0) throw new DataException("Product description is required.");
            string barcode = (product.Barcode ?? "").Trim();
            if (barcode.Length > 0)
            {
                long duplicate = _db.ScalarLong(
                    "SELECT COUNT(*) FROM products WHERE shop_id = ? AND barcode = ? AND id <> ? AND active = 1",
                    product.ShopId, barcode, product.Id);
                if (duplicate > 0) throw new DataException("Another product already uses this barcode.");
            }
            double qty = Money.Round3(product.Qty);
            if (!allowNegativeStock && qty < 0d) throw new DataException("Stock cannot be negative for this shop.");

            string imagePath = existing.ImagePath;
            string imageFilename = existing.ImageFilename;
            string savedPhotoPath = null;
            if (!string.IsNullOrEmpty(photoSourcePath))
            {
                imagePath = StoreProductPhoto(product.ShopId, product.CategoryId, description, product.Id, photoSourcePath);
                imageFilename = Path.GetFileName(imagePath);
                savedPhotoPath = imagePath;
            }
            else if (removePhoto)
            {
                imagePath = "";
                imageFilename = "";
            }

            string now = Now();
            try
            {
                _db.Execute(@"UPDATE products SET description = ?, barcode = ?, category_id = ?, unit = ?, qty = ?,
                              low_stock_level = ?, price1 = ?, price2 = ?, price3 = ?, cost = ?,
                              image_path = ?, image_filename = ?, updated_at = ?
                              WHERE id = ? AND shop_id = ?",
                    description, barcode, product.CategoryId, (product.Unit ?? "").Trim(), qty,
                    Money.Round3(Math.Max(0d, product.LowStockLevel)), Money.Round2(Math.Max(0d, product.Price1)),
                    Money.Round2(Math.Max(0d, product.Price2)), Money.Round2(Math.Max(0d, product.Price3)),
                    Money.Round2(Math.Max(0d, product.Cost)), imagePath, imageFilename, now, product.Id, product.ShopId);
            }
            catch (Exception)
            {
                if (savedPhotoPath != null && savedPhotoPath != existing.ImagePath)
                    DeleteProductPhoto(product.Id, savedPhotoPath);
                throw;
            }

            if (existing.ImagePath.Length > 0 && existing.ImagePath != imagePath)
            {
                DeleteProductPhoto(product.Id, existing.ImagePath);
            }

            double delta = qty - existing.Qty;
            if (Math.Abs(delta) > 0.0005)
            {
                _db.Execute(@"INSERT INTO stock_movements (shop_id, product_id, user_id, type, qty_change, qty_after, reference, note, created_at)
                              VALUES (?, ?, ?, 'adjustment', ?, ?, ?, ?, ?)",
                    product.ShopId, product.Id, userId, delta, qty, barcode, "Product editor", now);
            }
            return GetProduct(product.Id);
        }

        // ----------------------------------------------------- product photos ---

        /// <summary>
        /// Re-encode a chosen photo into this product's store folder and return its
        /// database-relative path. The name matches the import convention, and a
        /// numbered suffix keeps two products with the same description apart.
        /// </summary>
        private string StoreProductPhoto(long shopId, long? categoryId, string description, long productId, string sourcePath)
        {
            Shop shop = GetShop(shopId);
            if (shop == null) throw new DataException("Shop not found.");
            Category category = categoryId.HasValue ? GetCategory(categoryId.Value) : null;
            if (category != null && category.ShopId != shopId) category = null;
            string relativeDir = "store/" + Slugify(shop.Code) + "/" + Slugify(category == null ? "uncategorized" : category.Slug);
            string filename = NextPhotoFilename(relativeDir, description, productId);
            try
            {
                string target = Path.Combine(AppEnv.DataDir, relativeDir.Replace('/', Path.DirectorySeparatorChar));
                ImageStore.SaveJpeg(sourcePath, Path.Combine(target, filename), 1600, 88);
            }
            catch (Exception exception)
            {
                throw new DataException("The photo could not be read or saved: " + exception.Message);
            }
            return relativeDir + "/" + filename;
        }

        private string NextPhotoFilename(string relativeDir, string description, long productId)
        {
            string baseName = Path.GetFileNameWithoutExtension(ImageParser.CanonicalFilename(description));
            string candidate = baseName + ".jpg";
            int suffix = 2;
            while (_db.ScalarLong("SELECT COUNT(*) FROM products WHERE image_path = ? AND id <> ? AND active = 1",
                       relativeDir + "/" + candidate, productId) > 0)
            {
                candidate = baseName + " (" + suffix.ToString(CultureInfo.InvariantCulture) + ").jpg";
                suffix++;
                if (suffix > 999)
                {
                    candidate = baseName + " (" + Guid.NewGuid().ToString("N").Substring(0, 8) + ").jpg";
                    break;
                }
            }
            return candidate;
        }

        /// <summary>
        /// Delete a stored photo, but only inside the app's store folder and only when
        /// no other active product still points at the same file.
        /// </summary>
        private void DeleteProductPhoto(long productId, string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return;
            string full;
            try { full = Path.GetFullPath(AppEnv.ResolveImage(relativePath)); }
            catch (Exception) { return; }
            string storeRoot = Path.GetFullPath(AppEnv.StoreDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(storeRoot, StringComparison.OrdinalIgnoreCase)) return;
            long shared = _db.ScalarLong("SELECT COUNT(*) FROM products WHERE image_path = ? AND id <> ? AND active = 1",
                relativePath, productId);
            if (shared > 0) return;
            try { if (File.Exists(full)) File.Delete(full); }
            catch (Exception) { }
        }

        /// <summary>Manual stock adjustment (used by setup and the product editor).</summary>
        public void SetStock(long shopId, long productId, double qty, long userId, string note)
        {
            Product product = GetProduct(productId);
            if (product == null) throw new DataException("Product not found.");
            double next = Money.Round3(qty);
            string now = Now();
            _db.Execute("UPDATE products SET qty = ?, updated_at = ? WHERE id = ?", next, now, productId);
            _db.Execute(@"INSERT INTO stock_movements (shop_id, product_id, user_id, type, qty_change, qty_after, reference, note, created_at)
                          VALUES (?, ?, ?, 'adjustment', ?, ?, ?, ?, ?)",
                shopId, productId, userId, next - product.Qty, next, product.Barcode, note ?? "Stock adjustment", now);
        }

        // ----------------------------------------------------------- helpers ---

        public static string Slugify(string value)
        {
            string input = (value ?? "").Trim().ToLowerInvariant();
            if (input.Length == 0) return "item";
            StringBuilder builder = new StringBuilder();
            bool dash = false;
            foreach (char character in input)
            {
                bool keep = char.IsLetterOrDigit(character);
                if (keep)
                {
                    builder.Append(character);
                    dash = false;
                }
                else if (!dash && builder.Length > 0)
                {
                    builder.Append('-');
                    dash = true;
                }
            }
            string slug = builder.ToString().Trim('-');
            if (slug.Length == 0) slug = "item";
            if (slug.Length > 60) slug = slug.Substring(0, 60).Trim('-');
            return slug;
        }

        private static string ReceiptPrefix(string code)
        {
            StringBuilder builder = new StringBuilder();
            foreach (char character in (code ?? "").ToUpperInvariant())
            {
                if (char.IsLetterOrDigit(character) || character == '-') builder.Append(character);
            }
            string prefix = builder.ToString().Trim('-');
            if (prefix.Length > 24) prefix = prefix.Substring(0, 24);
            return prefix.Length == 0 ? "SHOP" : prefix;
        }

        public static bool IsEmail(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            return System.Text.RegularExpressions.Regex.IsMatch(value, @"^[^@\s]+@[^@\s]+\.[^@\s]+$");
        }

        private static Shop MapShop(Row row)
        {
            Shop shop = new Shop();
            shop.Id = row.Int("id");
            shop.Code = row.Str("code");
            shop.Name = row.Str("name");
            shop.Address = row.Str("address");
            shop.Phone = row.Str("phone");
            shop.Email = row.Str("email");
            shop.ReceiptHeader = row.Str("receipt_header");
            shop.ReceiptFooter = row.Str("receipt_footer");
            shop.CurrencySymbol = row.Str("currency_symbol");
            shop.AllowNegativeStock = row.Bool("allow_negative_stock");
            shop.VatPercent = row.Num("vat_percent");
            shop.ServiceChargePercent = row.Num("service_charge_percent");
            shop.DailyBillQuota = (int)row.Int("daily_bill_quota");
            shop.PromptPayId = row.Str("promptpay_id");
            shop.PromptPayName = row.Str("promptpay_name");
            shop.ImagePath = row.Str("image_path");
            return shop;
        }

        private static User MapUser(Row row)
        {
            User user = new User();
            user.Id = row.Int("id");
            user.Username = row.Str("username");
            user.FullName = row.Str("full_name");
            user.Role = row.Str("role");
            user.PriceTier = (int)row.Int("price_tier");
            user.Active = row.Bool("active");
            return user;
        }

        private static Product MapProduct(Row row)
        {
            Product product = new Product();
            product.Id = row.Int("id");
            product.ShopId = row.Int("shop_id");
            product.CategoryId = row.IsNull("category_id") ? (long?)null : row.Int("category_id");
            product.Barcode = row.Str("barcode");
            product.Description = row.Str("description");
            product.Qty = row.Num("qty");
            product.Unit = row.Str("unit");
            product.LowStockLevel = row.Num("low_stock_level");
            product.Price1 = row.Num("price1");
            product.Price2 = row.Num("price2");
            product.Price3 = row.Num("price3");
            product.Cost = row.Num("cost");
            product.ImagePath = row.Str("image_path");
            product.ImageFilename = row.Str("image_filename");
            product.Active = row.Bool("active");
            try
            {
                product.CategoryName = row.Str("category_name");
                product.CategoryColor = row.Str("category_color");
            }
            catch (DataException) { }
            return product;
        }

        private static PendingBill MapPending(Row row)
        {
            PendingBill bill = new PendingBill();
            bill.Id = row.Int("id");
            bill.ShopId = row.Int("shop_id");
            bill.UserId = row.Int("user_id");
            bill.CashierName = row.Str("cashier_name");
            if (bill.CashierName.Length == 0) bill.CashierName = "Staff";
            bill.CreatedAt = row.Date("created_at");
            bill.OrderStartedAt = row.Date("order_started_at");
            if (bill.OrderStartedAt == DateTime.MinValue) bill.OrderStartedAt = bill.CreatedAt;
            bill.PriceTier = (int)row.Int("price_tier");
            bill.Discount = row.Num("discount");
            bill.Note = row.Str("note");
            bill.ItemCount = row.Num("item_count");
            bill.Total = row.Num("total");

            List<Dictionary<string, object>> items = Json.AsList(Json.Decode(row.Str("items_json")));
            foreach (Dictionary<string, object> map in items)
            {
                PendingItem item = new PendingItem();
                item.LineId = Json.Str(map, "line_id", "");
                item.ProductId = Json.Long(map, "product_id", 0);
                item.Qty = Json.Num(map, "qty", 0);
                long ordered = Json.Long(map, "ordered_at", 0);
                item.OrderedAt = ordered > 0 ? FromUnix(ordered) : bill.OrderStartedAt;
                if (item.ProductId > 0 && item.Qty != 0d) bill.Items.Add(item);
            }
            return bill;
        }

        public static string Now()
        {
            return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        public static string Format(DateTime value)
        {
            return value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        public static long ToUnix(DateTime value)
        {
            return (long)(value.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        public static DateTime FromUnix(long seconds)
        {
            if (seconds <= 0) return DateTime.Now;
            return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(seconds).ToLocalTime();
        }
    }
}
