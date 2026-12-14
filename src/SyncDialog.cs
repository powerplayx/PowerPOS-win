using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>
    /// "Upgrade" menu: copies the local shop database to an online MariaDB or
    /// PostgreSQL database. Connection details are remembered per machine.
    /// </summary>
    public sealed class SyncDialog : ModalForm
    {
        private readonly Repo _repo;
        private readonly Shop _shop;
        private readonly User _user;

        private readonly DropdownField _engine;
        private readonly TextField _host;
        private readonly TextField _port;
        private readonly TextField _database;
        private readonly TextField _userField;
        private readonly TextField _password;
        private readonly ToggleSwitch _remember;
        private readonly TextBox _logBox;
        private readonly ProgressBar _progress;
        private readonly TextField _webUrl;
        private readonly TextField _webKey;
        private readonly ToggleSwitch _uploadImages;
        private readonly FlatButton _testButton;
        private readonly FlatButton _webTestButton;
        private readonly FlatButton _syncButton;
        private readonly BackgroundWorker _worker = new BackgroundWorker();

        private bool _busy;

        public SyncDialog(Repo repo, Shop shop, User user)
            : base("Upgrade - sync to online database",
                   "Copy products, categories, sales and sale lines, and optionally upload product photos.",
                   700, 760)
        {
            _repo = repo;
            _shop = shop;
            _user = user;

            BuildFields(out _engine, out _host, out _port, out _database, out _userField, out _password, out _remember);
            BuildWebFields(out _webUrl, out _webKey, out _uploadImages);
            _logBox = BuildLogBox();
            _progress = new ProgressBar();
            _progress.Minimum = 0;
            _progress.Maximum = 100;
            _progress.Value = 0;
            _progress.Visible = false;
            Body.Controls.Add(_progress);
            _testButton = AddFooterButton("Test connection", ButtonVariant.Outline, 150, delegate { TestConnection(); }, null);
            _webTestButton = AddFooterButton("Test web", ButtonVariant.Outline, 118, delegate { TestWebUpload(); }, null);
            _syncButton = AddFooterButton("Sync now", ButtonVariant.Primary, 140, delegate { RunSync(); }, IconKind.Upload);
            AddFooterButton("Close", ButtonVariant.Outline, 96, delegate { Close(); }, null);

            _worker.WorkerReportsProgress = true;
            _worker.DoWork += delegate(object sender, DoWorkEventArgs e)
            {
                WorkItem item = (WorkItem)e.Argument;
                e.Result = new object[] { item, item.Work() };
            };
            _worker.RunWorkerCompleted += WorkerCompleted;

            SyncSettings saved = LoadSettings();
            _engine.SelectItem(saved.Engine == SyncEngine.PostgreSql ? "PostgreSQL" : "MariaDB");
            _host.Text = saved.Host;
            _port.Text = saved.Port > 0 ? saved.Port.ToString(CultureInfo.InvariantCulture) : DefaultPortText();
            _database.Text = saved.Database;
            _userField.Text = saved.User;
            _remember.Checked = saved.RememberPassword;
            if (saved.RememberPassword) _password.Text = saved.Password;
            _webUrl.Text = saved.WebUploadUrl;
            _webKey.Text = saved.WebUploadKey;
            _uploadImages.Checked = saved.UploadImages && saved.WebUploadUrl.Length > 0;
            _engine.SelectionChanged += delegate { _port.Text = DefaultPortText(); };

            Shown += delegate { LayoutBody(); _host.Focus(); };
            Resize += delegate { LayoutBody(); };
        }

        private void BuildFields(out DropdownField engine, out TextField host, out TextField port,
            out TextField database, out TextField userField, out TextField password, out ToggleSwitch remember)
        {
            Label engineLabel = MakeLabel("Engine", 8.8f, Theme.Muted, false);
            engineLabel.Name = "engineLabel";
            Body.Controls.Add(engineLabel);
            engine = new DropdownField();
            engine.AccessibleName = "Engine";
            engine.SetItems(new System.Collections.Generic.List<string> { "MariaDB", "PostgreSQL" });
            engine.SelectItem("MariaDB");
            Body.Controls.Add(engine);

            port = Field("Port", "", 120);
            host = Field("Host / IP address", "", 360);
            database = Field("Database name", "", 220);
            userField = Field("Database user", "", 260);
            password = Field("Password", "", 300);
            password.Inner.UseSystemPasswordChar = true;

            Label hint = MakeLabel("", 8.2f, Theme.Muted, false);
            hint.Name = "engineHint";
            hint.Text = "MariaDB default port 3306 · PostgreSQL default port 5432. Tables are created as pp_*; photos go to store/<shop>/<category>/.";
            Body.Controls.Add(hint);

            remember = new ToggleSwitch();
            remember.AccessibleName = "Remember password";
            Body.Controls.Add(remember);
            Label rememberLabel = MakeLabel("Remember password on this computer", 9f, Theme.InkSoft, false);
            rememberLabel.Name = "rememberLabel";
            Body.Controls.Add(rememberLabel);
        }

        private TextBox BuildLogBox()
        {
            TextBox box = new TextBox();
            box.Multiline = true;
            box.ReadOnly = true;
            box.ScrollBars = ScrollBars.Vertical;
            box.WordWrap = true;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.BackColor = Theme.SurfaceSoft;
            box.ForeColor = Theme.Ink;
            box.Font = Theme.Font(8.6f);
            box.Text = "Fill in the server details, then test the connection.";
            Body.Controls.Add(box);
            return box;
        }

        private void BuildWebFields(out TextField webUrl, out TextField webKey, out ToggleSwitch uploadImages)
        {
            Label section = MakeLabel("Product photos (optional) - upload to the web server", 8.8f, Theme.Muted, false);
            section.Name = "webLabel";
            Body.Controls.Add(section);

            webUrl = Field("Photo upload URL (php-server/upload.php)", "", 420);
            webUrl.Placeholder = "https://server/powerpos/php-server/upload.php";
            webKey = Field("Photo upload key", "", 220);
            webKey.Inner.UseSystemPasswordChar = true;

            uploadImages = new ToggleSwitch();
            uploadImages.AccessibleName = "Upload product photos";
            uploadImages.Checked = true;
            Body.Controls.Add(uploadImages);
            Label uploadLabel = MakeLabel("Upload product photos when syncing", 9f, Theme.InkSoft, false);
            uploadLabel.Name = "uploadLabel";
            Body.Controls.Add(uploadLabel);
        }

        private void LayoutBody()
        {
            int left = 26;
            int width = Body.Width - 52;

            Control engineLabel = Find("engineLabel");
            if (engineLabel != null) engineLabel.SetBounds(left, 6, 200, 18);
            _engine.SetBounds(left, 24, 240, 42);
            LayoutField("Port", _port, left + 260, 6, 120);
            LayoutField("Host / IP address", _host, left + 400, 6, width - 400);

            LayoutField("Database name", _database, left, 78, 300);
            LayoutField("Database user", _userField, left + 320, 78, 260);
            LayoutField("Password", _password, left, 150, 300);

            _remember.SetBounds(left, 214, 44, 24);
            Control rememberLabel = Find("rememberLabel");
            if (rememberLabel != null) rememberLabel.SetBounds(left + 56, 212, width - 56, 28);

            Control webLabel = Find("webLabel");
            if (webLabel != null) webLabel.SetBounds(left, 250, width, 18);
            LayoutField("Photo upload URL (php-server/upload.php)", _webUrl, left, 268, 420);
            LayoutField("Photo upload key", _webKey, left + 440, 268, width - 440);

            _uploadImages.SetBounds(left, 340, 44, 24);
            Control uploadLabel = Find("uploadLabel");
            if (uploadLabel != null) uploadLabel.SetBounds(left + 56, 338, width - 56, 28);

            Control hint = Find("engineHint");
            if (hint != null) hint.SetBounds(left, 372, width, 20);

            _progress.SetBounds(left, 396, width, 14);
            _logBox.SetBounds(left, 418, width, Body.Height - 432);
        }

        private TextField Field(string name, string value, int width)
        {
            Label label = MakeLabel(name, 8.8f, Theme.Muted, false);
            label.Name = name + "Label";
            Body.Controls.Add(label);
            TextField field = new TextField();
            field.Text = value ?? "";
            field.Height = 42;
            field.Inner.Font = Theme.Font(10f);
            Body.Controls.Add(field);
            return field;
        }

        private void LayoutField(string name, TextField field, int left, int top, int width)
        {
            Control label = Find(name + "Label");
            if (label != null) label.SetBounds(left, top, width, 18);
            field.SetBounds(left, top + 18, width, 42);
        }

        private Control Find(string name)
        {
            foreach (Control control in Body.Controls)
            {
                if (control.Name == name) return control;
            }
            return null;
        }

        private Label MakeLabel(string text, float size, Color color, bool bold)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = false;
            label.BackColor = Color.Transparent;
            label.ForeColor = color;
            label.Font = bold ? Theme.Bold(size) : Theme.Font(size);
            label.TextAlign = ContentAlignment.TopLeft;
            return label;
        }

        // -------------------------------------------------------- operations ---

        private string DefaultPortText()
        {
            return _engine.SelectedItem == "PostgreSQL" ? "5432" : "3306";
        }

        private SyncSettings ReadSettings()
        {
            SyncSettings settings = new SyncSettings();
            settings.Engine = _engine.SelectedIndex == 1 ? SyncEngine.PostgreSql : SyncEngine.MariaDb;
            settings.Host = _host.Text.Trim();
            settings.Database = _database.Text.Trim();
            settings.User = _userField.Text.Trim();
            settings.Password = _password.Text;
            settings.RememberPassword = _remember.Checked;
            settings.WebUploadUrl = _webUrl.Text.Trim();
            settings.WebUploadKey = _webKey.Text;
            settings.UploadImages = _uploadImages.Checked;
            int port;
            if (int.TryParse(_port.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out port) && port > 0 && port < 65536)
                settings.Port = port;
            return settings;
        }

        public bool Synced { get; private set; }

        private bool Warn(string message, Control field)
        {
            Log("Warning: " + message);
            MessageBox.Show(FindForm(), message, "Upgrade", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (field != null) field.Focus();
            return false;
        }

        private bool ValidateDatabase()
        {
            if (_host.Text.Trim().Length == 0) return Warn("Enter the server host (IP address or name).", _host);
            int port;
            string portText = _port.Text.Trim();
            if (portText.Length > 0 && (!int.TryParse(portText, NumberStyles.Integer, CultureInfo.InvariantCulture, out port) || port < 1 || port > 65535))
                return Warn("The port must be a number between 1 and 65535.", _port);
            if (_database.Text.Trim().Length == 0) return Warn("Enter the database name.", _database);
            if (_userField.Text.Trim().Length == 0) return Warn("Enter the database user.", _userField);
            return true;
        }

        private bool ValidateWebUpload()
        {
            if (_webUrl.Text.Trim().Length == 0)
                return Warn("Enter the photo upload URL (…/php-server/upload.php).", _webUrl);
            if (!_webUrl.Text.Trim().StartsWith("http", StringComparison.OrdinalIgnoreCase))
                return Warn("The photo upload URL must start with http:// or https://.", _webUrl);
            if (_webKey.Text.Length == 0)
                return Warn("Enter the photo upload key from php-server/config.php.", _webKey);
            return true;
        }

        private void TestConnection()
        {
            if (_busy) return;
            if (!ValidateDatabase()) return;
            SyncSettings settings = ReadSettings();
            StartWork("Testing connection…", delegate
            {
                string version = OnlineSync.Describe(settings);
                return string.IsNullOrEmpty(version)
                    ? "Connection succeeded."
                    : "Connection succeeded — server version " + version + ".";
            }, false);
        }

        private void TestWebUpload()
        {
            if (_busy) return;
            if (!ValidateWebUpload()) return;
            SyncSettings settings = ReadSettings();
            StartWork("Testing photo upload…", delegate
            {
                return WebImageUploader.Ping(settings.WebUploadUrl, settings.WebUploadKey);
            }, false);
        }

        private void RunSync()
        {
            if (_busy) return;
            if (!ValidateDatabase()) return;
            if (_uploadImages.Checked && !ValidateWebUpload()) return;
            SyncSettings settings = ReadSettings();
            try { SaveSettings(settings); } catch (Exception) { }
            StartWork("Syncing…", delegate
            {
                SyncResult result = OnlineSync.Run(_repo, _shop, settings, Log, ReportProgress);
                string message = result.Message;
                if (settings.UploadImages && !string.IsNullOrEmpty(settings.WebUploadUrl))
                {
                    Log("Uploading product photos…");
                    WebUploadResult upload = WebImageUploader.Upload(settings, _shop,
                        _repo.GetCategories(_shop.Id), _repo.GetProducts(_shop.Id), Log, ReportProgress);
                    message = message + " " + upload.Message;
                }
                Synced = true;
                SyncStatus.MarkSuccess(message);
                ReportProgress(100);
                return message;
            }, true);
        }

        private void ReportProgress(int value)
        {
            if (_progress == null) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action<int>(ReportProgress), value);
                return;
            }
            if (value < 0) value = 0;
            if (value > 100) value = 100;
            _progress.Value = value;
        }

        private void StartWork(string label, Func<string> work, bool sync)
        {
            _busy = true;
            _testButton.Enabled = false;
            _webTestButton.Enabled = false;
            _syncButton.Enabled = false;
            _progress.Visible = true;
            _progress.Value = 0;
            Cursor = Cursors.WaitCursor;
            Log(label);
            _worker.RunWorkerAsync(new WorkItem { Work = work, Sync = sync });
        }

        private sealed class WorkItem
        {
            public Func<string> Work;
            public bool Sync;
        }

        private void WorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            _busy = false;
            Cursor = Cursors.Default;
            _testButton.Enabled = true;
            _webTestButton.Enabled = true;
            _syncButton.Enabled = true;
            _progress.Visible = false;
            if (e.Error != null)
            {
                Log("Failed: " + e.Error.Message);
                return;
            }
            object[] payload = e.Result as object[];
            WorkItem item = payload != null ? payload[0] as WorkItem : null;
            string message = payload != null ? payload[1] as string : null;
            Log(string.IsNullOrEmpty(message) ? "Done." : message);
            if (item != null && item.Sync && message != null && message.StartsWith("Synced", StringComparison.Ordinal))
                Log("Upgrade finished. The online database now holds this shop's data.");
        }

        /// <summary>Append a line to the scrollable log box (thread-safe) and keep the newest line visible.</summary>
        private void Log(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(Log), message);
                return;
            }
            _logBox.AppendText("\r\n" + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "  " + message);
            _logBox.SelectionStart = _logBox.TextLength;
            _logBox.ScrollToCaret();
        }

        // ---------------------------------------------------------- settings ---

        private static string SettingsPath
        {
            get { return Path.Combine(AppEnv.DataDir, "sync.txt"); }
        }

        private static SyncSettings LoadSettings()
        {
            SyncSettings settings = new SyncSettings();
            settings.UploadImages = true;
            try
            {
                if (!File.Exists(SettingsPath)) return settings;
                foreach (string line in File.ReadAllLines(SettingsPath))
                {
                    int split = line.IndexOf('=');
                    if (split <= 0) continue;
                    string key = line.Substring(0, split);
                    string value = line.Substring(split + 1);
                    if (key == "engine") settings.Engine = value == "PostgreSql" ? SyncEngine.PostgreSql : SyncEngine.MariaDb;
                    else if (key == "host") settings.Host = value;
                    else if (key == "port")
                    {
                        int savedPort;
                        settings.Port = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out savedPort) ? savedPort : 0;
                    }
                    else if (key == "database") settings.Database = value;
                    else if (key == "user") settings.User = value;
                    else if (key == "remember") settings.RememberPassword = value == "1";
                    else if (key == "web_url") settings.WebUploadUrl = value;
                    else if (key == "upload_images") settings.UploadImages = value == "1";
                    else if (key == "web_key" && value.Length > 0)
                    {
                        try
                        {
                            byte[] data = ProtectedData.Unprotect(Convert.FromBase64String(value), null, DataProtectionScope.CurrentUser);
                            settings.WebUploadKey = Encoding.UTF8.GetString(data);
                        }
                        catch (Exception) { settings.WebUploadKey = ""; }
                    }
                    else if (key == "password" && value.Length > 0)
                    {
                        try
                        {
                            byte[] data = ProtectedData.Unprotect(Convert.FromBase64String(value), null, DataProtectionScope.CurrentUser);
                            settings.Password = Encoding.UTF8.GetString(data);
                        }
                        catch (Exception) { settings.Password = ""; }
                    }
                }
            }
            catch (Exception) { }
            return settings;
        }

        private static void SaveSettings(SyncSettings settings)
        {
            try
            {
                AppEnv.Initialize();
                StringBuilder builder = new StringBuilder();
                builder.AppendLine("engine=" + (settings.Engine == SyncEngine.PostgreSql ? "PostgreSql" : "MariaDb"));
                builder.AppendLine("host=" + settings.Host);
                builder.AppendLine("port=" + (settings.Port > 0 ? settings.Port.ToString(CultureInfo.InvariantCulture) : ""));
                builder.AppendLine("database=" + settings.Database);
                builder.AppendLine("user=" + settings.User);
                builder.AppendLine("remember=" + (settings.RememberPassword ? "1" : "0"));
                builder.AppendLine("web_url=" + settings.WebUploadUrl);
                builder.AppendLine("upload_images=" + (settings.UploadImages ? "1" : "0"));
                if (!string.IsNullOrEmpty(settings.WebUploadKey))
                {
                    byte[] data = ProtectedData.Protect(Encoding.UTF8.GetBytes(settings.WebUploadKey), null, DataProtectionScope.CurrentUser);
                    builder.AppendLine("web_key=" + Convert.ToBase64String(data));
                }
                if (settings.RememberPassword && !string.IsNullOrEmpty(settings.Password))
                {
                    byte[] data = ProtectedData.Protect(Encoding.UTF8.GetBytes(settings.Password), null, DataProtectionScope.CurrentUser);
                    builder.AppendLine("password=" + Convert.ToBase64String(data));
                }
                File.WriteAllText(SettingsPath, builder.ToString());
            }
            catch (Exception) { }
        }
    }
}
