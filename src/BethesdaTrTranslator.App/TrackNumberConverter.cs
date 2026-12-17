using System;
using System.Globalization;
using System.Windows.Data;

namespace BethesdaTrTranslator.App
{
    /// <summary>ListBox satırının AlternationIndex değerini 1 tabanlı sıra numarasına çevirir.</summary>
    internal sealed class TrackNumberConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is int i ? (i + 1).ToString(CultureInfo.InvariantCulture) : string.Empty;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}