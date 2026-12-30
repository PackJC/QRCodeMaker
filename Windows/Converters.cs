using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace QRCodeMaker.Windows;

/// <summary>Ties each button of a group to the chosen value.</summary>
public sealed class IsChosen : IValueConverter
{
    public object Convert(object value, Type target, object parameter, CultureInfo culture) => Equals(value, parameter);
    public object ConvertBack(object value, Type target, object parameter, CultureInfo culture) => value is true ? parameter : Binding.DoNothing;
}

/// <summary>Shows something only while a certain value is chosen.</summary>
public sealed class ShowWhen : IValueConverter
{
    public object Convert(object value, Type target, object parameter, CultureInfo culture) => Equals(value, parameter) ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type target, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class ToBrush : IValueConverter
{
    public object Convert(object value, Type target, object parameter, CultureInfo culture) => new SolidColorBrush((Color)value);
    public object ConvertBack(object value, Type target, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
