using System;
using System.IO;

namespace PowerPosWin
{
    /// <summary>
    /// Remembers whether the scan view draws the product code as Code 128 bars or
    /// as a QR code. The choice is per machine, saved next to the database.
    /// </summary>
    public static class ScanDisplay
    {
        private static bool? _showQr;

        public static bool ShowQr
        {
            get
            {
                if (!_showQr.HasValue) _showQr = Load();
                return _showQr.Value;
            }
            set
            {
                if (_showQr.HasValue && _showQr.Value == value) return;
                _showQr = value;
                Save(value);
            }
        }

        /// <summary>Forget the cached value so the saved file is read again.</summary>
        public static void Reset()
        {
            _showQr = null;
        }

        private static bool Load()
        {
            try
            {
                string path = Path.Combine(AppEnv.DataDir, "scan-code.txt");
                return File.Exists(path) && File.ReadAllText(path).Trim().Equals("qr", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void Save(bool showQr)
        {
            try
            {
                AppEnv.Initialize();
                File.WriteAllText(Path.Combine(AppEnv.DataDir, "scan-code.txt"), showQr ? "qr" : "barcode");
            }
            catch (Exception)
            {
            }
        }
    }
}
