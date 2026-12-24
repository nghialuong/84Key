using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Controls;
using TextBlock = System.Windows.Controls.TextBlock;

namespace Key84.Controls;

/// <summary>
/// One row of a settings page, laid out like a row in Windows 11 Settings: a
/// title with an optional one-line explanation on the left, the control on the
/// right. It is WPF-UI's CardControl with the header built from two strings, so
/// every row on every page gets the same typography and spacing.
/// </summary>
public class SettingCard : CardControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(SettingCard), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(SettingCard), new PropertyMetadata(string.Empty, OnDescriptionChanged));

    private readonly TextBlock _description;

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public SettingCard()
    {
        // A derived type does not pick up the implicit style of its base.
        SetResourceReference(StyleProperty, typeof(CardControl));
        Margin = new Thickness(0, 0, 0, 4);
        Focusable = false;
        IsTabStop = false;

        var title = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 14 };
        title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Title)) { Source = this });

        _description = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Margin = new Thickness(0, 2, 0, 0),
            Visibility = Visibility.Collapsed,
        };
        _description.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _description.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Description)) { Source = this });

        var header = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        header.Children.Add(title);
        header.Children.Add(_description);
        Header = header;
    }

    private static void OnDescriptionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var card = (SettingCard)d;
        card._description.Visibility = string.IsNullOrEmpty(e.NewValue as string)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }
}
