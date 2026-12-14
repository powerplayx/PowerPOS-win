using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace PowerPosWin
{
    internal static class SelfTest
    {
        private static int _checks;
        private static int _failures;

        private static void Check(string label, bool condition, string detail)
        {
            _checks++;
            if (condition)
            {
                Console.WriteLine("  OK   " + label);
            }
            else
            {
                _failures++;
                Console.WriteLine("  FAIL " + label + (string.IsNullOrEmpty(detail) ? "" : "  -> " + detail));
            }
        }

        private static int Main(string[] args)
        {
            Console.WriteLine("PowerPOS win - data layer self-test");
            TestParser();
            TestTotals();
            TestDatabase();
            Console.WriteLine();
            Console.WriteLine(_checks + " checks, " + _failures + " failure(s).");
            return _failures == 0 ? 0 : 1;
        }

        private static void TestParser()
        {
            Console.WriteLine("Filename parser");
            ParsedImage valid = ImageParser.Parse("885100100001_Pad Thai_24_plate_89.00_95.00_105.00.jpg");
            Check("valid filename parses", valid.Ok, valid.Error);
            Check("barcode", valid.Barcode == "885100100001", valid.Barcode);
            Check("description", valid.Description == "Pad Thai", valid.Description);
            Check("quantity", valid.Qty == 24d, valid.Qty.ToString());
            Check("unit", valid.Unit == "plate", valid.Unit);
            Check("prices", valid.Price1 == 89d && valid.Price2 == 95d && valid.Price3 == 105d, "");

            Check("underscore in description rejected", !ImageParser.Parse("123_Test_Product_Deluxe_5_pcs_10_20_30.jpg").Ok, "");
            ParsedImage upper = ImageParser.Parse("ABC-1_Coffee 2.5_5_pcs_10_20_30.JPEG");
            Check("uppercase JPEG accepted", upper.Ok && upper.Description == "Coffee 2.5", upper.Error);
            ParsedImage dec = ImageParser.Parse("ABC-1_Coffee 2.5_2.5_kg_100.50_110_120.jpg");
            Check("decimal qty and prices", dec.Ok && dec.Qty == 2.5d && dec.Price1 == 100.5d, dec.Error);
            ParsedImage neg = ImageParser.Parse("123_Test Item_-5_pcs_10_20_30.jpg");
            Check("negative qty accepted", neg.Ok && neg.Qty == -5d, neg.Error);
            ParsedImage blank = ImageParser.Parse("123_Test Item_5__10_20_30.jpg");
            Check("blank unit accepted", blank.Ok && blank.Unit == "", blank.Error);
            ParsedImage noUnit = ImageParser.Parse("123_Test Item_5_10_20_30.jpg");
            Check("omitted unit accepted", noUnit.Ok && noUnit.Unit == "" && noUnit.Qty == 5d, noUnit.Error);
            ParsedImage single = ImageParser.Parse("123_Test_5_10_20_30.jpg");
            Check("six field filename accepted", single.Ok && single.Unit == "" && single.Description == "Test", single.Error);
            ParsedImage numeric = ImageParser.Parse("123_Test 2024_5_10_20_30.jpg");
            Check("numeric words preserved", numeric.Ok && numeric.Description == "Test 2024" && numeric.Qty == 5d, numeric.Error);

            string[] rejected = new string[]
            {
                "photo.png", "only_two_parts.jpg", "123_Test_5_pcs_10_20.jpg",
                "123_Test_5_pcs_10_abc_30.jpg", "123_Bad_5_pcs_10_20_30.png",
                "123_Test_Product_5_pcs_10_20_30.jpg", "123_Test_5_pcs_10_20_30.txt"
            };
            foreach (string name in rejected) Check("rejects " + name, !ImageParser.Parse(name).Ok, "");
            Check("canonical name", ImageParser.CanonicalFilename("Pad Thai") == "Pad Thai.jpg", ImageParser.CanonicalFilename("Pad Thai"));
        }

        private static void TestTotals()
        {
            Console.WriteLine("Totals");
            OrderTotals totals = CartMath.Compute(100d, 10d, 10d, 7d);
            Check("subtotal", totals.Subtotal == 100d, totals.Subtotal.ToString());
            Check("discount", totals.Discount == 10d, totals.Discount.ToString());
            Check("service 9.00", totals.ServiceCharge == 9d, totals.ServiceCharge.ToString());
            Check("vat 6.93", totals.VatAmount == 6.93d, totals.VatAmount.ToString());
            Check("total 105.93", totals.Total == 105.93d, totals.Total.ToString());
            Check("discount capped at subtotal", CartMath.Compute(50d, 80d, 0d, 0d).Discount == 50d, "");
            Check("money format", Money.Format(1234.5d, "฿") == "฿1,234.50", Money.Format(1234.5d, "฿"));
            Check("qty format whole", Quantity.Format(24d) == "24", Quantity.Format(24d));
            Check("qty format decimal", Quantity.Format(2.5d) == "2.5", Quantity.Format(2.5d));
        }

        private static string SaveTestPhoto(string directory, string name, Color color)
        {
            string path = Path.Combine(directory, name + "-photo.jpg");
            using (Bitmap bitmap = new Bitmap(240, 180))
            {
                using (Graphics graphics = Graphics.FromImage(bitmap)) graphics.Clear(color);
                bitmap.Save(path, ImageFormat.Jpeg);
            }
            return path;
        }

        private static void TestDatabase()
        {
            Console.WriteLine("Database, hold and checkout");
            string dataDir = Path.Combine(Path.GetTempPath(), "powerpos-selftest-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("POWERPOS_DATA_DIR", dataDir);
            try
            {
                Repo repo = Bootstrap.Initialize(false);
                Check("database created", File.Exists(AppEnv.DbPath), AppEnv.DbPath);
                Check("engine version", repo.Database.EngineVersion.Length > 0, repo.Database.EngineVersion);

                User admin = repo.Authenticate("admin", "admin123");
                Check("admin login", admin != null && admin.IsAdmin, "");
                Check("wrong password rejected", repo.Authenticate("admin", "nope") == null, "");

                Shop shop = repo.GetShop();
                Check("shop exists", shop != null && shop.Id > 0, "");
                Check("default vat", shop.VatPercent == 7d, shop.VatPercent.ToString());

                Category category = repo.EnsureCategory(shop.Id, "Noodles", "#12856F");
                Check("category created", category.Id > 0, "");
                Check("category slug", category.Slug == "noodles", category.Slug);

                string photo = Path.Combine(dataDir, "885100100001_Pad Thai_24_plate_89.00_95.00_105.00.jpg");
                using (Bitmap bitmap = new Bitmap(320, 240))
                {
                    using (Graphics graphics = Graphics.FromImage(bitmap)) graphics.Clear(Color.FromArgb(220, 120, 70));
                    bitmap.Save(photo, ImageFormat.Jpeg);
                }
                ImportOutcome outcome = repo.ImportPhoto(shop, category, photo, true, admin.Id);
                Check("photo imported", outcome.Ok, outcome.Message);
                List<Product> products = repo.GetProducts(shop.Id);
                Check("one product", products.Count == 1, products.Count.ToString());
                Check("product fields", products[0].Description == "Pad Thai" && products[0].Qty == 24d && products[0].Price1 == 89d, "");
                Check("product image copied", File.Exists(AppEnv.ResolveImage(products[0].ImagePath)), products[0].ImagePath);

                Product product = products[0];
                List<CartLine> lines = new List<CartLine>();
                CartLine line = new CartLine();
                line.LineId = "line-1";
                line.ProductId = product.Id;
                line.Name = product.Description;
                line.Price = product.Price1;
                line.Qty = 2d;
                line.Stock = product.Qty;
                lines.Add(line);

                PendingBill held = repo.HoldBill(shop.Id, admin.Id, 1, lines, 10d, "  Table 5 - John  ", DateTime.Now);
                Check("bill held", held.Id > 0, "");
                Check("hold note trimmed", held.Note == "Table 5 - John", held.Note);
                Check("pending count", repo.CountPending(shop.Id) == 1, "");
                List<PendingBill> pending = repo.GetPendingBills(shop.Id);
                Check("pending list payload", pending.Count == 1 && pending[0].Items.Count == 1 && pending[0].Discount == 10d, "");
                Check("pending total net of discount", pending[0].Total == 168d, pending[0].Total.ToString());

                PendingBill resumed = repo.TakePendingBill(shop.Id, held.Id);
                Check("bill resumed", resumed != null && resumed.Items.Count == 1, "");
                Check("pending cleared after resume", repo.CountPending(shop.Id) == 0, "");

                SaleRequest request = new SaleRequest();
                request.ShopId = shop.Id;
                request.UserId = admin.Id;
                request.PriceTier = 1;
                request.Items = lines;
                request.Discount = 10d;
                request.Paid = 200d;
                request.PaymentMethod = "cash";
                request.Note = "Table 5";
                SaleResult sale = repo.Checkout(request, shop);
                Check("sale receipt number", sale.ReceiptNo.StartsWith("POWERPOS-"), sale.ReceiptNo);
                Check("sale total", sale.Total == 179.76d, sale.Total.ToString());
                Check("sale change", sale.Change == 20.24d, sale.Change.ToString());
                Check("stock decremented", repo.GetProduct(product.Id).Qty == 22d, repo.GetProduct(product.Id).Qty.ToString());
                Check("sale item stored", sale.LineNames.Count == 1 && sale.LineNames[0] == "Pad Thai", "");

                bool insufficient = false;
                try
                {
                    SaleRequest bad = new SaleRequest();
                    bad.ShopId = shop.Id;
                    bad.UserId = admin.Id;
                    bad.Items = lines;
                    bad.Paid = 10d;
                    repo.Checkout(bad, shop);
                }
                catch (DataException) { insufficient = true; }
                Check("insufficient cash rejected", insufficient, "");

                bool overstock = false;
                try
                {
                    List<CartLine> tooMany = new List<CartLine>();
                    CartLine big = new CartLine();
                    big.ProductId = product.Id;
                    big.Qty = 999d;
                    tooMany.Add(big);
                    SaleRequest bad2 = new SaleRequest();
                    bad2.ShopId = shop.Id;
                    bad2.UserId = admin.Id;
                    bad2.Items = tooMany;
                    bad2.Paid = 100000d;
                    repo.Checkout(bad2, shop);
                }
                catch (DataException) { overstock = true; }
                Check("over-stock rejected", overstock, "");

                DayStats stats = repo.GetDayStats(shop.Id);
                Check("day stats", stats.BillCount == 1 && stats.Revenue == 179.76d, stats.Revenue.ToString());
                Check("recent sales", repo.GetRecentSales(shop.Id, 5).Count == 1, "");

                string productImage = AppEnv.ResolveImage(product.ImagePath);
                CategoryDeleteResult categoryDelete = repo.DeleteCategory(shop.Id, category.Id);
                Check("category deletion removed product", categoryDelete.ProductsDeleted == 1, categoryDelete.ProductsDeleted.ToString());
                Check("category deletion removed photo", categoryDelete.ImagesDeleted == 1 && !File.Exists(productImage), productImage);
                Check("deleted product is inactive", !repo.GetProduct(product.Id).Active, "");
                Check("deleted product hidden from register", repo.GetProducts(shop.Id).Count == 0, "");
                Check("category no longer listed", repo.GetCategories(shop.Id).Count == 0, "");
                Check("sales history survives category deletion", repo.GetRecentSales(shop.Id, 5).Count == 1, "");

                // Product editor photo: upload on create, replace, rename and remove.
                Category photoCategory = repo.EnsureCategory(shop.Id, "Photo test", "#2D62B7");
                string firstSource = SaveTestPhoto(dataDir, "first", Color.FromArgb(30, 120, 200));
                Product photoProduct = repo.CreateProduct(new Product
                {
                    ShopId = shop.Id,
                    CategoryId = photoCategory.Id,
                    Description = "Photo Dish",
                    Barcode = "PHOTO-1",
                    Qty = 3d,
                    Price1 = 10d
                }, admin.Id, firstSource);
                string firstStored = AppEnv.ResolveImage(photoProduct.ImagePath);
                Check("photo stored on create", photoProduct.ImagePath.Length > 0 && File.Exists(firstStored), photoProduct.ImagePath);
                Check("photo folder follows category", photoProduct.ImagePath.Replace('\\', '/').StartsWith("store/powerpos/photo-test/"), photoProduct.ImagePath);
                Check("photo filename follows description", photoProduct.ImagePath.EndsWith("/Photo Dish.jpg"), photoProduct.ImagePath);

                string secondSource = SaveTestPhoto(dataDir, "second", Color.FromArgb(200, 90, 30));
                Product replaced = repo.UpdateProduct(new Product
                {
                    Id = photoProduct.Id,
                    ShopId = shop.Id,
                    CategoryId = photoCategory.Id,
                    Description = "Photo Dish",
                    Barcode = "PHOTO-1",
                    Qty = 3d,
                    Price1 = 12d
                }, false, admin.Id, secondSource, false);
                Check("photo replaced in place", replaced.ImagePath == photoProduct.ImagePath && File.Exists(firstStored), replaced.ImagePath);
                Check("photo change keeps prices", replaced.Price1 == 12d, replaced.Price1.ToString());

                string thirdSource = SaveTestPhoto(dataDir, "third", Color.FromArgb(20, 150, 90));
                Product renamed = repo.UpdateProduct(new Product
                {
                    Id = photoProduct.Id,
                    ShopId = shop.Id,
                    CategoryId = photoCategory.Id,
                    Description = "Photo Dish Deluxe",
                    Barcode = "PHOTO-1",
                    Qty = 3d,
                    Price1 = 12d
                }, false, admin.Id, thirdSource, false);
                Check("photo renamed with description", renamed.ImagePath.EndsWith("/Photo Dish Deluxe.jpg"), renamed.ImagePath);
                Check("replaced photo file removed", !File.Exists(firstStored), firstStored);
                Check("new photo file exists", File.Exists(AppEnv.ResolveImage(renamed.ImagePath)), renamed.ImagePath);

                Product withoutPhoto = repo.UpdateProduct(new Product
                {
                    Id = photoProduct.Id,
                    ShopId = shop.Id,
                    CategoryId = null,
                    Description = "Photo Dish Deluxe",
                    Barcode = "PHOTO-1",
                    Qty = 3d,
                    Price1 = 12d
                }, false, admin.Id, null, true);
                Check("photo removed", withoutPhoto.ImagePath.Length == 0 && withoutPhoto.ImageFilename.Length == 0, withoutPhoto.ImagePath);
                Check("removed photo file deleted", !File.Exists(AppEnv.ResolveImage(renamed.ImagePath)), renamed.ImagePath);

                // Scan view: the barcode/QR preference is remembered between scans.
                string scanPreference = Path.Combine(dataDir, "scan-code.txt");
                ScanDisplay.ShowQr = true;
                Check("scan preference saved as QR", File.ReadAllText(scanPreference).Trim() == "qr", "");
                ScanDisplay.Reset();
                Check("scan preference restored as QR", ScanDisplay.ShowQr, "");
                ScanDisplay.ShowQr = false;
                Check("scan preference saved as barcode", File.ReadAllText(scanPreference).Trim() == "barcode", "");
                ScanDisplay.Reset();
                Check("scan preference restored as barcode", !ScanDisplay.ShowQr, "");

                // Bill note running numbers: every new order reserves a fresh number.
                long runFirst = repo.NextBillRun(shop.Id);
                long runSecond = repo.NextBillRun(shop.Id);
                Check("bill run number increases", runSecond == runFirst + 1, runFirst + "," + runSecond);
                Check("bill run numbers are persisted", repo.NextBillRun(shop.Id) == runSecond + 1, "");

                // Photo upload filename convention for the PHP endpoint.
                Product webProduct = new Product();
                webProduct.Barcode = "885100100010";
                webProduct.Description = "Fresh Lime Soda";
                webProduct.Unit = "glass";
                webProduct.Qty = 46d;
                webProduct.Price1 = 39d;
                webProduct.Price2 = 45d;
                webProduct.Price3 = 49d;
                string webName = WebImageUploader.BuildFilename(webProduct);
                Check("upload filename uses underscores", webName == "885100100010_Fresh Lime Soda_46_glass_39.00_45.00_49.00.jpg", webName);

                Product webNoUnit = new Product();
                webNoUnit.Barcode = "123";
                webNoUnit.Description = "Test_Item Deluxe";
                webNoUnit.Qty = 5d;
                webNoUnit.Price1 = 10d;
                string webName2 = WebImageUploader.BuildFilename(webNoUnit);
                Check("upload filename keeps spaces and empty unit", webName2 == "123_Test Item Deluxe_5__10.00_0.00_0.00.jpg", webName2);

                // settings.sync export/import round trip.
                SyncSettings exported = new SyncSettings();
                exported.Engine = SyncEngine.MariaDb;
                exported.Host = "192.168.1.104";
                exported.Port = 3306;
                exported.Database = "local_powerpos_ent";
                exported.User = "deck";
                exported.Password = "0000";
                exported.WebUploadUrl = "https://example.test/php-server/upload.php";
                exported.WebUploadKey = "secret-key";
                exported.UploadImages = true;
                string configText = SyncConfigFile.Build(exported);
                SyncSettings imported;
                string configError;
                bool parsed = SyncConfigFile.TryParse(configText, out imported, out configError);
                Check("settings.sync round trip", parsed && imported.Engine == SyncEngine.MariaDb && imported.Host == "192.168.1.104" &&
                    imported.Port == 3306 && imported.Database == "local_powerpos_ent" && imported.User == "deck" &&
                    imported.Password == "0000" && imported.WebUploadUrl == exported.WebUploadUrl &&
                    imported.WebUploadKey == "secret-key" && imported.UploadImages, configError);

                SyncSettings pgSettings;
                string pgError;
                Check("settings.sync rejects PostgreSQL", !SyncConfigFile.TryParse("engine=PostgreSql\nhost=10.0.0.5\ndatabase=shop\nuser=pos\n", out pgSettings, out pgError) && pgError.Length > 0, pgError);

                SyncSettings broken;
                string brokenError;
                Check("settings.sync rejects missing host", !SyncConfigFile.TryParse("engine=MariaDb\ndatabase=x\nuser=y\n", out broken, out brokenError) && brokenError.Length > 0, brokenError);

                SyncSettings minimal;
                string minimalError;
                Check("settings.sync defaults the port", SyncConfigFile.TryParse("engine=MariaDb\nhost=10.0.0.5\ndatabase=shop\nuser=pos\n", out minimal, out minimalError) && minimal.Port == 3306, minimalError);

                // ZIP export keeps the web-store folder and filename convention.
                Category zipCategory = repo.EnsureCategory(shop.Id, "Zip test", "#12856F");
                string zipSource = SaveTestPhoto(dataDir, "zip", Color.FromArgb(90, 150, 40));
                repo.CreateProduct(new Product
                {
                    ShopId = shop.Id,
                    CategoryId = zipCategory.Id,
                    Description = "Zip Dish",
                    Barcode = "ZIP-1",
                    Qty = 2d,
                    Price1 = 50d
                }, admin.Id, zipSource);
                string zipPath = Path.Combine(dataDir, "store-export.zip");
                ZipExportResult zip = StoreZipExporter.Export(shop, repo.GetCategories(shop.Id), repo.GetProducts(shop.Id), zipPath);
                Check("zip export created a file with photos", File.Exists(zipPath) && zip.Photos >= 1, zipPath);
                using (ZipArchive archive = ZipFile.OpenRead(zipPath))
                {
                    Check("zip keeps the store layout", archive.Entries.Any(e => e.FullName.StartsWith("store/powerpos/zip-test/", StringComparison.OrdinalIgnoreCase)), "");
                    Check("zip uses the sync filename", archive.Entries.Any(e => e.FullName.EndsWith("ZIP-1_Zip Dish_2__50.00_0.00_0.00.jpg", StringComparison.Ordinal)), string.Join(" | ", archive.Entries.Select(e => e.FullName)));
                }
            }
            finally
            {
                try { Directory.Delete(dataDir, true); } catch (Exception) { }
            }
        }
    }
}
