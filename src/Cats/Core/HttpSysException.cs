// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.ComponentModel;
using Cats.Localization;

namespace Cats.Core
{
    /// <summary>HTTP Server API error with a readable description.</summary>
    public sealed class HttpSysException : Exception
    {
        public uint Code { get; }

        public HttpSysException(uint code) : base(Describe(code))
        {
            Code = code;
        }

        /// <summary>Error with a more specific message than the generic description of the code.</summary>
        public HttpSysException(uint code, string message) : base(message)
        {
            Code = code;
        }

        public bool IsAccessDenied => Code == Native.ERROR_ACCESS_DENIED;
        public bool IsNotFound => Code == Native.ERROR_FILE_NOT_FOUND;

        private static string Describe(uint code)
        {
            switch (code)
            {
                case Native.ERROR_ACCESS_DENIED: return Loc.T("Api.AccessDenied");
                case Native.ERROR_ALREADY_EXISTS: return Loc.T("Api.AlreadyExists");
                case Native.ERROR_FILE_NOT_FOUND: return Loc.T("Api.NotFound");
                case Native.ERROR_INVALID_PARAMETER: return Loc.T("Api.InvalidParameter");
                case Native.ERROR_NO_SUCH_LOGON_SESSION: return Loc.T("Api.NoLogonSession");
                default: return Loc.F("Api.Other", new Win32Exception(unchecked((int)code)).Message, code);
            }
        }
    }
}
