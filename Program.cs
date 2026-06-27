using System;
using System.Security.Principal;
using System.Windows.Forms;

namespace HttpDebugger
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            if (!IsRunningAsAdmin())
            {
                MessageBox.Show(
                    "Для перехвата пакетов приложение необходимо запускать от имени администратора.\n\n" +
                    "Нажмите OK для перезапуска с правами администратора.",
                    "Требуются права администратора",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                try
                {
                    var process = new System.Diagnostics.Process
                    {
                        StartInfo = new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = Application.ExecutablePath,
                            Verb = "runas",
                            UseShellExecute = true
                        }
                    };
                    process.Start();
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    MessageBox.Show("Запуск отменён пользователем.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.Run(new MainForm());
        }

        static bool IsRunningAsAdmin()
        {
            var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
    }
}
