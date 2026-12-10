using System;
using System.Drawing;
using System.Linq;
using Microsoft.Win32;
using ShiftsView.Model;

namespace ShiftsView.Infrastructure
{
    public sealed class Palette
    {
        public Color Surface { get; set; }
        public Color SurfaceHover { get; set; }
        public Color Border { get; set; }
        public Color Text { get; set; }
        public Color Muted { get; set; }
        public Color Caption { get; set; }
        public Color AccentText { get; set; }
        public Color TodayCell { get; set; }
        public Color BlockAlt { get; set; }
        public Color GridLine { get; set; }
        public Color GridHeader { get; set; }
        public Color WindowBack { get; set; }
    }

    public static class ThemeManager
    {
        private static readonly Color[] Accents =
        {
            ColorTranslator.FromHtml("#2563EB"),
            ColorTranslator.FromHtml("#0D9488"),
            ColorTranslator.FromHtml("#7C3AED"),
            ColorTranslator.FromHtml("#D97706"),
            ColorTranslator.FromHtml("#E11D48"),
            ColorTranslator.FromHtml("#0284C7")
        };

        public static bool IsSystemLight()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key != null)
                    {
                        object value = key.GetValue("AppsUseLightTheme");
                        if (value is int)
                        {
                            return (int)value != 0;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }

            return true;
        }

        public static Palette GetPalette(string theme)
        {
            bool light = theme == "light" || (theme != "dark" && IsSystemLight());
            if (light)
            {
                return new Palette
                {
                    Surface = ColorTranslator.FromHtml("#FFFFFF"),
                    SurfaceHover = ColorTranslator.FromHtml("#F1F5F9"),
                    Border = ColorTranslator.FromHtml("#D8E0EA"),
                    Text = ColorTranslator.FromHtml("#0F172A"),
                    Muted = ColorTranslator.FromHtml("#64748B"),
                    Caption = ColorTranslator.FromHtml("#8A97A8"),
                    AccentText = Color.White,
                    TodayCell = ColorTranslator.FromHtml("#DBEAFE"),
                    BlockAlt = ColorTranslator.FromHtml("#F8FAFC"),
                    GridLine = ColorTranslator.FromHtml("#E2E8F0"),
                    GridHeader = ColorTranslator.FromHtml("#F1F5F9"),
                    WindowBack = ColorTranslator.FromHtml("#F3F5F8")
                };
            }

            return new Palette
            {
                Surface = ColorTranslator.FromHtml("#1E2430"),
                SurfaceHover = ColorTranslator.FromHtml("#27303E"),
                Border = ColorTranslator.FromHtml("#3A4557"),
                Text = ColorTranslator.FromHtml("#F1F5F9"),
                Muted = ColorTranslator.FromHtml("#A7B3C6"),
                Caption = ColorTranslator.FromHtml("#8B98AC"),
                AccentText = Color.White,
                TodayCell = ColorTranslator.FromHtml("#1E3A5F"),
                BlockAlt = ColorTranslator.FromHtml("#232B38"),
                GridLine = ColorTranslator.FromHtml("#313B4C"),
                GridHeader = ColorTranslator.FromHtml("#252D3A"),
                WindowBack = ColorTranslator.FromHtml("#171C25")
            };
        }

        public static Color AccentFor(int index)
        {
            if (index < 0)
            {
                index = 0;
            }

            return Accents[index % Accents.Length];
        }

        public static string BadgeText(StoreSettings store)
        {
            if (store == null)
            {
                return "?";
            }

            string name = (store.Name ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                return "?";
            }

            string[] parts = name.Split(new[] { ' ', '-', '—', '·', '.', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 0)
            {
                string last = parts[parts.Length - 1];
                if (last.Length <= 2)
                {
                    return last.Substring(0, 1).ToUpperInvariant();
                }
            }

            return name.Substring(0, 1).ToUpperInvariant();
        }

        public static int StoreIndex(AppSettings settings, StoreSettings store)
        {
            if (settings == null || settings.Stores == null || store == null)
            {
                return 0;
            }

            int index = settings.Stores.IndexOf(store);
            return index < 0 ? 0 : index;
        }
    }
}
