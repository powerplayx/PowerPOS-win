using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace PowerPosWin
{
    public sealed class WebUploadResult
    {
        public bool Ok;
        public int Uploaded;
        public int Skipped;
        public int Failed;
        public string Message = "";
    }

    /// <summary>
    /// Uploads product photos to the PHP endpoint in <c>php-server/upload.php</c>.
    /// Files keep the PHP app's folder convention:
    /// <c>store/&lt;shop&gt;/&lt;category&gt;/&lt;barcode&gt;_&lt;description&gt;_&lt;qty&gt;_&lt;unit&gt;_&lt;p1&gt;_&lt;p2&gt;_&lt;p3&gt;.jpg</c>.
    /// </summary>
    public static class WebImageUploader
    {
        static WebImageUploader()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }
            catch (Exception) { }
        }

        /// <summary>Build the upload filename for a product (underscore separator, spaces inside the description).</summary>
        public static string BuildFilename(Product product)
        {
            if (product == null) return "";
            string barcode = CleanField(product.Barcode, "0000", false);
            string description = CleanField(product.Description, "product", true);
            string qty = Quantity.Format(product.Qty);
            string unit = CleanField(product.Unit, "", true);
            string price1 = product.Price1.ToString("0.00", CultureInfo.InvariantCulture);
            string price2 = product.Price2.ToString("0.00", CultureInfo.InvariantCulture);
            string price3 = product.Price3.ToString("0.00", CultureInfo.InvariantCulture);
            return barcode + "_" + description + "_" + qty + "_" + unit + "_" + price1 + "_" + price2 + "_" + price3 + ".jpg";
        }

        /// <summary>Check the endpoint and token. Throws with a readable message on failure.</summary>
        public static string Ping(string url, string token)
        {
            string address = AppendQuery(url, "ping=1");
            string json = Request(address, token, null, null);
            Dictionary<string, object> map = Json.Decode(json) as Dictionary<string, object>;
            if (map == null) throw new DataException("The photo upload endpoint did not return JSON. Check the URL.");
            bool ok = string.Equals(Json.Str(map, "ok", "false"), "True", StringComparison.OrdinalIgnoreCase);
            if (!ok)
            {
                string error = Json.Str(map, "error", "");
                throw new DataException(error.Length > 0 ? error : "The photo upload endpoint reported that it is not ready.");
            }
            bool writable = string.Equals(Json.Str(map, "writable", "false"), "True", StringComparison.OrdinalIgnoreCase);
            if (!writable)
                throw new DataException("The endpoint answered, but its store folder is not writable. Check config.php and folder permissions.");
            return "Photo upload ready — store: " + Json.Str(map, "store_dir", "?");
        }

        public static WebUploadResult Upload(SyncSettings settings, Shop shop, IList<Category> categories,
            IList<Product> products, Action<string> progress, Action<int> percent = null)
        {
            WebUploadResult result = new WebUploadResult();
            if (settings == null) throw new DataException("Connection settings are missing.");
            if (string.IsNullOrEmpty(settings.WebUploadUrl))
                throw new DataException("Enter the photo upload URL (upload.php) first.");
            if (string.IsNullOrEmpty(settings.WebUploadKey))
                throw new DataException("Enter the photo upload key from php-server/config.php.");

            Dictionary<long, string> slugs = new Dictionary<long, string>();
            if (categories != null)
            {
                foreach (Category category in categories) slugs[category.Id] = Repo.Slugify(category.Slug);
            }
            string shopSlug = Repo.Slugify(shop == null ? "shop" : shop.Code);

            List<Product> withPhoto = new List<Product>();
            foreach (Product product in products)
            {
                if (product != null && !string.IsNullOrEmpty(product.ImagePath)) withPhoto.Add(product);
            }
            if (progress != null) progress("Photos: " + withPhoto.Count + " product photo(s) to upload");
            if (percent != null) percent(76);

            int done = 0;
            foreach (Product product in withPhoto)
            {
                done++;
                string path = AppEnv.ResolveImage(product.ImagePath);
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    result.Failed++;
                    if (progress != null) progress("Photo missing for \"" + product.Description + "\" — skipped");
                    continue;
                }
                string categorySlug;
                if (!product.CategoryId.HasValue || !slugs.TryGetValue(product.CategoryId.Value, out categorySlug))
                    categorySlug = "uncategorized";
                string filename = BuildFilename(product);
                string address = settings.WebUploadUrl;
                address = AppendQuery(address, "shop=" + Uri.EscapeDataString(shopSlug));
                address = AppendQuery(address, "category=" + Uri.EscapeDataString(categorySlug));
                address = AppendQuery(address, "filename=" + Uri.EscapeDataString(filename));
                try
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    string json = Request(address, settings.WebUploadKey, bytes, "image/jpeg");
                    Dictionary<string, object> map = Json.Decode(json) as Dictionary<string, object>;
                    bool skipped = map != null && "True".Equals(Json.Str(map, "skipped", "false"), StringComparison.OrdinalIgnoreCase);
                    if (skipped) result.Skipped++; else result.Uploaded++;
                    if (percent != null) percent(76 + (int)(23d * done / Math.Max(1, withPhoto.Count)));
                    if (progress != null && (done % 10 == 0 || done == withPhoto.Count))
                        progress("Photos: " + done + " / " + withPhoto.Count + " (" + result.Uploaded + " uploaded, " + result.Skipped + " unchanged)");
                }
                catch (Exception exception)
                {
                    result.Failed++;
                    if (progress != null) progress("Photo failed for \"" + product.Description + "\": " + exception.Message);
                }
            }

            result.Ok = result.Failed == 0;
            result.Message = "Photos: " + result.Uploaded + " uploaded, " + result.Skipped + " unchanged" +
                             (result.Failed > 0 ? ", " + result.Failed + " failed" : "") + ".";
            return result;
        }

        // ---------------------------------------------------------- helpers ----

        private static string AppendQuery(string url, string pair)
        {
            string text = (url ?? "").Trim();
            if (text.Length == 0) throw new DataException("Enter the photo upload URL (upload.php) first.");
            return text + (text.IndexOf('?') >= 0 ? "&" : "?") + pair;
        }

        private static string Request(string address, string token, byte[] body, string contentType)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(address);
            request.Method = body == null ? "GET" : "POST";
            request.Headers["X-PowerPOS-Key"] = token ?? "";
            request.Timeout = body == null ? 15000 : 60000;
            request.ReadWriteTimeout = body == null ? 15000 : 60000;
            request.KeepAlive = false;
            if (body != null)
            {
                request.ContentType = contentType ?? "application/octet-stream";
                request.ContentLength = body.Length;
                using (Stream stream = request.GetRequestStream()) stream.Write(body, 0, body.Length);
            }
            try
            {
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
            catch (WebException exception)
            {
                string message = exception.Message;
                if (exception.Response != null)
                {
                    try
                    {
                        using (StreamReader reader = new StreamReader(exception.Response.GetResponseStream(), Encoding.UTF8))
                        {
                            string text = reader.ReadToEnd();
                            Dictionary<string, object> map = Json.Decode(text) as Dictionary<string, object>;
                            string error = map == null ? "" : Json.Str(map, "error", "");
                            if (error.Length > 0) message = error;
                        }
                    }
                    catch (Exception) { }
                }
                throw new DataException("Web upload failed: " + message);
            }
        }

        /// <summary>Sanitise one filename field: no path characters, no underscores in the description.</summary>
        private static string CleanField(string value, string fallback, bool keepSpaces)
        {
            string text = (value ?? "").Trim();
            if (keepSpaces) text = text.Replace('_', ' ');
            StringBuilder builder = new StringBuilder();
            foreach (char character in text)
            {
                if (char.IsControl(character) || "/\\:*?\"<>|".IndexOf(character) >= 0) builder.Append(' ');
                else builder.Append(character);
            }
            text = builder.ToString();
            if (keepSpaces) text = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();
            text = text.Trim(' ', '.');
            if (text.Length > 120) text = text.Substring(0, 120).Trim();
            return text.Length == 0 ? fallback : text;
        }
    }
}
