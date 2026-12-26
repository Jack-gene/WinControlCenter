using System;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace WinControlCenter
{
    /// <summary>Start with Windows, and whether this user has seen the first-run hints.</summary>
    static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string AppKey = @"Software\WinControlCenter";
        const string Name = "WinControlCenter"; // installer.iss uses the same names; Hotkey.cs shares AppKey

        static string Command { get { return "\"" + Assembly.GetExecutingAssembly().Location + "\" --tray"; } }

        static object Read(string key, string name)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(key)) return k == null ? null : k.GetValue(name);
        }

        public static bool Get()
        {
            if (Read(RunKey, Name) == null) return false;
            // Task Manager and Settings switch an entry off here (odd first byte) and leave the Run value alone.
            var approved = Read(ApprovedKey, Name) as byte[];
            return approved == null || approved.Length == 0 || (approved[0] & 1) == 0;
        }

        public static void Set(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                if (on) k.SetValue(Name, Command);
                else k.DeleteValue(Name, false);
            using (var k = Registry.CurrentUser.OpenSubKey(ApprovedKey, true))
                if (k != null) k.DeleteValue(Name, false);
        }

        /// <summary>
        /// Points the entry at this exe if the one it names is gone (portable folder moved). An entry whose
        /// exe still exists is another copy, e.g. the installed one, and is left alone.
        /// </summary>
        public static void Repair()
        {
            var command = Read(RunKey, Name) as string;
            if (command == null) return;
            string[] parts = command.Split('"');
            if (parts.Length > 1 && File.Exists(parts[1])) return;
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue(Name, Command);
        }

        /// <returns>true the first time only</returns>
        public static bool TakeFirstRun()
        {
            if (Read(AppKey, "Welcomed") != null) return false;
            using (var k = Registry.CurrentUser.CreateSubKey(AppKey)) k.SetValue("Welcomed", 1);
            return true;
        }
    }
}
