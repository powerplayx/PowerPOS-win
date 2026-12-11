using System;
using System.Drawing;
using PowerPosWin;

internal static class PromptPayTest
{
    private static int Main()
    {
        PromptPayAccount phone = PromptPay.Parse("0812345678");
        if (phone == null || phone.Display != "0812345678" || phone.Subtag != "01") return 1;
        PromptPayAccount national = PromptPay.Parse("1234567890123");
        if (national == null || national.Subtag != "02") return 2;
        PromptPayAccount wallet = PromptPay.Parse("123456789012345");
        if (wallet == null || wallet.Subtag != "03") return 3;
        if (PromptPay.Parse("123") != null) return 4;

        string payload = PromptPay.BuildPayload("0812345678", 100.00);
        if (string.IsNullOrEmpty(payload)) return 5;
        if (!payload.StartsWith("000201")) return 6;
        if (!payload.Contains("5303764")) return 7;
        if (!payload.Contains("5406100.00")) return 8;
        if (payload.Length < 40 || !payload.EndsWith(PromptPay.Crc16(payload.Substring(0, payload.Length - 4)))) return 9;

        Bitmap qr = PromptPay.CreateQr(payload, 6);
        if (qr == null || qr.Width < 100) return 10;
        qr.Save("tests\\promptpay-test.png", System.Drawing.Imaging.ImageFormat.Png);
        qr.Dispose();
        Console.WriteLine("PromptPay test OK; payload=" + payload);
        return 0;
    }
}
