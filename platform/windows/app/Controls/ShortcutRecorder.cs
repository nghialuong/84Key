using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using Key84.Services;
using Button = Wpf.Ui.Controls.Button;

namespace Key84.Controls;

/// <summary>
/// A button that records a keyboard shortcut. Click it, press the new
/// combination: one key with Ctrl/Alt/Win, or two or more of Ctrl/Alt/Shift/Win
/// on their own (released together). Esc cancels; Backspace or Delete clears.
/// Counterpart of ShortcutRecorder.swift.
/// </summary>
public class ShortcutRecorder : Button
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(int), typeof(ShortcutRecorder),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((ShortcutRecorder)d).Refresh()));

    /// <summary>The shortcut, encoded as the engine's vSwitchKeyStatus.</summary>
    public int Value
    {
        get => (int)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Raised when recording starts (true) and ends (false).</summary>
    public event Action<bool>? RecordingChanged;

    private bool _recording;
    private int _held;      // modifiers down right now
    private int _peak;      // most modifiers held at once in this attempt
    private bool _rejected; // the last attempt was not a usable shortcut

    public ShortcutRecorder()
    {
        SetResourceReference(StyleProperty, typeof(Button));
        MinWidth = 150;
        Click += (_, _) => { if (_recording) Stop(); else Start(); };
        LostKeyboardFocus += (_, _) => Stop();
        IsVisibleChanged += (_, _) => { if (!IsVisible) Stop(); };
        Refresh();
    }

    private void Start()
    {
        _recording = true;
        _held = _peak = 0;
        _rejected = false;
        RecordingChanged?.Invoke(true);
        Focus();
        Refresh();
    }

    private void Stop()
    {
        if (!_recording) return;
        _recording = false;
        RecordingChanged?.Invoke(false);
        Refresh();
    }

    private void Refresh()
    {
        string text;
        if (!_recording)
            text = SwitchKey.DisplayString(Value);
        else if (_held != 0)
            text = SwitchKey.ModifiersText(_held) + " + …";
        else if (_rejected)
            text = "Chưa hợp lệ, hãy thử tổ hợp khác";
        else
            text = "Nhấn tổ hợp phím…";
        Content = text;
        Appearance = _recording ? Wpf.Ui.Controls.ControlAppearance.Primary : Wpf.Ui.Controls.ControlAppearance.Secondary;
        AutomationProperties.SetName(this, _recording ? "Đang ghi phím tắt" : "Phím tắt: " + text);
    }

    private static int ModifierBit(Key key) => key switch
    {
        Key.LeftCtrl or Key.RightCtrl => SwitchKey.Ctrl,
        Key.LeftAlt or Key.RightAlt => SwitchKey.Alt,
        Key.LeftShift or Key.RightShift => SwitchKey.Shift,
        Key.LWin or Key.RWin => SwitchKey.Win,
        _ => 0,
    };

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (!_recording) { base.OnPreviewKeyDown(e); return; }
        e.Handled = true;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        int bit = ModifierBit(key);
        if (bit != 0)
        {
            _held |= bit;
            _peak |= _held;
            _rejected = false;
            Refresh();
            return;
        }

        if (_held == 0)
        {
            if (key == Key.Escape) { Stop(); return; }
            if (key is Key.Back or Key.Delete) { Value = 0; Stop(); return; }
        }

        int candidate = _held | (KeyInterop.VirtualKeyFromKey(key) & 0xFF);
        if (SwitchKey.KeyOf(candidate) != SwitchKey.ModifierOnlyKey && SwitchKey.IsValid(candidate))
        {
            Value = candidate;
            Stop();
        }
        else
        {
            _peak = 0;
            _rejected = true;
            Refresh();
        }
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        if (!_recording) { base.OnPreviewKeyUp(e); return; }
        e.Handled = true;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        int bit = ModifierBit(key);
        if (bit == 0) return;

        _held &= ~bit;
        if (_held != 0) { Refresh(); return; }

        // Every modifier is up again: what was held at the peak is the shortcut.
        int candidate = _peak | SwitchKey.ModifierOnlyKey;
        _peak = 0;
        if (SwitchKey.IsValid(candidate))
        {
            Value = candidate;
            Stop();
        }
        else
        {
            _rejected = true;
            Refresh();
        }
    }
}
