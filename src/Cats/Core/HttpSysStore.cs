// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using static Cats.Core.Native;

namespace Cats.Core
{
    /// <summary>
    /// Access to the HTTP.SYS configuration store (URL reservations and SSL bindings)
    /// directly through the HTTP Server API – no detour via netsh.
    /// </summary>
    public static unsafe class HttpSysStore
    {
        private static readonly object Gate = new object();
        private static bool _initialized;

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            uint rc = HttpInitialize(HTTPAPI_VERSION_1, HTTP_INITIALIZE_CONFIG, IntPtr.Zero);
            if (rc != ERROR_SUCCESS) throw new HttpSysException(rc);
            _initialized = true;
        }

        public static void Shutdown()
        {
            lock (Gate)
            {
                if (!_initialized) return;
                HttpTerminate(HTTP_INITIALIZE_CONFIG, IntPtr.Zero);
                _initialized = false;
            }
        }

        // =====================================================================================
        //  URL reservations
        // =====================================================================================

        public static List<UrlAclEntry> QueryUrlAcls()
        {
            List<KeyValuePair<string, string>> raw;
            lock (Gate)
            {
                EnsureInitialized();
                raw = EnumerateUrlAcls();
            }

            // Resolve SIDs outside the lock (may take a while for domain accounts)
            var result = new List<UrlAclEntry>(raw.Count);
            foreach (var pair in raw) result.Add(new UrlAclEntry(pair.Key, pair.Value));
            return result;
        }

        public static void AddUrlAcl(string url, string sddl)
        {
            lock (Gate)
            {
                EnsureInitialized();
                uint rc = UrlAclCall(url, sddl, false);
                if (rc != ERROR_SUCCESS) throw Failure(rc, url, null);
            }
        }

        public static void DeleteUrlAcl(string url)
        {
            lock (Gate)
            {
                EnsureInitialized();
                uint rc = UrlAclCall(url, null, true);
                if (rc != ERROR_SUCCESS) throw new HttpSysException(rc);
            }
        }

        /// <summary>
        /// Replaces a reservation. The API has no update: for the same URL it deletes and re-creates
        /// (restoring the original on failure); for a changed URL the new one is created first.
        /// </summary>
        public static void ReplaceUrlAcl(UrlAclEntry original, string url, string sddl)
        {
            lock (Gate)
            {
                EnsureInitialized();
                uint rc;

                // HTTP.SYS refuses to add a reservation whose host, port and path already exist with the other
                // scheme (ERROR_ALREADY_EXISTS), although lookups do distinguish http and https. A pure scheme
                // change is therefore treated as an in-place update: delete + re-create.
                if (!SameReservationKey(original.Url, url))
                {
                    // Different key: create the new entry first so the old one stays if anything fails.
                    rc = UrlAclCall(url, sddl, false);
                    if (rc == ERROR_SUCCESS)
                    {
                        rc = UrlAclCall(original.Url, null, true);
                        if (rc != ERROR_SUCCESS && rc != ERROR_FILE_NOT_FOUND)
                        {
                            UrlAclCall(url, null, true); // Rollback
                            throw new HttpSysException(rc);
                        }
                        return;
                    }
                    if (rc != ERROR_ALREADY_EXISTS) throw Failure(rc, url, original.Url);
                    // ALREADY_EXISTS: HTTP.SYS considers the new URL equal to the original (or another entry
                    // occupies it) -> fall through to delete + re-create; the rollback restores the original
                    // if the conflict was with a different entry.
                }

                rc = UrlAclCall(original.Url, null, true);
                if (rc != ERROR_SUCCESS && rc != ERROR_FILE_NOT_FOUND) throw new HttpSysException(rc);

                rc = UrlAclCall(url, sddl, false);
                if (rc != ERROR_SUCCESS)
                {
                    UrlAclCall(original.Url, original.Sddl, false); // Rollback
                    throw Failure(rc, url, original.Url);
                }
            }
        }

