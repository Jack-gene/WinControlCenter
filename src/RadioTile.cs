using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace WinControlCenter
{
    class RadioInfo
    {
        public bool Present, On, Connected;
        public string Name; // connected network or device(s), when known
    }

    /// <summary>Binds a tile to a wireless radio, doing the slow system calls off the UI thread.</summary>
    class RadioTile
    {
        readonly ToggleButton tile;
        readonly Func<RadioInfo> get;
        readonly Action<bool> set;
        readonly Action<ToggleButton, bool> check;
        readonly string missingText, idleText;
        bool busy;

        /// <param name="check">sets the tile's state without triggering <see cref="Toggle"/></param>
        public RadioTile(ToggleButton tile, Func<RadioInfo> get, Action<bool> set, Action<ToggleButton, bool> check,
            string missingText, string idleText)
        {
            this.tile = tile; this.get = get; this.set = set; this.check = check;
            this.missingText = missingText; this.idleText = idleText;
        }

        void Sub(string text) { AutomationProperties.SetHelpText(tile, text); }

        void Show(RadioInfo s)
        {
            tile.IsEnabled = s.Present;
            check(tile, s.On);
            Sub(!s.Present ? missingText : !s.On ? Lang.T("已关闭", "Off")
                : !s.Connected ? idleText : string.IsNullOrEmpty(s.Name) ? Lang.T("已连接", "Connected") : s.Name);
        }

        public async void Refresh()
        {
            if (busy) return;
            busy = true;
            try { Show(await Task.Run(get)); }
            catch (Exception) { Sub(Lang.T("无法读取状态", "Cannot read state")); } // retried on the next refresh
            finally { busy = false; }
        }

        /// <summary>Applies the state the user just gave the tile.</summary>
        public async void Toggle()
        {
            bool on = tile.IsChecked == true;
            while (busy) await Task.Delay(20); // let a running refresh finish
            busy = true;
            check(tile, on); // that refresh may have flipped it back
            Sub(on ? Lang.T("正在打开…", "Turning on…") : Lang.T("正在关闭…", "Turning off…"));
            string error = null;
            try
            {
                Show(await Task.Run(delegate
                {
                    set(on);
                    RadioInfo s = get();
                    // The driver takes a moment to report the new state.
                    for (int i = 0; i < 20 && s.On != on; i++) { Thread.Sleep(100); s = get(); }
                    return s;
                }));
            }
            catch (Exception e) { error = e.Message; }
            if (error != null)
            {
                check(tile, !on);
                Sub(error);
                await Task.Delay(3000); // keep the message readable before refreshes resume
            }
            busy = false;
        }
    }
}
