using System.Text;

namespace ConceptHaus.Fighting.Net
{
    /// <summary>Cleans what players type before it is sent to the lobby.</summary>
    public static class LobbyText
    {
        public const int MaxNameLength = 24;

        /// <summary>Printable, trimmed and at most <see cref="MaxNameLength"/> characters; the fallback when nothing is left.</summary>
        public static string CleanName(string text, string fallback)
        {
            var sb = new StringBuilder();
            foreach (char c in text ?? "")
            {
                // Angle brackets would be read as rich text tags by the labels that show the name.
                if (char.IsControl(c) || c == '<' || c == '>') continue;
                sb.Append(c);
            }
            string clean = sb.ToString().Trim();
            if (clean.Length > MaxNameLength) clean = clean.Substring(0, MaxNameLength).TrimEnd();
            return clean.Length > 0 ? clean : fallback;
        }

        /// <summary>Join codes are letters and digits, shown in capitals. Spaces and dashes from pasting are dropped.</summary>
        public static string CleanCode(string text)
        {
            var sb = new StringBuilder();
            foreach (char c in text ?? "")
                if (c < 128 && char.IsLetterOrDigit(c)) sb.Append(char.ToUpperInvariant(c));
            return sb.ToString();
        }
    }
}
