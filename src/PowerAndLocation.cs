using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace WinControlCenter
{
    /// <summary>Keeps the PC and the screen on. Windows drops the request by itself when the app exits.</summary>
    static class KeepAwake
    {
        const uint Continuous = 0x80000000, System = 1, Display = 2;

        [DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint flags);

        public static bool On { get; private set; }

        /// <summary>The request belongs to the calling thread: always call from the UI thread.</summary>
        public static void Set(bool on)
        {
            if (SetThreadExecutionState(on ? Continuous | System | Display : Continuous) != 0) On = on;
        }
    }

    /// <summary>The device-wide location switch from Settings. Changing it needs administrator rights.</summary>
    static class Location
    {
        const string Key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location";

        public static bool Get()
        {
            using (var k = Registry.LocalMachine.OpenSubKey(Key))
                return k != null && Equals(k.GetValue("Value"), "Allow");
        }

        /// <summary>
        /// Goes through the helper the Settings app uses. Writing the registry value directly changes what
        /// Settings displays, but Windows keeps granting access. Shows a UAC prompt when not elevated and
        /// throws Win32Exception if the user declines it.
        /// </summary>
        public static void Set(bool on)
        {
            var info = new ProcessStartInfo(Environment.SystemDirectory + @"\SystemSettingsAdminFlows.exe",
                "SetCamSystemGlobal location " + (on ? 1 : 0)) { Verb = "runas", UseShellExecute = true };
            using (var p = Process.Start(info)) p.WaitForExit();
        }
    }
}
