using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ShiftsView.Infrastructure
{
    /// <summary>Автозапуск через HKCU\...\CurrentVersion\Run (не требует прав администратора).</summary>
    public static class AutoStart
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "ShiftsView";

        public static bool IsEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null)
                    {
                        return false;
                    }

                    var value = key.GetValue(ValueName) as string;
                    return !string.IsNullOrWhiteSpace(value);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static string ExpectedCommand
        {
            get { return "\"" + Application.ExecutablePath + "\" --autostart"; }
        }

        /// <summary>Включает или выключает автозапуск. Бросает исключение при ошибке доступа к реестру.</summary>
        public static void SetEnabled(bool enabled)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                if (key == null)
                {
                    throw new InvalidOperationException("Не удалось открыть раздел автозапуска реестра.");
                }

                if (enabled)
                {
                    key.SetValue(ValueName, ExpectedCommand, RegistryValueKind.String);
                }
                else if (key.GetValue(ValueName) != null)
                {
                    key.DeleteValue(ValueName, false);
                }
            }
        }
    }
}
