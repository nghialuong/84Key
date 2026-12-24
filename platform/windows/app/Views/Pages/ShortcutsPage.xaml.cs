using System.Windows;
using Key84.Services;

namespace Key84.Views.Pages;

public partial class ShortcutsPage
{
    public ShortcutsPage()
    {
        InitializeComponent();
        DataContext = App.Current.Settings;
    }

    private void OnRecordingChanged(bool recording) => App.Current.Engine.SetSwitchKeyCapture(recording);

    private void OnResetDefault(object sender, RoutedEventArgs e) =>
        App.Current.Settings.SwitchKeyValue = SwitchKey.Default;
}
