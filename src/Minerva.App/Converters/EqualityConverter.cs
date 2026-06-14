using System.Globalization;
using System.Windows.Data;

namespace Minerva.App.Converters;

/// <summary>
/// Returns true when the bound value equals the converter parameter. Useful for RadioButton IsChecked bindings.
/// </summary>
[ValueConversion(typeof(object), typeof(bool))]
public class EqualityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value?.ToString() == parameter?.ToString();

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is true) return parameter?.ToString() ?? string.Empty;
        return Binding.DoNothing;
    }
}
