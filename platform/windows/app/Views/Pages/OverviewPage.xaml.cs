using System.Windows;

namespace Key84.Views.Pages;

public partial class OverviewPage
{
    public OverviewPage()
    {
        InitializeComponent();
        DataContext = App.Current.Settings;
        StatusPanel.DataContext = App.Current.Status;
    }

    private void OnRestart(object sender, RoutedEventArgs e) => App.Current.Restart();

    private void OnChangeShortcut(object sender, RoutedEventArgs e) =>
        App.Current.ShowSettings(typeof(ShortcutsPage));

    private void OnToggleLanguage(object sender, RoutedEventArgs e)
    {
        // Same action as the tray icon: flip the engine language.
        App.Current.Settings.IsVietnamese = !App.Current.Settings.IsVietnamese;
    }
}
