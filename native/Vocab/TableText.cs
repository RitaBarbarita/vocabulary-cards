using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Data;

namespace Vocab
{
    // Shows lists as "a; b" and status codes as their labels in table cells.
    public sealed class TableText : IValueConverter
    {
        public object Convert(object value, Type target, object parameter, CultureInfo culture)
        {
            var list = value as IEnumerable<string>;
            if (list != null)
                return string.Join("; ", list);

            string text = System.Convert.ToString(value);
            return Defaults.Statuses.Contains(text) ? Defaults.Status(text) : text;
        }

        public object ConvertBack(object value, Type target, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