        /// <summary>Reads all reservations as (URL, SDDL) pairs. Caller must hold the lock.</summary>
        private static List<KeyValuePair<string, string>> EnumerateUrlAcls()
        {
            var raw = new List<KeyValuePair<string, string>>();
            using (var buffer = new NativeBuffer(4096))
            {
                for (uint token = 0; ; token++)
                {
                    var query = new URLACL_QUERY { QueryDesc = HttpServiceConfigQueryNext, dwToken = token };
                    uint rc = Query(HttpServiceConfigUrlAclInfo, &query, sizeof(URLACL_QUERY), buffer);
                    if (rc == ERROR_NO_MORE_ITEMS) break;
                    if (rc != ERROR_SUCCESS) throw new HttpSysException(rc);

                    var set = (URLACL_SET*)buffer.Pointer;
                    raw.Add(new KeyValuePair<string, string>(
                        Marshal.PtrToStringUni(set->pUrlPrefix),
                        Marshal.PtrToStringUni(set->pStringSecurityDescriptor)));
                }
            }
            return raw;
        }

        /// <summary>
        /// Builds the exception for a failed add. ERROR_ALREADY_EXISTS is also returned when the port already has
        /// reservations with the other scheme (HTTP and HTTPS cannot share a port); that case gets a clear message
        /// naming the conflicting reservation. Caller must hold the lock.
        /// </summary>
        private static HttpSysException Failure(uint rc, string url, string ignoreUrl)
        {
            if (rc != ERROR_ALREADY_EXISTS) return new HttpSysException(rc);
            try
            {
                var wanted = new UrlAclEntry(url, "D:");
                foreach (var pair in EnumerateUrlAcls())
                {
                    if (string.Equals(pair.Key, ignoreUrl, StringComparison.OrdinalIgnoreCase)) continue;
                    var other = new UrlAclEntry(pair.Key, "D:");
                    if (other.Port == wanted.Port && !string.Equals(other.Scheme, wanted.Scheme, StringComparison.OrdinalIgnoreCase))
                        return new HttpSysException(rc, Localization.Loc.F("Api.SchemeConflict", wanted.Port, other.Scheme, pair.Key));
                }
            }
            catch (Exception)
            {
                // diagnosis is best effort only
            }
            return new HttpSysException(rc);
        }

        /// <summary>True if both URL prefixes address the same reservation (comparison without the scheme).</summary>
        private static bool SameReservationKey(string a, string b)
        {
            return string.Equals(StripScheme(a), StripScheme(b), StringComparison.OrdinalIgnoreCase);
        }

        private static string StripScheme(string url)
        {
            int i = (url ?? string.Empty).IndexOf("://", StringComparison.Ordinal);
            return i >= 0 ? url.Substring(i + 3) : url ?? string.Empty;
        }

        private static uint UrlAclCall(string url, string sddl, bool delete)
        {
            IntPtr pUrl = Marshal.StringToHGlobalUni(url);
            IntPtr pSddl = sddl == null ? IntPtr.Zero : Marshal.StringToHGlobalUni(sddl);
            try
            {
                var set = new URLACL_SET { pUrlPrefix = pUrl, pStringSecurityDescriptor = pSddl };
                return delete
                    ? HttpDeleteServiceConfiguration(IntPtr.Zero, HttpServiceConfigUrlAclInfo, &set, sizeof(URLACL_SET), IntPtr.Zero)
                    : HttpSetServiceConfiguration(IntPtr.Zero, HttpServiceConfigUrlAclInfo, &set, sizeof(URLACL_SET), IntPtr.Zero);
            }
            finally
            {
                Marshal.FreeHGlobal(pUrl);
                if (pSddl != IntPtr.Zero) Marshal.FreeHGlobal(pSddl);
            }
        }

        // =====================================================================================
        //  SSL bindings
        // =====================================================================================

