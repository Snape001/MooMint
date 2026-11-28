using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Icon = System.Drawing.Icon;
using SystemIcons = System.Drawing.SystemIcons;

namespace MooMint
{
    internal sealed class DesktopHost : IDisposable
    {
        private static readonly TimeSpan FirstHold = TimeSpan.FromSeconds(8);
        private static readonly TimeSpan TrayHold = TimeSpan.FromSeconds(6);
        private static readonly TimeSpan ExpandDelay = TimeSpan.FromMilliseconds(170);
        private static readonly TimeSpan CollapseDelay = TimeSpan.FromMilliseconds(420);
        private static readonly TimeSpan TooltipRefreshDelay = TimeSpan.FromMilliseconds(300);

        private const double WorkAreaInset = 14;
        private const int SettingChange = 0x001A;
        private const int DisplayChange = 0x007E;
        private const int DeviceChange = 0x0219;
        private const int DpiChanged = 0x02E0;
        private const uint MonitorDefaultToNearest = 2;
        private const uint NoSize = 0x0001;
        private const uint NoZOrder = 0x0004;
        private const uint NoActivate = 0x0010;

        private readonly Window main;
        private readonly FrameworkElement dock;
        private readonly FrameworkElement panel;
        private readonly Func<string> balanceTooltip;
        private readonly Size dockSize;
        private readonly Size panelSize;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly DispatcherTimer transitionTimer;
        private readonly Forms.ContextMenuStrip trayMenu;
        private readonly Forms.NotifyIcon trayIcon;

        private HwndSource source;
        private IntPtr handle;
        private IntPtr monitor;
        private TimeSpan holdUntil;
        private TimeSpan nextTooltipRefresh;
        private bool expanded;
        private bool loaded;
        private bool settingsOpen;
        private bool trayMenuOpen;
        private bool waitForMouseLeave;
        private bool positionScheduled;
        private bool disposed;

        public DesktopHost(Window main, FrameworkElement dock, FrameworkElement panel,
            Action openSettings, Func<string> balanceTooltip, Icon icon)
        {
            this.main = main;
            this.dock = dock;
            this.panel = panel;
            this.balanceTooltip = balanceTooltip;
            dockSize = new Size(DimensionOrDefault(dock.Width, 54), DimensionOrDefault(dock.Height, 96));
            panelSize = new Size(DimensionOrDefault(panel.Width, 410), DimensionOrDefault(panel.Height, 548));

            transitionTimer = new DispatcherTimer(DispatcherPriority.Background, main.Dispatcher);
            transitionTimer.Tick += TransitionTick;

            main.ShowInTaskbar = false;
            main.ShowActivated = false;
            main.Topmost = true;
            main.SizeToContent = SizeToContent.Manual;
            main.WindowStartupLocation = WindowStartupLocation.Manual;
            main.SourceInitialized += MainSourceInitialized;
            main.Loaded += MainLoaded;
            main.Closed += MainClosed;
            main.MouseEnter += MainMouseEnter;
            main.MouseLeave += MainMouseLeave;
            main.SizeChanged += MainSizeChanged;

            trayMenu = new TrayMenu(OpenFromTray, openSettings, Exit);
            trayMenu.Opening += TrayMenuOpening;
            trayMenu.Closed += TrayMenuClosed;
            trayIcon = new Forms.NotifyIcon
            {
                Icon = icon ?? SystemIcons.Application,
                ContextMenuStrip = trayMenu
            };
            trayIcon.MouseClick += TrayMouseClick;
            trayIcon.MouseMove += TrayMouseMove;
            RefreshTooltip();
            trayIcon.Visible = true;

            monitor = MonitorAtPointer();
            SetExpanded(true);
            if (new WindowInteropHelper(main).Handle != IntPtr.Zero)
                MainSourceInitialized(main, EventArgs.Empty);
            if (main.IsLoaded)
                MainLoaded(main, new RoutedEventArgs());
        }

        public void ShowPanel()
        {
            if (disposed)
                return;

            holdUntil = clock.Elapsed + TrayHold;
            waitForMouseLeave = false;
            SetExpanded(true);
            if (!main.IsVisible)
            {
                main.Show();
                UpdateTransition();
            }
        }

