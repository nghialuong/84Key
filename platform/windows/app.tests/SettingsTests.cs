using System.IO;
using Key84.Native;
using Key84.Services;
using Xunit;

namespace Key84.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "84key-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void A_fresh_install_gets_the_documented_defaults()
    {
        AppSettings settings = new SettingsStore(_dir).Load();

        Assert.True(settings.IsVietnamese);
        Assert.Equal(0, settings.InputType);
        Assert.True(settings.AutoDetectEnglish);   // flagship, ON by default
        Assert.True(settings.CheckSpelling);
        Assert.True(settings.SmartSwitchKey);
        Assert.False(settings.SendKeyStepByStep);
        Assert.Equal(SwitchKey.Default, settings.SwitchKeyValue);
        Assert.False(settings.OnboardingDone);
        Assert.True(settings.AutoCheckUpdates);   // on unless the user turns it off
        Assert.Empty(settings.ExcludedApps);
    }

    [Fact]
    public void Everything_that_is_saved_comes_back()
    {
        var store = new SettingsStore(_dir);
        AppSettings settings = store.Load();
        settings.InputType = 1;
        settings.AutoDetectEnglish = false;
        settings.QuickTelex = true;
        settings.IsVietnamese = false;
        settings.SwitchKeyValue = SwitchKey.Ctrl | SwitchKey.Alt | 'Z';
        settings.RunOnStartup = true;
        settings.OnboardingDone = true;
        settings.AutoCheckUpdates = false;
        settings.SetExcludedApps(new[] { @"C:\Games\Game.EXE", "bank" });
        store.Save(settings);

        AppSettings loaded = new SettingsStore(_dir).Load();

        Assert.Equal(1, loaded.InputType);
        Assert.False(loaded.AutoDetectEnglish);
        Assert.True(loaded.QuickTelex);
        Assert.False(loaded.IsVietnamese);
        Assert.Equal(SwitchKey.Ctrl | SwitchKey.Alt | 'Z', loaded.SwitchKeyValue);
        Assert.True(loaded.RunOnStartup);
        Assert.True(loaded.OnboardingDone);
        Assert.False(loaded.AutoCheckUpdates);
        Assert.Equal(new[] { "bank.exe", "game.exe" }, loaded.ExcludedApps);
    }

    [Fact]
    public void A_key_missing_from_an_older_file_keeps_its_default_instead_of_zero()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "settings.json"), """{ "schemaVersion": 1, "vInputType": 1 }""");

        AppSettings settings = new SettingsStore(_dir).Load();

        Assert.Equal(1, settings.InputType);
        Assert.True(settings.AutoDetectEnglish);
        Assert.True(settings.CheckSpelling);
        Assert.Equal(SwitchKey.Default, settings.SwitchKeyValue);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[1, 2, 3]")]
    [InlineData("")]
    public void A_damaged_file_does_not_stop_84Key_from_starting(string content)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "settings.json"), content);

        AppSettings settings = new SettingsStore(_dir).Load();

        Assert.True(settings.AutoDetectEnglish);
        Assert.Equal(SwitchKey.Default, settings.SwitchKeyValue);
    }

    [Fact]
    public void A_hotkey_that_ordinary_typing_would_trigger_is_not_loaded()
    {
        Directory.CreateDirectory(_dir);
        // Shift+A: valid JSON, unusable as a hotkey.
        File.WriteAllText(Path.Combine(_dir, "settings.json"),
            $$"""{ "vSwitchKeyStatus": {{SwitchKey.Shift | 'A'}} }""");

        Assert.Equal(SwitchKey.Default, new SettingsStore(_dir).Load().SwitchKeyValue);
    }

    [Fact]
    public void Changing_an_option_tells_the_engine_once()
    {
        var settings = new AppSettings();
        var seen = new List<(string, int)>();
        settings.OptionChanged += (name, value) => seen.Add((name, value));

        settings.QuickTelex = true;
        settings.QuickTelex = true;   // no change, no second notification

        Assert.Equal(new[] { ("vQuickTelex", 1) }, seen);
    }
}

public class SwitchKeyTests
{
    [Theory]
    [InlineData(0, "Chưa đặt")]
    [InlineData(SwitchKey.Ctrl | SwitchKey.Shift | 0xFF, "Ctrl + Shift")]
    [InlineData(SwitchKey.Ctrl | SwitchKey.Alt | 'Z', "Ctrl + Alt + Z")]
    [InlineData(SwitchKey.Alt | 0x20, "Alt + Space")]
    [InlineData(SwitchKey.Ctrl | SwitchKey.Shift | SwitchKey.Win | 0x70, "Ctrl + Shift + Win + F1")]
    public void Shortcuts_read_the_way_Windows_writes_them(int value, string expected) =>
        Assert.Equal(expected, SwitchKey.DisplayString(value));