        public static List<SslBinding> QuerySslBindings()
        {
            var result = new List<SslBinding>();
            lock (Gate)
            {
                EnsureInitialized();
                using (var buffer = new NativeBuffer(4096))
                {
                    // --- IP:Port ---
                    for (uint token = 0; ; token++)
                    {
                        var query = new SSL_QUERY { QueryDesc = HttpServiceConfigQueryNext, dwToken = token };
                        uint rc = Query(HttpServiceConfigSSLCertInfo, &query, sizeof(SSL_QUERY), buffer);
                        if (rc == ERROR_NO_MORE_ITEMS) break;
                        if (rc != ERROR_SUCCESS) throw new HttpSysException(rc);

                        var set = (SSL_SET*)buffer.Pointer;
                        var binding = new SslBinding { Kind = SslBindingKind.IpPort };
                        IPAddress address;
                        int port;
                        ReadSockaddr((byte*)set->pIpPort, out address, out port);
                        binding.Address = address;
                        binding.Port = port;
                        ReadParam(&set->ParamDesc, binding);
                        result.Add(binding);
                    }

                    // --- Hostname:Port (SNI), Windows 8 / Server 2012 and later ---
                    for (uint token = 0; ; token++)
                    {
                        var query = new SSL_SNI_QUERY { QueryDesc = HttpServiceConfigQueryNext, dwToken = token };
                        uint rc = Query(HttpServiceConfigSslSniCertInfo, &query, sizeof(SSL_SNI_QUERY), buffer);
                        if (rc != ERROR_SUCCESS) break; // no more entries or not supported

                        var set = (SSL_SNI_SET*)buffer.Pointer;
                        var binding = new SslBinding { Kind = SslBindingKind.HostnamePort };
                        IPAddress address;
                        int port;
                        ReadSockaddr((byte*)&set->KeyDesc.IpPort, out address, out port);
                        binding.Port = port;
                        binding.Host = Marshal.PtrToStringUni(set->KeyDesc.Host);
                        ReadParam(&set->ParamDesc, binding);
                        result.Add(binding);
                    }

                    // --- Central Certificate Store (CCS) ---
                    for (uint token = 0; ; token++)
                    {
                        var query = new SSL_CCS_QUERY { QueryDesc = HttpServiceConfigQueryNext, dwToken = token };
                        uint rc = Query(HttpServiceConfigSslCcsCertInfo, &query, sizeof(SSL_CCS_QUERY), buffer);
                        if (rc != ERROR_SUCCESS) break;

                        var set = (SSL_CCS_SET*)buffer.Pointer;
                        var binding = new SslBinding { Kind = SslBindingKind.Ccs };
                        IPAddress address;
                        int port;
                        ReadSockaddr((byte*)&set->LocalAddress, out address, out port);
                        binding.Port = port;
                        ReadParam(&set->ParamDesc, binding);
                        result.Add(binding);
                    }
                }
            }

            foreach (var binding in result)
                binding.AttachCertificate(CertStore.Find(binding.CertStoreName, binding.Thumbprint));
            return result;
        }

        public static void AddSslBinding(SslBinding binding)
        {
            lock (Gate)
            {
                EnsureInitialized();
                uint rc = SslCall(binding, SslOperation.Set);
                if (rc != ERROR_SUCCESS) throw new HttpSysException(rc);
            }
        }

        public static void DeleteSslBinding(SslBinding binding)
        {
            lock (Gate)
            {
                EnsureInitialized();
                uint rc = SslCall(binding, SslOperation.Delete);
                if (rc != ERROR_SUCCESS) throw new HttpSysException(rc);
            }
        }

        /// <summary>
        /// Replaces a binding. With an unchanged key it is updated atomically (no outage window);
        /// otherwise the new binding is created first and the old one removed afterwards.
        /// </summary>
        public static void ReplaceSslBinding(SslBinding original, SslBinding updated)
        {
            lock (Gate)
            {
                EnsureInitialized();
                uint rc;
                if (original.Key == updated.Key)
                {
                    rc = SslCall(updated, SslOperation.Update);
                    if (rc == ERROR_SUCCESS) return;
                    if (rc == ERROR_ACCESS_DENIED || rc == ERROR_NO_SUCH_LOGON_SESSION) throw new HttpSysException(rc);

                    // Fallback for systems without update support: delete + re-create
                    uint del = SslCall(original, SslOperation.Delete);
                    if (del != ERROR_SUCCESS && del != ERROR_FILE_NOT_FOUND) throw new HttpSysException(rc);
                    uint add = SslCall(updated, SslOperation.Set);
                    if (add != ERROR_SUCCESS)
                    {
                        SslCall(original, SslOperation.Set); // Rollback
                        throw new HttpSysException(add);
                    }
                }
                else
                {
                    rc = SslCall(updated, SslOperation.Set);
                    if (rc != ERROR_SUCCESS) throw new HttpSysException(rc);

                    rc = SslCall(original, SslOperation.Delete);
                    if (rc != ERROR_SUCCESS && rc != ERROR_FILE_NOT_FOUND)
                    {
                        SslCall(updated, SslOperation.Delete); // Rollback
                        throw new HttpSysException(rc);
                    }
                }
            }
        }

