using System;

namespace ShiftsView.Model
{
    /// <summary>Русские даты в коротком виде для виджета и предпросмотра.</summary>
    public static class RussianDate
    {
        private static readonly string[] MonthsShort =
        {
            "янв", "фев", "мар", "апр", "мая", "июн",
            "июл", "авг", "сен", "окт", "ноя", "дек"
        };

        private static readonly string[] MonthsFull =
        {
            "января", "февраля", "марта", "апреля", "мая", "июня",
            "июля", "августа", "сентября", "октября", "ноября", "декабря"
        };

        private static readonly string[] WeekdaysShort = { "вс", "пн", "вт", "ср", "чт", "пт", "сб" };

        public static string MonthShort(int month)
        {
            return MonthsShort[(month - 1 + 12) % 12];
        }

        public static string MonthFull(int month)
        {
            return MonthsFull[(month - 1 + 12) % 12];
        }

        public static string WeekdayShort(DayOfWeek day)
        {
            return WeekdaysShort[(int)day];
        }

        /// <summary>"10–11 дек", "30 дек – 2 янв", "10 дек".</summary>
        public static string FormatRange(DateTime start, DateTime endExclusive)
        {
            DateTime end = endExclusive.AddDays(-1);
            if (start.Date == end.Date)
            {
                return start.Day + " " + MonthShort(start.Month);
            }

            if (start.Year == end.Year && start.Month == end.Month)
            {
                return start.Day + "–" + end.Day + " " + MonthShort(start.Month);
            }

            if (start.Year == end.Year || IsNewYearCrossing(start, end))
            {
                return start.Day + " " + MonthShort(start.Month) + " – " + end.Day + " " + MonthShort(end.Month);
            }

            return start.Day + " " + MonthShort(start.Month) + " " + start.Year + " – " +
                   end.Day + " " + MonthShort(end.Month) + " " + end.Year;
        }

        /// <summary>"10–11 декабря".</summary>
        public static string FormatRangeFull(DateTime start, DateTime endExclusive)
        {
            DateTime end = endExclusive.AddDays(-1);
            if (start.Date == end.Date)
            {
                return start.Day + " " + MonthFull(start.Month);
            }

            if (start.Year == end.Year && start.Month == end.Month)
            {
                return start.Day + "–" + end.Day + " " + MonthFull(start.Month);
            }

            if (start.Year == end.Year || IsNewYearCrossing(start, end))
            {
                return start.Day + " " + MonthFull(start.Month) + " – " + end.Day + " " + MonthFull(end.Month);
            }

            return start.Day + " " + MonthFull(start.Month) + " " + start.Year + " – " +
                   end.Day + " " + MonthFull(end.Month) + " " + end.Year;
        }

        private static bool IsNewYearCrossing(DateTime start, DateTime end)
        {
            return end.Year == start.Year + 1 && start.Month == 12 && end.Month == 1;
        }

        /// <summary>"12.12" или "12.12.2027", если год отличается от текущего.</summary>
        public static string FormatShort(DateTime date, DateTime? relativeTo)
        {
            int year = (relativeTo ?? DateTime.Today).Year;
            return date.Year == year
                ? date.ToString("dd.MM")
                : date.ToString("dd.MM.yyyy");
        }

        /// <summary>"10.12\nчт" для шапки таблицы.</summary>
        public static string FormatHeader(DateTime date)
        {
            return date.ToString("dd.MM") + Environment.NewLine + WeekdayShort(date.DayOfWeek);
        }
    }
}
