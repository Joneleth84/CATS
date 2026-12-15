// CATS – Certificate & ACL Tool for http.Sys
// Copyright (C) 2026 Johannes Gritsch <office@gritsch.dev>
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace Cats.Core
{
    public enum ElevationState
    {
        /// <summary>Process runs with full administrator rights.</summary>
        Elevated,
        /// <summary>User is an administrator, but the process runs with a filtered token (UAC).</summary>
        AdminNotElevated,
        /// <summary>User is not a local administrator.</summary>
        StandardUser,
    }

    public static class Elevation
    {
        private static ElevationState? _state;

        public static ElevationState State
        {
            get
            {
                if (_state == null) _state = Detect();
                return _state.Value;
            }
        }

        public static bool IsElevated => State == ElevationState.Elevated;

        public static string UserName
        {
            get
            {
                try { return WindowsIdentity.GetCurrent().Name; }
                catch (Exception) { return Environment.UserName; }
            }
        }

        private static ElevationState Detect()
        {
            bool isAdminRole = false;
            try
            {
                using (var identity = WindowsIdentity.GetCurrent())
                    isAdminRole = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception) { }

            if (isAdminRole) return ElevationState.Elevated;

            // TokenElevationType: 1 = Default, 2 = Full, 3 = Limited (admin with filtered token)
            IntPtr token;
            if (Native.OpenProcessToken(Native.GetCurrentProcess(), Native.TOKEN_QUERY, out token))
            {
                try
                {
                    int type, length;
                    if (Native.GetTokenInformation(token, Native.TokenElevationType, out type, sizeof(int), out length) && type == 3)
                        return ElevationState.AdminNotElevated;
                }
                finally
                {
                    Native.CloseHandle(token);
                }
            }
            return ElevationState.StandardUser;
        }

        /// <summary>
        /// Restarts the program with administrator rights via the UAC prompt.
        /// Returns false if the user cancelled the prompt.
        /// </summary>
        public static bool TryRestartElevated(string arguments)
        {
            var info = new ProcessStartInfo
            {
                FileName = Process.GetCurrentProcess().MainModule.FileName,
                Arguments = arguments ?? string.Empty,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = Environment.CurrentDirectory,
            };
            try
            {
                Process.Start(info);
                return true;
            }
            catch (Win32Exception ex) when ((uint)ex.NativeErrorCode == Native.ERROR_CANCELLED)
            {
                return false;
            }
        }
    }
}
