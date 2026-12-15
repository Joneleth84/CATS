// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Net.NetworkInformation;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Cats.Core;
using Cats.Localization;
using Cats.Themes;

namespace Cats.Views
{
    /// <summary>Dialog for creating and editing a URL reservation.</summary>
    public partial class UrlAclEditorWindow : Window
    {
        /// <summary>Editable row of the permission list.</summary>
        public sealed class AceRow : INotifyPropertyChanged
        {
            private bool _listen = true;
            private bool _delegate;

            public string Sid { get; set; }
            public string Account { get; set; }

            public bool Listen
            {
                get { return _listen; }
                set { _listen = value; Raise(nameof(Listen)); }
            }

            public bool Delegate
            {
                get { return _delegate; }
                set { _delegate = value; Raise(nameof(Delegate)); }
            }

            public event PropertyChangedEventHandler PropertyChanged;
            private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        private readonly UrlAclEntry _original; // null = new
        private readonly ObservableCollection<AceRow> _aces = new ObservableCollection<AceRow>();
        private bool _loading = true;

        /// <summary>URL of the saved entry (to select it in the list).</summary>
        public string ResultUrl { get; private set; }

        public UrlAclEditorWindow(UrlAclEntry entry, bool duplicate)
        {
            InitializeComponent();
            ThemeManager.Attach(this);

            _original = duplicate ? null : entry;
            Heading.Text = Loc.T(entry == null ? "UrlEd.New" : duplicate ? "UrlEd.Dup" : "UrlEd.Edit");
            SaveButton.Content = Loc.T(_original == null ? "Common.Create" : "Common.Save");
            NotElevatedHint.Visibility = Elevation.IsElevated ? Visibility.Collapsed : Visibility.Visible;

            // Host suggestions
            HostBox.Items.Add("+");
            HostBox.Items.Add("*");
            HostBox.Items.Add("localhost");
            try
            {
                string machine = Environment.MachineName.ToLowerInvariant();
                HostBox.Items.Add(machine);
                string domain = IPGlobalProperties.GetIPGlobalProperties().DomainName;
                if (!string.IsNullOrEmpty(domain)) HostBox.Items.Add(machine + "." + domain.ToLowerInvariant());
            }
            catch (Exception) { }

            foreach (string account in SidResolver.GetCommonAccounts()) AccountBox.Items.Add(account);

            AceList.ItemsSource = _aces;
            _aces.CollectionChanged += (s, e) => OnAcesChanged();
            HostBox.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler(OnUrlPartChanged));

            if (entry != null)
            {
                SchemeBox.SelectedIndex = entry.Scheme == "https" ? 1 : 0;
                HostBox.Text = entry.Host;
                PortBox.Text = entry.Port.ToString();
                PathBox.Text = entry.Path;
                foreach (var ace in entry.Aces)
                    AddRow(new AceRow { Sid = ace.Sid, Account = ace.Account, Listen = ace.Listen, Delegate = ace.Delegate });
                SddlBox.Text = entry.Sddl;
                if (!entry.IsSimple)
                {
                    // Cannot be represented losslessly in the simple view -> force SDDL mode
                    ExpertCheck.IsChecked = true;
                    ExpertCheck.IsEnabled = false;
                    ExpertCheck.Content = Loc.T("UrlEd.ExpertForced");
                }
            }
            else
            {
                SchemeBox.SelectedIndex = 0;
                HostBox.Text = "+";
                PortBox.Text = "8080";
                PathBox.Text = "/";
                // Sensible default: the current user may listen
                SecurityIdentifier sid;
                string name;
                if (SidResolver.TryResolve(Elevation.UserName, out sid, out name))
                    AddRow(new AceRow { Sid = sid.Value, Account = name });
            }

            _loading = false;
            ApplyExpertMode();
            OnAcesChanged();
            UpdatePreview();

            Loaded += (s, e) =>
            {
                if (entry == null) { PortBox.Focus(); PortBox.SelectAll(); }
            };
        }

        // ---------------------------------------------------------------- URL

        private string Scheme => SchemeBox.SelectedIndex == 1 ? "https" : "http";

        private void OnUrlPartChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            ErrorText.Text = string.Empty;
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            string port = PortBox.Text.Trim();
            PreviewText.Text = Scheme + "://" + HostBox.Text.Trim() + ":" + (port.Length == 0 ? "?" : port) + NormalizePath(PathBox.Text);
        }

