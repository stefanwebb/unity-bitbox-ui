using TMPro;
using UnityEngine;

namespace BitboxUI
{
    /// <summary>
    /// Resizes a <see cref="PixelBox"/> vertically so it exactly fits its text as the number of lines
    /// changes (new text, wrapping at a different width, font scale changes).
    ///
    /// Height = text lines + any gap around the text inside Content + (border + padding) top and bottom.
    /// The box's pivot decides the growth direction: pivot y = 1 grows downward from the top edge,
    /// 0 grows upward from the bottom edge, 0.5 grows evenly from the middle.
    ///
    /// Only the height is driven; width, anchors and position are left alone. The box's vertical
    /// anchors must not be stretched (anchorMin.y == anchorMax.y), otherwise height is set by the parent.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PixelBox))]
    public class PixelAutoHeight : MonoBehaviour
    {
        [Tooltip("Text to fit. Empty = first PixelText inside the box's Content.")]
        [SerializeField] PixelText text;

        [Tooltip("Never shrink below this many lines (keeps empty boxes from collapsing).")]
        [SerializeField, Min(0)] int minLines = 1;

        [Tooltip("Stop growing after this many lines; further text overflows. 0 = unlimited.")]
        [SerializeField, Min(0)] int maxLines;

        PixelBox _box;
        bool _warnedStretched;

        // Last measured inputs, so text is only re-measured when something relevant changed.
        string _lastText;
        float _lastWidth = -1f, _lastFontSize, _lastLineSpacing, _lastExtra;
        int _lastInset = -1, _lastMin = -1, _lastMax = -1;

        public int MinLines { get => minLines; set { minLines = Mathf.Max(0, value); Fit(true); } }
        public int MaxLines { get => maxLines; set { maxLines = Mathf.Max(0, value); Fit(true); } }

        /// <summary>Number of lines the text currently lays out to (after wrapping).</summary>
        public int LineCount { get; private set; }

        PixelBox Box => _box ? _box : (_box = GetComponent<PixelBox>());

        public PixelText Target
        {
            get
            {
                if (text) return text;
                return Box.Content ? Box.Content.GetComponentInChildren<PixelText>(true) : null;
            }
            set { text = value; Fit(true); }
        }

        void OnEnable() => Fit(true);
        void LateUpdate() => Fit(false);

#if UNITY_EDITOR
        void OnValidate()
        {
            minLines = Mathf.Max(0, minLines);
            maxLines = Mathf.Max(0, maxLines);
            // RectTransform changes aren't allowed inside OnValidate.
            UnityEditor.EditorApplication.delayCall += () => { if (this) Fit(true); };
        }
#endif

        /// <summary>Resize now. Normally runs automatically every frame when its inputs change.</summary>
        public void Fit(bool force = true)
        {
            var box = Box;
            RectTransform rt = box.rectTransform;
            if (!Mathf.Approximately(rt.anchorMin.y, rt.anchorMax.y))
            {
                if (!_warnedStretched)
                {
                    Debug.LogWarning("[Bitbox UI] PixelAutoHeight needs non-stretched vertical anchors; " +
                                     "the parent is controlling this box's height.", this);
                    _warnedStretched = true;
                }
                return;
            }
            _warnedStretched = false;

            PixelText pt = Target;
            if (!pt) return;
            TextMeshProUGUI tmp = pt.Text;
            RectTransform textRt = tmp.rectTransform;
            RectTransform content = box.Content;

            int inset = box.InsetTop + box.InsetBottom; // title bar makes top and bottom differ
            float width = textRt.rect.width;
            // Space inside Content not covered by the text rect (0 when the text stretches to fill it).
            float extra = Mathf.Max(0f, content.rect.height - textRt.rect.height);

            if (!force && tmp.text == _lastText && width == _lastWidth && tmp.fontSize == _lastFontSize &&
                tmp.lineSpacing == _lastLineSpacing && inset == _lastInset && extra == _lastExtra &&
                minLines == _lastMin && maxLines == _lastMax)
                return;

            _lastText = tmp.text; _lastWidth = width; _lastFontSize = tmp.fontSize;
            _lastLineSpacing = tmp.lineSpacing; _lastInset = inset; _lastExtra = extra;
            _lastMin = minLines; _lastMax = maxLines;

            float lineHeight = LineHeight(tmp);
            float textHeight = 0f;
            LineCount = 0;
            if (!string.IsNullOrEmpty(tmp.text) && width > 0f)
            {
                // Lays the text out at the current width (wrapping included) without touching the mesh.
                // GetPreferredValues(string) skips TMP's text preprocessor, so apply it here to
                // measure what's actually drawn (e.g. PixelFontFilter's character substitutions).
                string measured = tmp.textPreprocessor != null ? tmp.textPreprocessor.PreprocessText(tmp.text) : tmp.text;
                textHeight = Mathf.Ceil(tmp.GetPreferredValues(measured, width, 0f).y - 0.01f);
                LineCount = lineHeight > 0f ? Mathf.RoundToInt(textHeight / lineHeight) : 0;
            }

            textHeight = Mathf.Max(textHeight, minLines * lineHeight);
            if (maxLines > 0) textHeight = Mathf.Min(textHeight, maxLines * lineHeight);

            float height = Mathf.Ceil(textHeight + extra) + inset;
            if (!Mathf.Approximately(rt.rect.height, height))
                rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        /// <summary>Height of one line in simulated pixels, matching TMP's own layout.</summary>
        internal static float LineHeight(TextMeshProUGUI tmp)
        {
            TMP_FontAsset font = tmp.font;
            if (!font || font.faceInfo.pointSize <= 0f) return 0f;
            float scale = PixelText.UnitScale(font, tmp.fontSize);
            // TMP's lineSpacing is in hundredths of an em (orthographic UI text).
            return font.faceInfo.lineHeight * scale + tmp.lineSpacing * 0.01f * tmp.fontSize;
        }
    }
}
