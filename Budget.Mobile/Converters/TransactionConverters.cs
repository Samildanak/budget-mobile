using System.Globalization;

namespace Budget.Mobile.Converters
{
    // Converter pour la COULEUR (Vert si Revenu, Rouge si Dépense)
    public class AmountColorConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is bool estRevenu && estRevenu)
                return Colors.Green;

            return Colors.Red;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotImplementedException();
    }
}
