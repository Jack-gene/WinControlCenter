using System;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

namespace WinControlCenter
{
    /// <summary>
    /// Built-in panels through WMI, external monitors through DDC/CI. Both are slow (tens of ms per call),
    /// so call off the UI thread.
    /// </summary>
    static class Brightness
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PhysicalMonitor
        {
            public IntPtr Handle;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        }
        delegate bool MonitorProc(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);

        [DllImport("user32.dll")]
        static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc proc, IntPtr data);
        [DllImport("dxva2.dll")]
        static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out int count);
        [DllImport("dxva2.dll")]
        static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, int count, [Out] PhysicalMonitor[] monitors);
        [DllImport("dxva2.dll")]
        static extern bool DestroyPhysicalMonitors(int count, PhysicalMonitor[] monitors);
        [DllImport("dxva2.dll")]
        static extern bool GetMonitorBrightness(IntPtr monitor, out uint min, out uint current, out uint max);
        [DllImport("dxva2.dll")]
        static extern bool SetMonitorBrightness(IntPtr monitor, uint value);

        static void ForEach(Action<IntPtr> visit)
        {
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr dc, IntPtr rect, IntPtr data)
            {
                int n;
                if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out n) || n == 0) return true;
                var list = new PhysicalMonitor[n];
                if (!GetPhysicalMonitorsFromHMONITOR(m, n, list)) return true;
                try { foreach (var p in list) visit(p.Handle); }
                finally { DestroyPhysicalMonitors(n, list); }
                return true;
            }, IntPtr.Zero);
        }

        static bool Query(IntPtr h, out uint min, out uint current, out uint max)
        {
            // DDC/CI replies get lost now and then; one retry is usually enough.
            for (int i = 0; ; i++)
            {
                if (GetMonitorBrightness(h, out min, out current, out max) && max > min) return true;
                if (i == 1) return false;
                Thread.Sleep(60);
            }
        }

        /// <summary>Visits the built-in panels. A PC without one makes WMI throw "not supported".</summary>
        static void ForEachBuiltIn(string wmiClass, Action<ManagementObject> visit)
        {
            try
            {
                using (var search = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM " + wmiClass + " WHERE Active=TRUE"))
                using (var found = search.Get())
                    foreach (ManagementObject o in found)
                        using (o) visit(o);
            }
            catch (ManagementException) { }
        }

        /// <returns>percent of the built-in panel, else of the first monitor that answers, else null</returns>
        public static int? Get()
        {
            int? result = null;
            ForEachBuiltIn("WmiMonitorBrightness", delegate(ManagementObject o)
            {
                if (result == null) result = Convert.ToInt32(o["CurrentBrightness"]);
            });
            if (result != null) return result;
            ForEach(delegate(IntPtr h)
            {
                uint min, current, max;
                if (result == null && Query(h, out min, out current, out max))
                    result = (int)Math.Round((current - min) * 100.0 / (max - min));
            });
            return result;
        }

        /// <summary>Applies to every screen that supports it.</summary>
        public static void Set(int percent)
        {
            ForEachBuiltIn("WmiMonitorBrightnessMethods", delegate(ManagementObject o)
            {
                o.InvokeMethod("WmiSetBrightness", new object[] { 0u /*seconds*/, (byte)percent });
            });
            ForEach(delegate(IntPtr h)
            {
                uint min, current, max;
                if (Query(h, out min, out current, out max))
                    SetMonitorBrightness(h, min + (uint)Math.Round((max - min) * percent / 100.0));
            });
        }
    }
}
