using System;
using System.Collections.Generic;
using System.Linq;

namespace ShiftsView.Model
{
    public sealed class ValidationResult
    {
        public ValidationResult()
        {
            Errors = new List<string>();
            Warnings = new List<string>();
        }

        public List<string> Errors { get; private set; }

        public List<string> Warnings { get; private set; }

        public bool IsValid
        {
            get { return Errors.Count == 0; }
        }
    }

    public static class SettingsValidator
    {
        public static ValidationResult Validate(AppSettings settings)
        {
            var result = new ValidationResult();
            if (settings == null)
            {
                result.Errors.Add("Настройки не заданы.");
                return result;
            }

            if (settings.BlockDays < 1 || settings.BlockDays > 31)
            {
                result.Errors.Add("Длина смены должна быть от 1 до 31 дня.");
            }

            if (settings.CycleStart.Year < 2000 || settings.CycleStart.Year > 2100)
            {
                result.Errors.Add("Дата начала графика указана неверно.");
            }

            if (settings.Stores == null || settings.Stores.Count == 0)
            {
                result.Errors.Add("Добавьте хотя бы одну точку.");
                return result;
            }

            var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var store in settings.Stores)
            {
                if (store == null)
                {
                    continue;
                }

                string storeName = (store.Name ?? string.Empty).Trim();
                if (storeName.Length == 0)
                {
                    result.Errors.Add("У каждой точки должно быть название.");
                }
                else
                {
                    if (storeName.Length > 60)
                    {
                        result.Errors.Add("Название точки «" + storeName + "» слишком длинное (максимум 60 символов).");
                    }

                    int count;
                    if (names.TryGetValue(storeName, out count))
                    {
                        names[storeName] = count + 1;
                    }
                    else
                    {
                        names[storeName] = 1;
                    }
                }

                if (store.Sellers == null || store.Sellers.Count == 0)
                {
                    result.Errors.Add("В точке «" + storeName + "» не указан ни один продавец.");
                    continue;
                }

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var seller in store.Sellers)
                {
                    string name = (seller ?? string.Empty).Trim();
                    if (name.Length == 0)
                    {
                        result.Errors.Add("В точке «" + storeName + "» есть пустое имя продавца.");
                        continue;
                    }

                    if (name.Length > 40)
                    {
                        result.Errors.Add("Имя «" + name + "» слишком длинное (максимум 40 символов).");
                    }

                    if (!seen.Add(name))
                    {
                        result.Errors.Add("В точке «" + storeName + "» продавец «" + name +
                                          "» указан дважды. Уберите повтор, иначе график будет сбиваться.");
                    }
                }
            }

            foreach (var pair in names.Where(p => p.Value > 1))
            {
                result.Warnings.Add("Названия точек «" + pair.Key + "» совпадают — проверьте, что это не ошибка.");
            }

            if (settings.Stores.Count > 0 &&
                !settings.Stores.Any(s => string.Equals(s.Id, settings.ThisStoreId, StringComparison.OrdinalIgnoreCase)))
            {
                result.Errors.Add("Не выбрана точка, на которой стоит этот компьютер.");
            }

            if (settings.Stores.Count > 1)
            {
                var allSellers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var store in settings.Stores)
                {
                    if (store.Sellers != null)
                    {
                        foreach (var seller in store.Sellers)
                        {
                            if (!string.IsNullOrWhiteSpace(seller))
                            {
                                allSellers.Add(seller.Trim());
                            }
                        }
                    }
                }

                foreach (var store in settings.Stores)
                {
                    if (store.Sellers == null)
                    {
                        continue;
                    }

                    var duplicates = store.Sellers
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .GroupBy(s => s.Trim(), StringComparer.OrdinalIgnoreCase)
                        .Where(g => g.Count() > 1)
                        .Select(g => g.Key);
                    foreach (var duplicate in duplicates)
                    {
                        if (!result.Errors.Any(e => e.Contains(duplicate)))
                        {
                            result.Warnings.Add("Продавец «" + duplicate + "» повторяется в точке «" + store.Name + "».");
                        }
                    }
                }
            }

            return result;
        }
    }
}