        private enum SslOperation { Set, Delete, Update }

        private static uint SslCall(SslBinding b, SslOperation op)
        {
            using (var mem = new NativeAllocations())
            {
                var param = new SSL_PARAM();
                if (op != SslOperation.Delete)
                {
                    param.AppId = b.AppId;
                    param.DefaultCertCheckMode = (uint)b.CertCheckMode;
                    param.DefaultRevocationFreshnessTime = b.RevocationFreshnessTime;
                    param.DefaultRevocationUrlRetrievalTimeout = b.RevocationUrlRetrievalTimeout;
                    param.pDefaultSslCtlIdentifier = mem.String(b.CtlIdentifier);
                    param.pDefaultSslCtlStoreName = mem.String(b.CtlStoreName);
                    param.DefaultFlags = (uint)b.Flags;
                    if (b.Kind != SslBindingKind.Ccs && b.CertHash != null && b.CertHash.Length > 0)
                    {
                        param.pSslHash = mem.Bytes(b.CertHash);
                        param.SslHashLength = (uint)b.CertHash.Length;
                        param.pSslCertStoreName = mem.String(string.IsNullOrWhiteSpace(b.CertStoreName) ? "MY" : b.CertStoreName.Trim());
                    }
                }

                switch (b.Kind)
                {
                    case SslBindingKind.HostnamePort:
                    {
                        var set = new SSL_SNI_SET();
                        WriteSockaddr((byte*)&set.KeyDesc.IpPort, IPAddress.Any, b.Port);
                        set.KeyDesc.Host = mem.String(b.Host);
                        set.ParamDesc = param;
                        return Invoke(op, HttpServiceConfigSslSniCertInfo, &set, sizeof(SSL_SNI_SET));
                    }
                    case SslBindingKind.Ccs:
                    {
                        var set = new SSL_CCS_SET();
                        WriteSockaddr((byte*)&set.LocalAddress, IPAddress.Any, b.Port);
                        set.ParamDesc = param;
                        return Invoke(op, HttpServiceConfigSslCcsCertInfo, &set, sizeof(SSL_CCS_SET));
                    }
                    default:
                    {
                        IntPtr sockaddr = mem.Zeroed(sizeof(SOCKADDR_STORAGE));
                        WriteSockaddr((byte*)sockaddr, b.Address ?? IPAddress.Any, b.Port);
                        var set = new SSL_SET { pIpPort = sockaddr, ParamDesc = param };
                        return Invoke(op, HttpServiceConfigSSLCertInfo, &set, sizeof(SSL_SET));
                    }
                }
            }
        }

