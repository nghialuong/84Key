using System.Windows;

namespace Key84.Views.Pages;

public partial class AboutPage
{
    public AboutPage()
    {
        InitializeComponent();
        VersionText.Text = "Phiên bản " + App.VersionText;
        UpdateCard.DataContext = App.Current.Updates;
        AutoUpdateCard.DataContext = App.Current.Settings;
        // Nothing to switch off in a copy that cannot update itself.
        AutoUpdateCard.Visibility = App.Current.Updates.IsInstalled ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnCheck(object sender, RoutedEventArgs e) => await App.Current.Updates.CheckAsync();

    private void OnApply(object sender, RoutedEventArgs e) => App.Current.Updates.ApplyAndRestart();
}
