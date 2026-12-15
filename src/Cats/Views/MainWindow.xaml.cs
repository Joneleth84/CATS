// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Windows;
using System.Windows.Input;
using Cats.Core;
using Cats.Localization;
using Cats.Themes;

namespace Cats.Views
{
    public partial class MainWindow : Window
    {
        private readonly UrlAclPage _urlPage = new UrlAclPage();
        private readonly SslPage _sslPage = new SslPage();
        private readonly InfoPage _infoPage = new InfoPage();

        public MainWindow(string startPage)
        {
            InitializeComponent();
            ThemeManager.Attach(this);

            Title = "CATS – " + Environment.MachineName + (Elevation.IsElevated ? " (Administrator)" : string.Empty);

            foreach (UIElement page in new UIElement[] { _urlPage, _sslPage, _infoPage })
            {
                page.Visibility = Visibility.Collapsed;
                PageHost.Children.Add(page);
            }

            _urlPage.CountChanged += count => UrlCount.Text = count.ToString();
            _sslPage.CountChanged += count => SslCount.Text = count.ToString();

            Ui.RestartArguments = () => ("--page=" + CurrentPage + " --lang=" + Loc.Language + " " + ThemeManager.StartArgument).Trim();

            ApplyElevationState();

            if (string.Equals(startPage, "ssl", StringComparison.OrdinalIgnoreCase)) NavSsl.IsChecked = true;
            else if (string.Equals(startPage, "info", StringComparison.OrdinalIgnoreCase)) NavInfo.IsChecked = true;
            else NavUrl.IsChecked = true;

            Loaded += async (s, e) =>
            {
                // Load both lists in parallel in the background
                var url = _urlPage.ReloadAsync();
                var ssl = _sslPage.ReloadAsync();
                await url;
                await ssl;
            };
        }

        /// <summary>Identifier of the displayed page (url, ssl, info).</summary>
        public string CurrentPage => NavSsl.IsChecked == true ? "ssl" : NavInfo.IsChecked == true ? "info" : "url";

        private void ApplyElevationState()
        {
            switch (Elevation.State)
            {
                case ElevationState.Elevated:
                    ElevationIcon.SetResourceReference(ForegroundProperty, "Ok");
                    ElevationTitle.Text = Loc.T("Elev.Admin.Title");
                    ElevationText.Text = Loc.T("Elev.Admin.Text");
                    ElevateButton.Visibility = Visibility.Collapsed;
                    ReadOnlyBar.Visibility = Visibility.Collapsed;
                    break;
                case ElevationState.AdminNotElevated:
                    ElevationIcon.SetResourceReference(ForegroundProperty, "Warn");
                    ElevationTitle.Text = Loc.T("Elev.ReadOnly.Title");
                    ElevationText.Text = Loc.T("Elev.NotElevated.Text");
                    break;
                default:
                    ElevationIcon.SetResourceReference(ForegroundProperty, "Warn");
                    ElevationTitle.Text = Loc.T("Elev.ReadOnly.Title");
                    ElevationText.Text = Loc.F("Elev.Standard.Text", Elevation.UserName);
                    break;
            }
        }

        private void OnNavigate(object sender, RoutedEventArgs e)
        {
            _urlPage.Visibility = NavUrl.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            _sslPage.Visibility = NavSsl.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            _infoPage.Visibility = NavInfo.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

            // The notice is redundant on the help page – it shows the status in detail
            ReadOnlyBar.Visibility = Elevation.IsElevated || NavInfo.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
        }

        private void OnElevate(object sender, RoutedEventArgs e)
        {
            Ui.RestartElevated(this);
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (e.Key == Key.D1) { NavUrl.IsChecked = true; e.Handled = true; }
                else if (e.Key == Key.D2) { NavSsl.IsChecked = true; e.Handled = true; }
            }
        }
    }
}
