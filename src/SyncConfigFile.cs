using System;
using System.Globalization;
using System.Text;

namespace PowerPosWin
{
    /// <summary>
    /// Reads and writes the portable <c>settings.sync</c> file used to hand the
    /// online database configuration to a customer without retyping it.
    /// </summary>
    public static class SyncConfigFile
    {
        public const string DefaultFileName = "settings.sync";

        public static string Build(SyncSettings settings)
        {
            if (settings == null) throw new DataException("No settings to save.");
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("# PowerPOS win - online sync settings");
            builder.AppendLine("# Load this file in Upgrade > Config > Load settings.");
            builder.AppendLine("# It contains the database password and photo upload key: share it privately.");
            builder.AppendLine("version=1");
            builder.AppendLine("engine=" + (settings.Engine == SyncEngine.PostgreSql ? "PostgreSql" : "MariaDb"));
            builder.AppendLine("host=" + (settings.Host ?? ""));
            builder.AppendLine("port=" + (settings.Port > 0 ? settings.Port.ToString(CultureInfo.InvariantCulture) : ""));
            builder.AppendLine("database=" + (settings.Database ?? ""));
            builder.AppendLine("user=" + (settings.User ?? ""));
            builder.AppendLine("password=" + (settings.Password ?? ""));
            builder.AppendLine("web_url=" + (settings.WebUploadUrl ?? ""));
            builder.AppendLine("web_key=" + (settings.WebUploadKey ?? ""));
            builder.AppendLine("upload_images=" + (settings.UploadImages ? "1" : "0"));
            return builder.ToString();
        }

        public static bool TryParse(string text, out SyncSettings settings, out string error)
        {
            settings = new SyncSettings();
            error = "";
            if (string.IsNullOrEmpty(text))
            {
                error = "The settings file is empty.";
                return false;
            }

            bool hasEngine = false;
            bool hasHost = false;
            bool hasDatabase = false;
            bool hasUser = false;
            foreach (string rawLine in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                int split = line.IndexOf('=');
                if (split <= 0) continue;
                string key = line.Substring(0, split).Trim().ToLowerInvariant();
                string value = line.Substring(split + 1).Trim();
                switch (key)
                {
                    case "engine":
                        hasEngine = true;
                        settings.Engine = value.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase) ||
                                          value.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase)
                            ? SyncEngine.PostgreSql
                            : SyncEngine.MariaDb;
                        break;
                    case "host": settings.Host = value; hasHost = value.Length > 0; break;
                    case "port":
                        int port;
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out port) && port > 0 && port < 65536)
                            settings.Port = port;
                        break;
                    case "database": settings.Database = value; hasDatabase = value.Length > 0; break;
                    case "user": settings.User = value; hasUser = value.Length > 0; break;
                    case "password": settings.Password = value; break;
                    case "web_url": settings.WebUploadUrl = value; break;
                    case "web_key": settings.WebUploadKey = value; break;
                    case "upload_images": settings.UploadImages = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                }
            }

            if (!hasHost) { error = "The settings file has no host."; return false; }
            if (!hasDatabase) { error = "The settings file has no database name."; return false; }
            if (!hasUser) { error = "The settings file has no database user."; return false; }
            if (!hasEngine) settings.Engine = SyncEngine.MariaDb;
            if (settings.Port <= 0) settings.Port = settings.Engine == SyncEngine.PostgreSql ? 5432 : 3306;
            if (string.IsNullOrEmpty(settings.WebUploadUrl)) settings.UploadImages = false;
            return true;
        }
    }
}
