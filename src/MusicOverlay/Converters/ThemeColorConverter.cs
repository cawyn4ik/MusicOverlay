using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace MusicOverlay.Converters;

public class ThemeColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string themeName && parameter is string brushName)
        {
            var themeFile = themeName switch
            {
                "Neon" => "Styles/NeonTheme.xaml",
                "Glass" => "Styles/GlassTheme.xaml",
                _ => "Styles/MinimalTheme.xaml"
            };

            try
            {
                var dict = new ResourceDictionary { Source = new Uri($"pack://application:,,,/{themeFile}", UriKind.Absolute) };
                if (dict.Contains(brushName))
                {
                    return dict[brushName];
                }
            }
            catch { }
        }

        return Brushes.Transparent;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
