using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WinControlCenter
{
    /// <summary>Software radio switch through wlanapi. Needs no admin rights, unlike disabling the adapter.</summary>
    static class Wifi
    {
        const int OpRadioState = 4, OpCurrentConnection = 7;
        const int RadioOn = 1, RadioOff = 2;
        const int InterfaceInfoSize = 532; // GUID + WCHAR[256] + state

        [DllImport("wlanapi.dll")]
        static extern int WlanOpenHandle(int version, IntPtr reserved, out int negotiated, out IntPtr handle);
        [DllImport("wlanapi.dll")]
        static extern int WlanCloseHandle(IntPtr handle, IntPtr reserved);
        [DllImport("wlanapi.dll")]
        static extern int WlanEnumInterfaces(IntPtr handle, IntPtr reserved, out IntPtr list);
        [DllImport("wlanapi.dll")]
        static extern int WlanQueryInterface(IntPtr handle, ref Guid itf, int op, IntPtr reserved, out int size, out IntPtr data, IntPtr type);
        [DllImport("wlanapi.dll")]
        static extern int WlanSetInterface(IntPtr handle, ref Guid itf, int op, int size, int[] data, IntPtr reserved);
        [DllImport("wlanapi.dll")]
        static extern void WlanFreeMemory(IntPtr p);

        delegate void Visitor(IntPtr handle, Guid itf, int state);

        static void ForEach(Visitor visit)
        {
            int negotiated; IntPtr handle, list;
            // Fails when the WLAN service is missing or stopped: treated as "no Wi-Fi".
            if (WlanOpenHandle(2, IntPtr.Zero, out negotiated, out handle) != 0) return;
            try
            {
                if (WlanEnumInterfaces(handle, IntPtr.Zero, out list) != 0) return;
                try
                {
                    int count = Marshal.ReadInt32(list);
                    for (int i = 0; i < count; i++)
                    {
                        IntPtr p = IntPtr.Add(list, 8 + i * InterfaceInfoSize);
                        var id = (Guid)Marshal.PtrToStructure(p, typeof(Guid));
                        visit(handle, id, Marshal.ReadInt32(p, 528));
                    }
                }
                finally { WlanFreeMemory(list); }
            }
            finally { WlanCloseHandle(handle, IntPtr.Zero); }
        }

        /// <summary>Returns {phyIndex, software, hardware} triples, or null.</summary>
        static int[] QueryRadios(IntPtr handle, Guid itf)
        {
            int size; IntPtr data;
            if (WlanQueryInterface(handle, ref itf, OpRadioState, IntPtr.Zero, out size, out data, IntPtr.Zero) != 0) return null;
            try
            {
                var phys = new int[Marshal.ReadInt32(data) * 3];
                Marshal.Copy(IntPtr.Add(data, 4), phys, 0, phys.Length);
                return phys;
            }
            finally { WlanFreeMemory(data); }
        }

        public static RadioInfo Get()
        {
            var s = new RadioInfo();
            ForEach(delegate(IntPtr handle, Guid itf, int state)
            {
                s.Present = true;
                int[] phys = QueryRadios(handle, itf);
                for (int i = 0; phys != null && i < phys.Length; i += 3)
                    if (phys[i + 1] == RadioOn && phys[i + 2] == RadioOn) s.On = true;
                if (state != 1) return;
                s.Connected = true;
                int size; IntPtr data;
                // Windows 11 denies this one when location access is off; the name is then simply not shown.
                if (WlanQueryInterface(handle, ref itf, OpCurrentConnection, IntPtr.Zero, out size, out data, IntPtr.Zero) != 0) return;
                s.Name = Marshal.PtrToStringUni(IntPtr.Add(data, 8));
                WlanFreeMemory(data);
            });
            return s;
        }

        public static void Set(bool on)
        {
            int error = 0;
            ForEach(delegate(IntPtr handle, Guid itf, int state)
            {
                int[] phys = QueryRadios(handle, itf);
                for (int i = 0; phys != null && i < phys.Length; i += 3)
                {
                    var req = new[] { phys[i], on ? RadioOn : RadioOff, 0 };
                    int r = WlanSetInterface(handle, ref itf, OpRadioState, 12, req, IntPtr.Zero);
                    if (r != 0) error = r;
                }
            });
            if (error != 0) throw new Win32Exception(error);
        }
    }
}
