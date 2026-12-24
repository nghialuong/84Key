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
        HookCard.Description =
            $"Đang hoạt động. Xử lý chậm nhất {stats.SlowestCallbackUs / 1000.0:0.0} ms, " +
            $"cài lại {stats.HookReinstalls} lần kể từ khi mở 84Key.";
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
