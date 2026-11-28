using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Markup;

[assembly: AssemblyTitle("MooMint")]
[assembly: AssemblyProduct("MooMint")]
[assembly: AssemblyDescription("实习薪资桌面展示器")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace MooMint
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool first;
            using (var single = new Mutex(true, @"Local\MooMint.Desktop.Instance", out first))
            using (var reveal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\MooMint.Desktop.Reveal"))
            {
                if (!first)
                {
                    reveal.Set();
                    return;
                }
                try
                {
                    FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
                        new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("zh-CN")));
                    var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                    var store = new SettingsStore();
                    Settings settings = store.Load();
                    // Persist the first launch date even if the user never opens Preferences.
                    if (!File.Exists(store.FilePath)) store.Save(settings);
                    var dashboard = new Dashboard(settings, store);
                    var registered = ThreadPool.RegisterWaitForSingleObject(reveal, delegate
                    {
                        if (!app.Dispatcher.HasShutdownStarted)
                            app.Dispatcher.BeginInvoke(new Action(dashboard.Reveal));
                    }, null, Timeout.Infinite, false);
                    try { app.Run(dashboard); }
                    finally { registered.Unregister(null); }
                }
                catch (Exception error)
                {
                    MessageBox.Show("启动 MooMint 时遇到问题。\n" + error.GetBaseException().Message,
                        "MooMint", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally { single.ReleaseMutex(); }
            }
        }
    }
}
