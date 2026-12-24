using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Key84.Native;
using Key84.Services;
using Key84.Tray;
using Key84.Views;
using Wpf.Ui.Appearance;

namespace Key84;

/// <summary>
/// 84Key for Windows: a tray application. No main window; Settings and the
/// first-run welcome are opened on demand. Counterpart of Key84App.swift +
/// AppController.swift.
/// </summary>
public partial class App
{
    private const string InstanceMutexName = @"Local\84Key.SingleInstance";
    private const int EngineNotifyMessage = Win32.WM_APP + 84;
    private const string RestartedArgument = "--restarted";

    private Mutex? _instanceMutex;
    private uint _showSettingsMessage;
    private TrayIcon? _tray;
    private SettingsWindow? _settingsWindow;
    private OnboardingWindow? _onboardingWindow;
    private DispatcherTimer? _saveTimer;
    private bool _restarting;

    public static new App Current => (App)Application.Current;

    public SettingsStore Store { get; private set; } = null!;
    public AppSettings Settings { get; private set; } = null!;
    public EngineController Engine { get; private set; } = null!;
    public StatusViewModel Status { get; private set; } = null!;
    public UpdateService Updates { get; private set; } = null!;

    /// <summary>
    /// The last application the user typed in that is not 84Key itself, so the
    /// Compatibility page can offer to exclude it by name.
    /// </summary>
    public string LastForeignApp { get; internal set; } = string.Empty;

