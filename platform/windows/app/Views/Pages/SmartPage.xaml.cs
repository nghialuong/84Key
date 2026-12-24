namespace Key84.Views.Pages;

public partial class SmartPage
{
    public SmartPage()
    {
        InitializeComponent();
        DataContext = App.Current.Settings;
    }
}
