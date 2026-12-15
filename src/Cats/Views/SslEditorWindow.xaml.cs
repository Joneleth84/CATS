// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Cats.Core;
using Cats.Localization;
using Cats.Themes;

namespace Cats.Views
{
    /// <summary>Dialog for creating and editing an SSL certificate binding.</summary>
    public partial class SslEditorWindow : Window
    {
        private static readonly KeyValuePair<SslFlags, string>[] FlagOptions =
        {
            // Value = text key in the language files
            new KeyValuePair<SslFlags, string>(SslFlags.DisableHttp2, "Flag.DisableHttp2"),
            new KeyValuePair<SslFlags, string>(SslFlags.DisableQuic, "Flag.DisableQuic"),
            new KeyValuePair<SslFlags, string>(SslFlags.DisableTls12, "Flag.DisableTls12"),
            new KeyValuePair<SslFlags, string>(SslFlags.DisableTls13, "Flag.DisableTls13"),
            new KeyValuePair<SslFlags, string>(SslFlags.DisableLegacyTls, "Flag.DisableLegacyTls"),
            new KeyValuePair<SslFlags, string>(SslFlags.DisableOcspStapling, "Flag.DisableOcsp"),
            new KeyValuePair<SslFlags, string>(SslFlags.EnableTokenBinding, "Flag.TokenBinding"),
            new KeyValuePair<SslFlags, string>(SslFlags.EnableSessionTicket, "Flag.SessionTicket"),
            new KeyValuePair<SslFlags, string>(SslFlags.LogExtendedEvents, "Flag.LogExtended"),
            new KeyValuePair<SslFlags, string>(SslFlags.Reject, "Flag.Reject"),
        };

        // Flags edited via dedicated check boxes or the table above
        private const SslFlags EditableFlags =
            SslFlags.UseDsMapper | SslFlags.NegotiateClientCert | SslFlags.Reject | SslFlags.DisableHttp2 | SslFlags.DisableQuic |
            SslFlags.DisableTls13 | SslFlags.DisableOcspStapling | SslFlags.EnableTokenBinding | SslFlags.LogExtendedEvents |
            SslFlags.DisableLegacyTls | SslFlags.EnableSessionTicket | SslFlags.DisableTls12;

        private const CertCheckMode EditableCheckModes =
            CertCheckMode.NoRevocationCheck | CertCheckMode.CachedRevocationOnly | CertCheckMode.UseRevocationFreshnessTime | CertCheckMode.NoUsageCheck;

        private readonly SslBinding _original; // null = new
        private readonly SslFlags _otherFlags;
        private readonly CertCheckMode _otherCheckModes;
        private readonly List<CheckBox> _flagBoxes = new List<CheckBox>();
        private CertificateInfo _certificate;
        private bool _loading = true;

        /// <summary>Key of the saved binding (to select it in the list).</summary>
        public string ResultKey { get; private set; }

