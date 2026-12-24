using System.Windows;
using Key84.Services;

namespace Key84.Views.Pages;

public partial class ShortcutsPage
{
    public ShortcutsPage()
    {
        InitializeComponent();
        DataContext = App.Current.Settings;
        // Nothing to reset when the shortcut already is the default.
        void Sync() => DefaultButton.IsEnabled = App.Current.Settings.SwitchKeyValue != SwitchKey.Default;
        System.ComponentModel.PropertyChangedEventHandler handler = (_, _) => Sync();
        Loaded += (_, _) => { App.Current.Settings.PropertyChanged += handler; Sync(); };
        Unloaded += (_, _) => App.Current.Settings.PropertyChanged -= handler;
    }

    private void OnRecordingChanged(bool recording) => App.Current.Engine.SetSwitchKeyCapture(recording);

    private void OnResetDefault(object sender, RoutedEventArgs e) =>
        App.Current.Settings.SwitchKeyValue = SwitchKey.Default;
}
