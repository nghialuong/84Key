using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Key84.Controls;

/// <summary>
/// One row of a settings page, laid out like a row in Windows 11 Settings: a
/// title with an optional one-line explanation on the left, the control on the
/// right (the row's content). The look comes from the SettingCard style in
/// App.xaml.
///
/// The row itself is not interactive: it is a plain container, not a button,
/// so it has no hover or pressed state and is not announced as a control. The
/// control inside it is given the row's title and explanation as its
/// accessible name and help text unless it sets its own.
/// </summary>
public class SettingCard : ContentControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(SettingCard), new PropertyMetadata(string.Empty, OnTextChanged));

    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(SettingCard), new PropertyMetadata(string.Empty, OnTextChanged));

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
        Focusable = false;
        IsTabStop = false;
    }

    protected override void OnContentChanged(object oldContent, object newContent)
    {
        base.OnContentChanged(oldContent, newContent);
        DescribeContent();
    }

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((SettingCard)d).DescribeContent();

    private void DescribeContent()
    {
        if (Content is not DependencyObject control || Content is Panel || Content is TextBlock) return;
        if (control.ReadLocalValue(AutomationProperties.NameProperty) == DependencyProperty.UnsetValue ||
            (string)control.GetValue(AutomationProperties.NameProperty) == _lastName)
        {
            _lastName = Title;
            AutomationProperties.SetName(control, Title);
        }
        AutomationProperties.SetHelpText(control, Description ?? string.Empty);
    }

    private string? _lastName;
}
