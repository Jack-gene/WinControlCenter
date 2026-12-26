using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WinControlCenter
{
    /// <summary>Do Not Disturb through the shell's undocumented quiet hours object; there is no public API.</summary>
    static class DoNotDisturb
    {
        const string Off = "Microsoft.QuietHoursProfile.Unrestricted", PriorityOnly = "Microsoft.QuietHoursProfile.PriorityOnly";

        [ComImport, Guid("F53321FA-34F8-4B7F-B9A3-361877CB94CF")]
        class QuietHoursSettings { }

        [ComImport, Guid("6BFF4732-81EC-4FFB-AE67-B6C1BC29631F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IQuietHoursSettings
        {
            void GetUserSelectedProfile([MarshalAs(UnmanagedType.LPWStr)] out string profile);
            void SetUserSelectedProfile([MarshalAs(UnmanagedType.LPWStr)] string profile);
        }

        /// <returns>null when this version of Windows does not offer the interface</returns>
        public static bool? Get()
        {
            try
            {
                string profile;
                ((IQuietHoursSettings)new QuietHoursSettings()).GetUserSelectedProfile(out profile);
                return string.IsNullOrEmpty(profile) ? (bool?)null : profile != Off;
            }
            catch (COMException) { return null; }
            catch (InvalidCastException) { return null; }
        }

        public static void Set(bool on)
        {
            ((IQuietHoursSettings)new QuietHoursSettings()).SetUserSelectedProfile(on ? PriorityOnly : Off);
        }
    }

    static class QuickActions
    {
        [DllImport("user32.dll")]
        static extern bool LockWorkStation();
        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);

        public static void Lock() { LockWorkStation(); }

        /// <summary>Opens the Windows snipping overlay.</summary>
        public static void Screenshot()
        {
            using (Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true })) { }
        }

        /// <param name="hwnd">a window of ours; its default handler carries out the request</param>
        public static void ScreenOff(IntPtr hwnd)
        {
            PostMessage(hwnd, 0x112 /*WM_SYSCOMMAND*/, (IntPtr)0xF170 /*SC_MONITORPOWER*/, (IntPtr)2 /*off*/);
        }
    }
}
