using System;
using System.Collections.Generic;
using System.Drawing;
using PowerPosWin;

internal static class PreSaleBillTest
{
    private static int Main()
    {
        Shop shop = new Shop();
        shop.Name = "PowerPOS Demo Shop";
        shop.Address = "128 Sukhumvit Road, Bangkok 10110";
        shop.Phone = "02 123 4567";
        shop.PromptPayId = "0812345678";
        shop.PromptPayName = "PowerPOS Shop";
        shop.CurrencySymbol = "฿";
        shop.VatPercent = 7;
        shop.ImagePath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "shop-logo.png");

        User user = new User();
        user.FullName = "Alex Morgan";

        List<CartLine> lines = new List<CartLine>();
        CartLine line = new CartLine();
        line.Name = "29 Basil Chicken";
        line.Unit = "plate";
        line.Price = 139;
        line.Qty = 1;
        lines.Add(line);
        line = new CartLine();
        line.Name = "33 Sweet Basil Pork";
        line.Unit = "plate";
        line.Price = 139;
        line.Qty = 2;
        lines.Add(line);

        PreSaleBill bill = new PreSaleBill();
        bill.Shop = shop;
        bill.User = user;
        bill.Lines = lines;
        bill.Discount = 10;
        bill.PriceTier = 1;
        bill.Totals = CartMath.Compute(CartMath.Subtotal(lines), 10, 0, 7);
        bill.CreatedAt = DateTime.Now;

        float height = PreSaleBillRenderer.Measure(bill);
        using (Bitmap bitmap = new Bitmap(280, (int)Math.Ceiling(height), System.Drawing.Imaging.PixelFormat.Format32bppArgb))
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.White);
            PreSaleBillRenderer.Draw(graphics, 0, 0, 280, bill);
            bitmap.Save("tests\\presale-bill.png", System.Drawing.Imaging.ImageFormat.Png);
        }
        Console.WriteLine("PreSaleBill render OK: " + height + "px");
        return 0;
    }
}
