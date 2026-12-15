// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Security.Principal;

namespace Cats.Core
{
    /// <summary>Translates SIDs to account names (and back), with a cache.</summary>
    public static class SidResolver
    {
        private static readonly ConcurrentDictionary<string, string> NameCache =
            new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Returns the account name for a SID; the SID itself on failure.</summary>
        public static string GetName(SecurityIdentifier sid)
        {
            return NameCache.GetOrAdd(sid.Value, _ =>
            {
                try
                {
                    return ((NTAccount)sid.Translate(typeof(NTAccount))).Value;
                }
                catch (Exception)
                {
                    return sid.Value;
                }
            });
        }

        /// <summary>Resolves user input (account name or SID).</summary>
        public static bool TryResolve(string input, out SecurityIdentifier sid, out string name)
        {
            sid = null;
            name = null;
            input = (input ?? string.Empty).Trim();
            if (input.Length == 0) return false;

            try
            {
                if (input.StartsWith("S-1-", StringComparison.OrdinalIgnoreCase))
                    sid = new SecurityIdentifier(input.ToUpperInvariant());
                else
                    sid = (SecurityIdentifier)new NTAccount(input).Translate(typeof(SecurityIdentifier));
            }
            catch (Exception)
            {
                return false;
            }

            name = GetName(sid);
            return true;
        }

        /// <summary>Frequently used accounts (localized) for quick selection.</summary>
        public static List<string> GetCommonAccounts()
        {
            var result = new List<string>();
            try
            {
                var current = WindowsIdentity.GetCurrent();
                if (current != null) result.Add(current.Name);
            }
            catch (Exception) { }

            string[] sids =
            {
                "S-1-1-0",      // Everyone
                "S-1-5-11",     // Authenticated Users
                "S-1-5-32-545", // Users
                "S-1-5-32-544", // Administrators
                "S-1-5-20",     // Network Service
                "S-1-5-19",     // Local Service
                "S-1-5-18",     // SYSTEM
                "S-1-5-32-568", // IIS_IUSRS
            };
            foreach (var s in sids)
            {
                try
                {
                    var name = GetName(new SecurityIdentifier(s));
                    if (!name.StartsWith("S-1-", StringComparison.Ordinal) && !result.Contains(name))
                        result.Add(name);
                }
                catch (Exception) { }
            }
            return result;
        }
    }
}
