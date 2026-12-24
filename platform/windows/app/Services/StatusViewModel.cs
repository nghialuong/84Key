using System.ComponentModel;
using System.Windows.Threading;

namespace Key84.Services;

/// <summary>
/// What the Overview page and the tray say about 84Key right now: is it
/// typing, is something in its way. Refreshed when the engine reports a state
/// change and on a slow timer while anyone is looking (conflicting software can
/// start at any time and announces nothing).
/// </summary>
public sealed class StatusViewModel : INotifyPropertyChanged
{
    private readonly AppSettings _settings;
    private readonly EngineController _engine;
    private readonly DispatcherTimer _timer;
    private int _watchers;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string? ConflictMessage { get; private set; }
    public bool HasConflict => ConflictMessage is not null;

    public string? EngineError => _engine.StartError;
    public bool HasEngineError => _engine.StartError is not null;

    public bool IsPausedElevated => _engine.IsPausedElevated;
    public bool IsPausedExcluded => _engine.IsPausedExcluded;

    public string LanguageTitle => _settings.IsVietnamese ? "Tiếng Việt đang bật" : "Tiếng Việt đang tắt";
    public string ToggleLabel => _settings.IsVietnamese ? "Chuyển sang tiếng Anh" : "Chuyển sang tiếng Việt";

    /// <summary>One line for the tray tooltip.</summary>
    public string Tooltip
    {
        get
        {
            if (!_engine.IsRunning) return "84Key — chưa hoạt động";
            if (IsPausedElevated) return "84Key — tạm dừng trong ứng dụng chạy quyền Administrator";
            if (IsPausedExcluded) return "84Key — tắt cho ứng dụng này";
            return _settings.IsVietnamese ? "84Key — Tiếng Việt" : "84Key — English";
        }
    }

    public bool IsDimmed => !_engine.IsRunning || IsPausedElevated || IsPausedExcluded;

    public StatusViewModel(AppSettings settings, EngineController engine)
    {
        _settings = settings;
        _engine = engine;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _timer.Tick += (_, _) => RefreshConflicts();
        _engine.StateChanged += RaiseAll;
        _settings.PropertyChanged += (_, _) => RaiseAll();
    }

    /// <summary>A window showing this status opened; poll for conflicts while it is.</summary>
    public void BeginWatching()
    {
        if (_watchers++ == 0)
        {
            RefreshConflicts();
            _timer.Start();
        }
    }

    public void EndWatching()
    {
        if (--_watchers <= 0)
        {
            _watchers = 0;
            _timer.Stop();
        }
    }

    /// <summary>
    /// When set, shown instead of what detection finds. Only the screenshot mode
    /// uses it, to render the warning without installing another input method.
    /// </summary>
    internal string? SimulatedConflict { get; set; }

    public void RefreshConflicts()
    {
        string? message = SimulatedConflict ?? ConflictDetector.Describe(
            ConflictDetector.RunningInputMethods(), ConflictDetector.IsWindowsKeyboardVietnamese());
        if (message == ConflictMessage) return;
        ConflictMessage = message;
        RaiseAll();
    }

    private void RaiseAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
