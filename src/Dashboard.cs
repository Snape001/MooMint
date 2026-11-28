using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MooMint
{
    internal sealed class Dashboard : Window
    {
        private static readonly CultureInfo Chinese = CultureInfo.GetCultureInfo("zh-CN");
        private static readonly CultureInfo Digits = CultureInfo.InvariantCulture;
        private readonly Grid layout;
        private readonly FrameworkElement panel;
        private readonly FlipAmount todayAmount, monthAmount;
        private readonly TextBlock statusLabel, percentLabel, workdaysLabel;
        private readonly Border track, progress;
        private readonly Ellipse statusDot;
        private readonly SettingsStore store;
        private readonly DispatcherTimer timer;
        private readonly DesktopHost desktop;
        private readonly System.Drawing.Icon trayIcon;
        private Settings settings;
        private DateTime displayedDate;
        private PayrollStatus? visibleStatus;
        private Preferences preferences;

        internal Dashboard(Settings initial, SettingsStore store)
        {
            this.settings = initial;
            this.store = store;
            Title = "MooMint · 实习薪资";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            using (Stream stream = Asset("Dashboard.xaml"))
                layout = (Grid)XamlReader.Load(stream);
            Content = new Viewbox { Child = layout, StretchDirection = StretchDirection.DownOnly };
            panel = Part<FrameworkElement>("Panel");
            var dock = Part<FrameworkElement>("Dock");
            todayAmount = AttachAmount("TodayAmount");
            monthAmount = AttachAmount("MonthAmount");
            statusLabel = Part<TextBlock>("StatusLabel");
            percentLabel = Part<TextBlock>("PercentLabel");
            workdaysLabel = Part<TextBlock>("WorkdaysLabel");
            track = Part<Border>("Track");
            progress = Part<Border>("Progress");
            statusDot = Part<Ellipse>("StatusDot");

            var calf = ReadImage("mint-calf.png", 400);
            Part<Image>("Calf").Source = calf;
            Part<Image>("DockCalf").Source = calf;
            using (Stream stream = Asset("MooMint.ico"))
            {
                var frames = new IconBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
                Icon = frames[frames.Count - 1];
                Part<Image>("Brand").Source = Icon;
            }
            using (Stream stream = Asset("tray-calf.ico"))
            using (var source = new System.Drawing.Icon(stream, System.Windows.Forms.SystemInformation.SmallIconSize))
                trayIcon = (System.Drawing.Icon)source.Clone();

            desktop = new DesktopHost(this, dock, panel, Edit, Tooltip, trayIcon);
            Part<Button>("OpenPreferences").Click += delegate { Edit(); };
            Part<Button>("Tuck").Click += delegate { desktop.Collapse(); };
            dock.MouseLeftButtonUp += delegate { desktop.ShowPanel(); };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { desktop.Collapse(); e.Handled = true; }
            };
            timer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
            timer.Interval = TimeSpan.FromMilliseconds(250);
            timer.Tick += delegate { Refresh(DateTime.Now); };
            panel.IsVisibleChanged += delegate
            {
                if (panel.IsVisible)
                {
                    Refresh(DateTime.Now);
                    timer.Start();
                    if (SystemParameters.ClientAreaAnimation)
                        panel.BeginAnimation(OpacityProperty, Fade(.75, 1, 150));
                }
                else
                {
                    timer.Stop();
                    statusDot.BeginAnimation(OpacityProperty, null);
                    visibleStatus = null;
                }
            };
            track.SizeChanged += delegate { Refresh(DateTime.Now); };
            Closed += delegate { timer.Stop(); desktop.Dispose(); trayIcon.Dispose(); };
            Refresh(DateTime.Now);
        }

        internal void Reveal()
        {
            if (preferences != null)
                preferences.Activate();
            else
                desktop.ShowPanel();
        }

        private static Stream Asset(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream("MooMint." + name);
        }

        private static BitmapImage ReadImage(string name, int pixels)
        {
            using (var stream = Asset(name))
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = pixels;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }

        private T Part<T>(string name) where T : FrameworkElement
        {
            return (T)layout.FindName(name);
        }

        private void Edit()
        {
            if (preferences != null)
            {
                preferences.Activate();
                return;
            }
            desktop.ShowPanel();
            desktop.SetSettingsOpen(true);
            try
            {
                var startup = new StartupRegistration(typeof(Dashboard).Assembly.Location);
                bool? initialStartup = startup.ReadEnabled();
                preferences = new Preferences(this, settings, initialStartup, delegate(Settings next, bool enableStartup)
                {
                    if (initialStartup.HasValue && initialStartup.Value != enableStartup)
                        startup.ChangeAndSave(enableStartup, delegate { store.Save(next); });
                    else
                        store.Save(next);
                    settings = next;
                    displayedDate = DateTime.MinValue;
                    Refresh(DateTime.Now);
                });
                preferences.ShowDialog();
            }
            finally
            {
                preferences = null;
                desktop.SetSettingsOpen(false);
            }
        }

        private string Tooltip()
        {
            var pay = Payroll.Calculate(settings, DateTime.Now);
            return String.Format(Chinese, "MooMint\n今日 ¥{0:N2}  ·  本月 ¥{1:N2}", pay.TodayEarned, pay.MonthEarned);
        }

        private FlipAmount AttachAmount(string name)
        {
            var slot = Part<ContentControl>(name);
            var amount = new FlipAmount
            {
                FontFamily = slot.FontFamily,
                FontSize = slot.FontSize,
                FontWeight = slot.FontWeight,
                Foreground = slot.Foreground
            };
            slot.Content = amount;
            return amount;
        }

        private void Refresh(DateTime now)
        {
            var pay = Payroll.Calculate(settings, now);
            bool animate = displayedDate == now.Date && panel.IsVisible &&
                (visibleStatus == PayrollStatus.Working || visibleStatus == PayrollStatus.LunchBreak);
            todayAmount.SetValueText(pay.TodayEarned.ToString("N2", Digits), animate);
            monthAmount.SetValueText(pay.MonthEarned.ToString("N2", Digits), animate);
            percentLabel.Text = (pay.TodayProgress * 100).ToString("0.#", Digits) + "%";
            progress.Width = track.ActualWidth * (double)pay.TodayProgress;
            if (displayedDate != now.Date || visibleStatus != pay.Status)
            {
                workdaysLabel.Text = String.Format(Chinese, "已计薪 {0} 天", pay.CountedDays);
                SetStatus(pay.Status);
                displayedDate = now.Date;
            }
        }

        private static DoubleAnimation Fade(double from, double to, int milliseconds)
        {
            return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds)) { FillBehavior = FillBehavior.Stop };
        }

        private void SetStatus(PayrollStatus status)
        {
            visibleStatus = status;
            switch (status)
            {
                case PayrollStatus.BeforeStartDate:
                    statusLabel.Text = "待入职"; break;
                case PayrollStatus.DayOff:
                    statusLabel.Text = "休息日"; break;
                case PayrollStatus.BeforeWork:
                    statusLabel.Text = "待开工"; break;
                case PayrollStatus.LunchBreak:
                    statusLabel.Text = "午休中"; break;
                case PayrollStatus.Finished:
                    statusLabel.Text = "已下班"; break;
                default:
                    statusLabel.Text = "计薪中"; break;
            }
            statusDot.BeginAnimation(OpacityProperty, null);
            if (status == PayrollStatus.Working && panel.IsVisible && SystemParameters.ClientAreaAnimation)
            {
                var pulse = new DoubleAnimation(.45, 1, TimeSpan.FromMilliseconds(1100))
                    { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
                statusDot.BeginAnimation(OpacityProperty, pulse);
            }
        }
    }
}
