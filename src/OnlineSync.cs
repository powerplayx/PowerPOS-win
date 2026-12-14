using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
using System.Text;
using MySqlConnector;
using Npgsql;

namespace PowerPosWin
{
    /// <summary>
    /// Pushes the local catalogue and sales to an online MariaDB or PostgreSQL
    /// database. Tables are prefixed <c>pp_</c> and keyed by the shop code so one
    /// server can hold several shops.
    /// </summary>
    public static class OnlineSync
    {
        public static string Describe(SyncSettings settings)
        {
            using (DbConnection connection = CreateConnection(settings))
            {
                connection.Open();
                return connection.ServerVersion ?? "";
            }
        }

        public static SyncResult Run(Repo repo, Shop shop, SyncSettings settings, Action<string> progress, Action<int> percent = null)
        {
            if (repo == null) throw new DataException("Local database is not available.");
            if (shop == null) throw new DataException("Shop is not loaded.");
            if (settings == null) throw new DataException("Connection settings are missing.");
            if (string.IsNullOrEmpty(settings.Host)) throw new DataException("Enter the server host.");
            if (string.IsNullOrEmpty(settings.Database)) throw new DataException("Enter the database name.");
            if (string.IsNullOrEmpty(settings.User)) throw new DataException("Enter the database user.");

            SyncResult result = new SyncResult();
            _postgres = settings.Engine == SyncEngine.PostgreSql;
            Report(percent, 2);
            List<Category> categories = repo.GetCategories(shop.Id);
            List<Product> products = repo.GetProducts(shop.Id);
            List<SaleExport> sales = repo.GetSalesForSync(shop.Id);

            if (progress != null) progress("Connecting to " + settings.Host + ":" + settings.EffectivePort + "…");
            using (DbConnection connection = CreateConnection(settings))
            {
                connection.Open();
                result.ServerVersion = connection.ServerVersion ?? "";
                Report(percent, 8);
                if (progress != null) progress("Connected — " + EngineName(settings.Engine) + " " + result.ServerVersion);

                bool pg = settings.Engine == SyncEngine.PostgreSql;
                using (System.Data.Common.DbCommand command = connection.CreateCommand())
                {
                    command.CommandText = BuildSchema(pg);
                    command.CommandTimeout = 60;
                    command.ExecuteNonQuery();
                }
                Report(percent, 12);
                if (progress != null) progress("Online tables are ready (pp_shops, pp_categories, pp_products, pp_sales, pp_sale_items).");

                using (DbTransaction transaction = connection.BeginTransaction())
                {
                    UpsertShop(connection, transaction, shop, pg);
                    Report(percent, 15);
                    result.Categories = SyncCategories(connection, transaction, shop, categories, pg);
                    Report(percent, 20);
                    if (progress != null) progress("Categories: " + result.Categories);
                    result.Products = SyncProducts(connection, transaction, shop, products, pg, progress, percent);
                    if (progress != null) progress("Products: " + result.Products);
                    result.Sales = SyncSales(connection, transaction, shop, sales, pg, progress, percent, out result.SaleItems);
                    if (progress != null) progress("Sales: " + result.Sales + " with " + result.SaleItems + " line(s)");
                    transaction.Commit();
                }
            }
            Report(percent, 75);
            result.Ok = true;
            result.Message = "Synced " + result.Products + " products, " + result.Categories + " categories, " +
                             result.Sales + " sales (" + result.SaleItems + " lines).";
            return result;
        }

        private static string EngineName(SyncEngine engine)
        {
            return engine == SyncEngine.PostgreSql ? "PostgreSQL" : "MariaDB";
        }

        // ------------------------------------------------------- connection ----

        private static DbConnection CreateConnection(SyncSettings settings)
        {
            if (settings.Engine == SyncEngine.PostgreSql)
            {
                NpgsqlConnectionStringBuilder builder = new NpgsqlConnectionStringBuilder();
                builder.Host = settings.Host;
                builder.Port = settings.EffectivePort;
                builder.Database = settings.Database;
                builder.Username = settings.User;
                builder.Password = settings.Password ?? "";
                builder.Timeout = 10;
                builder.CommandTimeout = 60;
                builder.SslMode = SslMode.Disable;
                builder.Pooling = false;
                return new NpgsqlConnection(builder.ConnectionString);
            }
            MySqlConnectionStringBuilder mysql = new MySqlConnectionStringBuilder();
            mysql.Server = settings.Host;
            mysql.Port = (uint)settings.EffectivePort;
            mysql.Database = settings.Database;
            mysql.UserID = settings.User;
            mysql.Password = settings.Password ?? "";
            mysql.ConnectionTimeout = 10;
            mysql.SslMode = MySqlSslMode.None;
            mysql.AllowUserVariables = true;
            mysql.Pooling = false;
            return new MySqlConnection(mysql.ConnectionString);
        }

