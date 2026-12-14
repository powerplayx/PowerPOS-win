using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace PowerPosWin
{
    public sealed class ZipExportResult
    {
        public int Photos;
        public int Missing;
        public string Path = "";
        public long SizeBytes;
    }

    /// <summary>
    /// Packs every stored product photo into a ZIP using the same folder and file
    /// naming convention as the web store:
    /// store/&lt;shop&gt;/&lt;category&gt;/&lt;barcode&gt;_&lt;description&gt;_&lt;qty&gt;_&lt;unit&gt;_&lt;p1&gt;_&lt;p2&gt;_&lt;p3&gt;.jpg
    /// </summary>
    public static class StoreZipExporter
    {
        public static ZipExportResult Export(Shop shop, IList<Category> categories, IList<Product> products, string zipPath)
        {
            if (string.IsNullOrEmpty(zipPath)) throw new DataException("Choose where to save the ZIP file.");
            if (products == null) throw new DataException("No products to export.");

            Dictionary<long, string> slugs = new Dictionary<long, string>();
            if (categories != null)
            {
                foreach (Category category in categories) slugs[category.Id] = Repo.Slugify(category.Slug);
            }
            string shopSlug = Repo.Slugify(shop == null ? "shop" : shop.Code);

            string directory = System.IO.Path.GetDirectoryName(zipPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            if (File.Exists(zipPath)) File.Delete(zipPath);

            ZipExportResult result = new ZipExportResult();
            result.Path = zipPath;
            using (ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                foreach (Product product in products)
                {
                    if (product == null || string.IsNullOrEmpty(product.ImagePath)) continue;
                    string full = AppEnv.ResolveImage(product.ImagePath);
                    if (string.IsNullOrEmpty(full) || !File.Exists(full))
                    {
                        result.Missing++;
                        continue;
                    }
                    string categorySlug;
                    if (!product.CategoryId.HasValue || !slugs.TryGetValue(product.CategoryId.Value, out categorySlug))
                        categorySlug = "uncategorized";
                    string entryName = "store/" + shopSlug + "/" + categorySlug + "/" + WebImageUploader.BuildFilename(product);
                    ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                    using (Stream output = entry.Open())
                    using (FileStream input = File.OpenRead(full))
                    {
                        input.CopyTo(output);
                    }
                    result.Photos++;
                }
            }
            try { result.SizeBytes = new FileInfo(zipPath).Length; } catch (Exception) { }
            return result;
        }
    }
}
