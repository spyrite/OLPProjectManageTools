using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace CalculationTools.Customs
{
    public class GroupBoxHeaderColorConverter : IValueConverter
    {
        // Выносим в static readonly, чтобы не создавать объект при каждом вызове Convert
        private static readonly BrushConverter BrushConverter = new BrushConverter();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return (bool)value switch
            {
                true => (Brush)BrushConverter.ConvertFromString("#41B1E1"),
                false => Brushes.Gray,
            };
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}