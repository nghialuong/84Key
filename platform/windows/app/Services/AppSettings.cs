using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Key84.Services;

/// <summary>
/// Single source of truth for 84Key's options on Windows; the counterpart of
/// platform/macos/App/AppSettings.swift. Every engine option is stored under
/// the name of its engine global, so the two platforms and the native layer
/// agree on what a setting is called.
///
/// Setting a property raises <see cref="OptionChanged"/> (the engine picks it
/// up) and <see cref="INotifyPropertyChanged.PropertyChanged"/> (the UI and the
/// store pick it up).
/// </summary>
public sealed class AppSettings : INotifyPropertyChanged
{
    public const int CurrentSchemaVersion = 1;

    /// <summary>
    /// Engine option name -> default. A missing key in the settings file means
    /// this value, never 0: that is what keeps default-ON options ON for a
    /// fresh install and for a file written by an older version.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, int> EngineDefaults = new Dictionary<string, int>
    {
        ["vLanguage"] = 1,               // 1 Vietnamese, 0 English
        ["vInputType"] = 0,              // 0 Telex, 1 VNI, 2/3 Simple Telex
        ["vCodeTable"] = 0,              // 0 Unicode
        ["vFreeMark"] = 0,
        ["vCheckSpelling"] = 1,
        ["vUseModernOrthography"] = 1,
        ["vQuickTelex"] = 0,
        ["vRestoreIfWrongSpelling"] = 0,
        ["vFixRecommendBrowser"] = 0,
        ["vUseSmartSwitchKey"] = 1,
        ["vUpperCaseFirstChar"] = 0,
        ["vAllowConsonantZFWJ"] = 0,
        ["vQuickStartConsonant"] = 0,
        ["vQuickEndConsonant"] = 0,
        ["vAutoDetectEnglish"] = 1,      // flagship: default ON
        ["vSendKeyStepByStep"] = 0,
        ["vReinjectAllKeys"] = 0,        // experiment; not shown in Settings
        ["vInjectInsideHook"] = 0,       // diagnostic escape hatch; not shown in Settings
        ["vSwitchKeyStatus"] = SwitchKey.Default,
    };

    private readonly Dictionary<string, int> _engine = new(EngineDefaults);
    private bool _runOnStartup;
    private bool _onboardingDone;
    private bool _autoCheckUpdates = true;
    private List<string> _excludedApps = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>An engine option changed: (engine global name, new value).</summary>
    public event Action<string, int>? OptionChanged;

    /// <summary>Anything that is persisted changed.</summary>
    public event Action? Changed;

    public IReadOnlyDictionary<string, int> EngineValues => _engine;

    private int Get(string name) => _engine[name];

    private void Set(string name, int value, [CallerMemberName] string? property = null)
    {
        if (_engine[name] == value) return;
        _engine[name] = value;
        OptionChanged?.Invoke(name, value);
        Raise(property);
    }

