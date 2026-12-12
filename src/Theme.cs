using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;

namespace PowerPosWin
{
    public enum IconKind
    {
        Search, Cart, Plus, Minus, Close, Trash, Clock, Receipt, Printer, Check,
        ChevronDown, ChevronLeft, ChevronRight, User, Settings, Tag, Barcode,
        Power, Package, Alert, Banknote, Card, Qr, Edit, Upload, Folder, Info,
        Refresh, Lock, Eye, Logout, Store, Trend, Calendar, Mail, Phone, Location
    }

    public enum ButtonVariant
    {
        Primary, Outline, Soft, Ghost, Dark, Danger, Success, Blue, Purple, SuccessSoft
    }

    /// <summary>Design tokens and drawing helpers shared by every screen.</summary>
    public static class Theme
    {
        public static Color Bg = Hex("#F5F3EE");
        public static Color BgDeep = Hex("#ECE9E1");
        public static Color Surface = Hex("#FFFFFF");
        public static Color SurfaceSoft = Hex("#FBFAF7");
        public static Color SurfaceTint = Hex("#F4F1EA");
        public static Color Ink = Hex("#17212B");
        public static Color InkSoft = Hex("#3F4B57");
        public static Color Muted = Hex("#7A838E");
        public static Color MutedLight = Hex("#A4ABB4");
        public static Color Line = Hex("#E7E3DA");
        public static Color LineStrong = Hex("#D8D3C8");
        public static Color Brand = Hex("#FF5A2A");
        public static Color BrandDark = Hex("#E74313");
        public static Color BrandDeep = Hex("#BB3410");
        public static Color BrandSoft = Hex("#FFF0E9");
        public static Color BrandFaint = Hex("#FFF8F4");
        public static Color Navy = Hex("#101A25");
        public static Color NavySoft = Hex("#172533");
        public static Color Green = Hex("#12856F");
        public static Color GreenSoft = Hex("#E7F6F1");
        public static Color Amber = Hex("#B97808");
        public static Color AmberSoft = Hex("#FDF5E2");
        public static Color Red = Hex("#C73F44");
        public static Color RedSoft = Hex("#FDEEEF");
        public static Color Blue = Hex("#2D62B7");
        public static Color BlueSoft = Hex("#EDF3FD");
        public static Color Purple = Hex("#7C5CD6");
        public static Color PurpleSoft = Hex("#F1EDFF");

        public static bool IsDark { get; private set; }

        public static void Apply(bool dark)
        {
            IsDark = dark;
            if (dark)
            {
                Bg = Hex("#0D131B");
                BgDeep = Hex("#080D13");
                Surface = Hex("#18212C");
                SurfaceSoft = Hex("#1F2B38");
                SurfaceTint = Hex("#243140");
                Ink = Hex("#F2F6FA");
                InkSoft = Hex("#C3CDD8");
                Muted = Hex("#8B98A8");
                MutedLight = Hex("#6F7D8D");
                Line = Hex("#2A3746");
                LineStrong = Hex("#3A4A5E");
                Brand = Hex("#FF6A3D");
                BrandDark = Hex("#FF8966");
                BrandDeep = Hex("#FFB199");
                BrandSoft = Hex("#2B1A15");
                BrandFaint = Hex("#211511");
                Navy = Hex("#0C141D");
                NavySoft = Hex("#162431");
                Green = Hex("#37C7A4");
                GreenSoft = Hex("#163229");
                Amber = Hex("#F1B75E");
                AmberSoft = Hex("#342A17");
                Red = Hex("#FF6E76");
                RedSoft = Hex("#3A1C20");
                Blue = Hex("#6BA6FF");
                BlueSoft = Hex("#182B45");
                Purple = Hex("#C4B5FD");
                PurpleSoft = Hex("#241B3D");
            }
            else
            {
                Bg = Hex("#F5F3EE");
                BgDeep = Hex("#ECE9E1");
                Surface = Hex("#FFFFFF");
                SurfaceSoft = Hex("#FBFAF7");
                SurfaceTint = Hex("#F4F1EA");
                Ink = Hex("#17212B");
                InkSoft = Hex("#3F4B57");
                Muted = Hex("#7A838E");
                MutedLight = Hex("#A4ABB4");
                Line = Hex("#E7E3DA");
                LineStrong = Hex("#D8D3C8");
                Brand = Hex("#FF5A2A");
                BrandDark = Hex("#E74313");
                BrandDeep = Hex("#BB3410");
                BrandSoft = Hex("#FFF0E9");
                BrandFaint = Hex("#FFF8F4");
                Navy = Hex("#101A25");
                NavySoft = Hex("#172533");
                Green = Hex("#12856F");
                GreenSoft = Hex("#E7F6F1");
                Amber = Hex("#B97808");
                AmberSoft = Hex("#FDF5E2");
                Red = Hex("#C73F44");
                RedSoft = Hex("#FDEEEF");
                Blue = Hex("#2D62B7");
                BlueSoft = Hex("#EDF3FD");
                Purple = Hex("#7C5CD6");
                PurpleSoft = Hex("#F1EDFF");
            }
        }

