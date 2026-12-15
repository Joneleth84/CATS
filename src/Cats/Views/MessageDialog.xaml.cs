// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Cats.Localization;
using Cats.Themes;

namespace Cats.Views
{
    public enum DialogKind
    {
        Info,
        Warning,
        Danger,
        Error,
        Shield,
    }

    /// <summary>Message/confirmation dialog in the app style with an optional item list.</summary>
    public partial class MessageDialog : Window
    {
        private MessageDialog()
        {
            InitializeComponent();
            ThemeManager.Attach(this);
        }

        /// <summary>Shows the dialog; returns true if the primary button was chosen.</summary>
        public static bool Show(Window owner, string title, string message, string primary = null, string secondary = null,
            DialogKind kind = DialogKind.Info, IEnumerable<string> items = null)
        {
            var dialog = new MessageDialog();
            if (owner != null && owner.IsVisible) dialog.Owner = owner;
            else dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;

            dialog.TitleText.Text = title;
            dialog.MessageText.Text = message;
            dialog.MessageText.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
            dialog.PrimaryButton.Content = primary ?? Loc.T("Common.Ok");

            if (secondary == null)
            {
                dialog.SecondaryButton.Visibility = Visibility.Collapsed;
                dialog.PrimaryButton.IsCancel = true;
            }
            else
            {
                dialog.SecondaryButton.Content = secondary;
            }

            var list = items == null ? null : items.ToList();
            if (list == null || list.Count == 0) dialog.ItemsBorder.Visibility = Visibility.Collapsed;
            else dialog.ItemsList.ItemsSource = list;

            switch (kind)
            {
                case DialogKind.Warning:
                    dialog.KindIcon.Text = "";
                    dialog.KindIcon.SetResourceReference(ForegroundProperty, "Warn");
                    break;
                case DialogKind.Danger:
                    dialog.KindIcon.Text = "";
                    dialog.KindIcon.SetResourceReference(ForegroundProperty, "Danger");
                    break;
                case DialogKind.Error:
                    dialog.KindIcon.Text = "";
                    dialog.KindIcon.SetResourceReference(ForegroundProperty, "Danger");
                    break;
                case DialogKind.Shield:
                    dialog.KindIcon.Text = "";
                    dialog.KindIcon.SetResourceReference(ForegroundProperty, "Accent");
                    dialog.PrimaryButton.Tag = "";
                    break;
                default:
                    dialog.KindIcon.Text = "";
                    dialog.KindIcon.SetResourceReference(ForegroundProperty, "Accent");
                    break;
            }

            return dialog.ShowDialog() == true;
        }

        private void OnPrimary(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }
    }
}
