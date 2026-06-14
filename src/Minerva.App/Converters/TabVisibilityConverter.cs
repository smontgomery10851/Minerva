using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Minerva.App.Converters;

/// <summary>
/// Returns Visible when the bound value (as string) equals the ConverterParameter.
/// Use for tab content panel switching: Visibility="{Binding SelectedTab, Converter=..., ConverterParameter=0}"
/// </summary>
[ValueConversion(typeof(object), typeof(Visibility))]
public class TabVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value?.ToString() == parameter?.ToString() ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
