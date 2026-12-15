// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Text;
using Cats.Localization;

namespace Cats.Core
{
    /// <summary>Generates equivalent netsh commands (export/backup, documentation).</summary>
    public static class NetshScript
    {
        public static string Add(UrlAclEntry entry)
        {
            return "netsh http add urlacl url=" + entry.Url + " sddl=\"" + entry.Sddl + "\"";
        }

        public static string Delete(UrlAclEntry entry)
        {
            return "netsh http delete urlacl url=" + entry.Url;
        }

        private static string KeyArgument(SslBinding b)
        {
            switch (b.Kind)
            {
                case SslBindingKind.HostnamePort: return "hostnameport=" + b.Host + ":" + b.Port;
                case SslBindingKind.Ccs: return "ccs=" + b.Port;
                default: return "ipport=" + b.Endpoint;
            }
        }

        public static string Delete(SslBinding b)
        {
            return "netsh http delete sslcert " + KeyArgument(b);
        }

        public static string Add(SslBinding b)
        {
            var sb = new StringBuilder("netsh http add sslcert ");
            sb.Append(KeyArgument(b));
            if (b.Kind != SslBindingKind.Ccs)
            {
                sb.Append(" certhash=").Append(b.Thumbprint.ToLowerInvariant());
                sb.Append(" certstorename=").Append(Quote(string.IsNullOrEmpty(b.CertStoreName) ? "MY" : b.CertStoreName));
            }
            sb.Append(" appid=\"").Append(b.AppId.ToString("B")).Append('"');

            if ((b.CertCheckMode & CertCheckMode.NoRevocationCheck) != 0) sb.Append(" verifyclientcertrevocation=disable");
            if ((b.CertCheckMode & CertCheckMode.CachedRevocationOnly) != 0) sb.Append(" verifyrevocationwithcachedclientcertonly=enable");
            if ((b.CertCheckMode & CertCheckMode.NoUsageCheck) != 0) sb.Append(" usagecheck=disable");
            if (b.RevocationFreshnessTime != 0) sb.Append(" revocationfreshnesstime=").Append(b.RevocationFreshnessTime);
            if (b.RevocationUrlRetrievalTimeout != 0) sb.Append(" urlretrievaltimeout=").Append(b.RevocationUrlRetrievalTimeout);
            if (!string.IsNullOrEmpty(b.CtlIdentifier)) sb.Append(" sslctlidentifier=").Append(Quote(b.CtlIdentifier));
            if (!string.IsNullOrEmpty(b.CtlStoreName)) sb.Append(" sslctlstorename=").Append(Quote(b.CtlStoreName));

            Flag(sb, b, SslFlags.UseDsMapper, "dsmapperusage");
            Flag(sb, b, SslFlags.NegotiateClientCert, "clientcertnegotiation");
            Flag(sb, b, SslFlags.Reject, "reject");
            Flag(sb, b, SslFlags.DisableHttp2, "disablehttp2");
            Flag(sb, b, SslFlags.DisableQuic, "disablequic");
            Flag(sb, b, SslFlags.DisableTls12, "disabletls12");
            Flag(sb, b, SslFlags.DisableTls13, "disabletls13");
            Flag(sb, b, SslFlags.DisableLegacyTls, "disablelegacytls");
            Flag(sb, b, SslFlags.DisableOcspStapling, "disableocspstapling");
            Flag(sb, b, SslFlags.EnableTokenBinding, "enabletokenbinding");
            Flag(sb, b, SslFlags.LogExtendedEvents, "logextendedevents");
            Flag(sb, b, SslFlags.EnableSessionTicket, "enablesessionticket");
            return sb.ToString();
        }

        private static void Flag(StringBuilder sb, SslBinding b, SslFlags flag, string name)
        {
            if ((b.Flags & flag) != 0) sb.Append(' ').Append(name).Append("=enable");
        }

        private static string Quote(string value)
        {
            return value.IndexOf(' ') >= 0 ? "\"" + value + "\"" : value;
        }

        public static string BuildScript(string title, IEnumerable<string> commands)
        {
            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("rem " + title);
            sb.AppendLine("rem " + Loc.F("Script.Exported", DateTime.Now.ToString(Loc.T("Fmt.DateTime")), Environment.MachineName));
            sb.AppendLine("rem " + Loc.T("Script.Restore"));
            sb.AppendLine();
            foreach (string command in commands) sb.AppendLine(command);
            return sb.ToString();
        }
    }
}
