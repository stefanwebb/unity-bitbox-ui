using TMPro;
using UnityEngine;

namespace BitboxUI
{
    /// <summary>
    /// Constrains a TextMeshProUGUI to the simulated pixel grid:
    /// - uses the pixel font from the enclosing <see cref="PixelCanvas"/>
    /// - font size is locked to a whole multiple of the font's native pixel size
    /// - every glyph quad is snapped to the grid after layout, so any alignment, spacing or
    ///   line height still lands glyphs on whole simulated pixels.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TextMeshProUGUI), typeof(PixelSnap))]
    public class PixelText : MonoBehaviour
    {
        /// <summary>Native size assumed for non-bitmap (SDF) fonts; m5x7's native size.</summary>
        public const int DefaultNativePointSize = 16;

        [Tooltip("Font for this text. Empty = the PixelCanvas's pixel font. Use a bitmap asset made with " +
                 "Assets > Create > Bitbox UI > Pixel Font Asset so it stays crisp and on the grid.")]
        [SerializeField, PixelFont] TMP_FontAsset fontOverride;

        [Tooltip("Simulated pixels per font pixel (1 = native size, 7px tall capitals).")]
        [SerializeField, Min(1)] int fontScale = 1;

        [Tooltip("Swap characters the pixel font doesn't have for look-alikes (— → -, “ → \") or the placeholder, " +
                 "instead of letting TMP draw them from a smooth fallback font that breaks the pixel grid.")]
        [SerializeField] bool replaceMissingCharacters = true;
        [Tooltip("Shown for characters with no pixel-font equivalent.")]
        [SerializeField] char missingCharacter = '?';

        TextMeshProUGUI _tmp;
        PixelFontFilter _filter;
        PixelSnap _snap;
        Vector2 _gridPhase = new Vector2(float.NaN, float.NaN);
        bool[][] _snapped = new bool[1][];

        public TextMeshProUGUI Text => _tmp ? _tmp : (_tmp = GetComponent<TextMeshProUGUI>());
        public int FontScale { get => fontScale; set { fontScale = Mathf.Max(1, value); Configure(); } }

        /// <summary>Font used instead of the canvas font (null = canvas font).</summary>
        public TMP_FontAsset FontOverride { get => fontOverride; set { fontOverride = value; Configure(); } }

        /// <summary>
        /// Point size at which one font pixel is one simulated pixel; may be fractional (e.g. 8.8). Bitmap
        /// assets from the Bitbox UI importer store it as the face's point size; SDF assets have no pixel
        /// grid, so a default is used.
        /// </summary>
        public static float NativePointSize(TMP_FontAsset font)
        {
            if (font && IsBitmap(font) && font.faceInfo.pointSize > 0f)
                return font.faceInfo.pointSize;
            return DefaultNativePointSize;
        }

        /// <summary>Simulated pixels per face-metric unit at <paramref name="fontSize"/> (TMP's own scale).</summary>
        public static float UnitScale(TMP_FontAsset font, float fontSize)
        {
            if (!font || font.faceInfo.pointSize <= 0f) return 0f;
            return fontSize / font.faceInfo.pointSize * (font.faceInfo.scale > 0f ? font.faceInfo.scale : 1f);
        }

        public static bool IsBitmap(TMP_FontAsset font) =>
            font && !font.atlasRenderMode.ToString().StartsWith("SDF");

        TMP_FontAsset _warnedFont;
        TMP_FontAsset _appliedFont;   // font this component last assigned to the TMP component

        /// <summary>Align this text's rect within its parent. See <see cref="PixelLayout.Place"/>.</summary>
        public void Place(HAlign h, VAlign v, int x, int y, int width, int height)
            => PixelLayout.Place((RectTransform)transform, h, v, x, y, width, height);

        /// <summary>True for a PixelBox's title text, whose font is set by the box's Title Font.</summary>
        public bool IsDrivenByBox()
        {
            var box = transform.parent ? transform.parent.GetComponent<PixelBox>() : null;
            return box && box.TitleText == this;
        }

        /// <summary>Shortcut for Text.text.</summary>
        public string Value { get => Text.text; set => Text.text = value; }

        void OnEnable()
        {
            _snap = GetComponent<PixelSnap>();
            Text.OnPreRenderText += SnapGlyphs;
            Configure();
        }

        void OnDisable()
        {
            if (_tmp) _tmp.OnPreRenderText -= SnapGlyphs;
        }

        void OnValidate()
        {
            fontScale = Mathf.Max(1, fontScale);
            if (isActiveAndEnabled) Configure();
        }

        void LateUpdate()
        {
            Configure();

            // If the rect's sub-pixel phase relative to the grid changed since the mesh was built
            // (e.g. pivot/size changed), rebuild so glyphs re-snap.
            if (GridPhase() != _gridPhase) Text.SetVerticesDirty();
        }

        void Configure()
        {
            var tmp = Text;
            var pc = _snap ? _snap.Canvas : GetComponentInParent<PixelCanvas>();
            // Someone changed the font on the TextMeshPro component itself (its inspector or tmp.font):
            // keep it as this text's font instead of reverting it.
            if (_appliedFont && tmp.font && tmp.font != _appliedFont && !IsDrivenByBox()) fontOverride = tmp.font;

            TMP_FontAsset font = fontOverride ? fontOverride : (pc ? pc.Font : null);
            if (font && tmp.font != font) tmp.font = font;
            _appliedFont = tmp.font;
            if (fontOverride && !IsBitmap(fontOverride) && _warnedFont != fontOverride)
            {
                _warnedFont = fontOverride;
                Debug.LogWarning($"[Bitbox UI] {fontOverride.name} is an SDF font, so it won't be pixel-crisp or sized " +
                                 "to the grid. Make a bitmap version with Assets > Create > Bitbox UI > Pixel Font Asset.", this);
            }
            ConfigureFilter(tmp);

            float size = NativePointSize(tmp.font) * fontScale;
            if (tmp.fontSize != size) tmp.fontSize = size;
            if (tmp.enableAutoSizing) tmp.enableAutoSizing = false;
            if (tmp.extraPadding) tmp.extraPadding = false;
            // Faux bold/italic shift glyph geometry by fractional amounts and smear pixels.
            var style = tmp.fontStyle & ~(FontStyles.Bold | FontStyles.Italic);
            if (style != tmp.fontStyle) tmp.fontStyle = style;
        }

