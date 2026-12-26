using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace WinControlCenter
{
    class Output
    {
        public string Id, Name;
        public bool IsDefault;
    }

    /// <summary>Playback device selection, and master volume of the default playback device (Core Audio).</summary>
    static class Audio
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class MMDeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            void EnumAudioEndpoints(int flow, int stateMask, out IMMDeviceCollection devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            void Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object o);
            void OpenPropertyStore(int access, out IPropertyStore store);
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection
        {
            void GetCount(out int count);
            void Item(int index, out IMMDevice device);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PropertyKey { public Guid Id; public int Pid; }
        [StructLayout(LayoutKind.Sequential)]
        struct PropVariant { public short Type; short r1, r2, r3; public IntPtr Value; IntPtr extra; }
        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PropVariant v);

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            void GetCount_();
            void GetAt_();
            void GetValue(ref PropertyKey key, out PropVariant value);
        }

        // Undocumented, but it is what the Windows sound settings use; there is no public way to change the default device.
        [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
        class PolicyConfigClient { }

        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolicyConfig
        {
            void GetMixFormat_();
            void GetDeviceFormat_();
            void ResetDeviceFormat_();
            void SetDeviceFormat_();
            void GetProcessingPeriod_();
            void SetProcessingPeriod_();
            void GetShareMode_();
            void SetShareMode_();
            void GetPropertyValue_();
            void SetPropertyValue_();
            void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
        }

        // Method order is the vtable order; the trailing-underscore ones are placeholders.
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            void RegisterControlChangeNotify_();
            void UnregisterControlChangeNotify_();
            void GetChannelCount_();
            void SetMasterVolumeLevel_();
            void SetMasterVolumeLevelScalar(float level, IntPtr context);
            void GetMasterVolumeLevel_();
            void GetMasterVolumeLevelScalar(out float level);
            void SetChannelVolumeLevel_();
            void SetChannelVolumeLevelScalar_();
            void GetChannelVolumeLevel_();
            void GetChannelVolumeLevelScalar_();
            void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr context);
            void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        static string Id(IMMDevice device)
        {
            string id;
            device.GetId(out id);
            return id;
        }

        static string Name(IMMDevice device)
        {
            IPropertyStore store;
            device.OpenPropertyStore(0, out store);
            var key = new PropertyKey { Id = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Pid = 14 }; // friendly name
            PropVariant v;
            store.GetValue(ref key, out v);
            try { return v.Type == 31 /*VT_LPWSTR*/ ? Marshal.PtrToStringUni(v.Value) : Lang.T("未知设备", "Unknown device"); }
            finally { PropVariantClear(ref v); }
        }

        /// <summary>Active playback devices, the default one flagged.</summary>
        public static List<Output> Outputs()
        {
            var result = new List<Output>();
            var e = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            IMMDevice device;
            string current = e.GetDefaultAudioEndpoint(0, 1, out device) == 0 ? Id(device) : null;
            IMMDeviceCollection all;
            e.EnumAudioEndpoints(0, 1 /*active*/, out all);
            int count;
            all.GetCount(out count);
            for (int i = 0; i < count; i++)
            {
                all.Item(i, out device);
                string id = Id(device);
                result.Add(new Output { Id = id, Name = Name(device), IsDefault = id == current });
            }
            return result;
        }

        public static void SetOutput(string id)
        {
            var policy = (IPolicyConfig)new PolicyConfigClient();
            for (int role = 0; role < 3; role++) policy.SetDefaultEndpoint(id, role); // console, multimedia, calls
        }

        // Looked up on every call so switching the default device just works.
        static IAudioEndpointVolume Endpoint()
        {
            IMMDevice device;
            var e = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            if (e.GetDefaultAudioEndpoint(0, 1, out device) != 0) return null;
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            object o;
            device.Activate(ref iid, 23, IntPtr.Zero, out o);
            return (IAudioEndpointVolume)o;
        }

        /// <returns>false when there is no playback device</returns>
        public static bool TryGet(out int percent, out bool muted)
        {
            percent = 0; muted = false;
            var v = Endpoint();
            if (v == null) return false;
            float level;
            v.GetMasterVolumeLevelScalar(out level);
            v.GetMute(out muted);
            percent = (int)Math.Round(level * 100);
            return true;
        }

        public static void SetVolume(int percent)
        {
            var v = Endpoint();
            if (v != null) v.SetMasterVolumeLevelScalar(percent / 100f, IntPtr.Zero);
        }

        public static void SetMute(bool mute)
        {
            var v = Endpoint();
            if (v != null) v.SetMute(mute, IntPtr.Zero);
        }
    }
}
