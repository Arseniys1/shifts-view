using System;
using System.Collections.Generic;
using System.Linq;

namespace ShiftsView.Model
{
    /// <summary>Одна смена одного продавца в одной точке.</summary>
    public sealed class StoreShift
    {
        public StoreSettings Store { get; set; }

        public string StoreName
        {
            get { return Store == null ? string.Empty : Store.Name; }
        }

        public string Seller { get; set; }

        /// <summary>Первый день смены (включительно), 00:00.</summary>
        public DateTime Start { get; set; }

        /// <summary>Первый день следующей смены (не включается), 00:00.</summary>
        public DateTime End { get; set; }

        public int BlockIndex { get; set; }

        public int QueueIndex { get; set; }

        public string NextSeller { get; set; }

        public DateTime NextStart
        {
            get { return End; }
        }

        public bool HasSeller
        {
            get { return !string.IsNullOrEmpty(Seller); }
        }
    }

    public sealed class DaySchedule
    {
        public DaySchedule(DateTime date, List<StoreShift> shifts)
        {
            Date = date;
            Shifts = shifts;
        }

        public DateTime Date { get; private set; }

        public List<StoreShift> Shifts { get; private set; }

        public StoreShift ForStore(string storeId)
        {
            if (Shifts == null)
            {
                return null;
            }

            return Shifts.FirstOrDefault(s => s.Store != null &&
                string.Equals(s.Store.Id, storeId, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Расчёт графика. В каждой точке свой список продавцов, они меняются
    /// по кругу каждые BlockDays дней. Первый продавец списка работает
    /// в день CycleStart. Например, точка К: Климова, Лебедева; точка С:
    /// Лебедева, Утробина; смена 2 дня, старт 10.12:
    ///   10–11.12  К — Климова,    С — Лебедева
    ///   12–13.12  К — Лебедева,   С — Утробина
    ///   14–15.12  К — Климова,    С — Лебедева
    /// </summary>
    public static class ScheduleEngine
    {
        public static int BlockIndex(AppSettings settings, DateTime date)
        {
            if (settings == null)
            {
                return 0;
            }

            int blockDays = Math.Max(1, settings.BlockDays);
            long days = (date.Date - settings.CycleStart.Date).Days;
            return (int)FloorDiv(days, blockDays);
        }

        public static DateTime BlockStart(AppSettings settings, DateTime date)
        {
            int blockDays = Math.Max(1, settings == null ? 1 : settings.BlockDays);
            var start = settings == null ? date.Date : settings.CycleStart.Date;
            return start.AddDays((long)BlockIndex(settings, date) * blockDays);
        }

        public static StoreShift ShiftFor(AppSettings settings, StoreSettings store, DateTime date)
        {
            if (settings == null)
            {
                throw new ArgumentNullException("settings");
            }

            int blockDays = Math.Max(1, settings.BlockDays);
            int blockIndex = BlockIndex(settings, date);
            DateTime start = settings.CycleStart.Date.AddDays((long)blockIndex * blockDays);

            var result = new StoreShift
            {
                Store = store,
                Start = start,
                End = start.AddDays(blockDays),
                BlockIndex = blockIndex,
                QueueIndex = -1,
                Seller = string.Empty,
                NextSeller = string.Empty
            };

            if (store != null && store.Sellers != null && store.Sellers.Count > 0)
            {
                int count = store.Sellers.Count;
                int index = Mod(blockIndex, count);
                result.QueueIndex = index;
                result.Seller = store.Sellers[index] ?? string.Empty;
                result.NextSeller = store.Sellers[(index + 1) % count] ?? string.Empty;
            }

            return result;
        }

        public static DaySchedule ForDay(AppSettings settings, DateTime date)
        {
            var shifts = new List<StoreShift>();
            if (settings != null && settings.Stores != null)
            {
                foreach (var store in settings.Stores)
                {
                    if (store != null)
                    {
                        shifts.Add(ShiftFor(settings, store, date));
                    }
                }
            }

            return new DaySchedule(date.Date, shifts);
        }

        /// <summary>Несколько будущих смен подряд, начиная со смены, в которую попадает fromDate.</summary>
        public static List<StoreShift> Upcoming(AppSettings settings, StoreSettings store, DateTime fromDate, int count)
        {
            var result = new List<StoreShift>();
            if (store == null || count <= 0)
            {
                return result;
            }

            var shift = ShiftFor(settings, store, fromDate);
            for (int i = 0; i < count; i++)
            {
                result.Add(shift);
                shift = ShiftFor(settings, store, shift.End);
            }

            return result;
        }

        /// <summary>Сколько смен (точко-дней) выпадает на каждого продавца за период.</summary>
        public static Dictionary<string, int> Workload(AppSettings settings, DateTime fromDate, int days)
        {
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (settings == null || settings.Stores == null || days <= 0)
            {
                return result;
            }

            for (int day = 0; day < days; day++)
            {
                var schedule = ForDay(settings, fromDate.AddDays(day));
                foreach (var shift in schedule.Shifts)
                {
                    if (!shift.HasSeller)
                    {
                        continue;
                    }

                    int value;
                    result.TryGetValue(shift.Seller, out value);
                    result[shift.Seller] = value + 1;
                }
            }

            return result;
        }

        private static long FloorDiv(long value, int divisor)
        {
            if (value >= 0)
            {
                return value / divisor;
            }

            return -((-value + divisor - 1) / divisor);
        }

        private static int Mod(int value, int divisor)
        {
            int result = value % divisor;
            return result < 0 ? result + divisor : result;
        }
    }
}
