namespace Key84.Views.Pages;

public partial class InputPage
{
    public InputPage()
    {
        InitializeComponent();
        DataContext = App.Current.Settings;
    }
}
