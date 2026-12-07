using UnityEngine;

namespace BitboxUI.Samples
{
    /// <summary>
    /// Bitbox UI dropdown demo: a settings panel of <see cref="PixelDropdown"/>s that change a preview box live.
    ///   - Theme recolours the preview box.
    ///   - Corners switches the preview between square, cut and rounded corners.
    ///   - Text Size switches the preview text's font scale (1x or 2x).
    ///   - Margin sets the space between the preview box's border and its text (PixelBox.Padding); the box
    ///     grows or shrinks to keep fitting its text.
    ///   - Difficulty (starts with nothing chosen, showing the placeholder) changes the preview's line.
    ///   - Accent is a long list (16 colours) that scrolls; it recolours the highlight, check mark and
    ///     selected border of the settings dropdowns, and the swatch next to it.
    ///   - Language, near the bottom of the screen, opens upward; it changes the greeting.
    /// A status line shows the last change.
    ///
    /// Controls: click a dropdown, or select it with the arrow keys and press Enter or Space. In the list: the
    /// mouse or Up/Down, Page Up/Down, Home/End or a letter moves the highlight; click or Enter picks; Esc or a
    /// click outside closes; the mouse wheel scrolls long lists.
    /// </summary>
    public class DropdownDemo : MonoBehaviour
    {
        public static readonly string[] ThemeNames = { "Midnight", "Parchment", "Terminal", "Sierra", "Ember" };

        // fill, border, text (the title bar uses the border colour, with fill-coloured title text)
        static readonly Color32[,] ThemeColors =
        {
            { new Color32(20, 24, 46, 255), new Color32(230, 180, 80, 255), new Color32(235, 235, 245, 255) },
            { new Color32(232, 214, 170, 255), new Color32(92, 58, 30, 255), new Color32(64, 40, 20, 255) },
            { new Color32(6, 14, 8, 255), new Color32(90, 230, 120, 255), new Color32(90, 230, 120, 255) },
            { new Color32(255, 255, 255, 255), new Color32(40, 40, 120, 255), new Color32(0, 0, 0, 255) },
            { new Color32(46, 16, 12, 255), new Color32(240, 120, 50, 255), new Color32(255, 220, 190, 255) },
        };

        public static readonly string[] CornerNames = { "Square", "Cut", "Rounded" };

        public static readonly string[] TextSizeNames = { "Small", "Large" };

        public static readonly string[] MarginNames = { "Tight", "Normal", "Roomy", "Spacious" };

        /// <summary>The preview box's padding for each Margin option, in simulated pixels.</summary>
        static readonly int[] MarginPixels = { 1, 3, 6, 10 };

        /// <summary>Index of Normal (3 px), the starting margin.</summary>
        public const int DefaultMargin = 1;

        public static readonly string[] DifficultyNames = { "Story", "Easy", "Normal", "Hard", "Nightmare" };

        static readonly string[] DifficultyLines =
        {
            "Relax and enjoy the tale. Nothing here can hurt you.",
            "The river is calm tonight. I'll row slowly.",
            "The river is high tonight. Mind the rocks.",
            "The river is wild tonight. One wrong step and you swim.",
            "There is no river. Only the dark, and it is hungry.",
        };

        public static readonly string[] AccentNames =
        {
            "Black", "Dark Blue", "Dark Purple", "Dark Green", "Brown", "Dark Grey", "Light Grey", "White",
            "Red", "Orange", "Yellow", "Green", "Blue", "Lavender", "Pink", "Peach",
        };

        static readonly Color32[] AccentColors =
        {
            new Color32(0, 0, 0, 255), new Color32(29, 43, 83, 255), new Color32(126, 37, 83, 255),
            new Color32(0, 135, 81, 255), new Color32(171, 82, 54, 255), new Color32(95, 87, 79, 255),
            new Color32(194, 195, 199, 255), new Color32(255, 241, 232, 255), new Color32(255, 0, 77, 255),
            new Color32(255, 163, 0, 255), new Color32(255, 236, 39, 255), new Color32(0, 228, 54, 255),
            new Color32(41, 173, 255, 255), new Color32(131, 118, 156, 255), new Color32(255, 119, 168, 255),
            new Color32(255, 204, 170, 255),
        };

        /// <summary>Index of Orange, the starting accent.</summary>
        public const int DefaultAccent = 9;

        public static readonly string[] LanguageNames =
        {
            "English", "French", "Spanish", "German", "Italian", "Portuguese", "Dutch", "Swedish", "Norwegian",
            "Finnish", "Polish", "Czech", "Turkish", "Swahili", "Hawaiian", "Maori", "Welsh", "Irish",
            "Indonesian", "Esperanto",
        };

