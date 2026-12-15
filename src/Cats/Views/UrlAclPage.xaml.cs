// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Cats.Core;
using Cats.Localization;

namespace Cats.Views
{
    public partial class UrlAclPage : UserControl
    {
        private List<UrlAclEntry> _items = new List<UrlAclEntry>();
        private ICollectionView _view;
        private string _filter = string.Empty;

        public event Action<int> CountChanged;

        public UrlAclPage()
        {
            InitializeComponent();
            Ui.SelectRowOnRightClick(List);
            UpdateCommands();
        }

        private Window Owner => Window.GetWindow(this);

        // ---------------------------------------------------------------- Loading

        public async Task ReloadAsync(string selectUrl = null)
        {
            Busy.Visibility = Visibility.Visible;
            EmptyText.Visibility = Visibility.Collapsed;
            try
            {
                var selected = selectUrl != null
                    ? new HashSet<string>(new[] { selectUrl }, StringComparer.OrdinalIgnoreCase)
                    : new HashSet<string>(List.SelectedItems.Cast<UrlAclEntry>().Select(x => x.Url), StringComparer.OrdinalIgnoreCase);

                _items = await Task.Run(() => HttpSysStore.QueryUrlAcls()
                    .OrderBy(x => x.Port).ThenBy(x => x.Url, StringComparer.OrdinalIgnoreCase).ToList());

                _view = CollectionViewSource.GetDefaultView(_items);
                _view.Filter = Matches;
                List.ItemsSource = _view;

                foreach (var item in _items.Where(x => selected.Contains(x.Url))) List.SelectedItems.Add(item);
                if (List.SelectedItem != null) List.ScrollIntoView(List.SelectedItem);

                CountChanged?.Invoke(_items.Count);
            }
            catch (Exception ex)
            {
                MessageDialog.Show(Owner, Loc.T("Url.LoadError"), ex.Message, null, null, DialogKind.Error);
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
            string text = ((UrlAclEntry)item).SearchText;
            // All space-separated terms must be present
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

        private List<UrlAclEntry> Selection => List.SelectedItems.Cast<UrlAclEntry>().ToList();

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
            StatusText.Text = text;

            if (Busy.Visibility == Visibility.Visible) return;
            EmptyText.Visibility = visible == 0 ? Visibility.Visible : Visibility.Collapsed;
            EmptyText.Text = _items.Count == 0 ? Loc.T("Url.Empty") : Loc.T("List.NoMatches");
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

        private async Task OpenEditor(UrlAclEntry entry, bool duplicate)
        {
            var editor = new UrlAclEditorWindow(entry, duplicate) { Owner = Owner };
            if (editor.ShowDialog() == true) await ReloadAsync(editor.ResultUrl);
        }

        private async void OnDelete(object sender, RoutedEventArgs e)
        {
            var selection = Selection;
            if (selection.Count == 0) return;

            bool confirmed = MessageDialog.Show(Owner,
                selection.Count == 1 ? Loc.T("Url.Delete1") : Loc.F("Url.DeleteN", selection.Count),
                Loc.T("Url.DeleteText"),
                selection.Count == 1 ? Loc.T("Common.Delete") : Loc.F("Common.DeleteAll", selection.Count), Loc.T("Common.Cancel"), DialogKind.Danger,
                selection.Select(x => x.Url));
            if (!confirmed) return;

            Busy.Visibility = Visibility.Visible;
            var failures = await Task.Run(() =>
            {
                var errors = new List<KeyValuePair<string, Exception>>();
                foreach (var entry in selection)
                {
                    try
                    {
                        HttpSysStore.DeleteUrlAcl(entry.Url);
                    }
                    catch (HttpSysException ex) when (ex.IsNotFound)
                    {
                        // already removed -> goal reached
                    }
                    catch (Exception ex)
                    {
                        errors.Add(new KeyValuePair<string, Exception>(entry.Url, ex));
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
            var source = selection.Count > 0 ? selection : (_view == null ? _items : _view.Cast<UrlAclEntry>().ToList());
            if (source.Count == 0) return;
            Ui.ExportScript(Owner, "urlacl", Loc.F("Url.ExportTitle", source.Count), source.Select(NetshScript.Add).ToList());
        }

        private void OnCopyUrl(object sender, RoutedEventArgs e)
        {
            Ui.Copy(string.Join(Environment.NewLine, Selection.Select(x => x.Url)));
        }

        private void OnCopyNetsh(object sender, RoutedEventArgs e)
        {
            Ui.Copy(string.Join(Environment.NewLine, Selection.Select(NetshScript.Add)));
        }

        // ---------------------------------------------------------------- Input

        private void OnRowDoubleClick(object sender, MouseButtonEventArgs e)
        {
            // Only a double-click on a row (not on the header/empty space)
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
