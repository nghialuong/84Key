using System.Diagnostics;
using System.Windows;

namespace Key84.Views.Pages;

public partial class AdvancedPage
{
    public AdvancedPage()
    {
        InitializeComponent();
        DataContext = App.Current.Settings;
        VersionText.Text = App.VersionText;
        Loaded += (_, _) => ShowHookHealth();
    }

    /// <summary>
    /// Counters only: how many keys the hook handled and how healthy it is.
    /// Never what was typed.
    /// </summary>
    private void ShowHookHealth()
    {
        var engine = App.Current.Engine;
        if (!engine.IsRunning)
        {
            HookCard.Description = "Chưa hoạt động.";
            return;
        }
        var stats = engine.GetStats();
        var vietnamese = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
        string slowest = (stats.SlowestCallbackUs / 1000.0).ToString("0.0", vietnamese);
        HookCard.Description =
            $"Đang hoạt động. Lần xử lý phím chậm nhất: {slowest} ms. " +
            $"Tự khôi phục {stats.HookReinstalls} lần kể từ khi mở 84Key.";
    }

    private void OnRefresh(object sender, RoutedEventArgs e) => ShowHookHealth();

    private void OnOpenFolder(object sender, RoutedEventArgs e)
    {
        string folder = App.Current.Store.Directory;
        System.IO.Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
    }

    private void OnRestart(object sender, RoutedEventArgs e) => App.Current.Restart();
}
