using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Key84.Services;

/// <summary>
/// Reads and writes %AppData%\84Key\settings.json. Not %LocalAppData%\84Key:
/// that folder is where the installer puts the program, and it is deleted on
/// uninstall and rewritten on update. Settings kept apart survive both.
///
/// The file is plain JSON keyed by engine option name. Reading is forgiving: a
/// missing file, a damaged file or an unknown key never stops 84Key from
/// starting with sensible defaults. Writing is atomic (temp file + replace), so
/// a crash or power loss cannot leave half a file behind.
/// </summary>
public sealed class SettingsStore
{
    public string Directory { get; }
    public string FilePath => Path.Combine(Directory, "settings.json");
    public string SmartSwitchPath => Path.Combine(Directory, "smartswitch.bin");

    public SettingsStore(string? directory = null)
    {
        // KEY84_DATA_DIR redirects everything 84Key stores, for tests and for
        // trying a build without touching the installed copy's settings.
        string? overridden = Environment.GetEnvironmentVariable("KEY84_DATA_DIR");
        Directory = directory
            ?? (string.IsNullOrWhiteSpace(overridden) ? null : overridden)
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "84Key");
    }

    public AppSettings Load()
    {
        var settings = new AppSettings();
        JsonObject? root = null;
        try
        {
            if (File.Exists(FilePath))
                root = JsonNode.Parse(File.ReadAllText(FilePath)) as JsonObject;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // Keep the unreadable file for the user to look at; start from defaults.
            TryKeepDamagedFile();
        }
        if (root is null) return settings;

        foreach (string name in AppSettings.EngineDefaults.Keys)
        {
            if (TryGetInt(root, name, out int value))
                settings.SetEngineValue(name, value);
        }
        if (!SwitchKey.IsValid(settings.SwitchKeyValue))
            settings.SwitchKeyValue = SwitchKey.Default;
        if (TryGetBool(root, "runOnStartup", out bool startup)) settings.RunOnStartup = startup;
        if (TryGetBool(root, "onboardingDone", out bool done)) settings.OnboardingDone = done;
        if (TryGetBool(root, "autoCheckUpdates", out bool auto)) settings.AutoCheckUpdates = auto;
        if (root["excludedApps"] is JsonArray apps)
        {
            settings.SetExcludedApps(apps
                .Select(a => a is JsonValue v && v.TryGetValue(out string? s) ? s ?? "" : ""));
        }
        return settings;
    }

    public void Save(AppSettings settings)
    {
        var root = new JsonObject { ["schemaVersion"] = AppSettings.CurrentSchemaVersion };
        foreach (var pair in settings.EngineValues.OrderBy(p => p.Key, StringComparer.Ordinal))
            root[pair.Key] = pair.Value;
        root["runOnStartup"] = settings.RunOnStartup;
        root["onboardingDone"] = settings.OnboardingDone;
        root["autoCheckUpdates"] = settings.AutoCheckUpdates;
        root["excludedApps"] = new JsonArray(settings.ExcludedApps.Select(a => (JsonNode)a).ToArray());

        string json = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        WriteAtomically(FilePath, System.Text.Encoding.UTF8.GetBytes(json));
    }

    public byte[]? LoadSmartSwitch()
    {
        try { return File.Exists(SmartSwitchPath) ? File.ReadAllBytes(SmartSwitchPath) : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    public void SaveSmartSwitch(byte[] data) => WriteAtomically(SmartSwitchPath, data);

    private void WriteAtomically(string path, byte[] bytes)
    {
        System.IO.Directory.CreateDirectory(Directory);
        string temp = path + ".tmp";
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, path, overwrite: true);
    }

    private void TryKeepDamagedFile()
    {
        try { File.Move(FilePath, FilePath + ".damaged", overwrite: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private static bool TryGetInt(JsonObject root, string name, out int value)
    {
        value = 0;
        return root[name] is JsonValue v && v.TryGetValue(out value);
    }

    private static bool TryGetBool(JsonObject root, string name, out bool value)
    {
        value = false;
        return root[name] is JsonValue v && v.TryGetValue(out value);
    }
}