        public SslEditorWindow(SslBinding binding, bool duplicate)
        {
            InitializeComponent();
            ThemeManager.Attach(this);
            Height = Math.Min(Height, SystemParameters.WorkArea.Height - 48);

            _original = duplicate ? null : binding;
            Heading.Text = Loc.T(binding == null ? "SslEd.New" : duplicate ? "SslEd.Dup" : "SslEd.Edit");
            SaveButton.Content = Loc.T(_original == null ? "Common.Create" : "Common.Save");
            NotElevatedHint.Visibility = Elevation.IsElevated ? Visibility.Collapsed : Visibility.Visible;

            foreach (string address in GetLocalAddresses()) IpBox.Items.Add(address);
            foreach (string store in CertStore.CommonStores) StoreBox.Items.Add(store);
            foreach (var option in FlagOptions)
            {
                var box = new CheckBox { Content = Loc.T(option.Value), Tag = option.Key };
                _flagBoxes.Add(box);
                FlagsGrid.Children.Add(box);
            }

            var source = binding ?? new SslBinding { AppId = Guid.NewGuid() };
            _otherFlags = source.Flags & ~EditableFlags;
            _otherCheckModes = source.CertCheckMode & ~EditableCheckModes;

            KindBox.SelectedIndex = (int)source.Kind;
            IpBox.Text = FormatAddress(source.Address ?? IPAddress.Any);
            HostBox.Text = source.Host ?? string.Empty;
            PortBox.Text = source.Port.ToString();
            ThumbprintBox.Text = source.Thumbprint;
            StoreBox.Text = string.IsNullOrEmpty(source.CertStoreName) ? "MY" : source.CertStoreName;
            AppIdBox.Text = source.AppId.ToString("B");

            NegotiateCheck.IsChecked = (source.Flags & SslFlags.NegotiateClientCert) != 0;
            DsMapperCheck.IsChecked = (source.Flags & SslFlags.UseDsMapper) != 0;
            RevocationCheck.IsChecked = (source.CertCheckMode & CertCheckMode.NoRevocationCheck) == 0;
            CachedOnlyCheck.IsChecked = (source.CertCheckMode & CertCheckMode.CachedRevocationOnly) != 0;
            FreshnessCheck.IsChecked = (source.CertCheckMode & CertCheckMode.UseRevocationFreshnessTime) != 0;
            UsageCheck.IsChecked = (source.CertCheckMode & CertCheckMode.NoUsageCheck) == 0;
            FreshnessBox.Text = source.RevocationFreshnessTime.ToString();
            TimeoutBox.Text = source.RevocationUrlRetrievalTimeout.ToString();
            CtlIdBox.Text = source.CtlIdentifier ?? string.Empty;
            CtlStoreBox.Text = source.CtlStoreName ?? string.Empty;
            foreach (var box in _flagBoxes) box.IsChecked = (source.Flags & (SslFlags)box.Tag) != 0;

            if (_otherFlags != 0 || _otherCheckModes != 0)
            {
                OtherFlagsText.Visibility = Visibility.Visible;
                OtherFlagsText.Text = Loc.F("SslEd.OtherFlags", ((uint)_otherFlags).ToString("X"));
            }

            StoreBox.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler(OnCertFieldChanged));
            IpBox.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler(OnFieldChanged));

