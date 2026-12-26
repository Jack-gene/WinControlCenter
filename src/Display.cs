using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace WinControlCenter
{
    /// <summary>
    /// Windows has no public night light API; the state is an undocumented blob in the registry that
    /// the shell watches. Layout: header, "2A 06" + 5-byte varint unix time, "2A 2B 0E" + body length,
    /// then a body starting "43 42 01 00". The body has an extra "10 00" right after that when on.
    /// Anything that does not match this layout is left untouched.
    /// </summary>
    static class NightLight
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\" +
            @"default$windows.data.bluelightreduction.bluelightreductionstate\windows.data.bluelightreduction.bluelightreductionstate";
        const int TimeAt = 10, LengthAt = 18, BodyAt = 19, FlagAt = 23;

        static byte[] Read()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Key))
            {
                var d = k == null ? null : k.GetValue("Data") as byte[];
                if (d == null || d.Length < FlagAt + 2) return null;
                bool known = d[8] == 0x2A && d[9] == 0x06 && d[15] == 0x2A && d[16] == 0x2B && d[17] == 0x0E
                    && d[BodyAt] == 0x43 && d[BodyAt + 1] == 0x42 && d[BodyAt + 2] == 1 && d[BodyAt + 3] == 0
                    && BodyAt + d[LengthAt] <= d.Length;
                return known ? d : null;
            }
        }

        static bool IsOn(byte[] d) { return d[FlagAt] == 0x10 && d[FlagAt + 1] == 0; }

        /// <returns>null when the state cannot be read on this system</returns>
        public static bool? Get()
        {
            var d = Read();
            return d == null ? (bool?)null : IsOn(d);
        }

        public static void Set(bool on)
        {
            var d = Read();
            if (d == null) throw new NotSupportedException(Lang.T("无法识别夜览数据", "Unknown night light data"));
            if (IsOn(d) == on) return;
            var b = new List<byte>(d);
            if (on) b.InsertRange(FlagAt, new byte[] { 0x10, 0 });
            else b.RemoveRange(FlagAt, 2);
            b[LengthAt] = (byte)(b[LengthAt] + (on ? 2 : -2));

            // The shell ignores writes whose timestamp is not newer than the one it knows.
            long old = 0;
            for (int i = 0; i < 5; i++) old += (long)(d[TimeAt + i] & 0x7F) << (7 * i);
            long now = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
            long t = Math.Max(now, old + 1);
            for (int i = 0; i < 5; i++, t >>= 7) b[TimeAt + i] = (byte)((t & 0x7F) + (i < 4 ? 0x80 : 0));

            using (var k = Registry.CurrentUser.OpenSubKey(Key, true))
                k.SetValue("Data", b.ToArray(), RegistryValueKind.Binary);
        }
    }

    /// <summary>Light/dark mode for both apps and the taskbar/Start menu.</summary>
    static class Theme
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr hwnd, int msg, IntPtr w, string l, int flags, int timeout, out IntPtr result);

        public static bool IsDark()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Key))
                return k != null && Equals(k.GetValue("AppsUseLightTheme"), 0);
        }

        /// <summary>Blocks while open windows repaint; call it off the UI thread.</summary>
        public static void SetDark(bool dark)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Key))
            {
                k.SetValue("AppsUseLightTheme", dark ? 0 : 1, RegistryValueKind.DWord);
                k.SetValue("SystemUsesLightTheme", dark ? 0 : 1, RegistryValueKind.DWord);
            }
            IntPtr r;
            SendMessageTimeout((IntPtr)0xFFFF, 0x1A /*WM_SETTINGCHANGE*/, IntPtr.Zero, "ImmersiveColorSet", 2 /*ABORTIFHUNG*/, 200, out r);
        }
    }
}
