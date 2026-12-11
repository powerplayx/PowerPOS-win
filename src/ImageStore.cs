using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace PowerPosWin
{
    /// <summary>Image loading, thumbnailing and safe JPEG re-encoding.</summary>
    public static class ImageStore
    {
        /// <summary>
        /// Re-encode a JPEG into the store as a clean, size-capped image. This
        /// strips metadata and keeps product photos consistent, like the PHP app.
        /// </summary>
        public static void SaveJpeg(string sourcePath, string destinationPath, int maxDimension, long quality)
        {
            string directory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            using (Image source = LoadUnlocked(sourcePath))
            {
                int width = source.Width;
                int height = source.Height;
                double scale = Math.Min(1d, (double)maxDimension / Math.Max(width, height));
                int targetWidth = Math.Max(1, (int)Math.Round(width * scale));
                int targetHeight = Math.Max(1, (int)Math.Round(height * scale));
                using (Bitmap canvas = new Bitmap(targetWidth, targetHeight, PixelFormat.Format24bppRgb))
                {
                    using (Graphics graphics = Graphics.FromImage(canvas))
                    {
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        graphics.SmoothingMode = SmoothingMode.HighQuality;
                        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        graphics.Clear(Color.White);
                        graphics.DrawImage(source, 0, 0, targetWidth, targetHeight);
                    }
                    SaveBitmapJpeg(canvas, destinationPath, quality);
                }
            }
        }

        /// <summary>Resize an uploaded shop logo and store it as a transparent PNG.</summary>
        public static void SavePng(string sourcePath, string destinationPath, int maxDimension)
        {
            string directory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            using (Image source = LoadUnlocked(sourcePath))
            {
                double scale = Math.Min(1d, (double)maxDimension / Math.Max(source.Width, source.Height));
                int width = Math.Max(1, (int)Math.Round(source.Width * scale));
                int height = Math.Max(1, (int)Math.Round(source.Height * scale));
                using (Bitmap canvas = new Bitmap(width, height, PixelFormat.Format32bppArgb))
                {
                    using (Graphics graphics = Graphics.FromImage(canvas))
                    {
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        graphics.SmoothingMode = SmoothingMode.HighQuality;
                        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        graphics.Clear(Color.Transparent);
                        graphics.DrawImage(source, 0, 0, width, height);
                    }
                    canvas.Save(destinationPath, ImageFormat.Png);
                }
            }
        }
        public static void SaveBitmapJpeg(Bitmap bitmap, string destinationPath, long quality)
        {
            ImageCodecInfo codec = null;
            foreach (ImageCodecInfo candidate in ImageCodecInfo.GetImageEncoders())
            {
                if (candidate.FormatID == ImageFormat.Jpeg.Guid) { codec = candidate; break; }
            }
            if (codec == null)
            {
                bitmap.Save(destinationPath, ImageFormat.Jpeg);
                return;
            }
            using (EncoderParameters parameters = new EncoderParameters(1))
            {
                parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                bitmap.Save(destinationPath, codec, parameters);
            }
        }

        /// <summary>Load an image without keeping the source file locked.</summary>
        public static Image LoadUnlocked(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            using (MemoryStream stream = new MemoryStream(bytes))
            {
                using (Image temp = Image.FromStream(stream, false, false))
                {
                    return new Bitmap(temp);
                }
            }
        }

        /// <summary>Load a product photo scaled to fit a square box (for cards and carts).</summary>
        public static Bitmap LoadThumbnail(string path, int maxSize)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                using (Image source = LoadUnlocked(path))
                {
                    double scale = Math.Min((double)maxSize / source.Width, (double)maxSize / source.Height);
                    int width = Math.Max(1, (int)Math.Round(source.Width * scale));
                    int height = Math.Max(1, (int)Math.Round(source.Height * scale));
                    Bitmap thumbnail = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
                    using (Graphics graphics = Graphics.FromImage(thumbnail))
                    {
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        graphics.SmoothingMode = SmoothingMode.HighQuality;
                        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        graphics.DrawImage(source, 0, 0, width, height);
                    }
                    return thumbnail;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