            _loading = false;
            ApplyKind();
            RevocationPanel.IsEnabled = RevocationCheck.IsChecked == true;
            UpdateCertificateInfo();
        }

        // ---------------------------------------------------------------- Endpoint

        private SslBindingKind Kind => (SslBindingKind)Math.Max(0, KindBox.SelectedIndex);

        private void OnKindChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            ErrorText.Text = string.Empty;
            ApplyKind();
        }

        private void ApplyKind()
        {
            var kind = Kind;
            IpPanel.Visibility = kind == SslBindingKind.IpPort ? Visibility.Visible : Visibility.Collapsed;
            HostPanel.Visibility = kind == SslBindingKind.HostnamePort ? Visibility.Visible : Visibility.Collapsed;
            CertPanel.Visibility = kind == SslBindingKind.Ccs ? Visibility.Collapsed : Visibility.Visible;
            switch (kind)
            {
                case SslBindingKind.HostnamePort:
                    KindHint.Text = Loc.T("SslEd.Hint.Sni");
                    break;
                case SslBindingKind.Ccs:
                    KindHint.Text = Loc.T("SslEd.Hint.Ccs");
                    break;
                default:
                    KindHint.Text = Loc.T("SslEd.Hint.Ip");
                    break;
            }
        }

        private void OnFieldChanged(object sender, RoutedEventArgs e)
        {
            if (!_loading) ErrorText.Text = string.Empty;
        }

        private static string FormatAddress(IPAddress address)
        {
            return address.AddressFamily == AddressFamily.InterNetworkV6 ? "[" + address + "]" : address.ToString();
        }

        private static IEnumerable<string> GetLocalAddresses()
        {
            var result = new List<string> { "0.0.0.0", "[::]", "127.0.0.1" };
            try
            {
                foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation info in adapter.GetIPProperties().UnicastAddresses)
                    {
                        if (info.Address.IsIPv6LinkLocal) continue;
                        string text = FormatAddress(info.Address);
                        if (!result.Contains(text)) result.Add(text);
                    }
                }
            }
            catch (Exception) { }
            return result;
        }

        // ---------------------------------------------------------------- Certificate

        private void OnCertFieldChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            ErrorText.Text = string.Empty;
            UpdateCertificateInfo();
        }

        private void UpdateCertificateInfo()
        {
            byte[] hash = SslBinding.ParseThumbprint(ThumbprintBox.Text);
            string store = StoreBox.Text.Trim();
            _certificate = hash == null ? null : CertStore.Find(store, BitConverter.ToString(hash).Replace("-", string.Empty));
            CertViewButton.Visibility = _certificate == null ? Visibility.Collapsed : Visibility.Visible;

            if (hash == null)
            {
                SetCertInfo("", "TextSecondary", Loc.T("SslEd.CertNone.Title"), Loc.T("SslEd.CertNone.Text"));
            }
            else if (_certificate == null)
            {
                SetCertInfo("", "Warn", Loc.T("Ssl.CertNotFoundTitle"), Loc.F("Ssl.CertNotFoundText", store));
            }
            else
            {
                string detail = Loc.F("SslEd.CertDetail", Loc.FormatDate(_certificate.NotAfter), _certificate.Issuer);
                if (!_certificate.IsTimeValid)
                    SetCertInfo("", "Danger", _certificate.DisplayName, Loc.F("SslEd.CertInvalid", detail));
                else if (!_certificate.HasPrivateKey)
                    SetCertInfo("", "Warn", _certificate.DisplayName, Loc.F("SslEd.CertNoKey", detail));
                else if (!_certificate.AllowsServerAuth)
                    SetCertInfo("", "Warn", _certificate.DisplayName, Loc.F("SslEd.CertNoServerAuth", detail));
                else
                    SetCertInfo("", "Ok", _certificate.DisplayName, detail);
            }
        }

        private void SetCertInfo(string glyph, string brushKey, string title, string detail)
        {
            CertIcon.Text = glyph;
            CertIcon.SetResourceReference(ForegroundProperty, brushKey);
            CertTitle.Text = title;
            CertDetail.Text = detail;
        }

        private void OnPickCertificate(object sender, RoutedEventArgs e)
        {
            byte[] hash = SslBinding.ParseThumbprint(ThumbprintBox.Text);
            var picker = new CertificatePickerWindow(StoreBox.Text.Trim(),
                hash == null ? null : BitConverter.ToString(hash).Replace("-", string.Empty)) { Owner = this };
            if (picker.ShowDialog() == true && picker.SelectedCertificate != null)
            {
                StoreBox.Text = picker.StoreName;
                ThumbprintBox.Text = picker.SelectedCertificate.Thumbprint;
            }
        }

        private void OnViewCertificate(object sender, RoutedEventArgs e)
        {
            if (_certificate != null) SslPage.ShowCertificate(this, _certificate);
        }

        // ---------------------------------------------------------------- Misc

        private void OnNewGuid(object sender, RoutedEventArgs e)
        {
            AppIdBox.Text = Guid.NewGuid().ToString("B");
        }

        private void OnRevocationToggled(object sender, RoutedEventArgs e)
        {
            RevocationPanel.IsEnabled = RevocationCheck.IsChecked == true;
        }

        private void OnElevate(object sender, RoutedEventArgs e)
        {
            Ui.RestartElevated(this);
        }

        // ---------------------------------------------------------------- Save

        private bool Fail(string message, Control focus)
        {
            ErrorText.Text = message;
            if (focus != null)
            {
                focus.BringIntoView();
                focus.Focus();
            }
            return false;
        }

        private bool TryBuild(out SslBinding binding)
        {
            binding = new SslBinding { Kind = Kind };

            int port;
            if (!int.TryParse(PortBox.Text.Trim(), out port) || port < 1 || port > 65535)
                return Fail(Loc.T("Err.Port"), PortBox);
            binding.Port = port;

            if (binding.Kind == SslBindingKind.IpPort)
            {
                IPAddress address;
                string text = IpBox.Text.Trim().TrimStart('[').TrimEnd(']');
                if (!IPAddress.TryParse(text, out address))
                    return Fail(Loc.T("SslEd.Err.Ip"), IpBox);
                binding.Address = address;
            }
            else if (binding.Kind == SslBindingKind.HostnamePort)
            {
                string host = HostBox.Text.Trim();
                if (host.Length == 0 || host.IndexOfAny(new[] { ' ', '/', ':' }) >= 0)
                    return Fail(Loc.T("SslEd.Err.Host"), HostBox);
                binding.Host = host;
            }

            if (binding.Kind != SslBindingKind.Ccs)
            {
                byte[] hash = SslBinding.ParseThumbprint(ThumbprintBox.Text);
                if (hash == null || hash.Length != 20)
                    return Fail(Loc.T("SslEd.Err.Thumb"), ThumbprintBox);
                binding.CertHash = hash;
                binding.CertStoreName = StoreBox.Text.Trim().Length == 0 ? "MY" : StoreBox.Text.Trim();
            }

            Guid appId;
            if (!Guid.TryParse(AppIdBox.Text.Trim(), out appId))
                return Fail(Loc.T("SslEd.Err.AppId"), AppIdBox);
            binding.AppId = appId;

            uint freshness, timeout;
            if (!uint.TryParse(FreshnessBox.Text.Trim().Length == 0 ? "0" : FreshnessBox.Text.Trim(), out freshness))
                return Fail(Loc.T("SslEd.Err.Freshness"), FreshnessBox);
            if (!uint.TryParse(TimeoutBox.Text.Trim().Length == 0 ? "0" : TimeoutBox.Text.Trim(), out timeout))
                return Fail(Loc.T("SslEd.Err.Timeout"), TimeoutBox);
            binding.RevocationFreshnessTime = freshness;
            binding.RevocationUrlRetrievalTimeout = timeout;
            binding.CtlIdentifier = CtlIdBox.Text.Trim().Length == 0 ? null : CtlIdBox.Text.Trim();
            binding.CtlStoreName = CtlStoreBox.Text.Trim().Length == 0 ? null : CtlStoreBox.Text.Trim();

            CertCheckMode mode = _otherCheckModes;
            if (RevocationCheck.IsChecked != true) mode |= CertCheckMode.NoRevocationCheck;
            if (CachedOnlyCheck.IsChecked == true) mode |= CertCheckMode.CachedRevocationOnly;
            if (FreshnessCheck.IsChecked == true) mode |= CertCheckMode.UseRevocationFreshnessTime;
            if (UsageCheck.IsChecked != true) mode |= CertCheckMode.NoUsageCheck;
            binding.CertCheckMode = mode;

            SslFlags flags = _otherFlags;
            if (NegotiateCheck.IsChecked == true) flags |= SslFlags.NegotiateClientCert;
            if (DsMapperCheck.IsChecked == true) flags |= SslFlags.UseDsMapper;
            foreach (var box in _flagBoxes)
            {
                if (box.IsChecked == true) flags |= (SslFlags)box.Tag;
            }
            binding.Flags = flags;
            return true;
        }

        private void OnSave(object sender, RoutedEventArgs e)
        {
            ErrorText.Text = string.Empty;
            SslBinding binding;
            if (!TryBuild(out binding)) return;

            try
            {
                if (_original == null) HttpSysStore.AddSslBinding(binding);
                else HttpSysStore.ReplaceSslBinding(_original, binding);

                ResultKey = binding.Key;
                DialogResult = true;
            }
            catch (HttpSysException ex)
            {
                if (ex.IsAccessDenied && !Elevation.IsElevated)
                {
                    Ui.OfferElevation(this, Loc.T("SslEd.Err.Denied"));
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
