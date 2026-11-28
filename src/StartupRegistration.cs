using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace MooMint
{
    internal sealed class StartupRegistration
    {
        private const string ValueName = "MooMint";
        private readonly string keyPath;
        private readonly string command;

        internal StartupRegistration(string executable, string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Run")
        {
            this.keyPath = keyPath;
            command = "\"" + Path.GetFullPath(executable) + "\"";
        }

        internal bool? ReadEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(keyPath))
                    return key != null && IsOwnCommand(key.GetValue(ValueName) as string);
            }
            catch (UnauthorizedAccessException) { return null; }
            catch (SecurityException) { return null; }
            catch (IOException) { return null; }
        }

        private bool IsOwnCommand(string value)
        {
            return String.Equals(value, command, StringComparison.OrdinalIgnoreCase)
                || String.Equals(value, command.Trim('"'), StringComparison.OrdinalIgnoreCase);
        }

        internal void ChangeAndSave(bool enabled, Action saveSettings)
        {
            using (var key = enabled ? Registry.CurrentUser.CreateSubKey(keyPath) : Registry.CurrentUser.OpenSubKey(keyPath, true))
            {
                var previous = key == null ? null : key.GetValue(ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (key == null || enabled == IsOwnCommand(previous as string))
                {
                    saveSettings();
                    return;
                }
                var kind = previous == null ? RegistryValueKind.None : key.GetValueKind(ValueName);
                if (enabled) key.SetValue(ValueName, command, RegistryValueKind.String);
                else key.DeleteValue(ValueName, false);
                try { saveSettings(); }
                catch
                {
                    if (previous == null) key.DeleteValue(ValueName, false);
                    else key.SetValue(ValueName, previous, kind);
                    throw;
                }
            }
        }
    }
}
