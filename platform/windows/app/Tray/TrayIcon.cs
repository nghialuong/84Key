using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Key84.Native;

namespace Key84.Tray;

/// <summary>
/// The notification-area icon: a "V" or "E" badge showing the current language.
///
/// WPF has no tray icon of its own, so this talks to Shell_NotifyIcon through a
/// hidden window. The same window receives the engine's notifications and the
/// "show settings" request of a second instance, which is why it exposes
/// <see cref="Handle"/> and <see cref="MessageReceived"/>.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const int CallbackMessage = Win32.WM_APP + 1;

    private readonly HwndSource _window;
    private readonly uint _taskbarCreated;
    private IntPtr _icon;
    private bool _added;
    private string _tooltip = "84Key";
    private char _letter = 'V';
    private readonly System.Windows.Threading.DispatcherTimer _clickTimer;
    private bool _dimmed;

    public IntPtr Handle => _window.Handle;

    /// <summary>Single click: the quick action (switch language).</summary>
    public event Action? Clicked;
    /// <summary>Double click: the default action (open Settings).</summary>
    public event Action? DoubleClicked;
    /// <summary>Asked for the menu; the handler builds it fresh each time.</summary>
    public Func<ContextMenu>? MenuFactory { get; set; }
    /// <summary>Any other message sent to the hidden window.</summary>
    public event Action<int, IntPtr, IntPtr>? MessageReceived;

    public TrayIcon()
    {
        // A real (never shown) top-level window, not a message-only one: it must
        // be able to take the foreground so the context menu closes when the
        // user clicks elsewhere, and must receive broadcast messages.
        var parameters = new HwndSourceParameters("84Key")
        {
            Width = 0,
            Height = 0,
            WindowStyle = unchecked((int)0x80000000),    // WS_POPUP
            ExtendedWindowStyle = 0x00000080,            // WS_EX_TOOLWINDOW
        };
        _window = new HwndSource(parameters);
        _window.AddHook(WndProc);
        _taskbarCreated = Win32.RegisterWindowMessage("TaskbarCreated");

        // A double click arrives as a click first. Hold the single-click action
        // for the system's double-click time and drop it if a double click
        // follows, so opening Settings does not also switch the language.
        _clickTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(Win32.GetDoubleClickTime()),
        };
        _clickTimer.Tick += (_, _) => { _clickTimer.Stop(); Clicked?.Invoke(); };
    }

    /// <summary>Show or update the icon.</summary>
    public void Update(char letter, bool dimmed, string tooltip)
    {
        bool redraw = !_added || letter != _letter || dimmed != _dimmed;
        _letter = letter;
        _dimmed = dimmed;
        _tooltip = tooltip.Length > 127 ? tooltip[..127] : tooltip;
        if (redraw)
        {
            IntPtr old = _icon;
            _icon = RenderIcon(letter, dimmed);
            Push();
            if (old != IntPtr.Zero) Win32.DestroyIcon(old);
        }
        else
        {
            Push();
        }
    }

    private void Push()
    {
        var data = new Win32.NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<Win32.NOTIFYICONDATA>(),
            hWnd = Handle,
            uID = 1,
            uFlags = Win32.NIF_MESSAGE | Win32.NIF_ICON | Win32.NIF_TIP | Win32.NIF_SHOWTIP,
            uCallbackMessage = CallbackMessage,
            hIcon = _icon,
            szTip = _tooltip,
            szInfo = string.Empty,
            szInfoTitle = string.Empty,
            uVersion = Win32.NOTIFYICON_VERSION_4,
        };
        if (_added)
        {
            Win32.Shell_NotifyIcon(Win32.NIM_MODIFY, ref data);
        }
        else if (Win32.Shell_NotifyIcon(Win32.NIM_ADD, ref data))
        {
            Win32.Shell_NotifyIcon(Win32.NIM_SETVERSION, ref data);
            _added = true;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == CallbackMessage)
        {
            // NOTIFYICON_VERSION_4: the event is in the low word of lParam.
            switch (lParam.ToInt64() & 0xFFFF)
            {
                case Win32.NIN_SELECT:
                    _clickTimer.Stop();
                    _clickTimer.Start();
                    break;
                case Win32.NIN_KEYSELECT:
                    // From the keyboard there is no double click to wait for.
                    Clicked?.Invoke();
                    break;
                case Win32.WM_LBUTTONDBLCLK:
                    _clickTimer.Stop();
                    DoubleClicked?.Invoke();
                    break;
                case Win32.WM_CONTEXTMENU:
                    ShowMenu();
                    break;
            }
            handled = true;
        }
        else if (message == (int)_taskbarCreated)
        {
            // Explorer restarted and forgot every icon: add ours again.
            _added = false;
            Push();
        }
        else
        {
            MessageReceived?.Invoke(message, wParam, lParam);
        }
        return IntPtr.Zero;
    }

    private void ShowMenu()
    {
        ContextMenu? menu = MenuFactory?.Invoke();
        if (menu is null) return;
        // Without the foreground, a tray menu stays open when the user clicks
        // somewhere else.
        Win32.SetForegroundWindow(Handle);
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    /// <summary>
    /// Draw the badge at the size the notification area uses on this display:
    /// a rounded square with the letter, red for Vietnamese like the app icon,
    /// neutral grey for English, so the state reads at a glance on a light or a
    /// dark taskbar.
    /// </summary>
    private static unsafe IntPtr RenderIcon(char letter, bool dimmed)
    {
        int size = Math.Max(16, Win32.GetSystemMetrics(Win32.SM_CXSMICON));
        Color fill = letter == 'V' ? Color.FromRgb(0xD9, 0x2D, 0x20) : Color.FromRgb(0x6B, 0x72, 0x80);
        byte alpha = dimmed ? (byte)0x80 : (byte)0xFF;

        var visual = new DrawingVisual();
        using (DrawingContext context = visual.RenderOpen())
        {
            double radius = size * 0.22;
            context.DrawRoundedRectangle(
                new SolidColorBrush(Color.FromArgb(alpha, fill.R, fill.G, fill.B)), null,
                new Rect(0, 0, size, size), radius, radius);

            var text = new FormattedText(
                letter.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                size * 0.72, Brushes.White, 1.0);
            context.DrawText(text, new Point((size - text.Width) / 2, (size - text.Height) / 2));
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var pixels = new byte[size * size * 4];
        bitmap.CopyPixels(pixels, size * 4, 0);

        GCHandle pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        IntPtr color = IntPtr.Zero, mask = IntPtr.Zero;
        try
        {
            color = Win32.CreateBitmap(size, size, 1, 32, pinned.AddrOfPinnedObject());
            // The alpha channel of the colour bitmap does the masking; the
            // 1-bpp mask only has to exist, and be all zero (rows are word-aligned).
            var maskBits = new byte[((size + 15) / 16) * 2 * size];
            fixed (byte* maskPointer = maskBits)
                mask = Win32.CreateBitmap(size, size, 1, 1, (IntPtr)maskPointer);
            var info = new Win32.ICONINFO { fIcon = 1, hbmColor = color, hbmMask = mask };
            return Win32.CreateIconIndirect(ref info);
        }
        finally
        {
            pinned.Free();
            if (color != IntPtr.Zero) Win32.DeleteObject(color);
            if (mask != IntPtr.Zero) Win32.DeleteObject(mask);
        }
    }

    public void Dispose()
    {
        if (_added)
        {
            var data = new Win32.NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf<Win32.NOTIFYICONDATA>(),
                hWnd = Handle,
                uID = 1,
                szTip = string.Empty,
                szInfo = string.Empty,
                szInfoTitle = string.Empty,
            };
            Win32.Shell_NotifyIcon(Win32.NIM_DELETE, ref data);
            _added = false;
        }
        if (_icon != IntPtr.Zero)
        {
            Win32.DestroyIcon(_icon);
            _icon = IntPtr.Zero;
        }
        _window.Dispose();
    }
}
