using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Serialization;

namespace ShiftsView.Model
{
    /// <summary>
    /// Полные настройки приложения. Файл settings.xml лежит в папке данных
    /// приложения и может быть скопирован на второй кассовый компьютер.
    /// </summary>
    [XmlRoot("settings")]
    public sealed class AppSettings
    {
        public const int CurrentVersion = 1;

        public int Version { get; set; } = CurrentVersion;

        /// <summary>Длина одной смены в днях (обычно 2).</summary>
        public int BlockDays { get; set; } = 2;

        /// <summary>Первый день графика: в этот день в каждой точке работает первый продавец из её очереди.</summary>
        [XmlElement(DataType = "date")]
        public DateTime CycleStart { get; set; } = DateTime.Today;

        /// <summary>Id точки, на которой стоит этот компьютер.</summary>
        public string ThisStoreId { get; set; } = string.Empty;

        [XmlArray("stores")]
        [XmlArrayItem("store")]
        public List<StoreSettings> Stores { get; set; } = new List<StoreSettings>();

        public WindowSettings Window { get; set; } = new WindowSettings();

        [XmlIgnore]
        public StoreSettings ThisStore
        {
            get
            {
                if (Stores == null || Stores.Count == 0)
                {
                    return null;
                }

                return Stores.FirstOrDefault(s => s != null && s.Id == ThisStoreId) ?? Stores[0];
            }
        }

        public static AppSettings CreateDefault()
        {
            var settings = new AppSettings
            {
                Version = CurrentVersion,
                BlockDays = 2,
                CycleStart = DateTime.Today,
                Stores = new List<StoreSettings>
                {
                    new StoreSettings
                    {
                        Id = "k",
                        Name = "Точка К",
                        Sellers = new List<string> { "Климова", "Лебедева" }
                    },
                    new StoreSettings
                    {
                        Id = "s",
                        Name = "Точка С",
                        Sellers = new List<string> { "Лебедева", "Утробина" }
                    }
                },
                Window = new WindowSettings()
            };
            settings.ThisStoreId = settings.Stores[0].Id;
            return settings;
        }

        public AppSettings Clone()
        {
            var copy = new AppSettings
            {
                Version = Version,
                BlockDays = BlockDays,
                CycleStart = CycleStart,
                ThisStoreId = ThisStoreId,
                Stores = new List<StoreSettings>(),
                Window = Window == null ? new WindowSettings() : Window.Clone()
            };

            if (Stores != null)
            {
                foreach (var store in Stores)
                {
                    if (store != null)
                    {
                        copy.Stores.Add(store.Clone());
                    }
                }
            }

            return copy;
        }

        /// <summary>Приводит настройки в согласованный вид. Вызывается после загрузки и перед сохранением.</summary>
        public void Normalize()
        {
            Version = CurrentVersion;
            BlockDays = Math.Max(1, Math.Min(31, BlockDays));

            if (CycleStart == default(DateTime))
            {
                CycleStart = DateTime.Today;
            }
            CycleStart = CycleStart.Date;

            if (Window == null)
            {
                Window = new WindowSettings();
            }
            Window.Normalize();

            if (Stores == null)
            {
                Stores = new List<StoreSettings>();
            }

            Stores.RemoveAll(s => s == null);
            var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var store in Stores)
            {
                store.Id = (store.Id ?? string.Empty).Trim();
                if (store.Id.Length == 0 || usedIds.Contains(store.Id))
                {
                    store.Id = Guid.NewGuid().ToString("N");
                }
                usedIds.Add(store.Id);

                store.Name = (store.Name ?? string.Empty).Trim();
                if (store.Name.Length == 0)
                {
                    store.Name = "Точка";
                }

                var sellers = new List<string>();
                if (store.Sellers != null)
                {
                    foreach (var seller in store.Sellers)
                    {
                        var name = (seller ?? string.Empty).Trim();
                        if (name.Length > 0)
                        {
                            sellers.Add(name);
                        }
                    }
                }
                store.Sellers = sellers;
            }

            if (Stores.Count == 0)
            {
                var seeded = CreateDefault();
                Stores.AddRange(seeded.Stores.Select(s => s.Clone()));
            }

            if (!Stores.Any(s => string.Equals(s.Id, ThisStoreId, StringComparison.OrdinalIgnoreCase)))
            {
                ThisStoreId = Stores[0].Id;
            }
        }
    }

    public sealed class StoreSettings
    {
        [XmlAttribute("id")]
        public string Id { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        [XmlArray("sellers")]
        [XmlArrayItem("seller")]
        public List<string> Sellers { get; set; } = new List<string>();

        public StoreSettings Clone()
        {
            return new StoreSettings
            {
                Id = Id,
                Name = Name,
                Sellers = Sellers == null ? new List<string>() : new List<string>(Sellers)
            };
        }
    }

    public sealed class WindowSettings
    {
        /// <summary>Компактный вид — только имя продавца.</summary>
        public bool Compact { get; set; }

        /// <summary>Держать окно поверх панели задач и остальных окон.</summary>
        public bool TopMost { get; set; } = true;

        /// <summary>Пользователь перетащил окно в своё место.</summary>
        public bool CustomPosition { get; set; }

        public int X { get; set; } = -1;

        public int Y { get; set; } = -1;

        /// <summary>system, light или dark.</summary>
        public string Theme { get; set; } = "system";

        public WindowSettings Clone()
        {
            return new WindowSettings
            {
                Compact = Compact,
                TopMost = TopMost,
                CustomPosition = CustomPosition,
                X = X,
                Y = Y,
                Theme = Theme
            };
        }

        public void Normalize()
        {
            if (Theme != "light" && Theme != "dark")
            {
                Theme = "system";
            }

            if (X < -100000 || Y < -100000)
            {
                X = -1;
                Y = -1;
                CustomPosition = false;
            }

            if (!CustomPosition)
            {
                X = -1;
                Y = -1;
            }
        }
    }
}
