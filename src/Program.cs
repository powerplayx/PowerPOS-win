using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace PowerPosWin
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e) { ReportFatal(e.Exception); };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                Exception exception = e.ExceptionObject as Exception;
                ReportFatal(exception);
            };

            try
            {
                Repo repo = Bootstrap.Initialize(true);
                Theme.LoadPreference();
                while (true)
                {
                    using (LoginForm login = new LoginForm(repo))
                    {
                        if (login.ShowDialog() != DialogResult.OK) break;
                        User user = login.AuthenticatedUser;
                        if (user == null) break;
                        MainForm main = new MainForm(repo, repo.GetShop(), user);
                        Application.Run(main);
                        bool logout = main.LogoutRequested;
                        main.Dispose();
                        if (!logout) break;
                    }
                }
            }
            catch (Exception exception)
            {
                ReportFatal(exception);
            }
        }

        private static void ReportFatal(Exception exception)
        {
            if (exception == null) return;
            string message = exception.Message;
            try
            {
                AppEnv.Initialize();
                string path = Path.Combine(AppEnv.DataDir, "error.log");
                StringBuilder builder = new StringBuilder();
                builder.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                builder.AppendLine(exception.ToString());
                builder.AppendLine();
                File.AppendAllText(path, builder.ToString(), Encoding.UTF8);
                message += "\n\nDetails were written to:\n" + path;
            }
            catch (Exception)
            {
            }
            MessageBox.Show("PowerPOS win hit an unexpected problem.\n\n" + message, "PowerPOS win",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
