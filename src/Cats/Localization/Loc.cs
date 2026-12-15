// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using Microsoft.Win32;

namespace Cats.Localization
{
    /// <summary>
    /// Localization (German/English). The texts live in Strings.de.xaml / Strings.en.xaml.
    /// XAML accesses them via {StaticResource key}, code via Loc.T("key").
    /// </summary>
    public static class Loc
    {
        public const string German = "de";
        public const string English = "en";

        private const string RegistryPath = @"Software\CATS";
        private const int DictionaryIndex = 2; // Position in App.xaml (0 = colors, 1 = controls, 2 = texts)

        private static volatile Dictionary<string, string> _map = new Dictionary<string, string>();

        public static string Language { get; private set; } = English;

        /// <summary>Returns the text for the key (thread-safe).</summary>
        public static string T(string key)
        {
            string value;
            return _map.TryGetValue(key, out value) ? value : key;
        }

        /// <summary>Returns the formatted text for the key.</summary>
        public static string F(string key, params object[] args)
        {
            return string.Format(CultureInfo.CurrentCulture, T(key), args);
        }

        public static string FormatDate(DateTime date) => date.ToString(T("Fmt.Date"), CultureInfo.InvariantCulture);

        /// <summary>Loads the language file and replaces the application texts (UI thread).</summary>
        public static void Apply(string language)
        {
            language = Normalize(language);
            var dictionary = new ResourceDictionary
            {
                Source = new Uri("/CATS;component/Localization/Strings." + language + ".xaml", UriKind.Relative),
            };

            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (DictionaryEntry entry in dictionary)
            {
                var key = entry.Key as string;
                var value = entry.Value as string;
                if (key != null && value != null) map[key] = value;
            }

            var merged = Application.Current.Resources.MergedDictionaries;
            if (merged.Count > DictionaryIndex) merged[DictionaryIndex] = dictionary;
            else merged.Add(dictionary);

            _map = map;
            Language = language;

            var culture = new CultureInfo(language == German ? "de-DE" : "en-US");
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            System.Threading.Thread.CurrentThread.CurrentUICulture = culture;
        }

        /// <summary>Saved language; English (default) when nothing is saved.</summary>
        public static string LoadPreference()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RegistryPath))
                {
                    var value = key?.GetValue("Language") as string;
                    if (!string.IsNullOrEmpty(value)) return Normalize(value);
                }
            }
            catch (Exception) { }
            return English;
        }

        public static void SavePreference(string language)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RegistryPath))
                    key?.SetValue("Language", Normalize(language));
            }
            catch (Exception)
            {
                // Setting cannot be saved (e.g. locked registry) -> applies to this session only
            }
        }

        public static string Normalize(string language)
        {
            return string.Equals(language, German, StringComparison.OrdinalIgnoreCase) ? German : English;
        }
    }
}
