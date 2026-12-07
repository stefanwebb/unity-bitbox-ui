using TMPro;
using UnityEngine;

namespace BitboxUI
{
    /// <summary>
    /// A scrollable text box: a <see cref="PixelBox"/> of fixed size whose Content holds a
    /// <see cref="PixelScrollView"/> with one word-wrapped <see cref="PixelText"/>. The text is kept exactly
    /// as tall as its wrapped lines, so the view scrolls through it; set it with <see cref="Value"/> or add
    /// to it with <see cref="Append"/> / <see cref="AppendLine"/>.
    ///
    /// Build one with <see cref="Create"/> or <see cref="AddTo"/> (or <i>GameObject &gt; UI &gt; Bitbox UI &gt;
    /// Scroll Text Box</i>). The box doesn't grow with its text; size it with <see cref="SetVisibleLines"/>
    /// or its RectTransform.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PixelBox))]
    public class PixelScrollText : MonoBehaviour
    {
        [Tooltip("The scroll view. Empty = the first PixelScrollView under the box's Content.")]
        [SerializeField] PixelScrollView view;
        [Tooltip("The scrolling text. Empty = the first PixelText in the scroll view's Content.")]
        [SerializeField] PixelText text;
        [Tooltip("Put the scrollbar in the box's padding, against the border, instead of next to the text.")]
        [SerializeField] bool scrollbarInPadding = true;

        PixelBox _box;
        DrivenRectTransformTracker _tracker;
        RectTransform _trackedView, _trackedText;
        PixelScrollView _subscribed;

        // Last measured inputs, so the text is only re-measured when something relevant changed.
        string _lastText;
        float _lastWidth = -1f, _lastFontSize, _lastLineSpacing;
        TMP_FontAsset _lastFont;
        int _textHeight;
        bool _fitting;

        public PixelBox Box => _box ? _box : (_box = GetComponent<PixelBox>());

        public PixelScrollView View
        {
            get
            {
                if (view) return view;
                var content = Box.Content;
                return view = content ? content.GetComponentInChildren<PixelScrollView>(true) : null;
            }
            set { view = value; Fit(true); }
        }

        /// <summary>The scrolling text element.</summary>
        public PixelText Text
        {
            get
            {
                if (text) return text;
                var v = View;
                return text = v ? v.Content.GetComponentInChildren<PixelText>(true) : null;
            }
            set { text = value; Fit(true); }
        }

        /// <summary>The whole text. Setting it re-wraps and re-measures at once (Stick To Bottom follows it).</summary>
        public string Value
        {
            get => Text ? Text.Value : "";
            set { if (!Text) return; Text.Value = value ?? ""; Fit(true); }
        }

        public bool ScrollbarInPadding { get => scrollbarInPadding; set { scrollbarInPadding = value; Fit(true); } }

        /// <summary>Height of one line of the text in simulated pixels (12 for m5x7 at scale 1).</summary>
        public int LineHeight => Text ? Mathf.Max(1, Mathf.RoundToInt(PixelAutoHeight.LineHeight(Text.Text))) : 12;

        /// <summary>Height of the wrapped text in simulated pixels.</summary>
        public int TextHeight => _textHeight;

        /// <summary>Add <paramref name="more"/> to the end of the text.</summary>
        public void Append(string more)
        {
            if (string.IsNullOrEmpty(more) || !Text) return;
            Text.Value += more;
            Fit(true);
        }

        /// <summary>Add <paramref name="line"/> as a new line (no line break before it when the text is empty).</summary>
        public void AppendLine(string line)
        {
            if (!Text) return;
            string current = Text.Value;
            Text.Value = string.IsNullOrEmpty(current) ? line ?? "" : current + "\n" + line;
            Fit(true);
        }

        public void Clear() => Value = "";

        /// <summary>
        /// Set the box's height to show exactly <paramref name="lines"/> lines of text (plus its border,
        /// padding and title bar). Needs a box whose height isn't stretched by its anchors.
        /// </summary>
        public void SetVisibleLines(int lines)
        {
            var box = Box;
            int h = Mathf.Max(1, lines) * LineHeight + box.InsetTop + box.InsetBottom;
            box.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
            Fit(true);
        }

        /// <summary>
        /// Create a scroll text box: a box at <paramref name="x"/>,<paramref name="y"/> (top-left, simulated
        /// pixels, in <paramref name="parent"/> or the canvas's SafeArea) <paramref name="width"/> wide and
        /// tall enough for <paramref name="lines"/> lines, with a white 1px border, a dark fill and padding 2.
        /// Restyle it through <see cref="Box"/>, <see cref="Text"/> and <see cref="View"/>.
        /// </summary>
        public static PixelScrollText Create(PixelCanvas canvas, int x, int y, int width, int lines, string text = "",
                                             RectTransform parent = null, string name = "Scroll Text Box")
        {
            var box = canvas.CreateBox(x, y, width, Mathf.Max(1, lines) * 12 + 6, 1, Color.white,
                                       new Color(0.1f, 0.1f, 0.2f, 1f), 2, parent, name);
            var st = AddTo(box, text);
            st.SetVisibleLines(lines);
            return st;
        }

