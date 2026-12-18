using System;
using System.Globalization;

namespace LinearSystemsWinFormsMono
{
    public static class NumberParser
    {
        public static bool TryParse(string text, out double value)
        {
            value = 0.0;
            if (string.IsNullOrWhiteSpace(text)) return false;

            string normalized = text.Trim();
            if (double.TryParse(normalized, NumberStyles.Float, CultureInfo.CurrentCulture, out value) ||
                double.TryParse(normalized.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                return !double.IsNaN(value) && !double.IsInfinity(value);
            }
            return false;
        }

        public static string Format(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return value.ToString(CultureInfo.InvariantCulture);
            return value.ToString("G17", CultureInfo.InvariantCulture);
        }
    }
}
