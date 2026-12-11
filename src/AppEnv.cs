using System;
using System.IO;

namespace PowerPosWin
{
    /// <summary>Application folders. The app is portable when POWERPOS_DATA_DIR is set.</summary>
    public static class AppEnv
    {
        public static string DataDir = "";
        public static string DbPath = "";
        public static string StoreDir = "";
        public static string ExportDir = "";
        public static bool Initialized;

        public static string AppDir
        {
            get { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        public static string AssetsDir
        {
            get { return Path.Combine(AppDir, "assets"); }
        }

        public static string SeedDir
        {
            get { return Path.Combine(AppDir, "seed"); }
        }

        public static string FontsDir
        {
            get { return Path.Combine(AssetsDir, "fonts"); }
        }

        public static void Initialize()
        {
            if (Initialized) return;

            string custom = Environment.GetEnvironmentVariable("POWERPOS_DATA_DIR");
            string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PowerPOS Win");
            string roaming = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PowerPOS Win");
            string temp = Path.Combine(Path.GetTempPath(), "PowerPOS Win");

            DataDir = ChooseDataDir(custom, local, roaming, temp);
            StoreDir = Path.Combine(DataDir, "store");
            ExportDir = Path.Combine(DataDir, "exports");
            DbPath = Path.Combine(DataDir, "powerpos.db");
            TryCreate(StoreDir);
            TryCreate(ExportDir);
            Initialized = true;
        }

        /// <summary>
        /// Pick the first data folder we can actually write to. A Program Files
        /// install or a restricted Windows token can block LocalAppData, so roam
        /// or temp is used as a safe fallback instead of crashing at startup.
        /// </summary>
        private static string ChooseDataDir(string custom, string local, string roaming, string temp)
        {
            string[] candidates = new string[] { custom, local, roaming, temp };
            foreach (string candidate in candidates)
            {
                if (string.IsNullOrEmpty(candidate)) continue;
                if (IsUsable(candidate)) return candidate;
            }
            return local;
        }

        private static bool IsUsable(string directory)
        {
            try
            {
                Directory.CreateDirectory(directory);
                string probe = Path.Combine(directory, ".powerpos-write-test-" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void TryCreate(string directory)
        {
            try { Directory.CreateDirectory(directory); }
            catch (Exception) { }
        }

        /// <summary>Absolute path for a store-relative image path saved in the database.</summary>
        public static string ResolveImage(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return "";
            string cleaned = relativePath.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
            if (Path.IsPathRooted(cleaned)) return cleaned;
            return Path.Combine(DataDir, cleaned);
        }
    }
}