        private static uint Invoke(SslOperation op, int configId, void* info, int length)
        {
            switch (op)
            {
                case SslOperation.Delete:
                    return HttpDeleteServiceConfiguration(IntPtr.Zero, configId, info, length, IntPtr.Zero);
                case SslOperation.Update:
                    try
                    {
                        return HttpUpdateServiceConfiguration(IntPtr.Zero, configId, info, length, IntPtr.Zero);
                    }
                    catch (EntryPointNotFoundException)
                    {
                        return ERROR_NOT_SUPPORTED;
                    }
                default:
                    return HttpSetServiceConfiguration(IntPtr.Zero, configId, info, length, IntPtr.Zero);
            }
        }

#if DEBUG
        /// <summary>Debug only: verifies the struct layouts via exact queries for non-existent keys.</summary>
        internal static string Diagnose()
        {
            var sb = new System.Text.StringBuilder();
            lock (Gate)
            {
                EnsureInitialized();
                using (var buffer = new NativeBuffer(4096))
                using (var mem = new NativeAllocations())
                {
                    sb.AppendLine("sizeof SSL_PARAM=" + sizeof(SSL_PARAM) + " SSL_SET=" + sizeof(SSL_SET) + " SNI_SET=" + sizeof(SSL_SNI_SET) +
                                  " SNI_QUERY=" + sizeof(SSL_SNI_QUERY) + " CCS_SET=" + sizeof(SSL_CCS_SET) + " CCS_QUERY=" + sizeof(SSL_CCS_QUERY) +
                                  " SOCKADDR_STORAGE=" + sizeof(SOCKADDR_STORAGE));

                    var sniNext = new SSL_SNI_QUERY { QueryDesc = HttpServiceConfigQueryNext };
                    sb.AppendLine("SNI next  rc=" + Query(HttpServiceConfigSslSniCertInfo, &sniNext, sizeof(SSL_SNI_QUERY), buffer));

                    var sniExact = new SSL_SNI_QUERY { QueryDesc = HttpServiceConfigQueryExact };
                    WriteSockaddr((byte*)&sniExact.KeyDesc.IpPort, IPAddress.Any, 59999);
                    sniExact.KeyDesc.Host = mem.String("selftest.invalid");
                    sb.AppendLine("SNI exact rc=" + Query(HttpServiceConfigSslSniCertInfo, &sniExact, sizeof(SSL_SNI_QUERY), buffer));

                    var ccsNext = new SSL_CCS_QUERY { QueryDesc = HttpServiceConfigQueryNext };
                    sb.AppendLine("CCS next  rc=" + Query(HttpServiceConfigSslCcsCertInfo, &ccsNext, sizeof(SSL_CCS_QUERY), buffer));

                    var ccsExact = new SSL_CCS_QUERY { QueryDesc = HttpServiceConfigQueryExact };
                    WriteSockaddr((byte*)&ccsExact.LocalAddress, IPAddress.Any, 59999);
                    sb.AppendLine("CCS exact rc=" + Query(HttpServiceConfigSslCcsCertInfo, &ccsExact, sizeof(SSL_CCS_QUERY), buffer));

                    IntPtr sockaddr = mem.Zeroed(sizeof(SOCKADDR_STORAGE));
                    WriteSockaddr((byte*)sockaddr, IPAddress.Any, 59999);
                    var ipExact = new SSL_QUERY { QueryDesc = HttpServiceConfigQueryExact, pIpPort = sockaddr };
                    sb.AppendLine("IP exact (missing) rc=" + Query(HttpServiceConfigSSLCertInfo, &ipExact, sizeof(SSL_QUERY), buffer));

                    WriteSockaddr((byte*)sockaddr, IPAddress.Any, 44300);
                    ipExact = new SSL_QUERY { QueryDesc = HttpServiceConfigQueryExact, pIpPort = sockaddr };
                    sb.AppendLine("IP exact (0.0.0.0:44300) rc=" + Query(HttpServiceConfigSSLCertInfo, &ipExact, sizeof(SSL_QUERY), buffer));

                    IntPtr url = mem.String("http://+:59999/selftest-missing/");
                    var urlExact = new URLACL_QUERY { QueryDesc = HttpServiceConfigQueryExact, pUrlPrefix = url };
                    sb.AppendLine("URL exact (missing) rc=" + Query(HttpServiceConfigUrlAclInfo, &urlExact, sizeof(URLACL_QUERY), buffer));

                    // Is the scheme part of the reservation key? Query an existing http reservation via https.
                    foreach (string probe in new[] { "http://+:80/Temporary_Listen_Addresses/", "https://+:80/Temporary_Listen_Addresses/" })
                    {
                        var q = new URLACL_QUERY { QueryDesc = HttpServiceConfigQueryExact, pUrlPrefix = mem.String(probe) };
                        uint prc = Query(HttpServiceConfigUrlAclInfo, &q, sizeof(URLACL_QUERY), buffer);
                        string stored = prc == ERROR_SUCCESS ? Marshal.PtrToStringUni(((URLACL_SET*)buffer.Pointer)->pUrlPrefix) : "-";
                        sb.AppendLine("URL exact " + probe + " rc=" + prc + " stored=" + stored);
                    }
                }
            }
            return sb.ToString();
        }
#endif

        // =====================================================================================
        //  Helpers
        // =====================================================================================

        private static uint Query(int configId, void* query, int queryLength, NativeBuffer buffer)
        {
            for (; ; )
            {
                int needed;
                uint rc = HttpQueryServiceConfiguration(IntPtr.Zero, configId, query, queryLength,
                    (void*)buffer.Pointer, buffer.Size, out needed, IntPtr.Zero);
                if ((rc == ERROR_INSUFFICIENT_BUFFER || rc == ERROR_MORE_DATA) && needed > buffer.Size)
                {
                    buffer.Resize(needed);
                    continue;
                }
                return rc;
            }
        }

