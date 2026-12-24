using System.Windows;
using Key84.Views.Pages;
using Wpf.Ui.Appearance;

namespace Key84.Views;

public partial class SettingsWindow
{
    public SettingsWindow()
    {
        InitializeComponent();
        // Follow the Windows light/dark setting, including while open.
        SystemThemeWatcher.Watch(this);
        Loaded += OnLoaded;
        Navigation.Navigated += OnNavigated;
        Closed += (_, _) => App.Current.Status.EndWatching();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        App.Current.Status.BeginWatching();
        Navigation.Navigate(typeof(OverviewPage));
    }

    /// <summary>Open a specific page.</summary>
    public void ShowPage(Type page) => Navigation.Navigate(page);

    /// <summary>
    /// Every page starts at its top. The pages share one scroll viewer, which
    /// would otherwise keep the previous page's offset and open the next page
    /// somewhere in the middle, title out of sight.
    /// </summary>
    private void OnNavigated(Wpf.Ui.Controls.NavigationView sender, Wpf.Ui.Controls.NavigatedEventArgs args) =>
        Dispatcher.BeginInvoke(() => FindScrollViewer(Navigation)?.ScrollToTop(),
            System.Windows.Threading.DispatcherPriority.Loaded);

    internal static System.Windows.Controls.ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            // The page host, not a scroll viewer inside some control on the page.
            if (child is System.Windows.Controls.ScrollViewer viewer && viewer.Content is not null and not System.Windows.Controls.ItemsPresenter
                && viewer.TemplatedParent is not System.Windows.Controls.Primitives.TextBoxBase
                && viewer.TemplatedParent is not System.Windows.Controls.ComboBox
                && HostsPage(viewer))
                return viewer;
            if (FindScrollViewer(child) is { } nested) return nested;
        }
        return null;
    }

    private static bool HostsPage(DependencyObject viewer)
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(viewer); i++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(viewer, i);
            if (child is System.Windows.Controls.Page || HostsPage(child)) return true;
        }
        return false;
    }
}
