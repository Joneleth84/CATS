// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Windows;
using Cats.Localization;
using Cats.Themes;

namespace Cats.Views
{
    /// <summary>Shows the license text (GPL-3.0) embedded in the EXE.</summary>
    public partial class LicenseWindow : Window
    {
        public LicenseWindow()
        {
            InitializeComponent();
            ThemeManager.Attach(this);
            LicenseText.Text = Load();
        }

        private static string Load()
        {
            try
            {
                var info = Application.GetResourceStream(new Uri("/CATS;component/LICENSE.txt", UriKind.Relative));
                if (info != null)
                {
                    using (var reader = new StreamReader(info.Stream))
                        return reader.ReadToEnd();
                }
            }
            catch (Exception) { }
            return Loc.T("License.NotFound");
        }
    }
}