        public void Collapse()
        {
            if (disposed || settingsOpen || trayMenuOpen)
                return;

            holdUntil = TimeSpan.Zero;
            waitForMouseLeave = main.IsMouseOver;
            SetExpanded(false);
        }

        public void SetSettingsOpen(bool isOpen)
        {
            if (disposed || settingsOpen == isOpen)
                return;

            settingsOpen = isOpen;
            UpdateTransition();
            if (!isOpen)
                RefreshTooltip();
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            transitionTimer.Stop();
            transitionTimer.Tick -= TransitionTick;
            main.SourceInitialized -= MainSourceInitialized;
            main.Loaded -= MainLoaded;
            main.Closed -= MainClosed;
            main.MouseEnter -= MainMouseEnter;
            main.MouseLeave -= MainMouseLeave;
            main.SizeChanged -= MainSizeChanged;

            if (source != null && !source.IsDisposed)
                source.RemoveHook(WindowMessage);

            trayIcon.Visible = false;
            trayIcon.Dispose();
            trayMenu.Dispose();
        }

        private void MainSourceInitialized(object sender, EventArgs args)
        {
            if (handle != IntPtr.Zero)
                return;

            handle = new WindowInteropHelper(main).Handle;
            source = HwndSource.FromHwnd(handle);
            if (source != null)
                source.AddHook(WindowMessage);
            PositionWindow();
            SchedulePosition();
        }

        private void MainLoaded(object sender, RoutedEventArgs args)
        {
            if (loaded)
                return;

            loaded = true;
            if (expanded)
                holdUntil = clock.Elapsed + FirstHold;
            PositionWindow();
            UpdateTransition();
        }

        private void MainClosed(object sender, EventArgs args)
        {
            Dispose();
        }

        private void MainMouseEnter(object sender, System.Windows.Input.MouseEventArgs args)
        {
            UpdateTransition();
        }

        private void MainMouseLeave(object sender, System.Windows.Input.MouseEventArgs args)
        {
            waitForMouseLeave = false;
            UpdateTransition();
        }

        private void MainSizeChanged(object sender, SizeChangedEventArgs args)
        {
            SchedulePosition();
        }

        private void SetExpanded(bool value)
        {
            expanded = value;
            dock.Visibility = expanded ? Visibility.Collapsed : Visibility.Visible;
            panel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;

            if (handle == IntPtr.Zero)
            {
                Size preferred = expanded ? panelSize : dockSize;
                SetSize(preferred.Width, preferred.Height);
            }
            else
            {
                PositionWindow();
                SchedulePosition();
            }

            UpdateTransition();
        }

        private void UpdateTransition()
        {
            transitionTimer.Stop();
            if (disposed || !loaded || !main.IsVisible || settingsOpen || trayMenuOpen)
                return;

            if (expanded && !main.IsMouseOver)
            {
                TimeSpan remaining = holdUntil - clock.Elapsed;
                StartTransition(remaining > CollapseDelay ? remaining : CollapseDelay);
            }
            else if (!expanded && main.IsMouseOver && !waitForMouseLeave)
            {
                StartTransition(ExpandDelay);
            }
        }

        private void StartTransition(TimeSpan delay)
        {
            transitionTimer.Interval = delay;
            transitionTimer.Start();
        }

        private void TransitionTick(object sender, EventArgs args)
        {
            transitionTimer.Stop();
            if (disposed || !main.IsVisible || settingsOpen || trayMenuOpen)
                return;

            if (expanded && !main.IsMouseOver)
            {
                TimeSpan remaining = holdUntil - clock.Elapsed;
                if (remaining > TimeSpan.Zero)
                    StartTransition(remaining);
                else
                    SetExpanded(false);
            }
            else if (!expanded && main.IsMouseOver && !waitForMouseLeave)
            {
                SetExpanded(true);
            }
        }

        private void TrayMouseClick(object sender, Forms.MouseEventArgs args)
        {
            if (args.Button == Forms.MouseButtons.Left)
                OpenFromTray();
        }

        private void TrayMouseMove(object sender, Forms.MouseEventArgs args)
        {
            if (!disposed && clock.Elapsed >= nextTooltipRefresh)
                RefreshTooltip();
        }