        /// <summary>
        /// Turn <paramref name="box"/> into a scroll text box: add a <see cref="PixelScrollView"/> (with a
        /// scrollbar) filling its Content, a word-wrapped <see cref="PixelText"/> in the view, and this component.
        /// The box keeps its size.
        /// </summary>
        public static PixelScrollText AddTo(PixelBox box, string text = "", Color? textColor = null, int fontScale = 1)
        {
            var pc = box.GetComponentInParent<PixelCanvas>();
            var view = PixelScrollView.Create(box.Content);
            PixelText pt = pc ? pc.CreateText(text ?? "", 0, 0, 0, 0, textColor ?? Color.white, fontScale,
                                              TextAlignmentOptions.TopLeft, view.Content, "Text")
                              : null;
            if (!box.TryGetComponent(out PixelScrollText st)) st = box.gameObject.AddComponent<PixelScrollText>();
            st.view = view;
            st.text = pt;
            st.Fit(true);
            return st;
        }

        // ------------------------------------------------------------------ lifecycle

        void OnEnable()
        {
            _lastWidth = -1f;
            Fit(true);
        }

        void OnDisable()
        {
            _tracker.Clear();
            _trackedView = _trackedText = null;
            Subscribe(null);
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            // RectTransform changes aren't allowed inside OnValidate.
            UnityEditor.EditorApplication.delayCall += () => { if (this && isActiveAndEnabled) Fit(true); };
        }
#endif

        void LateUpdate() => Fit(false);

        void OnViewportResized() => Fit(false);

        void Subscribe(PixelScrollView v)
        {
            if (v == _subscribed) return;
            if (_subscribed) _subscribed.ViewportResized -= OnViewportResized;
            _subscribed = v;
            if (v) v.ViewportResized += OnViewportResized;
        }

        /// <summary>
        /// Lay out now: the scroll view fills the box's Content and the text fills the view's width, as tall
        /// as its wrapped lines. Runs automatically when the text, width or font changes.
        /// </summary>
        public void Fit(bool force = true)
        {
            if (_fitting) return;   // e.g. the view's layout reporting a resize that this fit caused
            _fitting = true;
            try { FitNow(force); }
            finally { _fitting = false; }
        }

        void FitNow(bool force)
        {
            var v = View;
            var pt = Text;
            if (!v || !pt) return;
            if (isActiveAndEnabled) Subscribe(v);

            var box = Box;
            var tmp = pt.Text;
            RectTransform viewRt = (RectTransform)v.transform;
            RectTransform textRt = tmp.rectTransform;
            Track(viewRt, textRt);

            // The scroll view fills the box's Content; its scrollbar can reach into the padding.
            SetRect(viewRt, Vector2.zero, Vector2.one, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            int outset = scrollbarInPadding ? box.Padding : 0;
            if (v.ScrollbarOutset != outset) v.ScrollbarOutset = outset;

            if (tmp.textWrappingMode != TextWrappingModes.Normal) tmp.textWrappingMode = TextWrappingModes.Normal;
            if (tmp.overflowMode != TextOverflowModes.Overflow) tmp.overflowMode = TextOverflowModes.Overflow;

            // Full width of the view's Content, from its top; the height is measured below.
            SetRect(textRt, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, 1f), Vector2.zero,
                    new Vector2(0f, textRt.sizeDelta.y));

            float width = textRt.rect.width;
            if (!force && tmp.text == _lastText && width == _lastWidth && tmp.fontSize == _lastFontSize &&
                tmp.lineSpacing == _lastLineSpacing && tmp.font == _lastFont)
                return;
            _lastText = tmp.text;
            _lastWidth = width;
            _lastFontSize = tmp.fontSize;
            _lastLineSpacing = tmp.lineSpacing;
            _lastFont = tmp.font;

            _textHeight = MeasureHeight(tmp, width);
            var size = new Vector2(0f, _textHeight);
            if (textRt.sizeDelta != size) textRt.sizeDelta = size;
            v.ContentChanged();
        }

        /// <summary>
        /// Height in whole simulated pixels that <paramref name="tmp"/>'s text takes when wrapped at
        /// <paramref name="width"/>, measured the way it's drawn (after PixelText's character substitutions).
        /// </summary>
        public static int MeasureHeight(TextMeshProUGUI tmp, float width)
        {
            if (!tmp || string.IsNullOrEmpty(tmp.text) || width <= 0f) return 0;
            // GetPreferredValues(string) skips TMP's text preprocessor, so apply it here.
            string measured = tmp.textPreprocessor != null ? tmp.textPreprocessor.PreprocessText(tmp.text) : tmp.text;
            return Mathf.Max(0, Mathf.CeilToInt(tmp.GetPreferredValues(measured, width, 0f).y - 0.01f));
        }

        void Track(RectTransform viewRt, RectTransform textRt)
        {
            if (viewRt == _trackedView && textRt == _trackedText) return;
            const DrivenTransformProperties props =
                DrivenTransformProperties.Anchors | DrivenTransformProperties.Pivot |
                DrivenTransformProperties.AnchoredPosition | DrivenTransformProperties.SizeDelta;
            _tracker.Clear();
            _tracker.Add(this, viewRt, props);
            _tracker.Add(this, textRt, props);
            _trackedView = viewRt;
            _trackedText = textRt;
        }

        static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            if (rt.anchorMin != anchorMin) rt.anchorMin = anchorMin;
            if (rt.anchorMax != anchorMax) rt.anchorMax = anchorMax;
            if (rt.pivot != pivot) rt.pivot = pivot;
            if (rt.sizeDelta != size) rt.sizeDelta = size;
            if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
        }
    }
}