    public static string VersionText
    {
        get
        {
            string? version = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            // Drop the "+<commit>" build metadata.
            int plus = version?.IndexOf('+') ?? -1;
            return (plus > 0 ? version![..plus] : version) ?? "—";
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        int render = Array.IndexOf(e.Args, "--render");
        if (render >= 0 && render + 1 < e.Args.Length)
        {
            StartForRendering(e.Args[render + 1]);
            return;
        }

        // One 84Key per session: two keyboard hooks would both transform the
        // same key. A second launch asks the first to show Settings and leaves.
        _showSettingsMessage = Win32.RegisterWindowMessage("84Key.ShowSettings");
        _instanceMutex = new Mutex(initiallyOwned: true, InstanceMutexName, out bool first);
        if (!first)
        {
            Win32.PostMessage(Win32.HWND_BROADCAST, _showSettingsMessage, IntPtr.Zero, IntPtr.Zero);
            _instanceMutex.Dispose();
            _instanceMutex = null;
            Shutdown();
            return;
        }

        ApplicationThemeManager.ApplySystemTheme();

        Store = new SettingsStore();
        Settings = Store.Load();
        Engine = new EngineController(Settings, Store);
        Status = new StatusViewModel(Settings, Engine);
        Updates = new UpdateService { BeforeRestart = PrepareForReplacement };

        // The setting is the user's choice; the registry entry is how Windows
        // carries it out. Uninstalling removes the entry but keeps the settings,
        // so after a reinstall put the entry back (this also refreshes the path
        // if the program moved). With the setting off, an entry that exists
        // anyway means the settings were reset: believe the entry.
        if (Settings.RunOnStartup && Environment.ProcessPath is string self)
            StartupManager.Apply(true, self);
        else
            Settings.RunOnStartup = StartupManager.IsEnabled();

        _tray = new TrayIcon { MenuFactory = BuildTrayMenu };
        _tray.Clicked += () => Settings.IsVietnamese = !Settings.IsVietnamese;
        _tray.DoubleClicked += ShowSettings;
        _tray.MessageReceived += OnTrayWindowMessage;

        Engine.Start(_tray.Handle, EngineNotifyMessage);
        Engine.StateChanged += OnEngineStateChanged;

        // Save shortly after the last change instead of on every toggle.
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); Save(); };
        Settings.Changed += () => { _saveTimer.Stop(); _saveTimer.Start(); };
        Settings.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(AppSettings.RunOnStartup) && Environment.ProcessPath is string exe)
                StartupManager.Apply(Settings.RunOnStartup, exe);
            RefreshTray();
        };

        RefreshTray();

        // Look for an update once, a while after start, without bothering the
        // user: if there is one it is downloaded and offered in the tray menu.
        if (Updates.IsInstalled)
        {
            // ...and then once a day: an input method runs for weeks at a time.
            var updateTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
            updateTimer.Tick += async (_, _) =>
            {
                updateTimer.Interval = TimeSpan.FromHours(24);
                if (Settings.AutoCheckUpdates) await Updates.CheckAsync();
            };
            updateTimer.Start();
        }

        if (e.Args.Contains(RestartedArgument))
            // Restarted from Settings: come back to where the user was, so the
            // restart visibly happened instead of the window just vanishing.
            Dispatcher.BeginInvoke(() => ShowSettings(typeof(Views.Pages.AdvancedPage)),
                DispatcherPriority.ApplicationIdle);
        else if (!Settings.OnboardingDone)
            ShowOnboarding();
        else if (Engine.StartError is not null)
            // Also at sign-in: otherwise the only sign that Vietnamese will not
            // type is a dimmed icon that Windows hides by default.
            ShowSettings();
    }

    /// <summary>
    /// Screenshot mode (see <see cref="Diagnostics.RenderMode"/>): the real
    /// windows and the real engine, but no tray icon, no single-instance lock
    /// and no registry writes, so it can run beside an installed 84Key.
    /// </summary>
    private async void StartForRendering(string folder)
    {
        int exitCode = 0;
        try
        {
            Store = new SettingsStore();
            Settings = Store.Load();
            Engine = new EngineController(Settings, Store);
            Status = new StatusViewModel(Settings, Engine);
            Updates = new UpdateService();
            Engine.Start(IntPtr.Zero, 0);
            await Diagnostics.RenderMode.RunAsync(this, folder);
        }
        catch (Exception error)
        {
            System.IO.Directory.CreateDirectory(folder);
            System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "render-error.txt"), error.ToString());
            exitCode = 1;
        }
        Engine?.Dispose();
        Shutdown(exitCode);
    }

    private void OnTrayWindowMessage(int message, IntPtr wParam, IntPtr lParam)
    {
        if (message == EngineNotifyMessage)
            Engine.HandleNotification(wParam, lParam);
        else if (message == (int)_showSettingsMessage)
            ShowSettings();
    }

    private void OnEngineStateChanged()
    {
        RememberForeignApp();
        RefreshTray();
    }

    private unsafe void RememberForeignApp()
    {
        if (!Engine.IsRunning) return;
        char* buffer = stackalloc char[260];
        int length = Key84Native.GetForegroundApp(buffer, 260);
        if (length <= 0) return;
        string exe = new(buffer, 0, length);
        string self = (Process.GetCurrentProcess().ProcessName + ".exe").ToLowerInvariant();
        if (exe != self && exe != "explorer.exe")
            LastForeignApp = exe;
    }

    private void RefreshTray() =>
        _tray?.Update(Settings.IsVietnamese ? 'V' : 'E', Status.IsDimmed, Status.Tooltip);

    /// <summary>
    /// The two languages as a checked pair (like the Windows input switcher),
    /// then the state if something is in the way, then the app commands.
    /// </summary>
    private ContextMenu BuildTrayMenu()
    {
        // The menu can open when no 84Key window exists to follow the system
        // theme, so match it now: otherwise a light menu pops up on a dark
        // desktop (seen on a real machine).
        ApplicationThemeManager.ApplySystemTheme();

        var menu = new ContextMenu();

        // One of two: a tick on the current language, as Windows draws an
        // exclusive choice, rather than two independent checkboxes.
        var vietnamese = new MenuItem { Header = "Tiếng Việt", Icon = TickIf(Settings.IsVietnamese) };
        vietnamese.Click += (_, _) => Settings.IsVietnamese = true;
        var english = new MenuItem { Header = "Tiếng Anh", Icon = TickIf(Settings.IsEnglish) };
        english.Click += (_, _) => Settings.IsVietnamese = false;
        System.Windows.Automation.AutomationProperties.SetName(vietnamese,
            Settings.IsVietnamese ? "Tiếng Việt, đang chọn" : "Tiếng Việt");
        System.Windows.Automation.AutomationProperties.SetName(english,
            Settings.IsEnglish ? "Tiếng Anh, đang chọn" : "Tiếng Anh");
        menu.Items.Add(vietnamese);
        menu.Items.Add(english);
        menu.Items.Add(new Separator());

        string? notice =
            Status.HasEngineError ? "84Key chưa hoạt động" :
            Status.IsPausedElevated ? "Tạm dừng trong ứng dụng Administrator" :
            Status.IsPausedExcluded ? "Đang tắt cho ứng dụng này" : null;
        if (notice is not null)
        {
            menu.Items.Add(new MenuItem { Header = notice, IsEnabled = false });
            menu.Items.Add(new Separator());
        }

        if (Updates.CanApply)
        {
            var update = new MenuItem { Header = $"Khởi động lại để cập nhật lên {Updates.PendingVersion}" };
            update.Click += (_, _) => Updates.ApplyAndRestart();
            menu.Items.Add(update);
        }
        else if (Updates.IsInstalled)
        {
            var check = new MenuItem { Header = "Kiểm tra cập nhật…" };
            check.Click += async (_, _) =>
            {
                ShowSettings(typeof(Views.Pages.AboutPage));
                await Updates.CheckAsync();
            };
            menu.Items.Add(check);
        }

        var settings = new MenuItem { Header = "Cài đặt…" };
        settings.Click += (_, _) => ShowSettings();
        var quit = new MenuItem { Header = "Thoát 84Key" };
        quit.Click += (_, _) => Shutdown();
        menu.Items.Add(settings);
        menu.Items.Add(quit);
        return menu;
    }

    // The unselected item keeps an invisible tick so both labels start at the
    // same place.
    private static object TickIf(bool selected) =>
        new Wpf.Ui.Controls.SymbolIcon
        {
            Symbol = Wpf.Ui.Controls.SymbolRegular.Checkmark20,
            Opacity = selected ? 1 : 0,
        };

    public void ShowSettings() => ShowSettings(null);

    /// <summary>Open Settings, optionally on a given page.</summary>
    public void ShowSettings(Type? page)
    {
        if (_settingsWindow is null)
        {
            RememberForeignApp();
            _settingsWindow = new SettingsWindow();
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        if (_settingsWindow.WindowState == WindowState.Minimized)
            _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
        if (page is not null) _settingsWindow.ShowPage(page);
    }

    private void ShowOnboarding()
    {
        if (_onboardingWindow is null)
        {
            _onboardingWindow = new OnboardingWindow();
            _onboardingWindow.Closed += (_, _) => _onboardingWindow = null;
            _onboardingWindow.Show();
        }
        _onboardingWindow.Activate();
    }

    private void Save()
    {
        try
        {
            Store.Save(Settings);
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            // Settings still apply for this session; they just are not kept.
        }
    }

    /// <summary>
    /// The updater is about to replace the program files and restart: save,
    /// and let go of the native DLL and the keyboard hook first.
    /// </summary>
    private void PrepareForReplacement()
    {
        _saveTimer?.Stop();
        Save();
        Engine.Dispose();
        _tray?.Dispose();
        _tray = null;
    }

    /// <summary>Quit and start again, e.g. after the hook stopped responding.</summary>
    public void Restart()
    {
        _restarting = true;
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_instanceMutex is not null)
        {
            _saveTimer?.Stop();
            Save();
            Engine.Dispose();
            _tray?.Dispose();
            _instanceMutex.ReleaseMutex();
            _instanceMutex.Dispose();

            if (_restarting && Environment.ProcessPath is string exe)
                Process.Start(new ProcessStartInfo(exe, RestartedArgument) { UseShellExecute = false });
        }
        base.OnExit(e);
    }
}
