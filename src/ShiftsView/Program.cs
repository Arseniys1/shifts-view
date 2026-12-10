using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using ShiftsView.Infrastructure;
using ShiftsView.Model;

namespace ShiftsView
{
    internal static class Program
    {
        private const string MutexName = @"Local\ShiftsView.SingleInstance";

        [STAThread]
        private static void Main(string[] args)
        {
            bool openSettings = args != null && args.Any(a =>
                string.Equals(a, "--settings", StringComparison.OrdinalIgnoreCase));
            bool autoStart = args != null && args.Any(a =>
                string.Equals(a, "--autostart", StringComparison.OrdinalIgnoreCase));

            using (var mutex = new Mutex(true, MutexName, out bool createdNew))
            {
                if (!createdNew)
                {
                    NativeMethods.NotifyRunningInstance();
                    return;
                }

                try
                {
                    Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
                    Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");
                }
                catch (Exception)
                {
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (sender, eventArgs) => HandleException(eventArgs.Exception);
                AppDomain.CurrentDomain.UnhandledException += (sender, eventArgs) =>
                    HandleException(eventArgs.ExceptionObject as Exception);

                Logger.Info("Запуск. Аргументы: " + string.Join(" ", args ?? new string[0]));
                Logger.Info("Файл настроек: " + AppPaths.SettingsFile);

                AppSettings settings;
                SettingsStore store;
                LoadResult load = null;
                try
                {
                    store = new SettingsStore(AppPaths.SettingsFile);
                    load = store.Load();
                    settings = load.Settings;
                }
                catch (Exception ex)
                {
                    Logger.Error("Не удалось загрузить настройки, используются стандартные.", ex);
                    settings = AppSettings.CreateDefault();
                    settings.Normalize();
                    store = new SettingsStore(AppPaths.SettingsFile);
                }

                if (load != null && !string.IsNullOrEmpty(load.Warning))
                {
                    Logger.Info("Предупреждение: " + load.Warning);
                    MessageBox.Show(load.Warning, "Смены", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }

                bool shouldOpenSettings = openSettings ||
                                          (load != null && load.Created && !autoStart);
                using (var controller = new AppController(store, settings))
                {
                    controller.Run(shouldOpenSettings);
                }

                Logger.Info("Программа завершена.");
            }
        }

        private static void HandleException(Exception exception)
        {
            if (exception == null)
            {
                return;
            }

            Logger.Error("Необработанная ошибка.", exception);
            try
            {
                MessageBox.Show(
                    "Произошла ошибка:" + Environment.NewLine + exception.Message +
                    Environment.NewLine + Environment.NewLine +
                    "Подробности записаны в журнал:" + Environment.NewLine + AppPaths.LogFile,
                    "Смены", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception)
            {
            }
        }
    }
}
