// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using Cats.Core;
using Cats.Localization;

namespace Cats.Views
{
    public partial class SslPage : UserControl
    {
        private List<SslBinding> _items = new List<SslBinding>();
        private ICollectionView _view;
        private string _filter = string.Empty;

        public event Action<int> CountChanged;

        public SslPage()
        {
            InitializeComponent();
            Ui.SelectRowOnRightClick(List);
            UpdateCommands();
        }

        private Window Owner => Window.GetWindow(this);

        // ---------------------------------------------------------------- Loading

        public async Task ReloadAsync(string selectKey = null)
        {
            Busy.Visibility = Visibility.Visible;
            EmptyText.Visibility = Visibility.Collapsed;
            try
            {
                var selected = selectKey != null
                    ? new HashSet<string>(new[] { selectKey })
                    : new HashSet<string>(List.SelectedItems.Cast<SslBinding>().Select(x => x.Key));

                _items = await Task.Run(() =>
                {
                    CertStore.Invalidate(); // Re-read certificates on every load
                    return HttpSysStore.QuerySslBindings()
                        .OrderBy(x => x.Port).ThenBy(x => x.Kind).ThenBy(x => x.Endpoint, StringComparer.OrdinalIgnoreCase).ToList();
                });

                _view = CollectionViewSource.GetDefaultView(_items);
                _view.Filter = Matches;
                List.ItemsSource = _view;

                foreach (var item in _items.Where(x => selected.Contains(x.Key))) List.SelectedItems.Add(item);
                if (List.SelectedItem != null) List.ScrollIntoView(List.SelectedItem);

                CountChanged?.Invoke(_items.Count);
            }
            catch (Exception ex)
            {
                MessageDialog.Show(Owner, Loc.T("Ssl.LoadError"), ex.Message, null, null, DialogKind.Error);
            }
            finally
            {
                Busy.Visibility = Visibility.Collapsed;
                UpdateStatus();
            }
        }

        private bool Matches(object item)
        {
            if (_filter.Length == 0) return true;
            string text = ((SslBinding)item).SearchText;
            foreach (string term in _filter.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (text.IndexOf(term, StringComparison.Ordinal) < 0) return false;
            }
            return true;
        }

        private void OnSearchChanged(object sender, TextChangedEventArgs e)
        {
            _filter = SearchBox.Text.Trim().ToLowerInvariant();
            _view?.Refresh();
            UpdateStatus();
        }

        // ---------------------------------------------------------------- State

        private List<SslBinding> Selection => List.SelectedItems.Cast<SslBinding>().ToList();

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateCommands();
            UpdateStatus();
        }

        private void UpdateCommands()
        {
            int count = List.SelectedItems.Count;
            EditButton.IsEnabled = count == 1;
            DuplicateButton.IsEnabled = count == 1;
            DeleteButton.IsEnabled = count > 0;
            DeleteButton.Content = count > 1 ? Loc.F("Common.DeleteCount", count) : Loc.T("Common.Delete");
        }

        private void UpdateStatus()
        {
            int visible = _view == null ? 0 : _view.Cast<object>().Count();
            int selected = List.SelectedItems.Count;
            string text = visible == _items.Count
                ? (_items.Count == 1 ? Loc.T("List.Entry1") : Loc.F("List.EntriesN", _items.Count))
                : Loc.F("List.Filtered", visible, _items.Count);
            if (selected > 0) text += "  ·  " + Loc.F("List.Selected", selected);

            int problems = _items.Count(x => x.Status == CertStatus.Error);
            if (problems > 0) text += "  ·  " + Loc.F("Ssl.Problems", problems);
            StatusText.Text = text;

            if (Busy.Visibility == Visibility.Visible) return;
            EmptyText.Visibility = visible == 0 ? Visibility.Visible : Visibility.Collapsed;
            EmptyText.Text = _items.Count == 0 ? Loc.T("Ssl.Empty") : Loc.T("List.NoMatches");
        }

        // ---------------------------------------------------------------- Actions

        private async void OnRefresh(object sender, RoutedEventArgs e)
        {
            await ReloadAsync();
        }

        private async void OnNew(object sender, RoutedEventArgs e)
        {
            await OpenEditor(null, false);
        }

        private async void OnEdit(object sender, RoutedEventArgs e)
        {
            var selection = Selection;
            if (selection.Count == 1) await OpenEditor(selection[0], false);
        }