    private void Raise(string? property)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        Changed?.Invoke();
    }

    /// <summary>Set an engine option by name; unknown names are ignored.</summary>
    public void SetEngineValue(string name, int value)
    {
        if (!_engine.ContainsKey(name) || _engine[name] == value) return;
        _engine[name] = value;
        OptionChanged?.Invoke(name, value);
        // Names map 1:1 to properties below; refresh every binding.
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        Changed?.Invoke();
    }

    public int Language { get => Get("vLanguage"); set { Set("vLanguage", value); RaiseDerived(); } }
    public bool IsVietnamese { get => Language == 1; set => Language = value ? 1 : 0; }
    public bool IsEnglish { get => Language == 0; set => Language = value ? 0 : 1; }

    private void RaiseDerived()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVietnamese)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEnglish)));
    }

    public int InputType
    {
        get => Get("vInputType");
        set
        {
            Set("vInputType", value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsTelex)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(InputTypeName)));
        }
    }

    /// <summary>Telex or one of its simplified forms: the Telex-only options apply.</summary>
    public bool IsTelex => InputType != 1;

    public string InputTypeName => InputType switch
    {
        1 => "VNI",
        2 => "Simple Telex 1",
        3 => "Simple Telex 2",
        _ => "Telex",
    };
    public int CodeTable { get => Get("vCodeTable"); set => Set("vCodeTable", value); }
    public bool FreeMark { get => Get("vFreeMark") != 0; set => Set("vFreeMark", value ? 1 : 0); }
    public bool CheckSpelling { get => Get("vCheckSpelling") != 0; set => Set("vCheckSpelling", value ? 1 : 0); }
    public bool ModernOrthography { get => Get("vUseModernOrthography") != 0; set => Set("vUseModernOrthography", value ? 1 : 0); }
    public bool QuickTelex { get => Get("vQuickTelex") != 0; set => Set("vQuickTelex", value ? 1 : 0); }
    public bool RestoreIfWrongSpelling { get => Get("vRestoreIfWrongSpelling") != 0; set => Set("vRestoreIfWrongSpelling", value ? 1 : 0); }
    public bool FixRecommendBrowser { get => Get("vFixRecommendBrowser") != 0; set => Set("vFixRecommendBrowser", value ? 1 : 0); }
    public bool SmartSwitchKey { get => Get("vUseSmartSwitchKey") != 0; set => Set("vUseSmartSwitchKey", value ? 1 : 0); }
    public bool UpperCaseFirstChar { get => Get("vUpperCaseFirstChar") != 0; set => Set("vUpperCaseFirstChar", value ? 1 : 0); }
    public bool AllowZFWJ { get => Get("vAllowConsonantZFWJ") != 0; set => Set("vAllowConsonantZFWJ", value ? 1 : 0); }
    public bool QuickStartConsonant { get => Get("vQuickStartConsonant") != 0; set => Set("vQuickStartConsonant", value ? 1 : 0); }
    public bool QuickEndConsonant { get => Get("vQuickEndConsonant") != 0; set => Set("vQuickEndConsonant", value ? 1 : 0); }
    public bool AutoDetectEnglish { get => Get("vAutoDetectEnglish") != 0; set => Set("vAutoDetectEnglish", value ? 1 : 0); }
    public bool SendKeyStepByStep { get => Get("vSendKeyStepByStep") != 0; set => Set("vSendKeyStepByStep", value ? 1 : 0); }

    public int SwitchKeyValue
    {
        get => Get("vSwitchKeyStatus");
        set
        {
            Set("vSwitchKeyStatus", value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SwitchKeyText)));
        }
    }

    public string SwitchKeyText => SwitchKey.DisplayString(SwitchKeyValue);

    /// <summary>Windows-local: start with Windows (HKCU Run key).</summary>
    public bool RunOnStartup
    {
        get => _runOnStartup;
        set { if (_runOnStartup != value) { _runOnStartup = value; Raise(nameof(RunOnStartup)); } }
    }

    public bool OnboardingDone
    {
        get => _onboardingDone;
        set { if (_onboardingDone != value) { _onboardingDone = value; Raise(nameof(OnboardingDone)); } }
    }

    /// <summary>
    /// Look for a new version on GitHub by itself. The only network access
    /// 84Key makes; off means it never goes online unless asked to check.
    /// </summary>
    public bool AutoCheckUpdates
    {
        get => _autoCheckUpdates;
        set { if (_autoCheckUpdates != value) { _autoCheckUpdates = value; Raise(nameof(AutoCheckUpdates)); } }
    }

    /// <summary>Executable names (lower case) in which 84Key stays out of the way.</summary>
    public IReadOnlyList<string> ExcludedApps => _excludedApps;

    public void SetExcludedApps(IEnumerable<string> apps)
    {
        var cleaned = apps.Select(NormalizeExe).Where(a => a.Length > 0).Distinct().OrderBy(a => a).ToList();
        if (cleaned.SequenceEqual(_excludedApps)) return;
        _excludedApps = cleaned;
        Raise(nameof(ExcludedApps));
    }

    /// <summary>"C:\Apps\Game.EXE" or "game" -> "game.exe".</summary>
    public static string NormalizeExe(string input)
    {
        string name = (input ?? string.Empty).Trim().Trim('"');
        int slash = name.LastIndexOfAny(new[] { '\\', '/' });
        if (slash >= 0) name = name[(slash + 1)..];
        name = name.ToLowerInvariant();
        if (name.Length == 0 || name.Contains('|')) return string.Empty;
        return name.EndsWith(".exe", StringComparison.Ordinal) ? name : name + ".exe";
    }
}
