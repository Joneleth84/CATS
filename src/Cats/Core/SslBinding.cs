// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Cats.Localization;

namespace Cats.Core
{
    public enum SslBindingKind
    {
        /// <summary>Binding to IP address and port.</summary>
        IpPort,
        /// <summary>Binding to host name and port (Server Name Indication).</summary>
        HostnamePort,
        /// <summary>Port uses the Central Certificate Store.</summary>
        Ccs,
    }

    public enum CertStatus
    {
        Ok,
        Warning,
        Error,
        None,
    }

    /// <summary>DefaultFlags of HTTP_SERVICE_CONFIG_SSL_PARAM.</summary>
    [Flags]
    public enum SslFlags : uint
    {
        None = 0,
        UseDsMapper = 0x1,
        NegotiateClientCert = 0x2,
        NoRawFilter = 0x4,
        Reject = 0x8,
        DisableHttp2 = 0x10,
        DisableQuic = 0x20,
        DisableTls13 = 0x40,
        DisableOcspStapling = 0x80,
        EnableTokenBinding = 0x100,
        LogExtendedEvents = 0x200,
        DisableLegacyTls = 0x400,
        EnableSessionTicket = 0x800,
        DisableTls12 = 0x1000,
    }

    /// <summary>DefaultCertCheckMode of HTTP_SERVICE_CONFIG_SSL_PARAM.</summary>
    [Flags]
    public enum CertCheckMode : uint
    {
        None = 0,
        NoRevocationCheck = 0x1,
        CachedRevocationOnly = 0x2,
        UseRevocationFreshnessTime = 0x4,
        NoUsageCheck = 0x10000,
    }

    /// <summary>An SSL certificate binding from the HTTP.SYS configuration store.</summary>
    public sealed class SslBinding
    {
        public SslBindingKind Kind { get; set; }
        public IPAddress Address { get; set; } = IPAddress.Any;
        public string Host { get; set; }
        public int Port { get; set; } = 443;

        public byte[] CertHash { get; set; }
        public Guid AppId { get; set; }
        public string CertStoreName { get; set; } = "MY";
        public CertCheckMode CertCheckMode { get; set; }
        public uint RevocationFreshnessTime { get; set; }
        public uint RevocationUrlRetrievalTimeout { get; set; }
        public string CtlIdentifier { get; set; }
        public string CtlStoreName { get; set; }
        public SslFlags Flags { get; set; }

        // ---- Display ---------------------------------------------------------------------

        public string KindDisplay
        {
            get
            {
                switch (Kind)
                {
                    case SslBindingKind.HostnamePort: return Loc.T("Kind.Sni");
                    case SslBindingKind.Ccs: return Loc.T("Kind.Ccs");
                    default: return Loc.T("Kind.Ip");
                }
            }
        }

        /// <summary>Key of the binding, e.g. "0.0.0.0:443", "[::]:443", "www.contoso.com:443".</summary>
        public string Endpoint
        {
            get
            {
                switch (Kind)
                {
                    case SslBindingKind.HostnamePort: return Host + ":" + Port;
                    case SslBindingKind.Ccs: return Loc.F("Kind.CcsEndpoint", Port);
                    default:
                        return Address.AddressFamily == AddressFamily.InterNetworkV6
                            ? "[" + Address + "]:" + Port
                            : Address + ":" + Port;
                }
            }
        }

        /// <summary>Unique key including the type (for restoring the selection and comparison).</summary>
        public string Key => Kind + "|" + Endpoint.ToLowerInvariant();

        public string Thumbprint => CertHash == null || CertHash.Length == 0
            ? string.Empty
            : BitConverter.ToString(CertHash).Replace("-", string.Empty);

        public string StoreDisplay => Kind == SslBindingKind.Ccs ? "–" : (string.IsNullOrEmpty(CertStoreName) ? "MY" : CertStoreName);

        public string AppDisplay
        {
            get
            {
                string known = KnownApps.GetName(AppId);
                return known ?? AppId.ToString("B");
            }
        }

        public CertificateInfo Certificate { get; private set; }
        public string CertName { get; private set; } = "–";
        public DateTime? CertExpiry { get; private set; }
        public string ExpiryDisplay { get; private set; } = "–";
        public CertStatus Status { get; private set; } = CertStatus.None;
        public string StatusText { get; private set; } = "–";
        public string SearchText { get; private set; } = string.Empty;

        /// <summary>Adds display information from the certificate store.</summary>
        public void AttachCertificate(CertificateInfo cert)
        {
            Certificate = cert;
            if (Kind == SslBindingKind.Ccs)
            {
                CertName = Loc.T("Cert.FromCcs");
                Status = CertStatus.None;
                StatusText = "–";
            }
            else if (cert == null)
            {
                CertName = Loc.T("Cert.Missing");
                Status = CertStatus.Error;
                StatusText = Loc.T("Status.Missing");
            }
            else
            {
                CertName = cert.DisplayName;
                CertExpiry = cert.NotAfter;
                ExpiryDisplay = Loc.FormatDate(cert.NotAfter);
                double days = (cert.NotAfter - DateTime.Now).TotalDays;
                if (days < 0)
                {
                    Status = CertStatus.Error;
                    StatusText = Loc.T("Status.Expired");
                }
                else if (cert.NotBefore > DateTime.Now)
                {
                    Status = CertStatus.Warning;
                    StatusText = Loc.T("Status.NotYetValid");
                }
                else if (days <= 30)
                {
                    Status = CertStatus.Warning;
                    StatusText = Loc.F("Status.ExpiresIn", (int)Math.Ceiling(days));
                }
                else if (!cert.HasPrivateKey)
                {
                    Status = CertStatus.Warning;
                    StatusText = Loc.T("Status.NoKey");
                }
                else
                {
                    Status = CertStatus.Ok;
                    StatusText = Loc.T("Status.Valid");
                }
            }

            SearchText = string.Join(" ", new[]
            {
                Endpoint, KindDisplay, Thumbprint, CertName, StoreDisplay, AppDisplay, AppId.ToString(), StatusText,
                cert != null ? cert.Subject : null,
            }.Where(s => !string.IsNullOrEmpty(s))).ToLowerInvariant();
        }

        public SslBinding Clone()
        {
            var copy = (SslBinding)MemberwiseClone();
            copy.CertHash = CertHash == null ? null : (byte[])CertHash.Clone();
            return copy;
        }

        /// <summary>Converts a thumbprint (any formatting) to bytes.</summary>
        public static byte[] ParseThumbprint(string text)
        {
            if (text == null) return null;
            // Keep hex digits only – strips spaces, colons and the notorious invisible
            // U+200E that comes along when copying from the certificates MMC snap-in.
            var sb = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (Uri.IsHexDigit(c)) sb.Append(c);
            }
            if (sb.Length == 0 || sb.Length % 2 != 0) return null;
            var bytes = new byte[sb.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = Convert.ToByte(sb.ToString(i * 2, 2), 16);
            return bytes;
        }

        public override string ToString() => Endpoint;
    }

    /// <summary>Well-known application IDs.</summary>
    public static class KnownApps
    {
        public static readonly Guid Iis = new Guid("4dc3e181-e14b-4a21-b022-59fc669b0914"); // Internet Information Services (IIS)
        public static readonly Guid Sstp = new Guid("ba195980-cd49-458b-9e23-c84ee0adcd75"); // Secure Socket Tunneling Protocol (SSTP)

        public static string GetName(Guid appId)
        {
            if (appId == Iis) return "IIS";
            if (appId == Sstp) return "SSTP (RAS)";
            return null;
        }
    }
}
