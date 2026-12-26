using System;
using System.Linq;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;

namespace WinControlCenter
{
    /// <summary>Bluetooth radio switch (WinRT). Call off the UI thread: these block.</summary>
    static class Bluetooth
    {
        static Radio Find()
        {
            return WinRt.Wait(Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == RadioKind.Bluetooth);
        }

        public static RadioInfo Get()
        {
            Radio radio = Find();
            var s = new RadioInfo { Present = radio != null, On = radio != null && radio.State == RadioState.On };
            if (!s.On) return s;
            var classic = WinRt.Wait(DeviceInformation.FindAllAsync(BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected)));
            var le = WinRt.Wait(DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected)));
            // Dual-mode devices show up in both lists.
            string[] names = classic.Concat(le).Select(d => d.Name.Trim()).Where(n => n != "").Distinct().ToArray();
            s.Connected = classic.Count + le.Count > 0;
            s.Name = string.Join(Lang.T("、", ", "), names);
            return s;
        }

        public static void Set(bool on)
        {
            Radio radio = Find();
            if (radio == null) throw new InvalidOperationException(Lang.T("没有蓝牙", "No Bluetooth"));
            if (WinRt.Wait(radio.SetStateAsync(on ? RadioState.On : RadioState.Off)) != RadioAccessStatus.Allowed)
                throw new InvalidOperationException(Lang.T("系统不允许更改", "Windows refused the change"));
        }
    }
}
