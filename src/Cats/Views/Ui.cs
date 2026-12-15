// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Cats.Core;
using Cats.Localization;
using Microsoft.Win32;

namespace Cats.Views
{
    /// <summary>Shared UI flows (elevation, error display, export).</summary>
    internal static class Ui
    {
        /// <summary>Set by MainWindow; returns the start arguments for the elevated restart.</summary>
        public static Func<string> RestartArguments = () => string.Empty;

        /// <summary>Asks for confirmation and restarts the program with administrator rights.</summary>
        public static void OfferElevation(Window owner, string reason)
        {
            string hint = Elevation.State == ElevationState.StandardUser
                ? Loc.T("Elev.Hint.Standard")
                : Loc.T("Elev.Hint.Admin");

            bool ok = MessageDialog.Show(owner, Loc.T("Elev.Required"),
                Loc.F("Elev.Restart.Text", reason, hint),
                Loc.T("Common.RestartAdmin"), Loc.T("Common.Cancel"), DialogKind.Shield);
            if (ok) RestartElevated(owner);
        }

        public static void RestartElevated(Window owner)
        {
            try
            {
                if (Elevation.TryRestartElevated(RestartArguments()))
                    Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                MessageDialog.Show(owner, Loc.T("Elev.RestartFailed"), ex.Message, null, null, DialogKind.Error);
            }
        }

        /// <summary>
        /// Shows the result of a bulk action. On "access denied" without admin rights, the elevated restart is offered.
        /// </summary>
        public static void ReportFailures(Window owner, string title, IList<KeyValuePair<string, Exception>> failures, int total)
        {
            if (failures == null || failures.Count == 0) return;

            bool denied = failures.Any(f => (f.Value as HttpSysException)?.IsAccessDenied == true);
            if (denied && !Elevation.IsElevated)
            {
                OfferElevation(owner, failures.Count == total
                    ? Loc.T("Fail.DeniedAll")
                    : Loc.F("Fail.DeniedSome", failures.Count, total));
                return;
            }

            MessageDialog.Show(owner, title,
                failures.Count == total
                    ? Loc.T("Fail.All")
                    : Loc.F("Fail.Some", failures.Count, total),
                null, null, DialogKind.Error,
                failures.Select(f => f.Key + "\n    " + f.Value.Message));
        }

        public static void ExportScript(Window owner, string defaultName, string title, IList<string> commands)
        {
            var dialog = new SaveFileDialog
            {
                Title = Loc.T("Export.DialogTitle"),
                Filter = Loc.T("Export.Filter"),
                FileName = defaultName + "-" + Environment.MachineName + "-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".cmd",
            };
            if (dialog.ShowDialog(owner) != true) return;
            try
            {
                File.WriteAllText(dialog.FileName, NetshScript.BuildScript(title, commands), Encoding.Default);
            }
            catch (Exception ex)
            {
                MessageDialog.Show(owner, Loc.T("Export.Failed"), ex.Message, null, null, DialogKind.Error);
            }
        }

        /// <summary>Finds the DataGrid row that contains the given element.</summary>
        public static DataGridRow FindRow(object source)
        {
            var element = source as DependencyObject;
            while (element != null && !(element is DataGridRow) && !(element is DataGrid))
            {
                element = element is Visual || element is System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(element)
                    : LogicalTreeHelper.GetParent(element);
            }
            return element as DataGridRow;
        }

        /// <summary>Right-click selects the row under the mouse pointer (an existing multi-selection is kept).</summary>
        public static void SelectRowOnRightClick(DataGrid grid)
        {
            grid.PreviewMouseRightButtonDown += (s, e) =>
            {
                var row = FindRow(e.OriginalSource);
                if (row != null && !row.IsSelected)
                {
                    grid.SelectedItems.Clear();
                    row.IsSelected = true;
                    row.Focus();
                }
            };
        }

        public static void Copy(string text)
        {
            try
            {
                Clipboard.SetDataObject(text ?? string.Empty, true);
            }
            catch (Exception)
            {
                // Clipboard temporarily locked -> ignore
            }
        }
    }
}