        // ----------------------------------------------------------- schema ----

        private static string BuildSchema(bool pg)
        {
            string number = pg ? "DOUBLE PRECISION" : "DOUBLE";
            StringBuilder sql = new StringBuilder();
            sql.AppendLine("CREATE TABLE IF NOT EXISTS pp_shops (");
            sql.AppendLine("  code VARCHAR(64) NOT NULL PRIMARY KEY,");
            sql.AppendLine("  name VARCHAR(190) NOT NULL,");
            sql.AppendLine("  address VARCHAR(255) NOT NULL DEFAULT '',");
            sql.AppendLine("  phone VARCHAR(64) NOT NULL DEFAULT '',");
            sql.AppendLine("  currency VARCHAR(8) NOT NULL DEFAULT '',");
            sql.AppendLine("  vat " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  service_charge " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  synced_at VARCHAR(26) NOT NULL");
            sql.AppendLine(");");
            sql.AppendLine("CREATE TABLE IF NOT EXISTS pp_categories (");
            sql.AppendLine("  shop_code VARCHAR(64) NOT NULL,");
            sql.AppendLine("  name VARCHAR(190) NOT NULL,");
            sql.AppendLine("  color VARCHAR(16) NOT NULL DEFAULT '',");
            sql.AppendLine("  sort_order INTEGER NOT NULL DEFAULT 0,");
            sql.AppendLine("  PRIMARY KEY (shop_code, name)");
            sql.AppendLine(");");
            sql.AppendLine("CREATE TABLE IF NOT EXISTS pp_products (");
            sql.AppendLine("  shop_code VARCHAR(64) NOT NULL,");
            sql.AppendLine("  barcode VARCHAR(64) NOT NULL DEFAULT '',");
            sql.AppendLine("  description VARCHAR(190) NOT NULL,");
            sql.AppendLine("  unit VARCHAR(32) NOT NULL DEFAULT '',");
            sql.AppendLine("  qty " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  low_stock_level " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  price1 " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  price2 " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  price3 " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  cost " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  category_name VARCHAR(190) NOT NULL DEFAULT '',");
            sql.AppendLine("  image_filename VARCHAR(255) NOT NULL DEFAULT '',");
            sql.AppendLine("  active INTEGER NOT NULL DEFAULT 1,");
            sql.AppendLine("  updated_at VARCHAR(26) NOT NULL DEFAULT '',");
            sql.AppendLine("  PRIMARY KEY (shop_code, barcode, description)");
            sql.AppendLine(");");
            sql.AppendLine("CREATE TABLE IF NOT EXISTS pp_sales (");
            sql.AppendLine("  shop_code VARCHAR(64) NOT NULL,");
            sql.AppendLine("  receipt_no VARCHAR(64) NOT NULL,");
            sql.AppendLine("  created_at VARCHAR(26) NOT NULL DEFAULT '',");
            sql.AppendLine("  price_tier INTEGER NOT NULL DEFAULT 1,");
            sql.AppendLine("  subtotal " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  discount " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  service_charge " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  vat_amount " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  total " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  paid " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  change_amount " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  payment_method VARCHAR(32) NOT NULL DEFAULT '',");
            sql.AppendLine("  note VARCHAR(255) NOT NULL DEFAULT '',");
            sql.AppendLine("  cashier_name VARCHAR(190) NOT NULL DEFAULT '',");
            sql.AppendLine("  PRIMARY KEY (shop_code, receipt_no)");
            sql.AppendLine(");");
            sql.AppendLine("CREATE TABLE IF NOT EXISTS pp_sale_items (");
            sql.AppendLine("  shop_code VARCHAR(64) NOT NULL,");
            sql.AppendLine("  receipt_no VARCHAR(64) NOT NULL,");
            sql.AppendLine("  line_no INTEGER NOT NULL,");
            sql.AppendLine("  barcode VARCHAR(64) NOT NULL DEFAULT '',");
            sql.AppendLine("  description VARCHAR(190) NOT NULL DEFAULT '',");
            sql.AppendLine("  unit VARCHAR(32) NOT NULL DEFAULT '',");
            sql.AppendLine("  qty " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  unit_price " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  line_total " + number + " NOT NULL DEFAULT 0,");
            sql.AppendLine("  PRIMARY KEY (shop_code, receipt_no, line_no)");
            sql.AppendLine(");");
            return sql.ToString();
        }

        // ------------------------------------------------------------ data ----

        private static void UpsertShop(DbConnection connection, DbTransaction transaction, Shop shop, bool pg)
        {
            string sql = "INSERT INTO pp_shops (code, name, address, phone, currency, vat, service_charge, synced_at) VALUES (" +
                Lit(shop.Code) + ", " + Lit(shop.Name) + ", " + Lit(shop.Address) + ", " + Lit(shop.Phone) + ", " +
                Lit(shop.CurrencySymbol) + ", " + Num(shop.VatPercent) + ", " + Num(shop.ServiceChargePercent) + ", " +
                Lit(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)) + ")";
            sql += pg
                ? " ON CONFLICT (code) DO UPDATE SET name = EXCLUDED.name, address = EXCLUDED.address, phone = EXCLUDED.phone, currency = EXCLUDED.currency, vat = EXCLUDED.vat, service_charge = EXCLUDED.service_charge, synced_at = EXCLUDED.synced_at"
                : " ON DUPLICATE KEY UPDATE name = VALUES(name), address = VALUES(address), phone = VALUES(phone), currency = VALUES(currency), vat = VALUES(vat), service_charge = VALUES(service_charge), synced_at = VALUES(synced_at)";
            Execute(connection, transaction, sql);
        }

