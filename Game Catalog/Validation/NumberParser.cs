using System.Globalization;

namespace Game_Catalog.Validation
{
    /// <summary>
    /// Parses numbers typed by the user, independent of the system culture:
    /// digits only, a fraction may use either a comma or a dot. Signs, spaces inside
    /// and thousands separators are not numbers here.
    /// </summary>
    public static class NumberParser
    {
        /// <summary> A whole number of digits only, e.g. a year or a rating. </summary>
        public static bool TryParseInteger(string text, out int value) =>
            int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value);

        /// <summary> A number with an optional fraction, e.g. a size in GB or hours. </summary>
        public static bool TryParseDecimal(string text, out double value)
        {
            value = 0;
            string normalized = text.Trim().Replace(',', '.');
            return double.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)
                && double.IsFinite(value);
        }
    }
}
