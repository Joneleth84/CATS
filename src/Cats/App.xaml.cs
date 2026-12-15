// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Windows;
using System.Windows.Threading;
using Cats.Core;
using Cats.Localization;
using Cats.Themes;
using Cats.Views;

namespace Cats
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            DispatcherUnhandledException += OnUnhandledException;

            // --page=ssl   : start page (passed on elevated restart)
            // --lang=en    : language (de | en), default: saved setting, otherwise English
            // --theme=dark : force theme for this session (dark | light), default: saved setting, otherwise Windows
            string page = null, lang = null, shot = null, shotView = null;
            foreach (string arg in e.Args)
            {
                if (arg.StartsWith("--page=", StringComparison.OrdinalIgnoreCase)) page = arg.Substring(7);
                else if (arg.StartsWith("--lang=", StringComparison.OrdinalIgnoreCase)) lang = arg.Substring(7);
                else if (arg.Equals("--theme=dark", StringComparison.OrdinalIgnoreCase)) ThemeManager.ForcedDark = true;
                else if (arg.Equals("--theme=light", StringComparison.OrdinalIgnoreCase)) ThemeManager.ForcedDark = false;
                else if (arg.StartsWith("--shot=", StringComparison.OrdinalIgnoreCase)) shot = arg.Substring(7);
                else if (arg.StartsWith("--shot-view=", StringComparison.OrdinalIgnoreCase)) shotView = arg.Substring(12);
            }

            Loc.Apply(lang ?? Loc.LoadPreference());
            ThemeManager.Initialize();

            var window = new MainWindow(page);
            MainWindow = window;
            window.Show();
#if DEBUG
            if (shot != null) DebugShot.Run(window, shot, shotView);
#endif
        }

        /// <summary>
        /// Switches the language: swaps the texts, saves the setting and rebuilds the main window
        /// (position, size and current page are preserved).
        /// </summary>
        public void SwitchLanguage(string language, string page)
        {
            language = Loc.Normalize(language);
            if (language == Loc.Language) return;

            Loc.Apply(language);
            Loc.SavePreference(language);

            var old = MainWindow;
            var window = new MainWindow(page);
            if (old != null)
            {
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                var bounds = old.RestoreBounds;
                if (!bounds.IsEmpty)
                {
                    window.Left = bounds.Left;
                    window.Top = bounds.Top;
                    window.Width = bounds.Width;
                    window.Height = bounds.Height;
                }
                if (old.WindowState == WindowState.Maximized) window.WindowState = WindowState.Maximized;
            }

            MainWindow = window;
            window.Show();
            old?.Close();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            HttpSysStore.Shutdown();
            base.OnExit(e);
        }

        private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;
            try
            {
                MessageDialog.Show(MainWindow != null && MainWindow.IsLoaded ? MainWindow : null,
                    Loc.T("Err.Unexpected"), e.Exception.Message, null, null, DialogKind.Error,
                    new[] { e.Exception.GetType().FullName });
            }
            catch (Exception)
            {
                MessageBox.Show(e.Exception.ToString(), "CATS");
            }
        }
    }
}
