// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Runtime.InteropServices;

namespace Cats.Core
{
    /// <summary>P/Invoke declarations (httpapi.dll, dwmapi.dll, advapi32.dll).</summary>
    internal static unsafe class Native
    {
        // ---- Win32 error codes -------------------------------------------------------------
        public const uint ERROR_SUCCESS = 0;
        public const uint ERROR_INVALID_FUNCTION = 1;
        public const uint ERROR_FILE_NOT_FOUND = 2;
        public const uint ERROR_ACCESS_DENIED = 5;
        public const uint ERROR_NOT_SUPPORTED = 50;
        public const uint ERROR_INVALID_PARAMETER = 87;
        public const uint ERROR_INSUFFICIENT_BUFFER = 122;
        public const uint ERROR_ALREADY_EXISTS = 183;
        public const uint ERROR_MORE_DATA = 234;
        public const uint ERROR_NO_MORE_ITEMS = 259;
        public const uint ERROR_CANCELLED = 1223;
        public const uint ERROR_NO_SUCH_LOGON_SESSION = 1312;
        public const uint ERROR_SHARING_VIOLATION = 32;

        // ---- HTTP Server API --------------------------------------------------------------
        public const uint HTTP_INITIALIZE_CONFIG = 0x00000002;
        public const uint HTTPAPI_VERSION_1 = 0x00000001; // { Major = 1, Minor = 0 }

        // HTTP_SERVICE_CONFIG_ID
        public const int HttpServiceConfigSSLCertInfo = 1;
        public const int HttpServiceConfigUrlAclInfo = 2;
        public const int HttpServiceConfigSslSniCertInfo = 5;
        public const int HttpServiceConfigSslCcsCertInfo = 6;

        // HTTP_SERVICE_CONFIG_QUERY_TYPE
        public const int HttpServiceConfigQueryExact = 0;
        public const int HttpServiceConfigQueryNext = 1;

        public const ushort AF_INET = 2;
        public const ushort AF_INET6 = 23;

        [DllImport("httpapi.dll")]
        public static extern uint HttpInitialize(uint version, uint flags, IntPtr reserved);

        [DllImport("httpapi.dll")]
        public static extern uint HttpTerminate(uint flags, IntPtr reserved);

        [DllImport("httpapi.dll")]
        public static extern uint HttpQueryServiceConfiguration(IntPtr serviceHandle, int configId,
            void* input, int inputLength, void* output, int outputLength, out int returnLength, IntPtr overlapped);

        [DllImport("httpapi.dll")]
        public static extern uint HttpSetServiceConfiguration(IntPtr serviceHandle, int configId,
            void* configInfo, int configInfoLength, IntPtr overlapped);

        [DllImport("httpapi.dll")]
        public static extern uint HttpDeleteServiceConfiguration(IntPtr serviceHandle, int configId,
            void* configInfo, int configInfoLength, IntPtr overlapped);

        [DllImport("httpapi.dll")]
        public static extern uint HttpUpdateServiceConfiguration(IntPtr serviceHandle, int configId,
            void* configInfo, int configInfoLength, IntPtr overlapped);

        // ---- Structures (all blittable, layout matches http.h) -----------------------------

        [StructLayout(LayoutKind.Sequential)]
        public struct URLACL_SET
        {
            public IntPtr pUrlPrefix;                // PWSTR
            public IntPtr pStringSecurityDescriptor; // PWSTR
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct URLACL_QUERY
        {
            public int QueryDesc;
            public IntPtr pUrlPrefix;
            public uint dwToken;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SSL_PARAM
        {
            public uint SslHashLength;
            public IntPtr pSslHash;
            public Guid AppId;
            public IntPtr pSslCertStoreName;
            public uint DefaultCertCheckMode;
            public uint DefaultRevocationFreshnessTime;
            public uint DefaultRevocationUrlRetrievalTimeout;
            public IntPtr pDefaultSslCtlIdentifier;
            public IntPtr pDefaultSslCtlStoreName;
            public uint DefaultFlags;
        }

        /// <summary>SOCKADDR_STORAGE: 128 bytes, 8-byte alignment.</summary>
        [StructLayout(LayoutKind.Explicit, Size = 128)]
        public struct SOCKADDR_STORAGE
        {
            [FieldOffset(0)] public ushort ss_family;
            [FieldOffset(8)] public long __ss_align;
        }

        // IP:Port
        [StructLayout(LayoutKind.Sequential)]
        public struct SSL_SET
        {
            public IntPtr pIpPort; // PSOCKADDR
            public SSL_PARAM ParamDesc;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SSL_QUERY
        {
            public int QueryDesc;
            public IntPtr pIpPort;
            public uint dwToken;
        }

        // Hostname:Port (SNI)
        [StructLayout(LayoutKind.Sequential)]
        public struct SSL_SNI_KEY
        {
            public SOCKADDR_STORAGE IpPort;
            public IntPtr Host; // PWSTR
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SSL_SNI_SET
        {
            public SSL_SNI_KEY KeyDesc;
            public SSL_PARAM ParamDesc;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SSL_SNI_QUERY
        {
            public int QueryDesc;
            public SSL_SNI_KEY KeyDesc;
            public uint dwToken;
        }

        // Central Certificate Store (CCS)
        [StructLayout(LayoutKind.Sequential)]
        public struct SSL_CCS_SET
        {
            public SOCKADDR_STORAGE LocalAddress;
            public SSL_PARAM ParamDesc;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SSL_CCS_QUERY
        {
            public int QueryDesc;
            public SOCKADDR_STORAGE LocalAddress;
            public uint dwToken;
        }

        // ---- Token / Elevation ------------------------------------------------------------
        public const uint TOKEN_QUERY = 0x0008;
        public const int TokenElevationType = 18;

        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool OpenProcessToken(IntPtr process, uint desiredAccess, out IntPtr token);

        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool GetTokenInformation(IntPtr token, int infoClass, out int info, int length, out int returnLength);

        [DllImport("kernel32.dll")]
        public static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        public static extern bool CloseHandle(IntPtr handle);

        // ---- DWM (title bar coloring) ----------------------------------------------------
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19;
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        public const int DWMWA_CAPTION_COLOR = 35;

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }
}
