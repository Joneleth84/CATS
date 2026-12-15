// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.AccessControl;
using System.Text;
using Cats.Localization;

namespace Cats.Core
{
    /// <summary>A permission entry of a URL reservation.</summary>
    public sealed class UrlAce
    {
        public string Sid { get; set; }
        public string Account { get; set; }
        /// <summary>May register the URL (GENERIC_EXECUTE).</summary>
        public bool Listen { get; set; }
        /// <summary>May reserve/delegate sub-paths further (GENERIC_WRITE).</summary>
        public bool Delegate { get; set; }
    }

    /// <summary>A URL reservation (URL ACL) from the HTTP.SYS configuration store.</summary>
    public sealed class UrlAclEntry
    {
        private const int GenericExecute = 0x20000000;
        private const int GenericWrite = 0x40000000;
        private const int GenericAll = 0x10000000;

        public string Url { get; }
        public string Sddl { get; }

        public string Scheme { get; private set; } = "http";
        public string Host { get; private set; } = "+";
        public int Port { get; private set; }
        public string Path { get; private set; } = "/";

        public List<UrlAce> Aces { get; } = new List<UrlAce>();

        /// <summary>true if the SDDL can be fully represented as "listen/delegate per account".</summary>
        public bool IsSimple { get; private set; } = true;

        public string AccountsDisplay { get; private set; }
        public string RightsDisplay { get; private set; }
        public string SearchText { get; private set; }

        public UrlAclEntry(string url, string sddl)
        {
            Url = url ?? string.Empty;
            Sddl = sddl ?? string.Empty;
            ParseUrl();
            ParseSddl();

            AccountsDisplay = Aces.Count == 0 ? "–" : string.Join(", ", Aces.Select(a => a.Account));
            if (!IsSimple) RightsDisplay = Loc.T("Rights.Custom");
            else if (Aces.Any(a => a.Delegate) && Aces.Any(a => a.Listen)) RightsDisplay = Loc.T("Rights.ListenDelegate");
            else if (Aces.Any(a => a.Delegate)) RightsDisplay = Loc.T("Rights.Delegate");
            else if (Aces.Any(a => a.Listen)) RightsDisplay = Loc.T("Rights.Listen");
            else RightsDisplay = "–";

            SearchText = (Url + " " + AccountsDisplay + " " + RightsDisplay + " " + Sddl).ToLowerInvariant();
        }

        private void ParseUrl()
        {
            // Format: scheme://host:port/path/   (host can be +, *, a name, IPv4 or [IPv6])
            string rest = Url;
            int schemeEnd = rest.IndexOf("://", StringComparison.Ordinal);
            if (schemeEnd > 0)
            {
                Scheme = rest.Substring(0, schemeEnd).ToLowerInvariant();
                rest = rest.Substring(schemeEnd + 3);
            }

            int slash = rest.IndexOf('/');
            string authority = slash >= 0 ? rest.Substring(0, slash) : rest;
            Path = slash >= 0 ? rest.Substring(slash) : "/";

            int portSep;
            if (authority.StartsWith("[", StringComparison.Ordinal))
            {
                int close = authority.IndexOf(']');
                portSep = close >= 0 ? authority.IndexOf(':', close) : -1;
            }
            else
            {
                portSep = authority.LastIndexOf(':');
            }

            if (portSep >= 0)
            {
                Host = authority.Substring(0, portSep);
                int port;
                int.TryParse(authority.Substring(portSep + 1), out port);
                Port = port;
            }
            else
            {
                Host = authority;
                Port = Scheme == "https" ? 443 : 80;
            }
        }

        private void ParseSddl()
        {
            RawSecurityDescriptor sd;
            try
            {
                sd = new RawSecurityDescriptor(Sddl);
            }
            catch (Exception)
            {
                IsSimple = false;
                return;
            }

            if (sd.Owner != null || sd.Group != null || sd.SystemAcl != null) IsSimple = false;
            if (sd.DiscretionaryAcl == null) return;

            foreach (GenericAce generic in sd.DiscretionaryAcl)
            {
                var ace = generic as CommonAce;
                if (ace == null)
                {
                    IsSimple = false;
                    continue;
                }

                int mask = ace.AccessMask;
                bool allow = ace.AceQualifier == AceQualifier.AccessAllowed;
                if (!allow || ace.AceFlags != AceFlags.None || (mask & ~(GenericExecute | GenericWrite | GenericAll)) != 0)
                    IsSimple = false;

                var entry = new UrlAce
                {
                    Sid = ace.SecurityIdentifier.Value,
                    Account = SidResolver.GetName(ace.SecurityIdentifier),
                    Listen = allow && (mask & (GenericExecute | GenericAll)) != 0,
                    Delegate = allow && (mask & (GenericWrite | GenericAll)) != 0,
                };

                // Merge multiple ACEs for the same account
                var existing = Aces.FirstOrDefault(a => a.Sid == entry.Sid);
                if (existing != null)
                {
                    existing.Listen |= entry.Listen;
                    existing.Delegate |= entry.Delegate;
                }
                else
                {
                    Aces.Add(entry);
                }
            }
        }

        /// <summary>Builds the SDDL from a simple list of permissions.</summary>
        public static string BuildSddl(IEnumerable<UrlAce> aces)
        {
            var sb = new StringBuilder("D:");
            foreach (var ace in aces)
            {
                if (!ace.Listen && !ace.Delegate) continue;
                string rights = ace.Listen && ace.Delegate ? "GA" : ace.Listen ? "GX" : "GW";
                sb.Append("(A;;").Append(rights).Append(";;;").Append(ace.Sid).Append(')');
            }
            return sb.ToString();
        }

        /// <summary>Assembles a URL prefix string from its parts.</summary>
        public static string BuildUrl(string scheme, string host, int port, string path)
        {
            path = (path ?? string.Empty).Trim().Replace('\\', '/');
            if (!path.StartsWith("/", StringComparison.Ordinal)) path = "/" + path;
            if (!path.EndsWith("/", StringComparison.Ordinal)) path += "/";
            return scheme + "://" + (host ?? string.Empty).Trim() + ":" + port + path;
        }

        public override string ToString() => Url;
    }
}