        private void TrayMenuOpening(object sender, CancelEventArgs args)
        {
            trayMenuOpen = true;
            UpdateTransition();
            RefreshTooltip();
        }

        private void TrayMenuClosed(object sender, Forms.ToolStripDropDownClosedEventArgs args)
        {
            trayMenuOpen = false;
            UpdateTransition();
        }

        private void OpenFromTray()
        {
            IntPtr pointerMonitor = MonitorAtPointer();
            if (pointerMonitor != IntPtr.Zero)
                monitor = pointerMonitor;
            ShowPanel();
        }

        private void RefreshTooltip()
        {
            nextTooltipRefresh = clock.Elapsed + TooltipRefreshDelay;
            string label = balanceTooltip();
            if (String.IsNullOrWhiteSpace(label))
                label = "MooMint";
            if (label.Length > 63)
            {
                int maximum = Char.IsHighSurrogate(label[62]) ? 62 : 63;
                label = label.Substring(0, maximum);
            }
            if (trayIcon.Text != label)
                trayIcon.Text = label;
        }

        private void Exit()
        {
            if (Application.Current != null)
                Application.Current.Shutdown();
            else
                main.Close();
        }

        private IntPtr WindowMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == SettingChange || message == DisplayChange || message == DeviceChange || message == DpiChanged)
                SchedulePosition();
            return IntPtr.Zero;
        }

        private void SchedulePosition()
        {
            if (disposed || handle == IntPtr.Zero || positionScheduled)
                return;

            positionScheduled = true;
            main.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                positionScheduled = false;
                if (!disposed)
                    PositionWindow();
            }));
        }

        private void PositionWindow()
        {
            MonitorInfo info;
            if (!TryGetMonitor(monitor, out info))
            {
                monitor = MonitorFromWindow(handle, MonitorDefaultToNearest);
                if (!TryGetMonitor(monitor, out info))
                    return;
            }

            Matrix scale = Matrix.Identity;
            if (source != null && source.CompositionTarget != null)
                scale = source.CompositionTarget.TransformToDevice;

            int insetX = (int)Math.Round(WorkAreaInset * scale.M11);
            int insetY = (int)Math.Round(WorkAreaInset * scale.M22);
            NativeRect work = info.WorkArea;
            double availableWidth = Math.Max(1, (work.Right - work.Left - 2 * insetX) / scale.M11);
            double availableHeight = Math.Max(1, (work.Bottom - work.Top - 2 * insetY) / scale.M22);
            Size preferred = expanded ? panelSize : dockSize;
            double fit = Math.Min(1, Math.Min(availableWidth / preferred.Width, availableHeight / preferred.Height));
            SetSize(preferred.Width * fit, preferred.Height * fit);

            NativeRect current;
            if (!GetWindowRect(handle, out current))
                return;

            int x = Math.Max(work.Left, work.Right - insetX - (current.Right - current.Left));
            int y = Math.Max(work.Top, work.Bottom - insetY - (current.Bottom - current.Top));
            if (current.Left != x || current.Top != y)
                SetWindowPos(handle, IntPtr.Zero, x, y, 0, 0, NoSize | NoZOrder | NoActivate);
        }

        private void SetSize(double width, double height)
        {
            if (main.Width != width)
                main.Width = width;
            if (main.Height != height)
                main.Height = height;
        }

        private static double DimensionOrDefault(double value, double fallback)
        {
            return value > 0 && !Double.IsInfinity(value) ? value : fallback;
        }

        private static IntPtr MonitorAtPointer()
        {
            NativePoint point;
            return GetCursorPos(out point) ? MonitorFromPoint(point, MonitorDefaultToNearest) : IntPtr.Zero;
        }

        private static bool TryGetMonitor(IntPtr candidate, out MonitorInfo info)
        {
            info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            return candidate != IntPtr.Zero && GetMonitorInfo(candidate, ref info);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect FullArea;
            public NativeRect WorkArea;
            public uint Flags;
        }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out NativePoint point);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitorHandle, ref MonitorInfo monitorInfo);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y,
            int width, int height, uint flags);
    }
}
