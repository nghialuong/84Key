using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Key84.Controls;
using Key84.Native;
using Key84.Services;
using Key84.Views;
using Key84.Views.Pages;
using Wpf.Ui.Appearance;

namespace Key84.Diagnostics;

/// <summary>
/// "Key84.exe --render &lt;folder&gt;": open every window and page in every state,
/// in the light and the dark theme, save a PNG of each, and exit.
///
/// This is how the UI gets looked at before a change ships: a page that
/// compiles and passes its tests says nothing about whether its text is
/// clipped. The pictures are of the real windows (PrintWindow), not a model.
/// Run it with KEY84_DATA_DIR pointing at a scratch folder so it does not touch
/// real settings.
/// </summary>
internal static class RenderMode
{
    private static readonly (string Name, Type Page)[] Pages =
    {
        ("01-overview", typeof(OverviewPage)),
        ("02-input", typeof(InputPage)),
        ("03-vietnamese", typeof(VietnamesePage)),
        ("04-smart", typeof(SmartPage)),
        ("05-compatibility", typeof(CompatibilityPage)),
        ("06-system", typeof(SystemPage)),
        ("07-shortcuts", typeof(ShortcutsPage)),
        ("08-advanced", typeof(AdvancedPage)),
        ("09-about", typeof(AboutPage)),
    };

    public static async Task RunAsync(App app, string folder)
    {
        Directory.CreateDirectory(folder);
        var log = new List<string>();

        foreach (ApplicationTheme theme in new[] { ApplicationTheme.Light, ApplicationTheme.Dark })
        {
            string tag = theme == ApplicationTheme.Light ? "light" : "dark";
            ApplicationThemeManager.Apply(theme);

            app.Settings.SetExcludedApps(Array.Empty<string>());
            app.Status.SimulatedConflict = null;
            app.Status.RefreshConflicts();

            var window = new SettingsWindow();
            window.Show();
            await Settle();

            foreach ((string name, Type page) in Pages)
            {
                window.ShowPage(page);
                await Settle();
                Capture(window, Path.Combine(folder, $"{tag}-settings-{name}.png"), log);
            }

            // States the default pass does not reach.
            app.Status.SimulatedConflict = ConflictDetector.Describe(new[] { "UniKey" }, true);
            app.Status.RefreshConflicts();
            window.ShowPage(typeof(OverviewPage));
            await Settle();
            Capture(window, Path.Combine(folder, $"{tag}-settings-01-overview-conflict.png"), log);

            app.Settings.IsVietnamese = false;
            await Settle();
            Capture(window, Path.Combine(folder, $"{tag}-settings-01-overview-english.png"), log);
            app.Settings.IsVietnamese = true;

            // "The app you were just in" offer, as a user arriving from Zalo sees it.
            app.LastForeignApp = "zalo.exe";
            window.ShowPage(typeof(InputPage));
            await Settle();
            window.ShowPage(typeof(CompatibilityPage));
            await Settle();
            Capture(window, Path.Combine(folder, $"{tag}-settings-05-compatibility-offer.png"), log);
            app.LastForeignApp = string.Empty;

            app.Settings.SetExcludedApps(new[] { "game.exe", "ung-dung-ngan-hang-ten-rat-dai.exe" });
            await Settle();
            Capture(window, Path.Combine(folder, $"{tag}-settings-05-compatibility-list.png"), log);

            // VNI selected: the Telex-only options must read as unavailable.
            app.Settings.InputType = 1;
            window.ShowPage(typeof(VietnamesePage));
            await Settle();
            if (SettingsWindow.FindScrollViewer(window) is { } vniScroller) vniScroller.ScrollToEnd();
            await Settle();
            Capture(window, Path.Combine(folder, $"{tag}-settings-03-vietnamese-vni-end.png"), log);
            app.Settings.InputType = 0;

            window.ShowPage(typeof(ShortcutsPage));
            await Settle();
            if (FindRecorder(window) is ShortcutRecorder recorder)
            {
                recorder.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                await Settle();
                Capture(window, Path.Combine(folder, $"{tag}-settings-07-shortcuts-recording.png"), log);
                Keyboard.ClearFocus();
                await Settle();
            }

            // The narrowest the window goes: nothing may be cut off there either.
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            app.LastForeignApp = "zalo.exe";
            foreach ((string name, Type page) in new[] { Pages[0], Pages[2], Pages[4], Pages[8] })
            {
                window.ShowPage(page);
                await Settle();
                Capture(window, Path.Combine(folder, $"{tag}-settings-{name}-minsize.png"), log);
                // And the end of the page must be reachable by scrolling.
                if (SettingsWindow.FindScrollViewer(window) is { ScrollableHeight: > 0 } scroller)
                {
                    scroller.ScrollToEnd();
                    await Settle();
                    Capture(window, Path.Combine(folder, $"{tag}-settings-{name}-minsize-end.png"), log);
                }
                else
                {
                    log.Add($"note {tag} {name} at minimum size: nothing to scroll");
                }
            }
            window.Close();

            var onboarding = new OnboardingWindow();
            onboarding.Show();
            await Settle();
            Capture(onboarding, Path.Combine(folder, $"{tag}-onboarding-conflict.png"), log);
            app.Status.SimulatedConflict = null;
            app.Status.RefreshConflicts();
            await Settle();
            Capture(onboarding, Path.Combine(folder, $"{tag}-onboarding.png"), log);
            onboarding.Close();
            await Settle();
        }

        log.Add($"engine running: {app.Engine.IsRunning}; start error: {app.Engine.StartError ?? "none"}");
        File.WriteAllLines(Path.Combine(folder, "render.log"), log);
    }

    private static ShortcutRecorder? FindRecorder(DependencyObject root) =>
        FindDescendant<ShortcutRecorder>(root, _ => true);

    private static T? FindDescendant<T>(DependencyObject root, Func<T, bool> match) where T : DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T typed && match(typed)) return typed;
            if (FindDescendant(child, match) is T nested) return nested;
        }
        return null;
    }

    /// <summary>Let layout, bindings, navigation transitions and rendering finish.</summary>
    private static async Task Settle()
    {
        await Task.Delay(450);
        await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    }

    private static void Capture(Window window, string path, List<string> log)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (!Win32.GetWindowRect(hwnd, out Win32.RECT rect)) { log.Add($"FAILED {path}: no window rect"); return; }
        int width = rect.Right - rect.Left, height = rect.Bottom - rect.Top;

        IntPtr screen = Win32.GetDC(IntPtr.Zero);
        IntPtr memory = Win32.CreateCompatibleDC(screen);
        IntPtr bitmap = Win32.CreateCompatibleBitmap(screen, width, height);
        IntPtr previous = Win32.SelectObject(memory, bitmap);
        try
        {
            const uint PW_RENDERFULLCONTENT = 2;
            bool ok = Win32.PrintWindow(hwnd, memory, PW_RENDERFULLCONTENT);
            Win32.SelectObject(memory, previous);
            BitmapSource source = Imaging.CreateBitmapSourceFromHBitmap(
                bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));
            using FileStream file = File.Create(path);
            encoder.Save(file);
            log.Add($"{(ok ? "ok" : "PrintWindow failed")} {Path.GetFileName(path)} {width}x{height}");
        }
        finally
        {
            Win32.DeleteObject(bitmap);
            Win32.DeleteDC(memory);
            Win32.ReleaseDC(IntPtr.Zero, screen);
        }
    }
}
