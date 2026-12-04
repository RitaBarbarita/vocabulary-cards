using System;
using System.Globalization;
using System.Windows.Data;

namespace Vocab
{
    // Dims the star in the table for cards that are not favorites.
    public sealed class FavoriteOpacity : IValueConverter
    {
        public object Convert(object value, Type target, object parameter, CultureInfo culture)
        {
            return value is bool && (bool)value ? 1.0 : 0.4;
        }

        public object ConvertBack(object value, Type target, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
