using System.IO;
using Key84.Native;

namespace Key84.Services;

/// <summary>
/// Owns the native engine on behalf of the app: starts it, keeps it in step
/// with <see cref="AppSettings"/>, and turns its window-message notifications
/// into events. Counterpart of AppController.swift.
/// </summary>
public sealed class EngineController : IDisposable
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private bool _started;

    /// <summary>The native state bits changed (running, paused in an elevated app...).</summary>
    public event Action? StateChanged;

    public int State { get; private set; }
    public bool IsRunning => (State & Key84Native.StateRunning) != 0;
    public bool IsPausedElevated => (State & Key84Native.StatePausedElevated) != 0;
    public bool IsPausedExcluded => (State & Key84Native.StatePausedExcluded) != 0;

    /// <summary>Why the engine could not start, for the user; null when it did.</summary>
    public string? StartError { get; private set; }

    /// <summary>
    /// Typing works but something is degraded (the English dictionary did not
    /// load). Not an error: Vietnamese typing is unaffected.
    /// </summary>
    public string? StartWarning { get; private set; }

    public EngineController(AppSettings settings, SettingsStore store)
    {
        _settings = settings;
        _store = store;
    }

    /// <summary>
    /// Start typing support. <paramref name="notifyWindow"/> receives
    /// <paramref name="notifyMessage"/> from the hook thread; route it to
    /// <see cref="HandleNotification"/>.
    /// </summary>
    public bool Start(IntPtr notifyWindow, uint notifyMessage)
    {
        try
        {
            string data = Path.Combine(AppContext.BaseDirectory, "data");
            bool dictionaries = Key84Native.LoadDictionaries(
                Path.Combine(data, "english_words.dat"), Path.Combine(data, "viet_telex.dat")) != 0;

            foreach (var pair in _settings.EngineValues)
                Key84Native.SetOption(pair.Key, pair.Value);
            Key84Native.SetExcludedApps(string.Join("|", _settings.ExcludedApps));
            LoadSmartSwitch();

            Key84Native.SetNotifyWindow(notifyWindow, notifyMessage);
            if (Key84Native.Start() == 0)
            {
                StartError = "Không cài được bộ bắt phím của Windows. Hãy khởi động lại 84Key.";
                return false;
            }

            _started = true;
            _settings.OptionChanged += OnOptionChanged;
            _settings.PropertyChanged += OnSettingsPropertyChanged;
            State = Key84Native.GetState();
            StartError = null;
            StartWarning = dictionaries
                ? null
                : "Không đọc được từ điển tiếng Anh, nên 84Key chưa phân biệt được từ tiếng Anh. Gõ tiếng Việt vẫn hoạt động bình thường. Cài lại 84Key để khắc phục.";
            return true;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            StartError = "Thiếu hoặc hỏng tệp Key84Native.dll. Hãy cài lại 84Key.";
            return false;
        }
    }

    /// <summary>Call from the window procedure of the notify window.</summary>
    public void HandleNotification(IntPtr wParam, IntPtr lParam)
    {
        switch (wParam.ToInt32())
        {
            case Key84Native.NotifyLanguage:
                // The hotkey or smart switching changed the language in the engine.
                _settings.Language = lParam.ToInt32() != 0 ? 1 : 0;
                break;
            case Key84Native.NotifyState:
                State = lParam.ToInt32();
                StateChanged?.Invoke();
                break;
        }
    }

    public void SetSwitchKeyCapture(bool active)
    {
        if (_started) Key84Native.SetSwitchKeyCapture(active ? 1 : 0);
    }

    internal Key84Native.Stats GetStats()
    {
        var stats = new Key84Native.Stats { StructSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Key84Native.Stats>() };
        if (_started) Key84Native.GetStats(ref stats);
        return stats;
    }

    private void OnOptionChanged(string name, int value) => Key84Native.SetOption(name, value);

    private void OnSettingsPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.ExcludedApps))
            Key84Native.SetExcludedApps(string.Join("|", _settings.ExcludedApps));
    }

    private unsafe void LoadSmartSwitch()
    {
        byte[]? data = _store.LoadSmartSwitch();
        if (data is null || data.Length == 0) return;
        fixed (byte* p = data) Key84Native.SmartSwitchLoad(p, data.Length);
    }

    /// <summary>Persist the per-application VI/EN table kept by the engine.</summary>
    public unsafe void SaveSmartSwitch()
    {
        if (!_started) return;
        int size = Key84Native.SmartSwitchSave(null, 0);
        if (size <= 0) return;
        var data = new byte[size];
        fixed (byte* p = data)
        {
            if (Key84Native.SmartSwitchSave(p, size) != size) return;
        }
        _store.SaveSmartSwitch(data);
    }

    public void Dispose()
    {
        if (!_started) return;
        _settings.OptionChanged -= OnOptionChanged;
        _settings.PropertyChanged -= OnSettingsPropertyChanged;
        SaveSmartSwitch();
        Key84Native.SetNotifyWindow(IntPtr.Zero, 0);
        Key84Native.Stop();
        _started = false;
    }
}