        static readonly string[] Greetings =
        {
            "Hello", "Bonjour", "Hola", "Hallo", "Ciao", "Ola", "Hoi", "Hej", "Hei", "Moi", "Czesc", "Ahoj",
            "Merhaba", "Jambo", "Aloha", "Kia ora", "Shwmae", "Dia duit", "Halo", "Saluton",
        };

        [Header("Settings")]
        [SerializeField] PixelDropdown theme;
        [SerializeField] PixelDropdown corners;
        [SerializeField] PixelDropdown textSize;
        [SerializeField] PixelDropdown margin;
        [SerializeField] PixelDropdown difficulty;
        [SerializeField] PixelDropdown accent;
        [SerializeField] PixelDropdown language;

        [Header("Targets")]
        [SerializeField] PixelBox preview;
        [SerializeField] PixelText previewText;
        [Tooltip("Filled with the accent colour.")]
        [SerializeField] PixelBox accentSwatch;
        [Tooltip("Dropdowns whose highlight, check mark and selected border follow the accent colour.")]
        [SerializeField] PixelDropdown[] accentTargets = new PixelDropdown[0];
        [SerializeField] PixelText status;

        string _textColor = "EBEBF5";

        void Start()
        {
            Listen(theme, i => ApplyTheme(i));
            Listen(corners, ApplyCorners);
            Listen(textSize, i => { if (previewText) previewText.FontScale = i + 1; });
            Listen(margin, ApplyMargin);
            Listen(difficulty, _ => UpdatePreviewText());
            Listen(accent, ApplyAccent);
            Listen(language, _ => UpdatePreviewText());

            // Show the starting choices.
            if (theme) ApplyTheme(theme.Value);
            if (corners) ApplyCorners(corners.Value);
            if (textSize && previewText) previewText.FontScale = Mathf.Max(0, textSize.Value) + 1;
            if (margin) ApplyMargin(margin.Value);
            if (accent) ApplyAccent(accent.Value);
            UpdatePreviewText();
            if (status) status.Value = "Last change: none yet";
        }

        void Listen(PixelDropdown dropdown, System.Action<int> apply)
        {
            if (!dropdown) return;
            string setting = dropdown.name.Replace(" Dropdown", "");
            dropdown.onValueChanged.AddListener(i =>
            {
                apply(i);
                if (status) status.Value = $"Last change: {setting} -> {dropdown.SelectedText}";
            });
        }

        void ApplyTheme(int i)
        {
            if (!preview || i < 0 || i >= ThemeColors.GetLength(0)) return;
            Color fill = ThemeColors[i, 0], border = ThemeColors[i, 1], text = ThemeColors[i, 2];
            preview.FillColor = fill;
            preview.BorderColor = border;
            preview.TitleTextColor = fill;
            _textColor = ColorUtility.ToHtmlStringRGB(text);
            UpdatePreviewText();
        }

        void ApplyCorners(int i)
        {
            if (!preview || i < 0) return;
            preview.CutCorners = i == 1;
            preview.CornerRadius = i == 2 ? 3 : 0;
        }

        void ApplyMargin(int i)
        {
            // PixelAutoHeight on the preview refits its height to the new padding by itself.
            if (preview && i >= 0 && i < MarginPixels.Length) preview.Padding = MarginPixels[i];
        }

        void ApplyAccent(int i)
        {
            if (i < 0 || i >= AccentColors.Length) return;
            Color c = AccentColors[i];
            if (accentSwatch) accentSwatch.FillColor = c;

            // Dark text on light accents, white on dark ones.
            float luminance = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
            Color onAccent = luminance > 0.5f ? (Color)new Color32(20, 24, 46, 255) : Color.white;
            foreach (var dd in accentTargets)
            {
                if (!dd) continue;
                dd.HighlightColor = c;
                dd.HighlightTextColor = onAccent;
                dd.CheckColor = c;
                var selected = dd.SelectedColors;
                selected.border = c;
                dd.SelectedColors = selected;
                var pressed = dd.PressedColors;
                pressed.border = c;
                dd.PressedColors = pressed;
            }
        }

        void UpdatePreviewText()
        {
            if (!previewText) return;
            int lang = language ? Mathf.Clamp(language.Value, 0, Greetings.Length - 1) : 0;
            // Difficulty starts unset (its placeholder shows): use Normal until one is chosen.
            int diff = difficulty && difficulty.Value >= 0 ? Mathf.Min(difficulty.Value, DifficultyLines.Length - 1) : 2;
            previewText.Value = $"<color=#{_textColor}>{Greetings[lang]}, traveller! {DifficultyLines[diff]}</color>";
        }
    }
}
