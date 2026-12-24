using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using Key84.Controls;
using Key84.Services;
using Button = Wpf.Ui.Controls.Button;

namespace Key84.Views.Pages;

public partial class CompatibilityPage
{
    private readonly AppSettings _settings = App.Current.Settings;

    public CompatibilityPage()
    {
        InitializeComponent();
        DataContext = _settings;
        Loaded += (_, _) =>
        {
            _settings.PropertyChanged += OnSettingsChanged;
            Rebuild();
        };
        Unloaded += (_, _) => _settings.PropertyChanged -= OnSettingsChanged;
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.ExcludedApps)) Rebuild();
    }

    /// <summary>One row per excluded application, each with its own remove button.</summary>
    private void Rebuild()
    {
        ExcludedList.Children.Clear();
        foreach (string exe in _settings.ExcludedApps)
        {
            var remove = new Button { Content = "Xoá", Tag = exe };
            AutomationProperties.SetName(remove, "Xoá " + exe);
            remove.Click += OnRemove;
            ExcludedList.Children.Add(new SettingCard { Title = exe, Content = remove });
        }
        EmptyText.Visibility = _settings.ExcludedApps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // Offer the application the user was in before opening Settings: nobody
        // knows the executable name of the program they are having trouble with.
        string last = App.Current.LastForeignApp;
        bool offer = last.Length > 0 && !_settings.ExcludedApps.Contains(last);
        CurrentAppCard.Visibility = offer ? Visibility.Visible : Visibility.Collapsed;
        if (offer)
        {
            CurrentAppCard.Description = last;
            AddCurrentButton.Content = "Tắt 84Key cho ứng dụng này";
            AutomationProperties.SetName(AddCurrentButton, "Tắt 84Key cho " + last);
            AddCurrentButton.Tag = last;
        }
    }

    private void Say(string message)
    {
        FeedbackText.Text = message;
        FeedbackText.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        // WPF only announces a live region when told it changed.
        System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(FeedbackText)?
            .RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        string exe = (string)((Button)sender).Tag;
        _settings.SetExcludedApps(_settings.ExcludedApps.Where(a => a != exe));
        Say($"Đã xoá {exe}. 84Key hoạt động lại trong ứng dụng này.");
        // The row that had focus is gone; put focus somewhere predictable.
        ExeBox.Focus();
    }

    private void OnAdd(object sender, RoutedEventArgs e) => AddFromBox();

    /// <summary>Screenshot mode: type a name and press Add.</summary>
    internal void TryAddForRender(string text)
    {
        ExeBox.Text = text;
        AddFromBox();
    }

    private void OnExeBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AddFromBox();
            e.Handled = true;
        }
    }

    private void AddFromBox()
    {
        if (string.IsNullOrWhiteSpace(ExeBox.Text))
        {
            Say("Hãy nhập tên tệp chạy, ví dụ game.exe.");
            ExeBox.Focus();
            return;
        }
        if (Add(AppSettings.NormalizeExe(ExeBox.Text)))
            ExeBox.Text = string.Empty;
        ExeBox.Focus();
    }

    private void OnAddCurrent(object sender, RoutedEventArgs e)
    {
        if (AddCurrentButton.Tag is string exe && Add(exe))
            ExeBox.Focus();
    }

    /// <summary>Add one name and say what happened. Returns false if nothing was added.</summary>
    private bool Add(string exe)
    {
        if (exe.Length == 0)
        {
            Say("Tên không hợp lệ. Chỉ nhập tên tệp, ví dụ game.exe.");
            return false;
        }
        if (_settings.ExcludedApps.Contains(exe))
        {
            Say($"{exe} đã có trong danh sách.");
            return false;
        }
        _settings.SetExcludedApps(_settings.ExcludedApps.Append(exe));
        Say($"Đã thêm {exe}. 84Key sẽ không can thiệp trong ứng dụng này.");
        return true;
    }
}