        private static void ReadParam(SSL_PARAM* p, SslBinding b)
        {
            if (p->SslHashLength > 0 && p->pSslHash != IntPtr.Zero)
            {
                b.CertHash = new byte[p->SslHashLength];
                Marshal.Copy(p->pSslHash, b.CertHash, 0, b.CertHash.Length);
            }
            b.AppId = p->AppId;
            string store = Marshal.PtrToStringUni(p->pSslCertStoreName);
            b.CertStoreName = string.IsNullOrEmpty(store) ? "MY" : store;
            b.CertCheckMode = (CertCheckMode)p->DefaultCertCheckMode;
            b.RevocationFreshnessTime = p->DefaultRevocationFreshnessTime;
            b.RevocationUrlRetrievalTimeout = p->DefaultRevocationUrlRetrievalTimeout;
            b.CtlIdentifier = Marshal.PtrToStringUni(p->pDefaultSslCtlIdentifier);
            b.CtlStoreName = Marshal.PtrToStringUni(p->pDefaultSslCtlStoreName);
            b.Flags = (SslFlags)p->DefaultFlags;
        }

        private static void ReadSockaddr(byte* p, out IPAddress address, out int port)
        {
            address = IPAddress.Any;
            port = 0;
            if (p == null) return;

            ushort family = *(ushort*)p;
            port = (p[2] << 8) | p[3];
            if (family == AF_INET6)
            {
                var bytes = new byte[16];
                Marshal.Copy((IntPtr)(p + 8), bytes, 0, 16);
                uint scope = *(uint*)(p + 24);
                address = new IPAddress(bytes, scope);
            }
            else
            {
                address = new IPAddress(new[] { p[4], p[5], p[6], p[7] });
            }
        }

        /// <summary>Writes sockaddr_in or sockaddr_in6; the target buffer must be zeroed.</summary>
        private static void WriteSockaddr(byte* p, IPAddress address, int port)
        {
            p[2] = (byte)(port >> 8);
            p[3] = (byte)(port & 0xFF);
            byte[] bytes = address.GetAddressBytes();
            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                *(ushort*)p = AF_INET6;
                Marshal.Copy(bytes, 0, (IntPtr)(p + 8), 16);
                *(uint*)(p + 24) = (uint)address.ScopeId;
            }
            else
            {
                *(ushort*)p = AF_INET;
                Marshal.Copy(bytes, 0, (IntPtr)(p + 4), 4);
            }
        }

        /// <summary>Growable buffer in unmanaged memory (the API writes absolute pointers into it).</summary>
        private sealed class NativeBuffer : IDisposable
        {
            public IntPtr Pointer { get; private set; }
            public int Size { get; private set; }

            public NativeBuffer(int size)
            {
                Pointer = Marshal.AllocHGlobal(size);
                Size = size;
            }

            public void Resize(int size)
            {
                Marshal.FreeHGlobal(Pointer);
                Pointer = Marshal.AllocHGlobal(size);
                Size = size;
            }

            public void Dispose()
            {
                if (Pointer != IntPtr.Zero) Marshal.FreeHGlobal(Pointer);
                Pointer = IntPtr.Zero;
            }
        }

        /// <summary>Collects the unmanaged allocations of one call and frees them together.</summary>
        private sealed class NativeAllocations : IDisposable
        {
            private readonly List<IntPtr> _blocks = new List<IntPtr>();

            public IntPtr String(string value)
            {
                if (string.IsNullOrEmpty(value)) return IntPtr.Zero;
                IntPtr p = Marshal.StringToHGlobalUni(value);
                _blocks.Add(p);
                return p;
            }

            public IntPtr Bytes(byte[] value)
            {
                IntPtr p = Marshal.AllocHGlobal(value.Length);
                Marshal.Copy(value, 0, p, value.Length);
                _blocks.Add(p);
                return p;
            }

            public IntPtr Zeroed(int size)
            {
                IntPtr p = Marshal.AllocHGlobal(size);
                for (int i = 0; i < size; i++) Marshal.WriteByte(p, i, 0);
                _blocks.Add(p);
                return p;
            }

            public void Dispose()
            {
                foreach (IntPtr p in _blocks) Marshal.FreeHGlobal(p);
                _blocks.Clear();
            }
        }
    }
}
