using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace MusicOverlay.Converters;

public class SelectedThemeBorderConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length == 2 && values[0] is string currentTheme && values[1] is string selectedTheme)
        {
            if (currentTheme == selectedTheme)
            {
                return new SolidColorBrush(Color.FromRgb(0, 120, 215));
            }
        }
        return Brushes.Transparent;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
