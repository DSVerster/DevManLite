using System.Globalization;
using System.Windows.Data;

namespace DeviceManagerLite.Infrastructure;

/// <summary>
/// Lets a RadioButton bind to a string property:
/// IsChecked = (property == ConverterParameter); checking it writes the parameter back.
/// </summary>
public sealed class EqualsToBoolConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.Ordinal);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? parameter : Binding.DoNothing;
}
