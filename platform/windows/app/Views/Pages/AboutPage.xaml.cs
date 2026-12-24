namespace Key84.Views.Pages;

public partial class AboutPage
{
    public AboutPage()
    {
        InitializeComponent();
        VersionText.Text = "Phiên bản " + App.VersionText;
    }
}
