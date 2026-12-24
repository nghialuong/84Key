namespace Key84.Views.Pages;

public partial class SystemPage
{
    public SystemPage()
    {
        InitializeComponent();
        DataContext = App.Current.Settings;
    }

    // While a new shortcut is being recorded the current one must not fire.
    private void OnRecordingChanged(bool recording) => App.Current.Engine.SetSwitchKeyCapture(recording);
}