        private static int SyncCategories(DbConnection connection, DbTransaction transaction, Shop shop,
            List<Category> categories, bool pg)
        {
            int count = 0;
            foreach (Category category in categories)
            {
                string sql = "INSERT INTO pp_categories (shop_code, name, color, sort_order) VALUES (" +
                    Lit(shop.Code) + ", " + Lit(category.Name) + ", " + Lit(category.Color) + ", " +
                    category.SortOrder.ToString(CultureInfo.InvariantCulture) + ")";
                sql += pg
                    ? " ON CONFLICT (shop_code, name) DO UPDATE SET color = EXCLUDED.color, sort_order = EXCLUDED.sort_order"
                    : " ON DUPLICATE KEY UPDATE color = VALUES(color), sort_order = VALUES(sort_order)";
                Execute(connection, transaction, sql);
                count++;
            }
            return count;
        }

        private static int SyncProducts(DbConnection connection, DbTransaction transaction, Shop shop,
            List<Product> products, bool pg, Action<string> progress, Action<int> percent)
        {
            int count = 0;
            foreach (Product product in products)
            {
                string sql = "INSERT INTO pp_products (shop_code, barcode, description, unit, qty, low_stock_level, price1, price2, price3, cost, category_name, image_filename, active, updated_at) VALUES (" +
                    Lit(shop.Code) + ", " + Lit(product.Barcode) + ", " + Lit(product.Description) + ", " + Lit(product.Unit) + ", " +
                    Num(product.Qty) + ", " + Num(product.LowStockLevel) + ", " + Num(product.Price1) + ", " + Num(product.Price2) + ", " +
                    Num(product.Price3) + ", " + Num(product.Cost) + ", " + Lit(product.CategoryName) + ", " + Lit(product.ImageFilename) + ", " +
                    (product.Active ? "1" : "0") + ", " + Lit(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)) + ")";
                sql += pg
                    ? " ON CONFLICT (shop_code, barcode, description) DO UPDATE SET unit = EXCLUDED.unit, qty = EXCLUDED.qty, low_stock_level = EXCLUDED.low_stock_level, price1 = EXCLUDED.price1, price2 = EXCLUDED.price2, price3 = EXCLUDED.price3, cost = EXCLUDED.cost, category_name = EXCLUDED.category_name, image_filename = EXCLUDED.image_filename, active = EXCLUDED.active, updated_at = EXCLUDED.updated_at"
                    : " ON DUPLICATE KEY UPDATE unit = VALUES(unit), qty = VALUES(qty), low_stock_level = VALUES(low_stock_level), price1 = VALUES(price1), price2 = VALUES(price2), price3 = VALUES(price3), cost = VALUES(cost), category_name = VALUES(category_name), image_filename = VALUES(image_filename), active = VALUES(active), updated_at = VALUES(updated_at)";
                Execute(connection, transaction, sql);
                count++;
                if (progress != null && count % 25 == 0) progress("Products: " + count + " / " + products.Count);
                Report(percent, 20 + (int)(35d * count / Math.Max(1, products.Count)));
            }
            return count;
        }

