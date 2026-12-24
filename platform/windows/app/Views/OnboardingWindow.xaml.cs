using System.Windows;
using Wpf.Ui.Appearance;

namespace Key84.Views;

/// <summary>
/// First-run welcome. Unlike macOS there is no permission to grant on Windows,
/// so this only has to say three things: it already works, how to switch
/// language, and whether another input method is in the way.
/// </summary>
public partial class OnboardingWindow
{
    public OnboardingWindow()
    {
        InitializeComponent();
        SystemThemeWatcher.Watch(this);
        DataContext = App.Current.Settings;
        StatusPanel.DataContext = App.Current.Status;
        DoneButton.DataContext = App.Current.Status;
        RestartButton.DataContext = App.Current.Status;
        Loaded += (_, _) => App.Current.Status.BeginWatching();
        Closed += (_, _) =>
        {
            App.Current.Status.EndWatching();
            // Closing the window by any route counts as having seen it.
            App.Current.Settings.OnboardingDone = true;
        };
    }

    private void OnDone(object sender, RoutedEventArgs e) => Close();

    private void OnRestart(object sender, RoutedEventArgs e) => App.Current.Restart();

    private void OnOpenSettings(object sender, RoutedEventArgs e)
    {
        Close();
        App.Current.ShowSettings();
    }
}
