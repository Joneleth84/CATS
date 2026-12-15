// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cats.Localization;

namespace Cats.Core
{
    /// <summary>Lightweight, UI-friendly view of a certificate.</summary>
    public sealed class CertificateInfo
    {
        public string Thumbprint { get; set; }
        public string DisplayName { get; set; }
        public string Subject { get; set; }
        public string Issuer { get; set; }
        public string FriendlyName { get; set; }
        public string DnsNames { get; set; }
        public DateTime NotBefore { get; set; }
        public DateTime NotAfter { get; set; }
        public bool HasPrivateKey { get; set; }
        public bool AllowsServerAuth { get; set; }
        public string StoreName { get; set; }
        public byte[] RawData { get; set; }

        public bool IsTimeValid => NotBefore <= DateTime.Now && NotAfter > DateTime.Now;
        /// <summary>Suitable as an HTTPS server certificate.</summary>
        public bool IsUsableForServer => IsTimeValid && HasPrivateKey && AllowsServerAuth;

        public string NotAfterDisplay => Loc.FormatDate(NotAfter);
        public string PrivateKeyDisplay => Loc.T(HasPrivateKey ? "Common.Yes" : "Common.No");
        public string SearchText => (DisplayName + " " + Subject + " " + Issuer + " " + Thumbprint + " " + FriendlyName + " " + DnsNames).ToLowerInvariant();
    }

    /// <summary>Read-only access to the local computer's certificate stores (no admin required).</summary>
    public static class CertStore
    {
        public static readonly string[] CommonStores = { "MY", "WebHosting", "Root", "CA", "TrustedPeople", "Remote Desktop" };

        private static readonly object Gate = new object();
        private static readonly Dictionary<string, Dictionary<string, CertificateInfo>> Cache =
            new Dictionary<string, Dictionary<string, CertificateInfo>>(StringComparer.OrdinalIgnoreCase);

        public static void Invalidate()
        {
            lock (Gate) Cache.Clear();
        }

        public static CertificateInfo Find(string storeName, string thumbprint)
        {
            if (string.IsNullOrEmpty(thumbprint)) return null;
            CertificateInfo info;
            return GetStore(storeName).TryGetValue(thumbprint, out info) ? info : null;
        }

        public static List<CertificateInfo> List(string storeName)
        {
            return new List<CertificateInfo>(GetStore(storeName).Values);
        }

        private static Dictionary<string, CertificateInfo> GetStore(string storeName)
        {
            if (string.IsNullOrWhiteSpace(storeName)) storeName = "MY";
            lock (Gate)
            {
                Dictionary<string, CertificateInfo> map;
                if (Cache.TryGetValue(storeName, out map)) return map;

                map = new Dictionary<string, CertificateInfo>(StringComparer.OrdinalIgnoreCase);
                var store = new X509Store(storeName, StoreLocation.LocalMachine);
                try
                {
                    store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                    foreach (X509Certificate2 cert in store.Certificates)
                    {
                        try
                        {
                            var info = Describe(cert, storeName);
                            map[info.Thumbprint] = info;
                        }
                        catch (Exception) { }
                        finally
                        {
                            cert.Reset();
                        }
                    }
                }
                catch (Exception)
                {
                    // Store does not exist or is not readable -> empty
                }
                finally
                {
                    store.Close();
                }

                Cache[storeName] = map;
                return map;
            }
        }

        private static CertificateInfo Describe(X509Certificate2 cert, string storeName)
        {
            bool hasEku = false, serverAuth = false;
            string dns = null;
            foreach (X509Extension ext in cert.Extensions)
            {
                var eku = ext as X509EnhancedKeyUsageExtension;
                if (eku != null)
                {
                    hasEku = true;
                    foreach (Oid oid in eku.EnhancedKeyUsages)
                    {
                        if (oid.Value == "1.3.6.1.5.5.7.3.1") serverAuth = true; // See TLS server authentication, RFC 5280 
                    }
                }
                else if (ext.Oid != null && ext.Oid.Value == "2.5.29.17") // subject alternative name (SAN)
                {
                    dns = ext.Format(false);
                }
            }

            string name = cert.GetNameInfo(X509NameType.SimpleName, false);
            if (string.IsNullOrEmpty(name)) name = cert.Subject;
            if (string.IsNullOrEmpty(name)) name = cert.FriendlyName;

            return new CertificateInfo
            {
                Thumbprint = cert.Thumbprint,
                DisplayName = name,
                Subject = cert.Subject,
                Issuer = cert.GetNameInfo(X509NameType.SimpleName, true),
                FriendlyName = cert.FriendlyName,
                DnsNames = dns,
                NotBefore = cert.NotBefore,
                NotAfter = cert.NotAfter,
                HasPrivateKey = cert.HasPrivateKey,
                AllowsServerAuth = !hasEku || serverAuth,
                StoreName = storeName,
                RawData = cert.RawData,
            };
        }
    }
}
