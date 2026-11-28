using System;
using System.IO;
using Microsoft.Win32;

namespace MooMint
{
    internal static class StartupRegistrationTests
    {
        internal static void Run()
        {
            string testKey = @"Software\MooMint.Tests." + Guid.NewGuid().ToString("N");
            string exe = Path.Combine(Path.GetTempPath(), "实习 工具", "MooMint.exe");
            var startup = new StartupRegistration(exe, testKey);
            try
            {
                Check(startup.ReadEnabled() == false, "fresh installation defaults to off");
                using (var missing = Registry.CurrentUser.OpenSubKey(testKey))
                    Check(missing == null, "reading the default creates no entry");
                startup.ChangeAndSave(true, delegate {});
                using (var key = Registry.CurrentUser.OpenSubKey(testKey, true))
                {
                    Check((string)key.GetValue("MooMint") == "\"" + exe + "\"", "quoted startup path");
                    Check(new StartupRegistration(exe, testKey).ReadEnabled() == true, "enabled after reopening");
                    try { startup.ChangeAndSave(false, delegate { throw new IOException("Disk full"); }); }
                    catch (IOException) {}
                    Check(startup.ReadEnabled() == true, "failed settings save restores startup");
                    startup.ChangeAndSave(false, delegate {});
                    Check(key.GetValue("MooMint") == null, "switching off removes the entry");
                    string other = @"%TEMP%\Other\MooMint.exe";
                    key.SetValue("MooMint", other, RegistryValueKind.ExpandString);
                    startup.ChangeAndSave(false, delegate {});
                    try { startup.ChangeAndSave(true, delegate { throw new IOException("Disk full"); }); }
                    catch (IOException) {}
                    Check((string)key.GetValue("MooMint", null, RegistryValueOptions.DoNotExpandEnvironmentNames) == other
                        && key.GetValueKind("MooMint") == RegistryValueKind.ExpandString, "another copy's entry survives");
                }
            }
            finally { Registry.CurrentUser.DeleteSubKey(testKey, false); }
        }

        private static void Check(bool passed, string scenario)
        {
            if (!passed) throw new InvalidOperationException("Startup test failed: " + scenario);
        }
    }
}
