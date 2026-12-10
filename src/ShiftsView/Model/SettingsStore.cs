using System;
using System.IO;

namespace ShiftsView.Model
{
    public static class AppPaths
    {
        public static string DataDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ShiftsView");
            }
        }

        public static string SettingsFile
        {
            get { return Path.Combine(DataDirectory, "settings.xml"); }
        }

        public static string LogFile
        {
            get { return Path.Combine(DataDirectory, "app.log"); }
        }
    }

    public sealed class LoadResult
    {
        public AppSettings Settings { get; set; }

        /// <summary>Предупреждение для пользователя (например, файл настроек был повреждён).</summary>
        public string Warning { get; set; }

        /// <summary>true, если файл настроек только что создан с настройками по умолчанию.</summary>
        public bool Created { get; set; }

        public string FilePath { get; set; }
    }

    /// <summary>Чтение и запись settings.xml.</summary>
    public sealed class SettingsStore
    {
        public SettingsStore(string filePath)
        {
            FilePath = string.IsNullOrWhiteSpace(filePath) ? AppPaths.SettingsFile : filePath;
        }

        public string FilePath { get; private set; }

        public LoadResult Load()
        {
            var result = new LoadResult { FilePath = FilePath };

            if (!File.Exists(FilePath))
            {
                var settings = AppSettings.CreateDefault();
                settings.Normalize();
                string error;
                Save(settings, out error);
                result.Settings = settings;
                result.Created = true;
                if (!string.IsNullOrEmpty(error))
                {
                    result.Warning = "Не удалось сохранить настройки по умолчанию: " + error;
                }
                return result;
            }

            try
            {
                var settings = ReadFile(FilePath);
                settings.Normalize();
                if (settings.Stores == null || settings.Stores.Count == 0)
                {
                    throw new InvalidDataException("В файле нет ни одной точки.");
                }

                result.Settings = settings;
                return result;
            }
            catch (Exception ex)
            {
                result.Settings = AppSettings.CreateDefault();
                result.Settings.Normalize();
                result.Warning = "Не удалось прочитать настройки (" + ex.Message +
                                 "). Созданы настройки по умолчанию, повреждённый файл сохранён рядом.";
                TryBackupBrokenFile();
                string saveError;
                Save(result.Settings, out saveError);
                return result;
            }
        }

        public bool Save(AppSettings settings, out string error)
        {
            error = null;
            if (settings == null)
            {
                error = "Нет настроек для сохранения.";
                return false;
            }

            settings.Normalize();
            var validation = SettingsValidator.Validate(settings);
            if (!validation.IsValid)
            {
                error = string.Join(Environment.NewLine, validation.Errors.ToArray());
                return false;
            }

            try
            {
                WriteFile(settings, FilePath);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public bool Export(AppSettings settings, string targetPath, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(targetPath))
            {
                error = "Не указан файл.";
                return false;
            }

            try
            {
                var copy = settings.Clone();
                copy.Normalize();
                WriteFile(copy, targetPath);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public AppSettings Import(string sourcePath, out string error)
        {
            error = null;
            try
            {
                var settings = ReadFile(sourcePath);
                settings.Normalize();
                if (settings.Stores == null || settings.Stores.Count == 0)
                {
                    error = "В выбранном файле нет ни одной точки.";
                    return null;
                }

                var validation = SettingsValidator.Validate(settings);
                if (!validation.IsValid)
                {
                    error = string.Join(Environment.NewLine, validation.Errors.ToArray());
                    return null;
                }

                return settings;
            }
            catch (Exception ex)
            {
                error = "Не удалось прочитать файл: " + ex.Message;
                return null;
            }
        }

        private static AppSettings ReadFile(string path)
        {
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(AppSettings));
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                return (AppSettings)serializer.Deserialize(stream);
            }
        }

        private static void WriteFile(AppSettings settings, string path)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempPath = path + ".tmp";
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(AppSettings));
            var writerSettings = new System.Xml.XmlWriterSettings
            {
                Indent = true,
                IndentChars = "  ",
                Encoding = new System.Text.UTF8Encoding(false),
                NewLineChars = Environment.NewLine
            };

            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = System.Xml.XmlWriter.Create(stream, writerSettings))
            {
                serializer.Serialize(writer, settings);
                writer.Flush();
                stream.Flush(true);
            }

            if (File.Exists(path))
            {
                string backup = path + ".bak";
                try
                {
                    File.Replace(tempPath, path, backup, true);
                    return;
                }
                catch (Exception)
                {
                    // File.Replace не работает на некоторых сетевых дисках — используем обычную замену.
                    File.Copy(tempPath, path, true);
                    TryDelete(tempPath);
                    return;
                }
            }

            File.Move(tempPath, path);
        }

        private void TryBackupBrokenFile()
        {
            try
            {
                if (!File.Exists(FilePath))
                {
                    return;
                }

                string backup = Path.Combine(
                    Path.GetDirectoryName(FilePath) ?? string.Empty,
                    "settings.bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".xml");
                File.Move(FilePath, backup);
            }
            catch (Exception)
            {
                // Резервная копия не критична.
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