        private static int SyncSales(DbConnection connection, DbTransaction transaction, Shop shop,
            List<SaleExport> sales, bool pg, Action<string> progress, Action<int> percent, out int itemCount)
        {
            int count = 0;
            itemCount = 0;
            foreach (SaleExport sale in sales)
            {
                string sql = "INSERT INTO pp_sales (shop_code, receipt_no, created_at, price_tier, subtotal, discount, service_charge, vat_amount, total, paid, change_amount, payment_method, note, cashier_name) VALUES (" +
                    Lit(shop.Code) + ", " + Lit(sale.ReceiptNo) + ", " + Lit(sale.CreatedAt) + ", " +
                    sale.PriceTier.ToString(CultureInfo.InvariantCulture) + ", " + Num(sale.Subtotal) + ", " + Num(sale.Discount) + ", " +
                    Num(sale.ServiceCharge) + ", " + Num(sale.VatAmount) + ", " + Num(sale.Total) + ", " + Num(sale.Paid) + ", " +
                    Num(sale.Change) + ", " + Lit(sale.PaymentMethod) + ", " + Lit(sale.Note) + ", " + Lit(sale.CashierName) + ")";
                sql += pg
                    ? " ON CONFLICT (shop_code, receipt_no) DO UPDATE SET created_at = EXCLUDED.created_at, price_tier = EXCLUDED.price_tier, subtotal = EXCLUDED.subtotal, discount = EXCLUDED.discount, service_charge = EXCLUDED.service_charge, vat_amount = EXCLUDED.vat_amount, total = EXCLUDED.total, paid = EXCLUDED.paid, change_amount = EXCLUDED.change_amount, payment_method = EXCLUDED.payment_method, note = EXCLUDED.note, cashier_name = EXCLUDED.cashier_name"
                    : " ON DUPLICATE KEY UPDATE created_at = VALUES(created_at), price_tier = VALUES(price_tier), subtotal = VALUES(subtotal), discount = VALUES(discount), service_charge = VALUES(service_charge), vat_amount = VALUES(vat_amount), total = VALUES(total), paid = VALUES(paid), change_amount = VALUES(change_amount), payment_method = VALUES(payment_method), note = VALUES(note), cashier_name = VALUES(cashier_name)";
                Execute(connection, transaction, sql);

                Execute(connection, transaction, "DELETE FROM pp_sale_items WHERE shop_code = " + Lit(shop.Code) +
                    " AND receipt_no = " + Lit(sale.ReceiptNo));
                int lineNo = 0;
                foreach (SaleLineExport line in sale.Lines)
                {
                    lineNo++;
                    Execute(connection, transaction, "INSERT INTO pp_sale_items (shop_code, receipt_no, line_no, barcode, description, unit, qty, unit_price, line_total) VALUES (" +
                        Lit(shop.Code) + ", " + Lit(sale.ReceiptNo) + ", " + lineNo.ToString(CultureInfo.InvariantCulture) + ", " +
                        Lit(line.Barcode) + ", " + Lit(line.Description) + ", " + Lit(line.Unit) + ", " +
                        Num(line.Qty) + ", " + Num(line.UnitPrice) + ", " + Num(line.LineTotal) + ")");
                    itemCount++;
                }
                count++;
                if (progress != null && count % 25 == 0) progress("Sales: " + count + " / " + sales.Count);
                Report(percent, 55 + (int)(20d * count / Math.Max(1, sales.Count)));
            }
            return count;
        }

        private static void Report(Action<int> percent, int value)
        {
            if (percent == null) return;
            if (value < 0) value = 0;
            if (value > 100) value = 100;
            percent(value);
        }

        // ---------------------------------------------------------- helpers ----

        private static void Execute(DbConnection connection, DbTransaction transaction, string sql)
        {
            using (System.Data.Common.DbCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = sql;
                command.CommandTimeout = 60;
                command.ExecuteNonQuery();
            }
        }

        private static string Num(double value)
        {
            return value.ToString("0.####", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Quote a text value for the target engine. PostgreSQL runs with
        /// standard_conforming_strings on, so backslashes stay literal; MySQL
        /// needs them escaped.
        /// </summary>
        private static string Lit(string value)
        {
            string text = value ?? "";
            if (_postgres)
            {
                return "'" + text.Replace("'", "''") + "'";
            }
            StringBuilder builder = new StringBuilder("'");
            foreach (char character in text)
            {
                switch (character)
                {
                    case '\0': builder.Append("\\0"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\'': builder.Append("\\'"); break;
                    case '"': builder.Append("\\\""); break;
                    case '\u001a': builder.Append("\\Z"); break;
                    default: builder.Append(character); break;
                }
            }
            builder.Append("'");
            return builder.ToString();
        }

        [ThreadStatic]
        private static bool _postgres;
    }
}
