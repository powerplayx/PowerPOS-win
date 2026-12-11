using System;
using System.Drawing;
using System.IO;
using PowerPosWin;

internal static class CategoryDeleteTest
{
    private static int Main()
    {
        Repo repo = Bootstrap.Initialize(false);
        Shop shop = repo.GetShop();
        if (shop == null) throw new Exception("shop missing");
        Category category = repo.EnsureCategory(shop.Id, "Delete Test", "#123456");
        string source = Path.Combine(AppEnv.DataDir, "123_Test_1_10_10_10.jpg");
        using (Bitmap image = new Bitmap(32, 32))
        {
            using (Graphics g = Graphics.FromImage(image)) g.Clear(Color.Orange);
            image.Save(source, System.Drawing.Imaging.ImageFormat.Jpeg);
        }
        ImportOutcome outcome = repo.ImportPhoto(shop, category, source, true, 1);
        if (!outcome.Ok) throw new Exception("import failed: " + outcome.Message);
        Product product = null;
        foreach (Product item in repo.GetProducts(shop.Id))
            if (item.CategoryId == category.Id) { product = item; break; }
        if (product == null) throw new Exception("product not in category");
        string imagePath = AppEnv.ResolveImage(product.ImagePath);
        if (!File.Exists(imagePath)) throw new Exception("source image missing");
        CategoryDeleteResult result = repo.DeleteCategory(shop.Id, category.Id);
        if (File.Exists(imagePath)) throw new Exception("image was not deleted");
        if (result.ImagesDeleted != 1) throw new Exception("image count " + result.ImagesDeleted);
        Product after = repo.GetProduct(product.Id);
        if (after == null || after.CategoryId.HasValue || after.ImagePath.Length != 0)
            throw new Exception("product was not uncategorised/cleared");
        if (repo.GetCategory(category.Id) != null) throw new Exception("category still exists");
        Console.WriteLine("CategoryDelete test OK: image removed, products moved to Uncategorised, bytes=" + result.BytesFreed);
        return 0;
    }
}
