using System;
using System.Globalization;
using System.IO;

namespace PowerPosWin
{
    /// <summary>
    /// Remembers the last successful online sync so the main window can show a
    /// status icon on the top bar, even after a restart.
    /// </summary>
    public static class SyncStatus
    {
        public static DateTime? LastSuccess { get; private set; }
        public static string Message { get; private set; }

        static SyncStatus()
        {
            Message = "";
        }

        public static string FilePath
        {
            get { return Path.Combine(AppEnv.DataDir, "sync-status.txt"); }
        }

        /// <summary>Read the saved state from disk (safe to call often).</summary>
        public static void Refresh()
        {
            LastSuccess = null;
            Message = "";
            try
            {
                if (!File.Exists(FilePath)) return;
                string[] lines = File.ReadAllLines(FilePath);
                DateTime when;
                if (lines.Length > 0 && DateTime.TryParse(lines[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out when))
                    LastSuccess = when;
                if (lines.Length > 1) Message = lines[1] ?? "";
            }
            catch (Exception) { }
        }

        public static void MarkSuccess(string message)
        {
            LastSuccess = DateTime.Now;
            Message = (message ?? "").Replace("\r", " ").Replace("\n", " ");
            try
            {
                AppEnv.Initialize();
                File.WriteAllText(FilePath,
                    LastSuccess.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\r\n" + Message + "\r\n");
            }
            catch (Exception) { }
        }

        public static void Clear()
        {
            LastSuccess = null;
            Message = "";
            try { if (File.Exists(FilePath)) File.Delete(FilePath); }
            catch (Exception) { }
        }

        public static string Label
        {
            get
            {
                if (!LastSuccess.HasValue) return "";
                return "Last sync " + LastSuccess.Value.ToString("MMM d, HH:mm", CultureInfo.InvariantCulture);
            }
        }
    }
}
