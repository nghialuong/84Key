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
            remove.Click += (sender, _) =>
                _settings.SetExcludedApps(_settings.ExcludedApps.Where(a => a != (string)((Button)sender).Tag));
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
            AddCurrentButton.Tag = last;
        }
    }

    private void OnAdd(object sender, RoutedEventArgs e) => AddFromBox();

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
        string exe = AppSettings.NormalizeExe(ExeBox.Text);
        if (exe.Length == 0) return;
        _settings.SetExcludedApps(_settings.ExcludedApps.Append(exe));
        ExeBox.Text = string.Empty;
    }

    private void OnAddCurrent(object sender, RoutedEventArgs e)
    {
        if (AddCurrentButton.Tag is string exe)
            _settings.SetExcludedApps(_settings.ExcludedApps.Append(exe));
    }
}
