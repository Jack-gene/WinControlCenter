using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace WinControlCenter
{
    /// <summary>The flyout itself: shows system state, and applies changes.</summary>
    class Panel
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Margins { public int L, R, T, B; }
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("dwmapi.dll")]
        static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins m);
        [StructLayout(LayoutKind.Sequential)]
        struct AccentPolicy { public int State, Flags; public uint Tint; public int Animation; }
        [StructLayout(LayoutKind.Sequential)]
        struct CompositionData { public int Attribute; public IntPtr Data; public IntPtr Size; }
        [DllImport("user32.dll")]
        static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref CompositionData data);
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hwnd);

        readonly Window win;
        readonly RadioTile wifi, bluetooth;
        readonly ToggleButton night, dark, mute, outputHeader, awake, location, dnd, settings, autoStart;
        readonly Button previous, playPause, next;
        readonly Border cover;
        readonly Slider volume, brightness;
        readonly TextBlock volumeText, brightnessText, mediaTitle, mediaArtist, hotkeyText;
        readonly System.Windows.Controls.Panel outputs;
        readonly FrameworkElement root, soundCard, brightnessCard, mediaCard;
        readonly DispatcherTimer timer;
        IntPtr hwnd;
        bool updating;     // true while code, not the user, changes a control
        bool themeBusy, locationBusy, brightnessBusy, dndBusy, mediaBusy;
        byte[] shownCover;
        int? wantedBrightness;   // latest slider value not sent to the monitor yet
        string shownOutputs;
        bool? shownDark;
        DateTime hiddenAt;

        const int HotkeyMessage = 0x312;
        bool choosingHotkey;

        public Hotkey Hotkey { get; private set; }

        public Panel()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
            using (var reader = new StreamReader(s))
                win = (Window)XamlReader.Parse(Lang.Resolve(reader.ReadToEnd()));
            night = (ToggleButton)win.FindName("Night");
            dark = (ToggleButton)win.FindName("Dark");
            mute = (ToggleButton)win.FindName("Mute");
            volume = (Slider)win.FindName("Volume");
            volumeText = (TextBlock)win.FindName("VolumeText");
            outputHeader = (ToggleButton)win.FindName("OutputHeader");
            outputs = (System.Windows.Controls.Panel)win.FindName("Outputs");
            awake = (ToggleButton)win.FindName("Awake");
            location = (ToggleButton)win.FindName("Location");
            brightness = (Slider)win.FindName("Brightness");
            brightnessText = (TextBlock)win.FindName("BrightnessText");
            brightnessCard = (FrameworkElement)win.FindName("BrightnessCard");
            dnd = (ToggleButton)win.FindName("Dnd");
            previous = (Button)win.FindName("Previous");
            playPause = (Button)win.FindName("PlayPause");
            next = (Button)win.FindName("Next");
            cover = (Border)win.FindName("Cover");
            mediaTitle = (TextBlock)win.FindName("MediaTitle");
            mediaArtist = (TextBlock)win.FindName("MediaArtist");
            mediaCard = (FrameworkElement)win.FindName("MediaCard");
            root = (FrameworkElement)win.FindName("Root");
            soundCard = (FrameworkElement)win.FindName("SoundCard");

            var wifiButton = (ToggleButton)win.FindName("Wifi");
            wifi = new RadioTile(wifiButton, Wifi.Get, Wifi.Set, Check, Lang.T("没有无线网卡", "No Wi-Fi adapter"), Lang.T("未连接", "Not connected"));
            OnUser(wifiButton, wifi.Toggle);
            var bluetoothButton = (ToggleButton)win.FindName("Bluetooth");
            bluetooth = new RadioTile(bluetoothButton, Bluetooth.Get, Bluetooth.Set, Check, Lang.T("没有蓝牙", "No Bluetooth"), Lang.T("已打开", "On"));
            OnUser(bluetoothButton, bluetooth.Toggle);
            OnUser(dark, ToggleDark);
            OnUser(night, delegate
            {
                try { NightLight.Set(night.IsChecked == true); RefreshNight(); }
                catch (Exception e) { RefreshNight(); Sub(night, e.Message); }
            });
            OnUser(mute, delegate { Guard(delegate { Audio.SetMute(mute.IsChecked == true); }); });
            volume.ValueChanged += delegate
            {
                if (updating) return;
                Guard(delegate
                {
                    Audio.SetVolume((int)Math.Round(volume.Value));
                    if (mute.IsChecked == true && volume.Value > 0) Audio.SetMute(false);
                });
            };
            soundCard.MouseWheel += delegate(object s, MouseWheelEventArgs e) { volume.Value += e.Delta > 0 ? 2 : -2; };

            brightness.ValueChanged += delegate
            {
                brightnessText.Text = Math.Round(brightness.Value) + "%";
                if (updating) return;
                wantedBrightness = (int)Math.Round(brightness.Value);
                SendBrightness();
            };
            brightnessCard.MouseWheel += delegate(object s, MouseWheelEventArgs e) { brightness.Value += e.Delta > 0 ? 5 : -5; };
            OnUser(awake, delegate { KeepAwake.Set(awake.IsChecked == true); Check(awake, KeepAwake.On); });
            OnUser(location, ToggleLocation);
            OnUser(dnd, ToggleDnd);
            previous.Click += delegate { SendMedia(MediaCommand.Previous); };
            playPause.Click += delegate { SendMedia(MediaCommand.Toggle); };
            next.Click += delegate { SendMedia(MediaCommand.Next); };
            OnAction("Screenshot", 150, QuickActions.Screenshot);  // let the panel vanish from the picture
            OnAction("Lock", 0, QuickActions.Lock);
            OnAction("ScreenOff", 600, delegate { QuickActions.ScreenOff(hwnd); }); // the hand leaving the mouse would wake it
            RoutedEventHandler expand = delegate
            {
                outputs.Visibility = outputHeader.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            };
            outputHeader.Checked += expand;
            outputHeader.Unchecked += expand;
            settings = (ToggleButton)win.FindName("Settings");
            autoStart = (ToggleButton)win.FindName("AutoStart");
            var settingsBox = (FrameworkElement)win.FindName("SettingsBox");
            RoutedEventHandler showSettings = delegate
            {
                settingsBox.Visibility = settings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
                Check(autoStart, Startup.Get());
            };
            settings.Checked += showSettings;
            settings.Unchecked += showSettings;
            OnUser(autoStart, delegate { Startup.Set(autoStart.IsChecked == true); });
            ((Button)win.FindName("Quit")).Click += delegate { Application.Current.Shutdown(); };
            // Keep the bottom edge in place when the content grows.
            win.SizeChanged += delegate { Place(); };

            win.SourceInitialized += delegate { InitGlass(); };
            win.Deactivated += delegate { Hide(); };
            win.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (choosingHotkey) { e.Handled = true; ChooseHotkey(e); }
                else if (e.Key == Key.Escape) Hide();
            };
            win.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                // Alt+F4 only hides the panel; real exit goes through the tray menu.
                if (!Application.Current.Dispatcher.HasShutdownStarted) { e.Cancel = true; Hide(); }
            };

            // Follow changes made elsewhere (volume keys, Settings...) while open.
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            timer.Tick += delegate { Refresh(); };

            new WindowInteropHelper(win).EnsureHandle(); // the hotkey needs a window before the first Open
            Hotkey = new Hotkey(hwnd);
            hotkeyText = (TextBlock)win.FindName("HotkeyText");
            ShowHotkey();
            ((Button)win.FindName("ChangeHotkey")).Click += delegate
            {
                choosingHotkey = true;
                Hotkey.Suspend();
                hotkeyText.Text = Lang.T("按下新的快捷键，Esc 取消", "Press a new shortcut, Esc to cancel");
            };
        }

        void ShowHotkey()
        {
            hotkeyText.Text = Hotkey + (Hotkey.Works ? Lang.T(" 随时呼出", " opens this panel") : Lang.T(" 被其他程序占用", " is taken by another app"));
        }

        void ChooseHotkey(KeyEventArgs e)
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key;
            if (key == Key.Escape) { StopChoosing(); return; }
            if (!Hotkey.IsUsable(Keyboard.Modifiers, key)) return; // still holding modifiers, or missing one
            bool changed = Hotkey.TryChange(Keyboard.Modifiers, key);
            StopChoosing();
            if (!changed) hotkeyText.Text = Lang.T("已被其他程序占用，请换一个", "Taken by another app, try another");
        }

        void StopChoosing()
        {
            choosingHotkey = false;
            Hotkey.Resume();
            ShowHotkey();
        }

        public void Toggle()
        {
            // Clicking the tray icon deactivates an open panel first; do not reopen it on the same click.
            if (win.IsVisible) Hide();
            else if ((DateTime.UtcNow - hiddenAt).TotalMilliseconds > 300) Open();
        }

        void Place()
        {
            Rect area = SystemParameters.WorkArea;
            win.Left = area.Right - win.ActualWidth - 12;
            win.Top = area.Bottom - win.ActualHeight - 12;
        }

        public void Open()
        {
            outputHeader.IsChecked = false;
            settings.IsChecked = Startup.TakeFirstRun(); // opened once by itself, so people find it
            Refresh();
            ReadBrightness();
            win.Show();
            win.UpdateLayout();
            Place();
            win.Activate();
            SetForegroundWindow(hwnd);

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var time = TimeSpan.FromMilliseconds(220);
            root.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, time));
            root.RenderTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(24, 0, time) { EasingFunction = ease });
            timer.Start();
        }

        void Hide()
        {
            if (!win.IsVisible) return;
            if (choosingHotkey) StopChoosing();
            timer.Stop();
            hiddenAt = DateTime.UtcNow;
            win.Hide();
        }

        // ---- glass -------------------------------------------------------

        void InitGlass()
        {
            hwnd = new WindowInteropHelper(win).Handle;
            var source = HwndSource.FromHwnd(hwnd);
            source.CompositionTarget.BackgroundColor = Colors.Transparent;
            source.AddHook(delegate(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
            {
                if (msg == HotkeyMessage) { handled = true; Toggle(); }
                return IntPtr.Zero;
            });
            var m = new Margins { L = -1, R = -1, T = -1, B = -1 };
            DwmExtendFrameIntoClientArea(hwnd, ref m);
            Dwm(33, 2); // DWMWA_WINDOW_CORNER_PREFERENCE = round
            ApplyColors(Theme.IsDark());
        }

        void Dwm(int attr, int value) { DwmSetWindowAttribute(hwnd, attr, ref value, 4); }

        /// <summary>
        /// Acrylic blur with a tint (AABBGGRR). The documented DWMWA_SYSTEMBACKDROP_TYPE is not used because
        /// it falls back to flat grey depending on activation timing, e.g. when the panel is shown again.
        /// </summary>
        void Acrylic(uint tint)
        {
            var policy = new AccentPolicy { State = 4 /*ACCENT_ENABLE_ACRYLICBLURBEHIND*/, Tint = tint };
            int size = Marshal.SizeOf(policy);
            IntPtr p = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(policy, p, false);
                var data = new CompositionData { Attribute = 19 /*WCA_ACCENT_POLICY*/, Data = p, Size = (IntPtr)size };
                SetWindowCompositionAttribute(hwnd, ref data);
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        void ApplyColors(bool isDark)
        {
            if (hwnd == IntPtr.Zero || shownDark == isDark) return;
            shownDark = isDark;
            Dwm(20, isDark ? 1 : 0); // DWMWA_USE_IMMERSIVE_DARK_MODE
            Acrylic(isDark ? 0x99202020 : 0x80F3F3F3);
            Brush("Text", isDark ? "#FFFFFFFF" : "#E6000000");
            Brush("SubText", isDark ? "#A6FFFFFF" : "#99000000");
            Brush("CardFill", isDark ? "#1FFFFFFF" : "#73FFFFFF");
            Brush("CardHover", isDark ? "#33FFFFFF" : "#A6FFFFFF");
            Brush("CardStroke", isDark ? "#1AFFFFFF" : "#40FFFFFF");
            Brush("DotOff", isDark ? "#33FFFFFF" : "#1F000000");
        }

        void Brush(string key, string color)
        {
            win.Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }

        // ---- state -------------------------------------------------------

        static void Sub(ToggleButton tile, string text) { AutomationProperties.SetHelpText(tile, text); }

        // Checked/Unchecked instead of Click: screen readers toggle through UI Automation, which raises no Click.
        void OnUser(ToggleButton b, Action action)
        {
            RoutedEventHandler h = delegate { if (!updating) action(); };
            b.Checked += h;
            b.Unchecked += h;
        }

        void Check(ToggleButton b, bool on)
        {
            updating = true;
            b.IsChecked = on;
            updating = false;
        }

        void Refresh()
        {
            wifi.Refresh();
            bluetooth.Refresh();
            RefreshNight();
            RefreshSound();
            RefreshDnd();
            RefreshMedia();
            Check(awake, KeepAwake.On);
            if (!locationBusy) Check(location, Location.Get());
            if (!themeBusy)
            {
                bool d = Theme.IsDark();
                Check(dark, d);
                Sub(dark, d ? Lang.T("已打开", "On") : Lang.T("已关闭", "Off"));
                ApplyColors(d);
            }
        }

        async void ToggleDark()
        {
            if (themeBusy) return;
            themeBusy = true;
            bool d = dark.IsChecked == true;
            Sub(dark, d ? Lang.T("已打开", "On") : Lang.T("已关闭", "Off"));
            ApplyColors(d);
            try { await Task.Run(delegate { Theme.SetDark(d); }); }
            catch (Exception e) { Sub(dark, e.Message); }
            finally { themeBusy = false; }
        }

        void RefreshNight()
        {
            bool? on = NightLight.Get();
            night.IsEnabled = on != null;
            Check(night, on == true);
            Sub(night, on == null ? Lang.T("不可用", "Unavailable") : on.Value ? Lang.T("已打开", "On") : Lang.T("已关闭", "Off"));
        }

        void OnAction(string button, int delay, Action action)
        {
            ((Button)win.FindName(button)).Click += async delegate
            {
                Hide();
                await Task.Delay(delay);
                try { action(); }
                catch (System.ComponentModel.Win32Exception e) { MessageBox.Show(e.Message, Lang.T("控制中心", "Control Center")); }
            };
        }

        async void RefreshDnd()
        {
            if (dndBusy) return;
            dndBusy = true;
            try
            {
                bool? on = await Task.Run(new Func<bool?>(DoNotDisturb.Get));
                dnd.IsEnabled = on != null;
                Check(dnd, on == true);
            }
            finally { dndBusy = false; }
        }

        async void ToggleDnd()
        {
            bool on = dnd.IsChecked == true;
            while (dndBusy) await Task.Delay(20);
            dndBusy = true;
            Check(dnd, on); // a refresh in flight may have flipped it back
            try { await Task.Run(delegate { DoNotDisturb.Set(on); }); }
            catch (Exception) { } // the refresh below shows the real state
            finally { dndBusy = false; }
            RefreshDnd();
        }

        async void RefreshMedia()
        {
            if (mediaBusy) return;
            mediaBusy = true;
            MediaInfo m = null;
            try { m = await Task.Run(new Func<MediaInfo>(Media.Get)); }
            catch (Exception) { } // the player may quit at any moment
            finally { mediaBusy = false; }
            mediaCard.Visibility = m == null ? Visibility.Collapsed : Visibility.Visible;
            if (m == null) return;
            mediaTitle.Text = m.Title;
            mediaArtist.Text = m.Artist;
            mediaArtist.Visibility = string.IsNullOrEmpty(m.Artist) ? Visibility.Collapsed : Visibility.Visible;
            playPause.Tag = m.Playing ? "\uE769" : "\uE768";
            playPause.IsEnabled = m.CanToggle;
            previous.IsEnabled = m.CanPrevious;
            next.IsEnabled = m.CanNext;
            if (m.Cover == shownCover) return;
            shownCover = m.Cover;
            cover.Background = CoverBrush(m.Cover);
        }

        async void SendMedia(MediaCommand command)
        {
            while (mediaBusy) await Task.Delay(20);
            mediaBusy = true;
            try { await Task.Run(delegate { Media.Send(command); }); }
            catch (Exception) { }
            finally { mediaBusy = false; }
            RefreshMedia();
        }

        static Brush CoverBrush(byte[] data)
        {
            if (data == null) return null;
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelHeight = 132;
                image.StreamSource = new MemoryStream(data);
                image.EndInit();
                return new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            }
            catch (Exception) { return null; } // the image comes from another program: any decoder error is possible
        }

        async void ToggleLocation()
        {
            if (locationBusy) return;
            locationBusy = true;
            bool on = location.IsChecked == true;
            // Declining the UAC prompt throws; the switch then just goes back to the real state.
            try { await Task.Run(delegate { Location.Set(on); }); }
            catch (Exception) { }
            finally { locationBusy = false; }
            Check(location, Location.Get());
        }

        // Read only when the panel opens: DDC/CI is too slow to poll.
        async void ReadBrightness()
        {
            if (brightnessBusy) return;
            brightnessBusy = true;
            int? percent = null;
            try { percent = await Task.Run(new Func<int?>(Brightness.Get)); }
            catch (Exception) { }
            finally { brightnessBusy = false; }
            if (wantedBrightness != null) { SendBrightness(); return; } // moved meanwhile: the user wins
            brightnessCard.Visibility = percent == null ? Visibility.Collapsed : Visibility.Visible;
            if (percent == null) return;
            updating = true;
            brightness.Value = percent.Value;
            updating = false;
        }

        /// <summary>One write at a time, always the newest value, so dragging does not queue up.</summary>
        async void SendBrightness()
        {
            if (brightnessBusy) return;
            brightnessBusy = true;
            try
            {
                while (wantedBrightness != null)
                {
                    int value = wantedBrightness.Value;
                    wantedBrightness = null;
                    await Task.Run(delegate { Brightness.Set(value); });
                }
            }
            finally { brightnessBusy = false; }
        }

        void ShowOutputs(List<Output> list)
        {
            string signature = string.Join("\n", list.Select(o => o.Id + o.Name + o.IsDefault));
            if (signature == shownOutputs) return;
            shownOutputs = signature;
            var current = list.FirstOrDefault(o => o.IsDefault);
            outputHeader.Content = current == null ? "" : current.Name;
            outputs.Children.Clear();
            foreach (var o in list)
            {
                string id = o.Id;
                var b = new Button { Style = (Style)win.FindResource("OutputItem"), Content = o.Name, Tag = o.IsDefault ? "\uE73E" : "" };
                b.Click += delegate { Guard(delegate { Audio.SetOutput(id); }); };
                outputs.Children.Add(b);
            }
        }

        void Guard(Action change)
        {
            // The playback device can vanish mid-call (unplugged headset); the refresh shows the truth.
            try { change(); } catch (COMException) { }
            RefreshSound();
        }

        void RefreshSound()
        {
            int percent = 0; bool muted = false, ok = false;
            try
            {
                ok = Audio.TryGet(out percent, out muted);
                ShowOutputs(Audio.Outputs());
            }
            catch (COMException) { }
            soundCard.IsEnabled = ok;
            soundCard.Opacity = ok ? 1 : 0.5;
            if (!volume.IsMouseCaptureWithin)
            {
                updating = true;
                volume.Value = percent;
                updating = false;
            }
            Check(mute, muted);
            mute.Tag = muted ? "\uE74F" : percent == 0 ? "\uE992" : percent < 34 ? "\uE993" : percent < 67 ? "\uE994" : "\uE995";
            volumeText.Text = !ok ? Lang.T("没有播放设备", "No playback device") : muted ? Lang.T("静音", "Muted") : percent + "%";
        }
    }
}
