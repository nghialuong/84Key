using System.Windows;
using Key84.Views.Pages;
using Wpf.Ui.Appearance;

namespace Key84.Views;

public partial class SettingsWindow
{
    public SettingsWindow()
    {
        InitializeComponent();
        // Follow the Windows light/dark setting, including while open.
        SystemThemeWatcher.Watch(this);
        Loaded += OnLoaded;
        Closed += (_, _) => App.Current.Status.EndWatching();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        App.Current.Status.BeginWatching();
        Navigation.Navigate(typeof(OverviewPage));
    }

    /// <summary>Open a specific page (used by tests and by "--page" for screenshots).</summary>
    public void ShowPage(Type page) => Navigation.Navigate(page);
}