        public static void LoadPreference()
        {
            try
            {
                string path = Path.Combine(AppEnv.DataDir, "theme.txt");
                Apply(File.Exists(path) && File.ReadAllText(path).Trim().Equals("dark", StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception) { Apply(false); }
        }

        public static void SavePreference(bool dark)
        {
            try
            {
                AppEnv.Initialize();
                File.WriteAllText(Path.Combine(AppEnv.DataDir, "theme.txt"), dark ? "dark" : "light");
            }
            catch (Exception) { }
        }

        private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();
        private static readonly object FontGate = new object();
        private static string _family = "Segoe UI";
        private static bool _fontsReady;

        public static string FontFamilyName
        {
            get
            {
                EnsureFonts();
                return _family;
            }
        }

        private static void EnsureFonts()
        {
            if (_fontsReady) return;
            lock (FontGate)
            {
                if (_fontsReady) return;
                try
                {
                    PrivateFontCollection collection = new PrivateFontCollection();
                    string directory = AppEnv.FontsDir;
                    if (Directory.Exists(directory))
                    {
                        foreach (string file in Directory.GetFiles(directory, "*.ttf"))
                        {
                            try { collection.AddFontFile(file); } catch (Exception) { }
                        }
                    }
                    if (collection.Families.Length > 0)
                    {
                        _family = collection.Families[0].Name;
                    }
                }
                catch (Exception)
                {
                    _family = "Segoe UI";
                }
                _fontsReady = true;
            }
        }

        public static Font Font(float size)
        {
            return GetFont(size, FontStyle.Regular);
        }

        public static Font Bold(float size)
        {
            return GetFont(size, FontStyle.Bold);
        }

        private static Font GetFont(float size, FontStyle style)
        {
            EnsureFonts();
            string key = size.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "|" + (int)style;
            lock (FontGate)
            {
                Font cached;
                if (FontCache.TryGetValue(key, out cached)) return cached;
                Font font;
                try { font = new Font(_family, size, style, GraphicsUnit.Point); }
                catch (Exception) { font = new Font("Segoe UI", size, style, GraphicsUnit.Point); }
                FontCache[key] = font;
                return font;
            }
        }

        public static Color Hex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.Gray;
            string value = hex.TrimStart('#');
            try
            {
                int r = Convert.ToInt32(value.Substring(0, 2), 16);
                int g = Convert.ToInt32(value.Substring(2, 2), 16);
                int b = Convert.ToInt32(value.Substring(4, 2), 16);
                return Color.FromArgb(r, g, b);
            }
            catch (Exception)
            {
                return Color.Gray;
            }
        }

        public static Color Alpha(Color color, int alpha)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), color);
        }

        public static Color GetColorSafe(string hex)
        {
            if (string.IsNullOrEmpty(hex) || hex.Length < 7) return MutedLight;
            return Hex(hex);
        }

        public static Color Mix(Color a, Color b, double amount)
        {
            double t = Math.Max(0d, Math.Min(1d, amount));
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        // ------------------------------------------------------------ shapes --

        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            float r = Math.Max(0f, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f));
            GraphicsPath path = new GraphicsPath();
            if (r <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static GraphicsPath RoundTop(RectangleF rect, float radius)
        {
            float r = Math.Max(0f, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f));
            GraphicsPath path = new GraphicsPath();
            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddLine(rect.Right, rect.Bottom, rect.X, rect.Bottom);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Brush brush, RectangleF rect, float radius)
        {
            using (GraphicsPath path = RoundRect(rect, radius)) g.FillPath(brush, path);
        }

        public static void DrawRound(Graphics g, Pen pen, RectangleF rect, float radius)
        {
            using (GraphicsPath path = RoundRect(rect, radius)) g.DrawPath(pen, path);
        }

        public static void Shadow(Graphics g, RectangleF rect, float radius, int spread, int alpha)
        {
            for (int i = spread; i >= 1; i--)
            {
                RectangleF shadowRect = new RectangleF(rect.X - i, rect.Y + i * 0.6f, rect.Width + i * 2, rect.Height + i * 2);
                int a = Math.Max(2, alpha / spread);
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(a, 23, 33, 43)))
                {
                    FillRound(g, brush, shadowRect, radius + i);
                }
            }
        }

        public static void Text(Graphics g, string text, Font font, Color color, RectangleF rect,
            StringAlignment align, StringAlignment line, bool wrap, bool ellipsis)
        {
            if (g == null || font == null) return;
            if (rect.Width <= 0.5f || rect.Height <= 0.5f) return;
            if (float.IsNaN(rect.X) || float.IsNaN(rect.Y) || float.IsNaN(rect.Width) || float.IsNaN(rect.Height)) return;
            if (float.IsInfinity(rect.Width) || float.IsInfinity(rect.Height)) return;
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = align;
                format.LineAlignment = line;
                format.Trimming = ellipsis ? StringTrimming.EllipsisCharacter : StringTrimming.None;
                format.FormatFlags = wrap ? 0 : StringFormatFlags.NoWrap;
                using (SolidBrush brush = new SolidBrush(color)) g.DrawString(text ?? "", font, brush, rect, format);
            }
        }

        public static void Text(Graphics g, string text, Font font, Color color, RectangleF rect)
        {
            Text(g, text, font, color, rect, StringAlignment.Near, StringAlignment.Near, false, true);
        }

        public static string Ellipsize(Graphics g, string text, Font font, float width)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (g.MeasureString(text, font).Width <= width) return text;
            string value = text;
            while (value.Length > 1 && g.MeasureString(value + "…", font).Width > width) value = value.Substring(0, value.Length - 1);
            return value.TrimEnd() + "…";
        }

        public static void SetQuality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        // ------------------------------------------------------------- logo ---

        public static void DrawLogo(Graphics g, RectangleF rect, bool onDark)
        {
            float radius = rect.Width * 0.29f;
            RectangleF body = rect;
            using (GraphicsPath path = RoundRect(body, radius))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(body, Hex("#FF7A4D"), Hex("#F14A18"), 45f))
                {
                    g.FillPath(brush, path);
                }
            }
            PointF[] bolt = new PointF[]
            {
                new PointF(rect.X + rect.Width * 0.558f, rect.Y + rect.Height * 0.1875f),
                new PointF(rect.X + rect.Width * 0.302f, rect.Y + rect.Height * 0.5646f),
                new PointF(rect.X + rect.Width * 0.4708f, rect.Y + rect.Height * 0.5646f),
                new PointF(rect.X + rect.Width * 0.4375f, rect.Y + rect.Height * 0.8125f),
                new PointF(rect.X + rect.Width * 0.6958f, rect.Y + rect.Height * 0.4333f),
                new PointF(rect.X + rect.Width * 0.525f, rect.Y + rect.Height * 0.4333f)
            };
            using (SolidBrush white = new SolidBrush(Color.White)) g.FillPolygon(white, bolt);
        }

        // ------------------------------------------------------------ icons ---

        public static void DrawIcon(Graphics g, IconKind kind, RectangleF rect, Color color, float weight)
        {
            float x = rect.X;
            float y = rect.Y;
            float w = rect.Width;
            float h = rect.Height;
            float sx = w / 24f;
            float sy = h / 24f;
            using (Pen pen = new Pen(color, weight))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                switch (kind)
                {
                    case IconKind.Search:
                        g.DrawEllipse(pen, x + 4 * sx, y + 4 * sy, 10 * sx, 10 * sy);
                        g.DrawLine(pen, x + 13.5f * sx, y + 13.5f * sy, x + 19.5f * sx, y + 19.5f * sy);
                        break;
                    case IconKind.Cart:
                        g.DrawLine(pen, x + 3 * sx, y + 5 * sy, x + 5.5f * sx, y + 5 * sy);
                        g.DrawLine(pen, x + 5.5f * sx, y + 5 * sy, x + 7.5f * sx, y + 15 * sy);
                        g.DrawLine(pen, x + 7.5f * sx, y + 15 * sy, x + 18 * sx, y + 15 * sy);
                        g.DrawLine(pen, x + 6.5f * sx, y + 8 * sy, x + 19.5f * sx, y + 8 * sy);
                        g.DrawLine(pen, x + 19.5f * sx, y + 8 * sy, x + 18 * sx, y + 15 * sy);
                        g.FillEllipse(new SolidBrush(color), x + 8 * sx, y + 17.5f * sy, 2.6f * sx, 2.6f * sy);
                        g.FillEllipse(new SolidBrush(color), x + 16 * sx, y + 17.5f * sy, 2.6f * sx, 2.6f * sy);
                        break;
                    case IconKind.Plus:
                        g.DrawLine(pen, x + 12 * sx, y + 5 * sy, x + 12 * sx, y + 19 * sy);
                        g.DrawLine(pen, x + 5 * sx, y + 12 * sy, x + 19 * sx, y + 12 * sy);
                        break;
                    case IconKind.Minus:
                        g.DrawLine(pen, x + 5 * sx, y + 12 * sy, x + 19 * sx, y + 12 * sy);
                        break;
                    case IconKind.Close:
                        g.DrawLine(pen, x + 6 * sx, y + 6 * sy, x + 18 * sx, y + 18 * sy);
                        g.DrawLine(pen, x + 18 * sx, y + 6 * sy, x + 6 * sx, y + 18 * sy);
                        break;
                    case IconKind.Trash:
                        g.DrawLine(pen, x + 4 * sx, y + 6.5f * sy, x + 20 * sx, y + 6.5f * sy);
                        g.DrawLine(pen, x + 9 * sx, y + 6.5f * sy, x + 9.8f * sx, y + 4 * sy);
                        g.DrawLine(pen, x + 9.8f * sx, y + 4 * sy, x + 14.2f * sx, y + 4 * sy);
                        g.DrawLine(pen, x + 14.2f * sx, y + 4 * sy, x + 15 * sx, y + 6.5f * sy);
                        g.DrawLine(pen, x + 6 * sx, y + 6.5f * sy, x + 7.2f * sx, y + 20 * sy);
                        g.DrawLine(pen, x + 7.2f * sx, y + 20 * sy, x + 16.8f * sx, y + 20 * sy);
                        g.DrawLine(pen, x + 16.8f * sx, y + 20 * sy, x + 18 * sx, y + 6.5f * sy);
                        g.DrawLine(pen, x + 10 * sx, y + 10 * sy, x + 10 * sx, y + 17 * sy);
                        g.DrawLine(pen, x + 14 * sx, y + 10 * sy, x + 14 * sx, y + 17 * sy);
                        break;
                    case IconKind.Clock:
                        g.DrawEllipse(pen, x + 3.5f * sx, y + 3.5f * sy, 17 * sx, 17 * sy);
                        g.DrawLine(pen, x + 12 * sx, y + 7.5f * sy, x + 12 * sx, y + 12.5f * sy);
                        g.DrawLine(pen, x + 12 * sx, y + 12.5f * sy, x + 15.5f * sx, y + 14.5f * sy);
                        break;
                    case IconKind.Receipt:
                        g.DrawLine(pen, x + 6 * sx, y + 3 * sy, x + 18 * sx, y + 3 * sy);
                        g.DrawLine(pen, x + 6 * sx, y + 3 * sy, x + 6 * sx, y + 21 * sy);
                        g.DrawLine(pen, x + 18 * sx, y + 3 * sy, x + 18 * sx, y + 21 * sy);
                        g.DrawLine(pen, x + 6 * sx, y + 21 * sy, x + 8.5f * sx, y + 19 * sy);
                        g.DrawLine(pen, x + 8.5f * sx, y + 19 * sy, x + 11 * sx, y + 21 * sy);
                        g.DrawLine(pen, x + 11 * sx, y + 21 * sy, x + 13.5f * sx, y + 19 * sy);
                        g.DrawLine(pen, x + 13.5f * sx, y + 19 * sy, x + 16 * sx, y + 21 * sy);
                        g.DrawLine(pen, x + 16 * sx, y + 21 * sy, x + 18 * sx, y + 21 * sy);
                        g.DrawLine(pen, x + 9.5f * sx, y + 8 * sy, x + 14.5f * sx, y + 8 * sy);
                        g.DrawLine(pen, x + 9.5f * sx, y + 12 * sy, x + 14.5f * sx, y + 12 * sy);
                        break;
                    case IconKind.Printer:
                        g.DrawLine(pen, x + 7 * sx, y + 8 * sy, x + 7 * sx, y + 3.5f * sy);
                        g.DrawLine(pen, x + 7 * sx, y + 3.5f * sy, x + 17 * sx, y + 3.5f * sy);
                        g.DrawLine(pen, x + 17 * sx, y + 3.5f * sy, x + 17 * sx, y + 8 * sy);
                        using (GraphicsPath body = RoundRect(new RectangleF(x + 3 * sx, y + 8 * sy, 18 * sx, 9 * sy), 2f * sx)) g.DrawPath(pen, body);
                        g.DrawLine(pen, x + 7 * sx, y + 17 * sy, x + 7 * sx, y + 21 * sy);
                        g.DrawLine(pen, x + 17 * sx, y + 17 * sy, x + 17 * sx, y + 21 * sy);
                        g.DrawLine(pen, x + 7 * sx, y + 21 * sy, x + 17 * sx, y + 21 * sy);
                        g.DrawLine(pen, x + 7 * sx, y + 17 * sy, x + 17 * sx, y + 17 * sy);
                        break;
                    case IconKind.Check:
                        g.DrawLine(pen, x + 5 * sx, y + 12.5f * sy, x + 10 * sx, y + 17.5f * sy);
                        g.DrawLine(pen, x + 10 * sx, y + 17.5f * sy, x + 19 * sx, y + 6.5f * sy);
                        break;
                    case IconKind.ChevronDown:
                        g.DrawLine(pen, x + 6 * sx, y + 9 * sy, x + 12 * sx, y + 15 * sy);
                        g.DrawLine(pen, x + 12 * sx, y + 15 * sy, x + 18 * sx, y + 9 * sy);
                        break;
                    case IconKind.ChevronLeft:
                        g.DrawLine(pen, x + 14.5f * sx, y + 6 * sy, x + 8.5f * sx, y + 12 * sy);
                        g.DrawLine(pen, x + 8.5f * sx, y + 12 * sy, x + 14.5f * sx, y + 18 * sy);
                        break;
                    case IconKind.ChevronRight:
                        g.DrawLine(pen, x + 9.5f * sx, y + 6 * sy, x + 15.5f * sx, y + 12 * sy);
                        g.DrawLine(pen, x + 15.5f * sx, y + 12 * sy, x + 9.5f * sx, y + 18 * sy);
                        break;
                    case IconKind.User:
                        g.DrawEllipse(pen, x + 8 * sx, y + 3.5f * sy, 8 * sx, 8 * sy);
                        g.DrawArc(pen, x + 3.5f * sx, y + 12.5f * sy, 17 * sx, 12 * sy, 200, 140);
                        break;
                    case IconKind.Settings:
                        g.DrawLine(pen, x + 4 * sx, y + 7 * sy, x + 20 * sx, y + 7 * sy);
                        g.DrawLine(pen, x + 4 * sx, y + 17 * sy, x + 20 * sx, y + 17 * sy);
                        g.FillEllipse(new SolidBrush(color), x + 13 * sx, y + 4.5f * sy, 5 * sx, 5 * sy);
                        g.FillEllipse(new SolidBrush(color), x + 6 * sx, y + 14.5f * sy, 5 * sx, 5 * sy);
                        break;
                    case IconKind.Tag:
                        g.DrawLine(pen, x + 4 * sx, y + 4 * sy, x + 13 * sx, y + 4 * sy);
                        g.DrawLine(pen, x + 13 * sx, y + 4 * sy, x + 20 * sx, y + 11 * sy);
                        g.DrawLine(pen, x + 20 * sx, y + 11 * sy, x + 11 * sx, y + 20 * sy);
                        g.DrawLine(pen, x + 11 * sx, y + 20 * sy, x + 4 * sx, y + 13 * sy);
                        g.DrawLine(pen, x + 4 * sx, y + 13 * sy, x + 4 * sx, y + 4 * sy);
                        g.FillEllipse(new SolidBrush(color), x + 7.5f * sx, y + 7.5f * sy, 2.2f * sx, 2.2f * sy);
                        break;
                    case IconKind.Barcode:
                        g.DrawLine(pen, x + 4 * sx, y + 5 * sy, x + 4 * sx, y + 19 * sy);
                        g.DrawLine(pen, x + 6.5f * sx, y + 5 * sy, x + 6.5f * sx, y + 19 * sy);
                        g.DrawLine(pen, x + 9 * sx, y + 5 * sy, x + 9 * sx, y + 13 * sy);
                        g.DrawLine(pen, x + 11.5f * sx, y + 5 * sy, x + 11.5f * sx, y + 19 * sy);
                        g.DrawLine(pen, x + 14 * sx, y + 5 * sy, x + 14 * sx, y + 19 * sy);
                        g.DrawLine(pen, x + 16.5f * sx, y + 5 * sy, x + 16.5f * sx, y + 13 * sy);
                        g.DrawLine(pen, x + 19.5f * sx, y + 5 * sy, x + 19.5f * sx, y + 19 * sy);
                        break;
                    case IconKind.Power:
                    case IconKind.Logout:
                        g.DrawArc(pen, x + 4 * sx, y + 4 * sy, 16 * sx, 16 * sy, -60, 300);
                        g.DrawLine(pen, x + 12 * sx, y + 2.5f * sy, x + 12 * sx, y + 11 * sy);
                        break;
                    case IconKind.Package:
                        g.DrawLine(pen, x + 12 * sx, y + 3 * sy, x + 20 * sx, y + 7 * sy);
                        g.DrawLine(pen, x + 20 * sx, y + 7 * sy, x + 20 * sx, y + 17 * sy);
                        g.DrawLine(pen, x + 20 * sx, y + 17 * sy, x + 12 * sx, y + 21 * sy);
                        g.DrawLine(pen, x + 12 * sx, y + 21 * sy, x + 4 * sx, y + 17 * sy);
                        g.DrawLine(pen, x + 4 * sx, y + 17 * sy, x + 4 * sx, y + 7 * sy);
                        g.DrawLine(pen, x + 4 * sx, y + 7 * sy, x + 12 * sx, y + 3 * sy);
                        g.DrawLine(pen, x + 4 * sx, y + 7 * sy, x + 12 * sx, y + 11 * sy);
                        g.DrawLine(pen, x + 12 * sx, y + 11 * sy, x + 20 * sx, y + 7 * sy);
                        g.DrawLine(pen, x + 12 * sx, y + 11 * sy, x + 12 * sx, y + 21 * sy);
                        break;
                    case IconKind.Alert:
                        g.DrawLine(pen, x + 12 * sx, y + 3 * sy, x + 21 * sx, y + 20 * sy);
                        g.DrawLine(pen, x + 21 * sx, y + 20 * sy, x + 3 * sx, y + 20 * sy);
                        g.DrawLine(pen, x + 3 * sx, y + 20 * sy, x + 12 * sx, y + 3 * sy);
                        g.DrawLine(pen, x + 12 * sx, y + 9 * sy, x + 12 * sx, y + 14 * sy);
                        g.FillEllipse(new SolidBrush(color), x + 11 * sx, y + 16.5f * sy, 2 * sx, 2 * sy);
                        break;
                    case IconKind.Banknote:
                        using (GraphicsPath note = RoundRect(new RectangleF(x + 2.5f * sx, y + 6 * sy, 19 * sx, 12 * sy), 2.5f * sx)) g.DrawPath(pen, note);
                        g.DrawEllipse(pen, x + 9.5f * sx, y + 9.5f * sy, 5 * sx, 5 * sy);
                        g.DrawLine(pen, x + 5.5f * sx, y + 9 * sy, x + 5.5f * sx, y + 9 * sy);
                        g.DrawLine(pen, x + 18.5f * sx, y + 15 * sy, x + 18.5f * sx, y + 15 * sy);
                        break;
                    case IconKind.Card:
                        using (GraphicsPath card = RoundRect(new RectangleF(x + 2.5f * sx, y + 5 * sy, 19 * sx, 14 * sy), 2.5f * sx)) g.DrawPath(pen, card);
                        g.DrawLine(pen, x + 2.5f * sx, y + 9.5f * sy, x + 21.5f * sx, y + 9.5f * sy);
                        g.DrawLine(pen, x + 5.5f * sx, y + 15 * sy, x + 10 * sx, y + 15 * sy);
                        break;
                    case IconKind.Qr:
                        g.DrawRectangle(pen, x + 3 * sx, y + 3 * sy, 7 * sx, 7 * sy);
                        g.DrawRectangle(pen, x + 14 * sx, y + 3 * sy, 7 * sx, 7 * sy);
                        g.DrawRectangle(pen, x + 3 * sx, y + 14 * sy, 7 * sx, 7 * sy);
                        g.FillRectangle(new SolidBrush(color), x + 14 * sx, y + 14 * sy, 3 * sx, 3 * sy);
                        g.FillRectangle(new SolidBrush(color), x + 18.5f * sx, y + 14 * sy, 2.5f * sx, 2.5f * sy);
                        g.FillRectangle(new SolidBrush(color), x + 14 * sx, y + 18.5f * sy, 2.5f * sx, 2.5f * sy);
                        break;
                    case IconKind.Edit:
                        g.DrawLine(pen, x + 4 * sx, y + 20 * sy, x + 7 * sx, y + 19 * sy);
                        g.DrawLine(pen, x + 7 * sx, y + 19 * sy, x + 20 * sx, y + 6 * sy);
                        g.DrawLine(pen, x + 20 * sx, y + 6 * sy, x + 17 * sx, y + 3 * sy);
                        g.DrawLine(pen, x + 17 * sx, y + 3 * sy, x + 4 * sx, y + 16 * sy);
                        g.DrawLine(pen, x + 4 * sx, y + 16 * sy, x + 4 * sx, y + 20 * sy);
                        break;
                    case IconKind.Upload:
                        g.DrawLine(pen, x + 12 * sx, y + 16 * sy, x + 12 * sx, y + 3.5f * sy);
                        g.DrawLine(pen, x + 7 * sx, y + 8.5f * sy, x + 12 * sx, y + 3.5f * sy);
                        g.DrawLine(pen, x + 17 * sx, y + 8.5f * sy, x + 12 * sx, y + 3.5f * sy);
                        g.DrawLine(pen, x + 4 * sx, y + 16 * sy, x + 4 * sx, y + 20.5f * sy);
                        g.DrawLine(pen, x + 4 * sx, y + 20.5f * sy, x + 20 * sx, y + 20.5f * sy);
                        g.DrawLine(pen, x + 20 * sx, y + 20.5f * sy, x + 20 * sx, y + 16 * sy);
                        break;
                    case IconKind.Folder:
                        g.DrawLine(pen, x + 3 * sx, y + 6 * sy, x + 9 * sx, y + 6 * sy);
                        g.DrawLine(pen, x + 9 * sx, y + 6 * sy, x + 11 * sx, y + 8.5f * sy);
                        g.DrawLine(pen, x + 11 * sx, y + 8.5f * sy, x + 21 * sx, y + 8.5f * sy);
                        g.DrawLine(pen, x + 21 * sx, y + 8.5f * sy, x + 21 * sx, y + 19 * sy);
                        g.DrawLine(pen, x + 21 * sx, y + 19 * sy, x + 3 * sx, y + 19 * sy);
                        g.DrawLine(pen, x + 3 * sx, y + 19 * sy, x + 3 * sx, y + 6 * sy);
                        break;
                    case IconKind.Info:
                        g.DrawEllipse(pen, x + 3.5f * sx, y + 3.5f * sy, 17 * sx, 17 * sy);
                        g.DrawLine(pen, x + 12 * sx, y + 11 * sy, x + 12 * sx, y + 17 * sy);
                        g.FillEllipse(new SolidBrush(color), x + 11 * sx, y + 7 * sy, 2 * sx, 2 * sy);
                        break;
                    case IconKind.Refresh:
                        g.DrawArc(pen, x + 3.5f * sx, y + 3.5f * sy, 17 * sx, 17 * sy, 30, 280);
                        g.DrawLine(pen, x + 20 * sx, y + 3 * sy, x + 20 * sx, y + 8.5f * sy);
                        g.DrawLine(pen, x + 20 * sx, y + 8.5f * sy, x + 14.5f * sx, y + 8.5f * sy);
                        break;
                    case IconKind.Lock:
                        using (GraphicsPath lockBody = RoundRect(new RectangleF(x + 4.5f * sx, y + 10 * sy, 15 * sx, 11 * sy), 2f * sx)) g.DrawPath(pen, lockBody);
                        g.DrawArc(pen, x + 7.5f * sx, y + 3 * sy, 9 * sx, 11 * sy, 180, 180);
                        g.FillEllipse(new SolidBrush(color), x + 11 * sx, y + 14 * sy, 2 * sx, 2 * sy);
                        break;
                    case IconKind.Eye:
                        using (GraphicsPath eye = new GraphicsPath())
                        {
                            eye.AddBezier(x + 2.5f * sx, y + 12 * sy, x + 8 * sx, y + 5 * sy, x + 16 * sx, y + 5 * sy, x + 21.5f * sx, y + 12 * sy);
                            eye.AddBezier(x + 21.5f * sx, y + 12 * sy, x + 16 * sx, y + 19 * sy, x + 8 * sx, y + 19 * sy, x + 2.5f * sx, y + 12 * sy);
                            g.DrawPath(pen, eye);
                        }
                        g.DrawEllipse(pen, x + 9.5f * sx, y + 9.5f * sy, 5 * sx, 5 * sy);
                        break;
                    case IconKind.Store:
                        g.DrawLine(pen, x + 3.5f * sx, y + 9 * sy, x + 5 * sx, y + 3.5f * sy);
                        g.DrawLine(pen, x + 5 * sx, y + 3.5f * sy, x + 19 * sx, y + 3.5f * sy);
                        g.DrawLine(pen, x + 19 * sx, y + 3.5f * sy, x + 20.5f * sx, y + 9 * sy);
                        g.DrawLine(pen, x + 3.5f * sx, y + 9 * sy, x + 3.5f * sx, y + 20 * sy);
                        g.DrawLine(pen, x + 3.5f * sx, y + 20 * sy, x + 20.5f * sx, y + 20 * sy);
                        g.DrawLine(pen, x + 20.5f * sx, y + 20 * sy, x + 20.5f * sx, y + 9 * sy);
                        g.DrawLine(pen, x + 3.5f * sx, y + 9 * sy, x + 20.5f * sx, y + 9 * sy);
                        g.DrawLine(pen, x + 9 * sx, y + 20 * sy, x + 9 * sx, y + 14 * sy);
                        g.DrawLine(pen, x + 9 * sx, y + 14 * sy, x + 15 * sx, y + 14 * sy);
                        g.DrawLine(pen, x + 15 * sx, y + 14 * sy, x + 15 * sx, y + 20 * sy);
                        break;
                    case IconKind.Trend:
                        g.DrawLine(pen, x + 3 * sx, y + 19 * sy, x + 9 * sx, y + 12 * sy);
                        g.DrawLine(pen, x + 9 * sx, y + 12 * sy, x + 14 * sx, y + 15 * sy);
                        g.DrawLine(pen, x + 14 * sx, y + 15 * sy, x + 21 * sx, y + 6 * sy);
                        g.DrawLine(pen, x + 15 * sx, y + 6 * sy, x + 21 * sx, y + 6 * sy);
                        g.DrawLine(pen, x + 21 * sx, y + 6 * sy, x + 21 * sx, y + 12 * sy);
                        break;
                    case IconKind.Calendar:
                        g.DrawRectangle(pen, x + 3.5f * sx, y + 5 * sy, 17 * sx, 16 * sy);
                        g.DrawLine(pen, x + 3.5f * sx, y + 10 * sy, x + 20.5f * sx, y + 10 * sy);
                        g.DrawLine(pen, x + 8 * sx, y + 2.5f * sy, x + 8 * sx, y + 7 * sy);
                        g.DrawLine(pen, x + 16 * sx, y + 2.5f * sy, x + 16 * sx, y + 7 * sy);
                        break;
                    case IconKind.Mail:
                        g.DrawRectangle(pen, x + 3 * sx, y + 5.5f * sy, 18 * sx, 13 * sy);
                        g.DrawLine(pen, x + 3 * sx, y + 6 * sy, x + 12 * sx, y + 13 * sy);
                        g.DrawLine(pen, x + 12 * sx, y + 13 * sy, x + 21 * sx, y + 6 * sy);
                        break;
                    case IconKind.Phone:
                        g.DrawArc(pen, x + 4 * sx, y + 3 * sy, 16 * sx, 16 * sy, 200, 160);
                        break;
                    case IconKind.Location:
                        g.DrawArc(pen, x + 5 * sx, y + 3 * sy, 14 * sx, 14 * sx, 180, 180);
                        g.DrawLine(pen, x + 5 * sx, y + 10 * sy, x + 12 * sx, y + 21 * sy);
                        g.DrawLine(pen, x + 19 * sx, y + 10 * sy, x + 12 * sx, y + 21 * sy);
                        g.DrawEllipse(pen, x + 9.5f * sx, y + 7.5f * sy, 5 * sx, 5 * sy);
                        break;
                }
            }
        }
    }

    public sealed class BarcodeBar
    {
        public bool Dark;
        public int Width;
    }

    /// <summary>Code 128 encoder ported from the PHP app (subset C for numeric codes).</summary>
    public static class Barcode128
    {
        private static readonly string[] Patterns = new string[]
        {
            "212222","222122","222221","121223","121322","131222","122213","122312","132212","221213",
            "221312","231212","112232","122132","122231","113222","123122","123221","223211","221132",
            "221231","213212","223112","312131","311222","321122","321221","312212","322112","322211",
            "212123","212321","232121","111323","131123","131321","112313","132113","132311","211313",
            "231113","231311","112133","112331","132131","113123","113321","133121","313121","211331",
            "231131","213113","213311","213131","311123","311321","331121","312113","312311","332111",
            "314111","221411","431111","111224","111422","121124","121421","141122","141221","112214",
            "112412","122114","122411","142112","142211","241211","221114","413111","241112","134111",
            "111242","121142","121241","114212","124112","124211","411212","421112","421211","212141",
            "214121","412121","111143","111341","131141","114113","114311","411113","411311","113141",
            "114131","311141","411131","211412","211214","211232","2331112"
        };

        public static List<BarcodeBar> Encode(string data)
        {
            List<BarcodeBar> bars = new List<BarcodeBar>();
            if (string.IsNullOrEmpty(data)) return bars;
            foreach (char character in data)
            {
                if (character < 32 || character > 126) return bars;
            }
            List<int> symbols = new List<int>();
            bool numeric = data.Length >= 4;
            foreach (char character in data) if (!char.IsDigit(character)) numeric = false;

            if (numeric)
            {
                if (data.Length % 2 == 1)
                {
                    symbols.Add(104);
                    symbols.Add((int)data[0] - 32);
                    symbols.Add(99);
                    for (int i = 1; i + 1 < data.Length; i += 2)
                        symbols.Add(int.Parse(data.Substring(i, 2), System.Globalization.CultureInfo.InvariantCulture));
                }
                else
                {
                    symbols.Add(105);
                    for (int i = 0; i + 1 < data.Length; i += 2)
                        symbols.Add(int.Parse(data.Substring(i, 2), System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            else
            {
                symbols.Add(104);
                foreach (char character in data) symbols.Add((int)character - 32);
            }

            int checksum = symbols[0];
            for (int i = 1; i < symbols.Count; i++) checksum += symbols[i] * i;
            symbols.Add(checksum % 103);
            symbols.Add(106);

            foreach (int value in symbols)
            {
                if (value < 0 || value >= Patterns.Length) return new List<BarcodeBar>();
                string pattern = Patterns[value];
                bool dark = true;
                foreach (char digit in pattern)
                {
                    BarcodeBar bar = new BarcodeBar();
                    bar.Dark = dark;
                    bar.Width = digit - '0';
                    bars.Add(bar);
                    dark = !dark;
                }
            }
            return bars;
        }

        public static int TotalWidth(List<BarcodeBar> bars)
        {
            int width = 0;
            foreach (BarcodeBar bar in bars) width += bar.Width;
            return width;
        }

        public static void Draw(Graphics g, string data, RectangleF rect, Color ink)
        {
            List<BarcodeBar> bars = Encode(data);
            int total = TotalWidth(bars);
            if (total <= 0 || rect.Width <= 0) return;
            const int quietModules = 10;
            float scale = rect.Width / (total + quietModules * 2f);
            float offset = rect.X + quietModules * scale;
            using (SolidBrush brush = new SolidBrush(ink))
            {
                foreach (BarcodeBar bar in bars)
                {
                    float width = Math.Max(0.6f, bar.Width * scale);
                    if (bar.Dark) g.FillRectangle(brush, offset, rect.Y, width, rect.Height);
                    offset += bar.Width * scale;
                }
            }
        }
    }
}