        void ConfigureFilter(TextMeshProUGUI tmp)
        {
            bool reparse = false;
            if (replaceMissingCharacters)
            {
                if (_filter == null || _filter.Font != tmp.font)
                {
                    _filter = new PixelFontFilter(tmp.font, missingCharacter);
                    reparse = true;
                }
                else if (_filter.Placeholder != missingCharacter)
                {
                    _filter.Placeholder = missingCharacter;
                    reparse = true;
                }
                if (!ReferenceEquals(tmp.textPreprocessor, _filter)) { tmp.textPreprocessor = _filter; reparse = true; }
            }
            else if (_filter != null && ReferenceEquals(tmp.textPreprocessor, _filter))
            {
                tmp.textPreprocessor = null;
                _filter = null;
                reparse = true;
            }

            // Assigning a preprocessor doesn't re-parse text that's already been parsed.
            if (reparse && tmp.isActiveAndEnabled) tmp.ForceMeshUpdate(false, true);
        }

        /// <summary>Fractional offset of the display grid in this rect's local space.</summary>
        Vector2 GridPhase()
        {
            var pc = _snap ? _snap.Canvas : null;
            if (!pc) return Vector2.zero;
            Vector3 origin = transform.InverseTransformPoint(pc.Display.TransformPoint(Vector3.zero));
            return new Vector2(Frac(origin.x), Frac(origin.y));
        }

        void SnapGlyphs(TMP_TextInfo info)
        {
            Vector2 phase = GridPhase();
            _gridPhase = phase;

            // 1. Character glyphs. TMP pads every bitmap glyph quad by 1 atlas texel on each side. With one
            //    texel per font pixel that padding is a whole pixel, but fonts baked at several texels per
            //    pixel (fractional native sizes, e.g. 8.8pt) have a fractional padding, and hinting can
            //    make a glyph bitmap a texel wider or narrower than a whole number of pixels. So snap the
            //    glyph's visible area (quad minus padding) to the grid and round its size to whole pixels.
            if (_snapped.Length < info.meshInfo.Length) _snapped = new bool[info.meshInfo.Length][];
            for (int m = 0; m < info.meshInfo.Length; m++)
            {
                int n = info.meshInfo[m].vertexCount;
                if (_snapped[m] == null || _snapped[m].Length < n) _snapped[m] = new bool[Mathf.Max(n, 64)];
                else System.Array.Clear(_snapped[m], 0, n);
            }

            for (int c = 0; c < info.characterCount; c++)
            {
                TMP_CharacterInfo ch = info.characterInfo[c];
                if (!ch.isVisible || ch.elementType != TMP_TextElementType.Character) continue;
                var verts = info.meshInfo[ch.materialReferenceIndex].vertices;
                int i = ch.vertexIndex;
                if (verts == null || i + 3 >= verts.Length) continue;

                float pad = IsBitmap(ch.fontAsset) ? ch.scale : 0f;   // 1 texel in local units
                float x0 = verts[i].x + pad, y0 = verts[i].y + pad;
                float x1 = verts[i + 2].x - pad, y1 = verts[i + 2].y - pad;

                float nx0 = PixelLayout.RoundPixel(x0 - phase.x) + phase.x;
                float ny0 = PixelLayout.RoundPixel(y0 - phase.y) + phase.y;
                float nx1 = nx0 + Mathf.Round(x1 - x0);
                float ny1 = ny0 + Mathf.Round(y1 - y0);

                float z = verts[i].z;
                verts[i]     = new Vector3(nx0 - pad, ny0 - pad, z);   // bottom-left
                verts[i + 1] = new Vector3(nx0 - pad, ny1 + pad, z);   // top-left
                verts[i + 2] = new Vector3(nx1 + pad, ny1 + pad, z);   // top-right
                verts[i + 3] = new Vector3(nx1 + pad, ny0 - pad, z);   // bottom-right
                var done = _snapped[ch.materialReferenceIndex];
                done[i] = done[i + 1] = done[i + 2] = done[i + 3] = true;
            }

            // 2. Everything else (underline/strikethrough segments, sprites): translate each quad so its
            //    bottom-left corner lands on the grid.
            for (int m = 0; m < info.meshInfo.Length; m++)
            {
                var verts = info.meshInfo[m].vertices;
                int count = info.meshInfo[m].vertexCount;
                if (verts == null) continue;

                for (int i = 0; i + 3 < count; i += 4)
                {
                    if (_snapped[m][i]) continue;
                    Vector3 bl = verts[i];
                    float dx = PixelLayout.RoundPixel(bl.x - phase.x) + phase.x - bl.x;
                    float dy = PixelLayout.RoundPixel(bl.y - phase.y) + phase.y - bl.y;
                    if (dx == 0f && dy == 0f) continue;
                    var d = new Vector3(dx, dy, 0f);
                    verts[i] += d; verts[i + 1] += d; verts[i + 2] += d; verts[i + 3] += d;
                }
            }
        }

        // Quantised so float noise doesn't register as a phase change.
        static float Frac(float v) { v = Mathf.Round(v * 1024f) / 1024f; return v - Mathf.Floor(v); }
    }
}