        private static string NormalizePath(string path)
        {
            path = (path ?? string.Empty).Trim().Replace('\\', '/');
            if (!path.StartsWith("/", StringComparison.Ordinal)) path = "/" + path;
            if (!path.EndsWith("/", StringComparison.Ordinal)) path += "/";
            return path;
        }

        // ---------------------------------------------------------------- Permissions

        private void AddRow(AceRow row)
        {
            row.PropertyChanged += (s, e) => OnAcesChanged();
            _aces.Add(row);
        }

        private void OnAcesChanged()
        {
            if (_loading) return;
            NoAcesText.Visibility = _aces.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (ExpertCheck.IsChecked != true)
                SddlBox.Text = UrlAclEntry.BuildSddl(_aces.Select(ToAce));
            ErrorText.Text = string.Empty;
        }

        private static UrlAce ToAce(AceRow row)
        {
            return new UrlAce { Sid = row.Sid, Account = row.Account, Listen = row.Listen, Delegate = row.Delegate };
        }

        private void OnAddAce(object sender, RoutedEventArgs e)
        {
            string input = AccountBox.Text.Trim();
            if (input.Length == 0)
            {
                AccountBox.Focus();
                return;
            }

            SecurityIdentifier sid;
            string name;
            if (!SidResolver.TryResolve(input, out sid, out name))
            {
                ErrorText.Text = Loc.F("UrlEd.Err.AccountNotFound", input);
                return;
            }
            if (_aces.Any(a => a.Sid == sid.Value))
            {
                ErrorText.Text = Loc.F("UrlEd.Err.AccountExists", name);
                return;
            }

            AddRow(new AceRow { Sid = sid.Value, Account = name });
            AccountBox.Text = string.Empty;
            ErrorText.Text = string.Empty;
        }

        private void OnAccountKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && !AccountBox.IsDropDownOpen && AccountBox.Text.Trim().Length > 0)
            {
                OnAddAce(sender, e);
                e.Handled = true;
            }
        }

        private void OnRemoveAce(object sender, RoutedEventArgs e)
        {
            var row = (sender as FrameworkElement)?.DataContext as AceRow;
            if (row != null) _aces.Remove(row);
        }

        private void OnExpertToggled(object sender, RoutedEventArgs e)
        {
            ApplyExpertMode();
            if (ExpertCheck.IsChecked != true) OnAcesChanged(); // Rebuild the SDDL from the list
        }

        private void ApplyExpertMode()
        {
            bool expert = ExpertCheck.IsChecked == true;
            SddlBox.IsReadOnly = !expert;
            SimplePanel.IsEnabled = !expert;
            SimplePanel.Opacity = expert ? 0.5 : 1.0;
        }

        // ---------------------------------------------------------------- Save

        private void OnSave(object sender, RoutedEventArgs e)
        {
            ErrorText.Text = string.Empty;

            string host = HostBox.Text.Trim();
            if (host.Length == 0 || host.IndexOfAny(new[] { ' ', '/', '\\' }) >= 0)
            {
                ErrorText.Text = Loc.T("UrlEd.Err.Host");
                HostBox.Focus();
                return;
            }

            int port;
            if (!int.TryParse(PortBox.Text.Trim(), out port) || port < 1 || port > 65535)
            {
                ErrorText.Text = Loc.T("Err.Port");
                PortBox.Focus();
                return;
            }

            string sddl;
            if (ExpertCheck.IsChecked == true)
            {
                sddl = SddlBox.Text.Trim();
                try
                {
                    new RawSecurityDescriptor(sddl);
                }
                catch (Exception)
                {
                    ErrorText.Text = Loc.T("UrlEd.Err.Sddl");
                    SddlBox.Focus();
                    return;
                }
            }
            else
            {
                if (!_aces.Any(a => a.Listen || a.Delegate))
                {
                    ErrorText.Text = Loc.T("UrlEd.Err.NoRights");
                    return;
                }
                sddl = UrlAclEntry.BuildSddl(_aces.Select(ToAce));
            }

            string url = UrlAclEntry.BuildUrl(Scheme, host, port, PathBox.Text);

            try
            {
                if (_original == null) HttpSysStore.AddUrlAcl(url, sddl);
                else HttpSysStore.ReplaceUrlAcl(_original, url, sddl);

                ResultUrl = url;
                DialogResult = true;
            }
            catch (HttpSysException ex)
            {
                if (ex.IsAccessDenied && !Elevation.IsElevated)
                {
                    Ui.OfferElevation(this, Loc.T("UrlEd.Err.Denied"));
                }
                ErrorText.Text = ex.Message;
            }
            catch (Exception ex)
            {
                ErrorText.Text = ex.Message;
            }
        }
    }
}
