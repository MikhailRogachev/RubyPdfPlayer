using System.Windows;
using System.Windows.Controls;

namespace RubyPdfPlayer.UI;

/// <summary>Makes the text of a <see cref="PasswordBox"/> bindable, so a key is never visible while it is entered.</summary>
public static class PasswordText
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.RegisterAttached(
        "Value", typeof(string), typeof(PasswordText),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

    public static string? GetValue(DependencyObject element) => (string?)element.GetValue(ValueProperty);

    public static void SetValue(DependencyObject element, string? value) => element.SetValue(ValueProperty, value);

    private static void OnValueChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        var box = (PasswordBox)element;
        box.PasswordChanged -= OnPasswordChanged;
        var value = (string?)e.NewValue ?? string.Empty;
        if (box.Password != value)
        {
            box.Password = value;
        }

        box.PasswordChanged += OnPasswordChanged;
    }

    private static void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        var box = (PasswordBox)sender;
        box.SetCurrentValue(ValueProperty, box.Password);
    }
}
