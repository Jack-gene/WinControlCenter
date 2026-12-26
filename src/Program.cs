using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace WinControlCenter
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll")]
        static extern bool AllowSetForegroundWindow(int processId);

        [STAThread]
        static void Main(string[] args)
        {
            int lang = Array.IndexOf(args, "--lang");
            if (lang >= 0 && lang + 1 < args.Length) Lang.Chinese = args[lang + 1] == "zh";
            bool first, quit = Array.IndexOf(args, "--quit") >= 0; // the installer uses this to close us
            using (var quitting = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\WinControlCenter.Quit"))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\WinControlCenter.Show", out first))
            {
                if (quit)
                {
                    if (!first) { quitting.Set(); WaitForOthers(); }
                    return;
                }
                if (!first)
                {
                    // Already running: ask that instance to open its panel, and hand it our right to take the focus.
                    AllowSetForegroundWindow(-1);
                    show.Set();
                    return;
                }

                Startup.Repair();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var panel = new Panel();
                ThreadPool.RegisterWaitForSingleObject(show,
                    delegate { app.Dispatcher.BeginInvoke(new Action(panel.Open)); }, null, -1, false);
                ThreadPool.RegisterWaitForSingleObject(quitting,
                    delegate { app.Dispatcher.BeginInvoke(new Action(app.Shutdown)); }, null, -1, true);

                using (var tray = new Forms.NotifyIcon())
                {
                    tray.Text = Lang.T("控制中心", "Control Center");
                    tray.Icon = DrawIcon();
                    tray.MouseUp += delegate(object s, Forms.MouseEventArgs e)
                    {
                        if (e.Button == Forms.MouseButtons.Left) panel.Toggle();
                    };
                    tray.ContextMenuStrip = BuildMenu(app, panel);
                    tray.Visible = true;
                    if (Array.IndexOf(args, "--tray") < 0)
                        app.Dispatcher.BeginInvoke(new Action(panel.Open), DispatcherPriority.ApplicationIdle);
                    app.Run();
                    tray.Visible = false;
                }
            }
        }

        /// <summary>Until the other copies are gone and their exe can be replaced.</summary>
        static void WaitForOthers()
        {
            using (var me = Process.GetCurrentProcess())
                foreach (var p in Process.GetProcessesByName("WinControlCenter"))
                    using (p)
                        if (p.Id != me.Id && p.SessionId == me.SessionId) p.WaitForExit(5000);
        }

        static Forms.ContextMenuStrip BuildMenu(Application app, Panel panel)
        {
            var menu = new Forms.ContextMenuStrip();
            var open = new Forms.ToolStripMenuItem(Lang.T("打开控制中心", "Open Control Center"), null, delegate { panel.Open(); });
            menu.Items.Add(open);
            var auto = new Forms.ToolStripMenuItem(Lang.T("开机启动", "Start with Windows"));
            auto.Click += delegate { Startup.Set(!auto.Checked); };
            menu.Items.Add(auto);
            menu.Opening += delegate
            {
                auto.Checked = Startup.Get();
                open.ShortcutKeyDisplayString = panel.Hotkey.Works ? panel.Hotkey.ToString() : "";
            };
            menu.Items.Add(Lang.T("退出", "Quit"), null, delegate { app.Shutdown(); });
            return menu;
        }

        /// <summary>Two stacked switches, like the macOS menu bar icon. Blue reads on light and dark taskbars.</summary>
        static Icon DrawIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(bmp))
                using (var pen = new Pen(Color.FromArgb(10, 132, 255), 12) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.DrawLine(pen, 8, 8, 24, 8);
                    g.DrawLine(pen, 8, 24, 24, 24);
                    g.FillEllipse(Brushes.White, 20, 4, 8, 8);
                    g.FillEllipse(Brushes.White, 4, 20, 8, 8);
                }
                IntPtr h = bmp.GetHicon();
                try { using (var i = Icon.FromHandle(h)) return (Icon)i.Clone(); }
                finally { DestroyIcon(h); }
            }
        }
    }
}
