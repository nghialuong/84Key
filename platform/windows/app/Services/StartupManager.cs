using Microsoft.Win32;

namespace Key84.Services;

/// <summary>
/// "Start 84Key when I sign in": a value under HKCU\...\Run. Per-user, no
/// administrator rights, and removed again by simply turning the setting off.
/// </summary>
public static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "84Key";

    /// <summary>Passed on the command line when Windows starts 84Key at sign-in.</summary>
    public const string AutostartArgument = "--autostart";

    public static string CommandFor(string exePath) => $"\"{exePath}\" {AutostartArgument}";

    public static bool IsEnabled()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string;
    }

    /// <summary>
    /// Register or unregister. Registering always rewrites the path, so the entry
    /// follows the app when an update or a reinstall moves the executable.
    /// </summary>
    public static void Apply(bool enabled, string exePath)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(ValueName, CommandFor(exePath), RegistryValueKind.String);
        else
            key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
