// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Cats.Core;
using Microsoft.Win32;

namespace Cats.Themes
{
    /// <summary>User-selectable appearance.</summary>
    public enum ThemeMode
    {
        /// <summary>Follow the Windows app mode.</summary>
        System,
        Light,
        Dark,
    }

    /// <summary>
    /// Follows the Windows theme (light/dark + accent color) and colors the title bar to match.
    /// </summary>
    public static class ThemeManager
    {
        private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string AccentKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
        private const string SettingsKey = @"Software\CATS";

        public static bool IsDark { get; private set; }

        /// <summary>Appearance chosen by the user (saved in the registry).</summary>
        public static ThemeMode Mode { get; private set; } = ThemeMode.System;

        /// <summary>Forces light/dark for this session only (start parameter --theme=dark|light).</summary>
        public static bool? ForcedDark { get; set; }

        public static void Initialize()
        {
            Mode = LoadPreference();
            Apply();
            SystemEvents.UserPreferenceChanged += (s, e) =>
            {
                if (e.Category != UserPreferenceCategory.General && e.Category != UserPreferenceCategory.Color &&
                    e.Category != UserPreferenceCategory.VisualStyle) return;
                var app = Application.Current;
                if (app == null) return;
                app.Dispatcher.BeginInvoke(new Action(() =>
                {
                    Apply();
                    foreach (Window window in app.Windows) ApplyChrome(window);
                }));
            };
        }

        /// <summary>Switches the appearance immediately for all open windows and remembers the choice.</summary>
        public static void SetMode(ThemeMode mode)
        {
            Mode = mode;
            ForcedDark = null; // an explicit choice overrides a --theme start parameter
            SavePreference(mode);
            Apply();
            foreach (Window window in Application.Current.Windows) ApplyChrome(window);
        }

        /// <summary>Start argument that reproduces an explicitly chosen appearance (for the elevated restart).</summary>
        public static string StartArgument
        {
            get
            {
                if (ForcedDark.HasValue) return ForcedDark.Value ? "--theme=dark" : "--theme=light";
                if (Mode == ThemeMode.Dark) return "--theme=dark";
                if (Mode == ThemeMode.Light) return "--theme=light";
                return string.Empty;
            }
        }

        private static ThemeMode LoadPreference()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(SettingsKey))
                {
                    var value = key?.GetValue("Theme") as string;
                    if (string.Equals(value, "dark", StringComparison.OrdinalIgnoreCase)) return ThemeMode.Dark;
                    if (string.Equals(value, "light", StringComparison.OrdinalIgnoreCase)) return ThemeMode.Light;
                }
            }
            catch (Exception) { }
            return ThemeMode.System;
        }

        private static void SavePreference(ThemeMode mode)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey))
                    key?.SetValue("Theme", mode.ToString().ToLowerInvariant());
            }
            catch (Exception)
            {
                // Setting cannot be saved (e.g. locked registry) -> applies to this session only
            }
        }

        private static bool SystemIsDark()
        {
            return !SystemParameters.HighContrast && ReadDword(PersonalizeKey, "AppsUseLightTheme", 1) == 0;
        }

        private static void Apply()
        {
            IsDark = ForcedDark ?? (Mode == ThemeMode.Dark || (Mode == ThemeMode.System && SystemIsDark()));

            var resources = Application.Current.Resources;
            var colors = new ResourceDictionary
            {
                Source = new Uri("/CATS;component/Themes/Colors." + (IsDark ? "Dark" : "Light") + ".xaml", UriKind.Relative),
            };
            resources.MergedDictionaries[0] = colors;

            // Accent color from the Windows palette: [0..2] Light3..Light1, [3] Accent, [4..6] Dark1..Dark3
            Color accent = IsDark ? Color.FromRgb(0x60, 0xCD, 0xFF) : Color.FromRgb(0x00, 0x5F, 0xB8);
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AccentKey))
                {
                    var palette = key?.GetValue("AccentPalette") as byte[];
                    if (palette != null && palette.Length >= 32)
                    {
                        int i = (IsDark ? 1 : 4) * 4;
                        accent = Color.FromRgb(palette[i], palette[i + 1], palette[i + 2]);
                    }
                }
            }
            catch (Exception) { }

            Color background = ((SolidColorBrush)colors["AppBg"]).Color;
            resources["Accent"] = Frozen(accent);
            resources["AccentHover"] = Frozen(Blend(accent, background, 0.10));
            resources["AccentPressed"] = Frozen(Blend(accent, background, 0.22));
            resources["OnAccent"] = Frozen(IsDark ? Colors.Black : Colors.White);
        }

        /// <summary>Registers a window so that its title bar matches the theme.</summary>
        public static void Attach(Window window)
        {
            if (new WindowInteropHelper(window).Handle != IntPtr.Zero) ApplyChrome(window);
            else window.SourceInitialized += (s, e) => ApplyChrome(window);
        }

        private static void ApplyChrome(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int dark = IsDark ? 1 : 0;
                if (Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int)) != 0)
                    Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref dark, sizeof(int));

                // Windows 11: title bar in the app background color (COLORREF = 0x00BBGGRR)
                var bg = Application.Current.Resources["AppBg"] as SolidColorBrush;
                if (bg != null)
                {
                    int colorRef = bg.Color.R | (bg.Color.G << 8) | (bg.Color.B << 16);
                    Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_CAPTION_COLOR, ref colorRef, sizeof(int));
                }
            }
            catch (Exception)
            {
                // dwmapi not available / attribute unknown -> default title bar
            }
        }

        private static SolidColorBrush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static Color Blend(Color a, Color b, double amount)
        {
            return Color.FromRgb(
                (byte)(a.R + (b.R - a.R) * amount),
                (byte)(a.G + (b.G - a.G) * amount),
                (byte)(a.B + (b.B - a.B) * amount));
        }

        private static int ReadDword(string path, string name, int fallback)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(path))
                {
                    object value = key?.GetValue(name);
                    return value is int ? (int)value : fallback;
                }
            }
            catch (Exception)
            {
                return fallback;
            }
        }
    }
}
