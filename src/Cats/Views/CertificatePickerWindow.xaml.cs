// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Cats.Core;
using Cats.Localization;
using Cats.Themes;

namespace Cats.Views
{
    /// <summary>Selects a certificate from a store of the local computer.</summary>
    public partial class CertificatePickerWindow : Window
    {
        private List<CertificateInfo> _all = new List<CertificateInfo>();
        private bool _loading = true;

        public CertificateInfo SelectedCertificate { get; private set; }

        public CertificatePickerWindow(string storeName, string currentThumbprint)
        {
            InitializeComponent();
            ThemeManager.Attach(this);

            foreach (string store in CertStore.CommonStores) StoreBox.Items.Add(store);
            StoreBox.Text = string.IsNullOrWhiteSpace(storeName) ? "MY" : storeName;
            StoreBox.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) => LoadStore()));

            _loading = false;
            LoadStore();

            if (!string.IsNullOrEmpty(currentThumbprint))
            {
                // Show the currently bound certificate even if the filter would hide it
                var current = _all.FirstOrDefault(c => string.Equals(c.Thumbprint, currentThumbprint, StringComparison.OrdinalIgnoreCase));
                if (current != null && !current.IsUsableForServer)
                {
                    UsableOnly.IsChecked = false;
                    ApplyFilter();
                }
                if (current != null)
                {
                    List.SelectedItem = current;
                    List.ScrollIntoView(current);
                }
            }

            Loaded += (s, e) => SearchBox.Focus();
        }

        public string StoreName => StoreBox.Text.Trim();

        private void LoadStore()
        {
            if (_loading) return;
            _all = CertStore.List(StoreName).OrderBy(c => c.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
            ApplyFilter();
        }

        private void OnFilterChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string filter = SearchBox.Text.Trim().ToLowerInvariant();
            bool usableOnly = UsableOnly.IsChecked == true;
            var visible = _all.Where(c => (!usableOnly || c.IsUsableForServer) &&
                                          (filter.Length == 0 || c.SearchText.Contains(filter))).ToList();
            List.ItemsSource = visible;

            EmptyText.Visibility = visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            EmptyText.Text = _all.Count == 0
                ? Loc.F("Pick.StoreEmpty", StoreName)
                : Loc.T("Pick.NoMatch") + (usableOnly ? "\n" + Loc.T("Pick.Tip") : string.Empty);
            UpdateButtons();
        }

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            bool any = List.SelectedItem != null;
            SelectButton.IsEnabled = any;
            ViewButton.IsEnabled = any;
        }

        private void OnSelect(object sender, RoutedEventArgs e)
        {
            SelectedCertificate = List.SelectedItem as CertificateInfo;
            if (SelectedCertificate != null) DialogResult = true;
        }

        private void OnRowDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (Ui.FindRow(e.OriginalSource) != null) OnSelect(sender, e);
        }

        private void OnView(object sender, RoutedEventArgs e)
        {
            var cert = List.SelectedItem as CertificateInfo;
            if (cert != null) SslPage.ShowCertificate(this, cert);
        }
    }
}
