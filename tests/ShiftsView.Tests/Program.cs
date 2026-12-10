using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ShiftsView.Model;

namespace ShiftsView.Tests
{
    internal static class Program
    {
        private static int _failed;
        private static int _passed;

        private static int Main()
        {
            Run("Пример из задачи: 10–11 декабря", TestExampleFirstBlock);
            Run("Пример из задачи: 12–13 декабря", TestExampleSecondBlock);
            Run("Цикл повторяется через 4 дня", TestCycleRepeats);
            Run("Смена длиной 3 дня", TestThreeDayBlocks);
            Run("Переход через Новый год", TestYearBoundary);
            Run("Дата до начала графика", TestBeforeCycleStart);
            Run("Один продавец в очереди", TestSingleSeller);
            Run("Будущие смены", TestUpcoming);
            Run("Нагрузка за 14 дней", TestWorkload);
            Run("Сохранение и загрузка XML", TestSettingsRoundTrip);
            Run("Экспорт и импорт настроек", TestExportImport);
            Run("Проверка ошибок настроек", TestValidation);
            Run("Русские даты", TestRussianDate);
            Run("Нормализация настроек", TestNormalize);
            Run("Отрицательные координаты окна", TestNegativeWindowPosition);

            Console.WriteLine();
            Console.WriteLine("Пройдено: {0}, провалено: {1}", _passed, _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static void TestExampleFirstBlock()
        {
            var settings = ExampleSettings(new DateTime(2026, 12, 10));
            var day = ScheduleEngine.ForDay(settings, new DateTime(2026, 12, 10));
            Equal("Климова", day.ForStore("k").Seller, "точка К, 10.12");
            Equal("Лебедева", day.ForStore("s").Seller, "точка С, 10.12");

            day = ScheduleEngine.ForDay(settings, new DateTime(2026, 12, 11));
            Equal("Климова", day.ForStore("k").Seller, "точка К, 11.12");
            Equal("Лебедева", day.ForStore("s").Seller, "точка С, 11.12");
            Equal(new DateTime(2026, 12, 10), day.ForStore("k").Start, "начало смены");
            Equal(new DateTime(2026, 12, 12), day.ForStore("k").End, "конец смены");
            Equal("Лебедева", day.ForStore("k").NextSeller, "следующий продавец");
        }

        private static void TestExampleSecondBlock()
        {
            var settings = ExampleSettings(new DateTime(2026, 12, 10));
            var day = ScheduleEngine.ForDay(settings, new DateTime(2026, 12, 12));
            Equal("Лебедева", day.ForStore("k").Seller, "точка К, 12.12");
            Equal("Утробина", day.ForStore("s").Seller, "точка С, 12.12");
            Equal(new DateTime(2026, 12, 12), day.ForStore("s").Start, "начало второй смены");
        }

        private static void TestCycleRepeats()
        {
            var settings = ExampleSettings(new DateTime(2026, 12, 10));
            var day = ScheduleEngine.ForDay(settings, new DateTime(2026, 12, 14));
            Equal("Климова", day.ForStore("k").Seller, "точка К, 14.12");
            Equal("Лебедева", day.ForStore("s").Seller, "точка С, 14.12");
        }

        private static void TestThreeDayBlocks()
        {
            var settings = ExampleSettings(new DateTime(2026, 12, 10));
            settings.BlockDays = 3;
            Equal("Климова", ScheduleEngine.ShiftFor(settings, settings.Stores[0], new DateTime(2026, 12, 12)).Seller,
                "12.12 ещё первая смена");
            Equal("Лебедева", ScheduleEngine.ShiftFor(settings, settings.Stores[0], new DateTime(2026, 12, 13)).Seller,
                "13.12 вторая смена");
            Equal(new DateTime(2026, 12, 13), ScheduleEngine.BlockStart(settings, new DateTime(2026, 12, 15)), "начало блока");
        }

        private static void TestYearBoundary()
        {
            var settings = ExampleSettings(new DateTime(2026, 12, 31));

            var januaryFirst = ScheduleEngine.ShiftFor(settings, settings.Stores[0], new DateTime(2027, 1, 1));
            Equal("Климова", januaryFirst.Seller, "1 января — ещё смена, начавшаяся в декабре");
            Equal(new DateTime(2026, 12, 31), januaryFirst.Start, "смена началась 31 декабря");
            Equal(new DateTime(2027, 1, 2), januaryFirst.End, "смена закончилась 2 января");
            Equal("31 дек – 1 янв", RussianDate.FormatRange(januaryFirst.Start, januaryFirst.End),
                "диапазон через Новый год");

            var januarySecond = ScheduleEngine.ShiftFor(settings, settings.Stores[0], new DateTime(2027, 1, 2));
            Equal("Лебедева", januarySecond.Seller, "2 января — следующая смена");
            Equal(new DateTime(2027, 1, 2), januarySecond.Start, "начало следующей смены");

            var secondStore = ScheduleEngine.ShiftFor(settings, settings.Stores[1], new DateTime(2027, 1, 1));
            Equal("Лебедева", secondStore.Seller, "1 января, точка С");
        }

        private static void TestBeforeCycleStart()
        {
            var settings = ExampleSettings(new DateTime(2026, 12, 10));
            var shift = ScheduleEngine.ShiftFor(settings, settings.Stores[0], new DateTime(2026, 12, 8));
            Equal("Лебедева", shift.Seller, "8.12 — предыдущий блок, вторая очередь");
            Equal(new DateTime(2026, 12, 8), shift.Start, "начало блока");
            Equal(new DateTime(2026, 12, 10), shift.End, "конец блока");
        }

        private static void TestSingleSeller()
        {
            var settings = ExampleSettings(new DateTime(2026, 12, 10));
            settings.Stores[0].Sellers = new List<string> { "Иванова" };
            var shift = ScheduleEngine.ShiftFor(settings, settings.Stores[0], new DateTime(2027, 5, 1));
            Equal("Иванова", shift.Seller, "единственный продавец");
            Equal("Иванова", shift.NextSeller, "следующий — тот же");
        }

        private static void TestUpcoming()
        {
            var settings = ExampleSettings(new DateTime(2026, 12, 10));
            var list = ScheduleEngine.Upcoming(settings, settings.Stores[1], new DateTime(2026, 12, 11), 3);
            Equal(3, list.Count, "количество смен");
            Equal("Лебедева", list[0].Seller, "смена 1");
            Equal("Утробина", list[1].Seller, "смена 2");
            Equal("Лебедева", list[2].Seller, "смена 3");
            Equal(new DateTime(2026, 12, 12), list[1].Start, "дата второй смены");
        }

        private static void TestWorkload()
        {
            var settings = ExampleSettings(new DateTime(2026, 12, 10));
            var workload = ScheduleEngine.Workload(settings, new DateTime(2026, 12, 10), 14);
            Equal(8, workload["Климова"], "Климова за 14 дней");
            Equal(14, workload["Лебедева"], "Лебедева за 14 дней");
            Equal(6, workload["Утробина"], "Утробина за 14 дней");
        }

        private static void TestSettingsRoundTrip()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ShiftsViewTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "settings.xml");
                var store = new SettingsStore(path);
                var settings = ExampleSettings(new DateTime(2026, 12, 10));
                string error;
                True(store.Save(settings, out error), "сохранение: " + error);
                True(File.Exists(path), "файл создан");

                var loaded = store.Load();
                Equal(null, loaded.Warning, "без предупреждений");
                Equal(settings.Stores.Count, loaded.Settings.Stores.Count, "количество точек");
                Equal("Климова", loaded.Settings.Stores[0].Sellers[0], "имя продавца");
                Equal(new DateTime(2026, 12, 10), loaded.Settings.CycleStart, "дата старта");
                Equal(2, loaded.Settings.BlockDays, "длина смены");
                True(loaded.Settings.Window.TopMost, "поверх окон по умолчанию");
                string xml = File.ReadAllText(path);
                True(xml.Contains("<CycleStart>2026-12-10</CycleStart>"), "дата хранится без времени и часового пояса");
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        private static void TestExportImport()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ShiftsViewTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var store = new SettingsStore(Path.Combine(dir, "settings.xml"));
                var settings = ExampleSettings(new DateTime(2026, 12, 10));
                string path = Path.Combine(dir, "copy.xml");
                string error;
                True(store.Export(settings, path, out error), "экспорт: " + error);

                var imported = store.Import(path, out error);
                True(imported != null, "импорт: " + error);
                Equal("Точка С", imported.Stores[1].Name, "название точки");
                Equal(2, imported.Stores[1].Sellers.Count, "продавцы точки");
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        private static void TestValidation()
        {
            var settings = ExampleSettings(new DateTime(2026, 12, 10));
            var validation = SettingsValidator.Validate(settings);
            True(validation.IsValid, "корректные настройки проходят проверку");

            settings.Stores[0].Sellers.Clear();
            validation = SettingsValidator.Validate(settings);
            True(!validation.IsValid, "пустая очередь — ошибка");

            settings = ExampleSettings(new DateTime(2026, 12, 10));
            settings.Stores[0].Sellers.Add("Климова");
            validation = SettingsValidator.Validate(settings);
            True(!validation.IsValid, "дубль в очереди — ошибка");

            settings = ExampleSettings(new DateTime(2026, 12, 10));
            settings.BlockDays = 0;
            validation = SettingsValidator.Validate(settings);
            True(!validation.IsValid, "нулевая длина смены — ошибка");
        }

        private static void TestRussianDate()
        {
            Equal("10–11 дек", RussianDate.FormatRange(new DateTime(2026, 12, 10), new DateTime(2026, 12, 12)), "диапазон");
            Equal("30 дек – 2 янв", RussianDate.FormatRange(new DateTime(2026, 12, 30), new DateTime(2027, 1, 3)), "через год");
            Equal("10 дек", RussianDate.FormatRange(new DateTime(2026, 12, 10), new DateTime(2026, 12, 11)), "один день");
            Equal("10–11 декабря", RussianDate.FormatRangeFull(new DateTime(2026, 12, 10), new DateTime(2026, 12, 12)), "полный месяц");
            Equal("чт", RussianDate.WeekdayShort(new DateTime(2026, 12, 10).DayOfWeek), "день недели");
        }

        private static void TestNormalize()
        {
            var settings = new AppSettings
            {
                BlockDays = 0,
                CycleStart = default(DateTime),
                Stores = new List<StoreSettings>
                {
                    new StoreSettings { Id = "", Name = "  Точка  ", Sellers = new List<string> { " Иванов ", "", "Иванов" } }
                },
                ThisStoreId = "missing"
            };
            settings.Normalize();
            Equal(1, settings.BlockDays, "длина смены исправлена");
            Equal(DateTime.Today, settings.CycleStart, "дата старта исправлена");
            Equal("Точка", settings.Stores[0].Name, "имя точки обрезано");
            Equal(2, settings.Stores[0].Sellers.Count, "пустые имена удалены");
            Equal("Иванов", settings.Stores[0].Sellers[0], "имя обрезано");
            Equal(settings.Stores[0].Id, settings.ThisStoreId, "точка этого ПК выбрана");
        }

        private static void TestNegativeWindowPosition()
        {
            var settings = AppSettings.CreateDefault();
            settings.Window.CustomPosition = true;
            settings.Window.X = -120;
            settings.Window.Y = 300;
            settings.Normalize();
            Equal(-120, settings.Window.X, "отрицательная координата на левом мониторе сохраняется");
            Equal(300, settings.Window.Y, "координата Y сохраняется");
            True(settings.Window.CustomPosition, "своя позиция сохраняется");

            settings.Window.CustomPosition = false;
            settings.Window.X = 500;
            settings.Window.Y = 500;
            settings.Normalize();
            Equal(-1, settings.Window.X, "без своей позиции X сбрасывается");
            Equal(-1, settings.Window.Y, "без своей позиции Y сбрасывается");
        }

        private static AppSettings ExampleSettings(DateTime cycleStart)
        {
            var settings = AppSettings.CreateDefault();
            settings.CycleStart = cycleStart;
            settings.BlockDays = 2;
            return settings;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("  OK   " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("  FAIL " + name + ": " + ex.Message);
            }
        }

        private static void Equal<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception(what + ": ожидалось «" + expected + "», получено «" + actual + "»");
            }
        }

        private static void True(bool condition, string what)
        {
            if (!condition)
            {
                throw new Exception(what);
            }
        }
    }
}
