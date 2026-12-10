using System;
using System.IO;
using System.Text;

namespace ShiftsView.Infrastructure
{
    /// <summary>Простой журнал в %LOCALAPPDATA%\ShiftsView\app.log.</summary>
    public static class Logger
    {
        private static readonly object Sync = new object();
        private const long MaxSize = 512 * 1024;

        public static void Info(string message)
        {
            Write("INFO", message);
        }

        public static void Error(string message, Exception exception)
        {
            var text = new StringBuilder(message);
            if (exception != null)
            {
                text.AppendLine();
                text.Append(exception);
            }
            Write("ERROR", text.ToString());
        }

        private static void Write(string level, string message)
        {
            try
            {
                lock (Sync)
                {
                    Directory.CreateDirectory(Model.AppPaths.DataDirectory);
                    string path = Model.AppPaths.LogFile;
                    RotateIfNeeded(path);
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + level + "] " +
                                  (message ?? string.Empty);
                    File.AppendAllText(path, line + Environment.NewLine, new UTF8Encoding(false));
                }
            }
            catch (Exception)
            {
                // Журнал не должен ломать работу программы.
            }
        }

        private static void RotateIfNeeded(string path)
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists || info.Length < MaxSize)
                {
                    return;
                }

                string previous = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, "app.1.log");
                if (File.Exists(previous))
                {
                    File.Delete(previous);
                }
                File.Move(path, previous);
            }
            catch (Exception)
            {
            }
        }
    }
}