        private async void OnDuplicate(object sender, RoutedEventArgs e)
        {
            var selection = Selection;
            if (selection.Count == 1) await OpenEditor(selection[0], true);
        }

        private async Task OpenEditor(SslBinding binding, bool duplicate)
        {
            var editor = new SslEditorWindow(binding, duplicate) { Owner = Owner };
            if (editor.ShowDialog() == true) await ReloadAsync(editor.ResultKey);
        }

        private async void OnDelete(object sender, RoutedEventArgs e)
        {
            var selection = Selection;
            if (selection.Count == 0) return;

            bool confirmed = MessageDialog.Show(Owner,
                selection.Count == 1 ? Loc.T("Ssl.Delete1") : Loc.F("Ssl.DeleteN", selection.Count),
                Loc.T("Ssl.DeleteText"),
                selection.Count == 1 ? Loc.T("Common.Delete") : Loc.F("Common.DeleteAll", selection.Count), Loc.T("Common.Cancel"), DialogKind.Danger,
                selection.Select(x => x.Endpoint + "   →   " + x.CertName));
            if (!confirmed) return;

            Busy.Visibility = Visibility.Visible;
            var failures = await Task.Run(() =>
            {
                var errors = new List<KeyValuePair<string, Exception>>();
                foreach (var binding in selection)
                {
                    try
                    {
                        HttpSysStore.DeleteSslBinding(binding);
                    }
                    catch (HttpSysException ex) when (ex.IsNotFound)
                    {
                        // already removed -> goal reached
                    }
                    catch (Exception ex)
                    {
                        errors.Add(new KeyValuePair<string, Exception>(binding.Endpoint, ex));
                    }
                }
                return errors;
            });

            await ReloadAsync();
            Ui.ReportFailures(Owner, Loc.T("Del.Failed"), failures, selection.Count);
        }

        private void OnExport(object sender, RoutedEventArgs e)
        {
            var selection = Selection;
            var source = selection.Count > 0 ? selection : (_view == null ? _items : _view.Cast<SslBinding>().ToList());
            if (source.Count == 0) return;
            Ui.ExportScript(Owner, "sslcert", Loc.F("Ssl.ExportTitle", source.Count), source.Select(NetshScript.Add).ToList());
        }

        private void OnCopyThumbprint(object sender, RoutedEventArgs e)
        {
            Ui.Copy(string.Join(Environment.NewLine, Selection.Select(x => x.Thumbprint)));
        }

        private void OnCopyNetsh(object sender, RoutedEventArgs e)
        {
            Ui.Copy(string.Join(Environment.NewLine, Selection.Select(NetshScript.Add)));
        }

        private void OnShowCertificate(object sender, RoutedEventArgs e)
        {
            var binding = Selection.FirstOrDefault();
            if (binding == null) return;
            if (binding.Certificate == null)
            {
                MessageDialog.Show(Owner, Loc.T("Ssl.CertNotFoundTitle"), Loc.F("Ssl.CertNotFoundText", binding.StoreDisplay),
                    null, null, DialogKind.Warning, new[] { binding.Thumbprint });
                return;
            }
            ShowCertificate(Owner, binding.Certificate);
        }

        internal static void ShowCertificate(Window owner, CertificateInfo info)
        {
            try
            {
                var cert = new X509Certificate2(info.RawData);
                X509Certificate2UI.DisplayCertificate(cert, new WindowInteropHelper(owner).Handle);
                cert.Reset();
            }
            catch (Exception ex)
            {
                MessageDialog.Show(owner, Loc.T("Ssl.CertShowError"), ex.Message, null, null, DialogKind.Error);
            }
        }

        // ---------------------------------------------------------------- Input

        private void OnRowDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (Ui.FindRow(e.OriginalSource) != null) OnEdit(sender, e);
        }

        private void OnListKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Delete) { OnDelete(sender, e); e.Handled = true; }
            else if (e.Key == Key.Enter) { OnEdit(sender, e); e.Handled = true; }
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (e.Key == Key.F5) { OnRefresh(this, e); e.Handled = true; }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.N) { OnNew(this, e); e.Handled = true; }
            else if (e.Key == Key.Escape && SearchBox.IsKeyboardFocusWithin && SearchBox.Text.Length > 0) { SearchBox.Clear(); e.Handled = true; }
        }
    }
}