    [Theory]
    [InlineData(0, true)]                                           // none
    [InlineData(SwitchKey.Ctrl | SwitchKey.Shift | 0xFF, true)]     // two modifiers alone
    [InlineData(SwitchKey.Ctrl | 'E', true)]
    [InlineData(SwitchKey.Shift | 0xFF, false)]                     // Shift alone: every capital letter
    [InlineData(SwitchKey.Ctrl | 0xFF, false)]                      // one modifier alone
    [InlineData(SwitchKey.Shift | 'A', false)]                      // typing a capital A
    [InlineData('A', false)]                                        // typing an a
    public void Only_combinations_typing_cannot_produce_are_accepted(int value, bool valid) =>
        Assert.Equal(valid, SwitchKey.IsValid(value));
}

public class ExcludedAppTests
{
    [Theory]
    [InlineData("game.exe", "game.exe")]
    [InlineData("  Game.EXE ", "game.exe")]
    [InlineData("zalo", "zalo.exe")]
    [InlineData(@"""C:\Program Files\App\App.exe""", "app.exe")]
    [InlineData("a|b.exe", "")]    // '|' separates entries in the native list
    [InlineData("   ", "")]
    public void Names_are_normalised_to_a_lower_case_file_name(string input, string expected) =>
        Assert.Equal(expected, AppSettings.NormalizeExe(input));
}

public class StartupTests
{
    [Fact]
    public void The_sign_in_command_quotes_the_path_and_marks_the_launch_as_automatic() =>
        Assert.Equal("\"C:\\Users\\A B\\84Key\\Key84.exe\" --autostart",
            StartupManager.CommandFor(@"C:\Users\A B\84Key\Key84.exe"));
}

public class UpdateTests
{
    [Fact]
    public void A_copy_run_from_a_folder_does_not_offer_to_update_itself()
    {
        // The test host is not an installed 84Key.
        var updates = new UpdateService();

        Assert.False(updates.IsInstalled);
        Assert.False(updates.CanCheck);
        Assert.False(updates.ShowCheck);
        Assert.False(updates.CanApply);
        Assert.Contains("bộ cài", updates.Status);
    }
}

public class ConflictTests
{
    [Fact]
    public void No_conflict_means_no_message() =>
        Assert.Null(ConflictDetector.Describe(Array.Empty<string>(), false));

    [Fact]
    public void The_message_names_the_other_input_method() =>
        Assert.Contains("UniKey", ConflictDetector.Describe(new[] { "UniKey" }, false));
}

/// <summary>
/// Needs Key84Native.dll next to the tests, so these run on Windows only (CI
/// copies the DLL in). They pin the contract between the two halves: every
/// option the app persists must be an option the native layer knows.
/// </summary>
public class NativeContractTests
{
    /// <summary>
    /// CI sets KEY84_REQUIRE_NATIVE=1 after copying the DLL in, so that a
    /// missing DLL fails there instead of quietly skipping the contract.
    /// </summary>
    public static bool NativeAvailable
    {
        get
        {
            bool present = OperatingSystem.IsWindows() &&
                           File.Exists(Path.Combine(AppContext.BaseDirectory, "Key84Native.dll"));
            if (Environment.GetEnvironmentVariable("KEY84_REQUIRE_NATIVE") == "1")
                Assert.True(present, "KEY84_REQUIRE_NATIVE is set but Key84Native.dll is not next to the tests");
            return present;
        }
    }

    [Fact]
    public void Every_persisted_option_exists_in_the_native_layer()
    {
        if (!NativeAvailable) return;
        foreach (string name in AppSettings.EngineDefaults.Keys)
            Assert.True(Key84Native.GetOption(name) != -1, $"native layer does not know '{name}'");
    }

    [Fact]
    public void The_native_default_hotkey_matches_the_app_default()
    {
        if (!NativeAvailable) return;
        Assert.Equal(SwitchKey.Default, Key84Native.GetOption("vSwitchKeyStatus"));
    }

    [Fact]
    public void Options_round_trip_through_the_native_layer()
    {
        if (!NativeAvailable) return;
        Assert.Equal(1, Key84Native.SetOption("vQuickTelex", 1));
        Assert.Equal(1, Key84Native.GetOption("vQuickTelex"));
        Assert.Equal(1, Key84Native.SetOption("vQuickTelex", 0));
        Assert.Equal(0, Key84Native.SetOption("vNoSuchOption", 1));
    }
}
