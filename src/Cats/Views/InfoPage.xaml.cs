// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Cats.Core;
using Cats.Localization;
using Cats.Themes;

namespace Cats.Views
{
    public partial class InfoPage : UserControl
    {
        private bool _loading = true;

        public InfoPage()
        {
            InitializeComponent();

            LanguageBox.SelectedIndex = Loc.Language == Loc.English ? 1 : 0;
            // Bilingual heading so the setting can be found in either language
            LanguageSuffix.Text = Loc.Language == Loc.English ? " · Sprache" : " · Language";
            ThemeBox.SelectedIndex = (int)ThemeManager.Mode;
            _loading = false;

            string user = Elevation.UserName;
            switch (Elevation.State)
            {
                case ElevationState.Elevated:
                    StateIcon.SetResourceReference(ForegroundProperty, "Ok");
                    StateTitle.Text = Loc.T("Info.State.Admin.Title");
                    StateText.Text = Loc.F("Info.State.Admin.Text", user);
                    ElevateButton.Visibility = Visibility.Collapsed;
                    break;
                case ElevationState.AdminNotElevated:
                    StateIcon.SetResourceReference(ForegroundProperty, "Warn");
                    StateTitle.Text = Loc.T("Info.State.NotElevated.Title");
                    StateText.Text = Loc.F("Info.State.NotElevated.Text", user);
                    break;
                default:
                    StateIcon.SetResourceReference(ForegroundProperty, "Warn");
                    StateTitle.Text = Loc.T("Info.State.Standard.Title");
                    StateText.Text = Loc.F("Info.State.Standard.Text", user);
                    break;
            }

            Version version = Assembly.GetExecutingAssembly().GetName().Version;
            VersionText.Text = Loc.F("Info.Version", version.ToString(3), Environment.Version,
                Loc.T(Environment.Is64BitProcess ? "Info.Bit64" : "Info.Bit32"));
        }

        private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            string language = (LanguageBox.SelectedItem as ComboBoxItem)?.Tag as string;
            if (language == null || language == Loc.Language) return;

            // Rebuild the window only after the selection event has completed
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                ((App)Application.Current).SwitchLanguage(language, "info")));
        }

        private const string AuthorMail = "office@gritsch.dev";

        private void OnLink(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            Open(e.Uri.AbsoluteUri);
            e.Handled = true;
        }

        private void OnMail(object sender, RoutedEventArgs e)
        {
            Open("mailto:" + AuthorMail + "?subject=CATS");
        }

        private void Open(string target)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
            }
            catch (Exception)
            {
                // No mail client / browser registered -> copy the address to the clipboard
                Ui.Copy(target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ? AuthorMail : target);
            }
        }

        private void OnShowLicense(object sender, RoutedEventArgs e)
        {
            new LicenseWindow { Owner = Window.GetWindow(this) }.ShowDialog();
        }

        private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            ThemeMode mode;
            if (Enum.TryParse((ThemeBox.SelectedItem as ComboBoxItem)?.Tag as string, out mode))
                ThemeManager.SetMode(mode); // colors are DynamicResources -> no window rebuild needed
        }

        private void OnElevate(object sender, RoutedEventArgs e)
        {
            Ui.RestartElevated(Window.GetWindow(this));
        }
    }
}
