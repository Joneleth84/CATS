// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Cats.Core;
using Cats.Views;

namespace Cats
{
    /// <summary>
    /// Debug builds only: renders an application window to a PNG file and exits.
    /// Usage: CATS.exe --shot=file.png [--shot-view=urledit|ssledit|sslnew|certpick|license|infofull|switch-en|switch-de|diag]
    /// </summary>
    internal static class DebugShot
    {
        public static void Run(Window main, string file, string view)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                Window target = main;
                FrameworkElement content = null;
                try
                {
                    switch ((view ?? string.Empty).ToLowerInvariant())
                    {
                        case "theme-dark":
                        case "theme-light":
                        case "theme-system":
                            // Real live theme switch (same as the dropdown on the settings page)
                            Themes.ThemeManager.SetMode((Themes.ThemeMode)Enum.Parse(typeof(Themes.ThemeMode), view.Substring(6), true));
                            break;
                        case "switch-en":
                        case "switch-de":
                            // Real language switch via the settings page (same as the dropdown)
                            ((App)Application.Current).SwitchLanguage(view.Substring(7), "info");
                            target = Application.Current.MainWindow;
                            break;
                        case "diag":
                            File.WriteAllText(file, HttpSysStore.Diagnose());
                            Application.Current.Shutdown();
                            return;
                        case "urledit":
                            target = new UrlAclEditorWindow(HttpSysStore.QueryUrlAcls().FirstOrDefault(), false) { Owner = main };
                            break;
                        case "ssledit":
                            target = new SslEditorWindow(HttpSysStore.QuerySslBindings().FirstOrDefault(), false) { Owner = main };
                            break;
                        case "sslnew":
                            target = new SslEditorWindow(null, false) { Owner = main };
                            break;
                        case "license":
                            target = new LicenseWindow { Owner = main };
                            break;
                        case "infofull":
                            // Complete help page (including the part scrolled out of view)
                            content = FindInfoContent(main);
                            break;
                        case "certpick":
                            target = new CertificatePickerWindow("MY", null) { Owner = main };
                            break;
                    }
                    if (target != main) target.Show();
                }
                catch (Exception ex)
                {
                    File.WriteAllText(file + ".error.txt", ex.ToString());
                    Application.Current.Shutdown();
                    return;
                }

                var render = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
                render.Tick += (s2, e2) =>
                {
                    render.Stop();
                    try
                    {
                        var root = content ?? (FrameworkElement)target.Content;
                        var dpi = VisualTreeHelper.GetDpi(target);
                        var bitmap = new RenderTargetBitmap(
                            (int)Math.Ceiling(root.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(root.ActualHeight * dpi.DpiScaleY),
                            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
                        var visual = new DrawingVisual();
                        using (var dc = visual.RenderOpen())
                        {
                            var rect = new Rect(0, 0, root.ActualWidth, root.ActualHeight);
                            dc.DrawRectangle(target.Background, null, rect);
                            dc.DrawRectangle(new VisualBrush(root), null, rect);
                        }
                        bitmap.Render(visual);
                        var encoder = new PngBitmapEncoder();
                        encoder.Frames.Add(BitmapFrame.Create(bitmap));
                        using (var stream = File.Create(file)) encoder.Save(stream);
                    }
                    catch (Exception ex)
                    {
                        File.WriteAllText(file + ".error.txt", ex.ToString());
                    }
                    Application.Current.Shutdown();
                };
                render.Start();
            };
            timer.Start();
        }

        private static FrameworkElement FindInfoContent(DependencyObject node)
        {
            if (node is InfoPage page) return (FrameworkElement)((System.Windows.Controls.ScrollViewer)page.Content).Content;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                var found = FindInfoContent(VisualTreeHelper.GetChild(node, i));
                if (found != null) return found;
            }
            return null;
        }
    }
}
#endif
