using System.Collections.Generic;
using System.Text;
using TMPro;

namespace BitboxUI
{
    /// <summary>
    /// TMP text preprocessor that keeps text inside the pixel font: characters the font asset doesn't
    /// contain are swapped for a pixel-font look-alike (— → -, “ → ", … → ...) or a placeholder,
    /// instead of TMP pulling them from a smooth fallback font with different line metrics.
    ///
    /// Coverage is read from the font asset's serialized character table, not TMP's lookup cache,
    /// because TMP also caches characters it borrowed from fallback fonts in that cache.
    /// </summary>
    public class PixelFontFilter : ITextPreprocessor
    {
        static readonly Dictionary<char, string> Substitutes = new Dictionary<char, string>
        {
            { '—', "-" },   // — em dash
            { '–', "-" },   // – en dash
            { '‒', "-" },   // ‒ figure dash
            { '−', "-" },   // − minus
            { '…', "..." }, // … ellipsis
            { '‘', "'" },   // ‘
            { '’', "'" },   // ’
            { '‚', "," },   // ‚
            { '“', "\"" },  // “
            { '”', "\"" },  // ”
            { '„', "\"" },  // „
            { '•', "·" }, // • → · (falls through to '*' if · is missing too)
            { ' ', " " },   // no-break space
            { ' ', " " },   // thin space
            { '​', "" },    // zero-width space
        };

        readonly HashSet<uint> _available = new HashSet<uint>();
        readonly StringBuilder _sb = new StringBuilder();
        public char Placeholder { get; set; }
        public TMP_FontAsset Font { get; }

        public PixelFontFilter(TMP_FontAsset font, char placeholder = '?')
        {
            Font = font;
            Placeholder = placeholder;
            if (font != null)
                foreach (var c in font.characterTable)
                    _available.Add(c.unicode);
        }

        bool Has(char c) => c < 0x20 || _available.Contains(c); // keep control chars (\n, \t, …)

        public string PreprocessText(string text)
        {
            if (string.IsNullOrEmpty(text) || _available.Count == 0) return text;

            // Fast path: nothing to replace.
            bool clean = true;
            foreach (char c in text) if (!Has(c)) { clean = false; break; }
            if (clean) return text;

            _sb.Clear();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (Has(c)) { _sb.Append(c); continue; }

                // Emoji and other astral characters are surrogate pairs: one placeholder for the pair.
                if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    _sb.Append(Placeholder);
                    i++;
                    continue;
                }

                if (Substitutes.TryGetValue(c, out string sub))
                {
                    foreach (char s in sub) _sb.Append(Has(s) ? s : (s == '·' && Has('*') ? '*' : Placeholder));
                    continue;
                }

                _sb.Append(Placeholder);
            }
            return _sb.ToString();
        }
    }
}
