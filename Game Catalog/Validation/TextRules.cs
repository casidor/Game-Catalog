using System.Linq;
using System.Text;

namespace Game_Catalog.Validation
{
    /// <summary>
    /// Cleaning of text typed by the user before it is saved.
    /// Names are trimmed and their inner whitespace is collapsed, so " Hades  II " and "Hades II" are the same name;
    /// free text such as a description is only trimmed.
    /// </summary>
    public static class TextRules
    {
        /// <summary> Trims a name and collapses any run of whitespace inside it, line breaks included, to one space. </summary>
        public static string NormalizeName(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;

            var result = new StringBuilder(text.Length);
            var pendingSpace = false;

            foreach (var c in text)
            {
                if (char.IsWhiteSpace(c))
                {
                    pendingSpace = result.Length > 0;
                    continue;
                }
                if (pendingSpace)
                {
                    result.Append(' ');
                    pendingSpace = false;
                }
                result.Append(c);
            }
            return result.ToString();
        }

        /// <summary> Trims free text and unifies its line breaks; the text inside is kept as typed. </summary>
        public static string NormalizeFree(string? text) =>
            string.IsNullOrWhiteSpace(text)
                ? string.Empty
                : text.Replace("\r\n", "\n").Replace('\r', '\n').Trim();

        /// <summary>
        /// Shortens text to the given length, ending with the last whole sentence that fits.
        /// If that would leave less than half, cuts at the last space instead and adds an ellipsis.
        /// </summary>
        public static string Shorten(string text, int maxLength)
        {
            if (text.Length <= maxLength) return text;

            // A sentence ends with . ! or ? followed by whitespace, so "v1.5" is not an end
            for (var i = maxLength - 1; i >= maxLength / 2; i--)
            {
                if (text[i] is '.' or '!' or '?' && char.IsWhiteSpace(text[i + 1]))
                    return text[..(i + 1)];
            }

            var space = text.LastIndexOf(' ', maxLength - 2);
            var cut = space > 0 ? text[..space] : text[..(maxLength - 1)];
            return cut.TrimEnd() + "…";
        }

        /// <summary> True when the text has at least one letter or digit, so a name such as "---" is rejected. </summary>
        public static bool HasLetterOrDigit(string text) =>
            text.Any(char.IsLetterOrDigit);
    }
}
