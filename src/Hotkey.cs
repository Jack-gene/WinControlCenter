using System;
using System.Runtime.InteropServices;
using System.Windows.Input;
using Microsoft.Win32;

namespace WinControlCenter
{
    /// <summary>The global shortcut that opens the panel, remembered in the registry.</summary>
    class Hotkey
    {
        const string AppKey = @"Software\WinControlCenter";
        const int Default = ((int)(ModifierKeys.Control | ModifierKeys.Alt) << 16) | 'C';
        const int NoRepeat = 0x4000, Id = 1;

        [DllImport("user32.dll")]
        static extern bool RegisterHotKey(IntPtr hwnd, int id, int modifiers, int key);
        [DllImport("user32.dll")]
        static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")]
        static extern int MapVirtualKey(int code, int type);

        readonly IntPtr hwnd;
        int combo; // ModifierKeys << 16 | virtual key; the modifier bits equal the MOD_* ones

        /// <summary>False when another program already owns the shortcut.</summary>
        public bool Works { get; private set; }

        public Hotkey(IntPtr hwnd)
        {
            this.hwnd = hwnd;
            using (var k = Registry.CurrentUser.OpenSubKey(AppKey))
                combo = k != null && k.GetValue("Hotkey") is int saved ? saved : Default;
            Resume();
        }

        /// <summary>Lets the keys through, so that the current shortcut can be typed again while choosing one.</summary>
        public void Suspend()
        {
            if (Works) UnregisterHotKey(hwnd, Id);
            Works = false;
        }

        public void Resume()
        {
            if (!Works) Works = RegisterHotKey(hwnd, Id, (combo >> 16) | NoRepeat, combo & 0xFFFF);
        }

        /// <summary>Call while suspended. Keeps the old shortcut and returns false if the new one is taken.</summary>
        public bool TryChange(ModifierKeys modifiers, Key key)
        {
            int old = combo;
            combo = ((int)modifiers << 16) | KeyInterop.VirtualKeyFromKey(key);
            Resume();
            if (!Works) { combo = old; Resume(); return false; }
            using (var k = Registry.CurrentUser.CreateSubKey(AppKey)) k.SetValue("Hotkey", combo);
            return true;
        }

        /// <summary>Shift alone would swallow ordinary typing, so another modifier is required.</summary>
        public static bool IsUsable(ModifierKeys modifiers, Key key)
        {
            return (modifiers & ~ModifierKeys.Shift) != 0 && !IsModifier(key) && KeyInterop.VirtualKeyFromKey(key) != 0;
        }

        static bool IsModifier(Key key)
        {
            return key >= Key.LeftShift && key <= Key.RightAlt || key == Key.LWin || key == Key.RWin;
        }

        public override string ToString()
        {
            var m = (ModifierKeys)(combo >> 16);
            int vk = combo & 0xFFFF;
            Key key = KeyInterop.KeyFromVirtualKey(vk);
            bool numpad = key >= Key.NumPad0 && key <= Key.Divide;
            char c = (char)(MapVirtualKey(vk, 2 /*to character*/) & 0x7FFF);
            return (m.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (m.HasFlag(ModifierKeys.Alt) ? "Alt+" : "")
                + (m.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + (m.HasFlag(ModifierKeys.Windows) ? "Win+" : "")
                + (c > ' ' && !numpad ? c.ToString() : key.ToString());
        }
    }
}
