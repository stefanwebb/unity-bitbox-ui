using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BitboxUI
{
    public enum TitleAlign { Left, Center, Right }

    /// <summary>
    /// A box with a border whose thickness is a whole number of simulated pixels, an optional fill,
    /// an optional drop shadow and an optional solid title bar (border-coloured, with its own text).
    /// Put content (e.g. <see cref="PixelText"/>) under <see cref="Content"/>, which is inset by
    /// border + padding (and by the title bar at the top, when shown).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(CanvasRenderer), typeof(PixelSnap))]
    public class PixelBox : MaskableGraphic
    {
        [Tooltip("Border thickness in simulated pixels. 0 = no border.")]
        [SerializeField, Min(0)] int borderThickness = 1;
        [SerializeField] Color borderColor = Color.white;
        [Tooltip("Draw the inside of the box. Off = hollow (border only).")]
        [SerializeField] bool fill = true;
        [Tooltip("Inner fill colour (alpha is respected, so semi-transparent fills work).")]
        [SerializeField] Color fillColor = Color.black;
        [Tooltip("Gap between the border and Content, in simulated pixels.")]
        [SerializeField, Min(0)] int padding = 1;
        [Tooltip("Leave the corner pixels of the border empty for a softened, retro look.")]
        [SerializeField] bool cutCorners;
        [Tooltip("Round the corners as pixel-stepped quarter circles of this radius, in simulated pixels. " +
                 "0 = square (or cut) corners. Overrides Cut Corners. Keep it within border + padding + 1 " +
                 "or the curve can touch the Content.")]
        [SerializeField, Min(0)] int cornerRadius;

        [Header("Drop Shadow")]
        [SerializeField] bool shadow;
        [Tooltip("Shadow offset in simulated pixels: +x right, +y down.")]
        [SerializeField] Vector2Int shadowOffset = new Vector2Int(2, 2);
        [SerializeField] Color shadowColor = new Color(0f, 0f, 0f, 0.5f);

        [Header("Title Bar")]
        [Tooltip("Solid bar across the top of the box in the border colour. Replaces the top border.")]
        [SerializeField] bool titleBar;
        [Tooltip("Optional title text, drawn on the bar. Separate from the Content text.")]
        [SerializeField] string title = "";
        [Tooltip("Bar height in simulated pixels. 0 = auto (capital height + vertical padding × 2).")]
        [SerializeField, Min(0)] int titleBarHeight;
        [Tooltip("Gap above and below the title's capitals when the height is auto.")]
        [SerializeField, Min(0)] int titlePadding = 3;
        [Tooltip("Font for the title. Empty = the PixelCanvas's pixel font.")]
        [SerializeField, PixelFont] TMP_FontAsset titleFont;
        [SerializeField] TitleAlign titleAlignment = TitleAlign.Left;
        [SerializeField] Color titleTextColor = Color.black;
        [SerializeField, Min(1)] int titleFontScale = 1;

        [SerializeField, HideInInspector] RectTransform content;
        [SerializeField, HideInInspector] PixelText titleText;

        public int BorderThickness { get => borderThickness; set { borderThickness = Mathf.Max(0, value); Refresh(); } }
        public Color BorderColor { get => borderColor; set { borderColor = value; SetVerticesDirty(); } }
        public bool Fill { get => fill; set { fill = value; SetVerticesDirty(); } }
        public Color FillColor { get => fillColor; set { fillColor = value; SetVerticesDirty(); } }
        public int Padding { get => padding; set { padding = Mathf.Max(0, value); Refresh(); } }
        public bool CutCorners { get => cutCorners; set { cutCorners = value; SetVerticesDirty(); } }
        /// <summary>Corner radius in simulated pixels (0 = square). Overrides <see cref="CutCorners"/>.</summary>
        public int CornerRadius { get => cornerRadius; set { cornerRadius = Mathf.Max(0, value); SetVerticesDirty(); } }

        public bool Shadow { get => shadow; set { shadow = value; SetVerticesDirty(); } }
        public Vector2Int ShadowOffset { get => shadowOffset; set { shadowOffset = value; SetVerticesDirty(); } }
        public Color ShadowColor { get => shadowColor; set { shadowColor = value; SetVerticesDirty(); } }

        public bool TitleBar { get => titleBar; set { titleBar = value; Refresh(); } }
        public string Title { get => title; set { title = value ?? ""; Refresh(); } }
        public int TitleBarHeight { get => titleBarHeight; set { titleBarHeight = Mathf.Max(0, value); Refresh(); } }
        public int TitlePadding { get => titlePadding; set { titlePadding = Mathf.Max(0, value); Refresh(); } }
        public TitleAlign TitleAlignment { get => titleAlignment; set { titleAlignment = value; Refresh(); } }
        /// <summary>Title font (null = the canvas's pixel font).</summary>
        public TMP_FontAsset TitleFont { get => titleFont; set { titleFont = value; Refresh(); } }
        public Color TitleTextColor { get => titleTextColor; set { titleTextColor = value; Refresh(); } }
        public int TitleFontScale { get => titleFontScale; set { titleFontScale = Mathf.Max(1, value); Refresh(); } }

        /// <summary>Child rect inset by border + padding (and the title bar). Parent text/children here.</summary>
        public RectTransform Content { get { EnsureContent(); return content; } }

        /// <summary>The title bar's text element (null until a title bar has been shown).</summary>
        public PixelText TitleText => titleText;

        /// <summary>Height of the solid top band: the title bar when shown, else the top border.</summary>
        public int TopBandHeight => titleBar ? Mathf.Max(ResolvedTitleBarHeight(), borderThickness) : borderThickness;

        float _reveal = 1f;

        /// <summary>
        /// Fraction of the box's height that is drawn (0 = nothing, 1 = all), for appear/disappear
        /// animations; see <see cref="PixelBoxAnimator"/>. Only the drawing changes, not the rect, so
        /// layout and text wrapping stay put. The pivot sets where it grows from: pivot y 1 = top edge
        /// (unrolls downward), 0.5 = middle, 0 = bottom. Rounded to whole pixels. Not saved.
        /// </summary>
        public float Reveal
        {
            get => _reveal;
            set { value = Mathf.Clamp01(value); if (value != _reveal) { _reveal = value; SetVerticesDirty(); } }
        }

        Vector2Int _drawOffset;

        /// <summary>
        /// Shifts what's drawn by this many simulated pixels (+x right, +y down) without moving the rect,
        /// e.g. a pressed <see cref="PixelButton"/> moving down a pixel. The drop shadow stays where it is,
        /// so the box covers more of it (a shadow offset of (0, 1) disappears under an offset of (0, 1)).
        /// Content doesn't move. Not saved.
        /// </summary>
        public Vector2Int DrawOffset
        {
            get => _drawOffset;
            set { if (value != _drawOffset) { _drawOffset = value; SetVerticesDirty(); } }
        }

        /// <summary>Shadow offset relative to the drawn box: the shadow stays put while the box moves by
        /// <see cref="DrawOffset"/>, so each axis shrinks toward 0 (never past it).</summary>
        Vector2Int DrawnShadowOffset()
        {
            static int Axis(int s, int o) => s > 0 ? Mathf.Max(0, s - o) : s < 0 ? Mathf.Min(0, s - o) : 0;
            return _drawOffset == Vector2Int.zero ? shadowOffset
                 : new Vector2Int(Axis(shadowOffset.x, _drawOffset.x), Axis(shadowOffset.y, _drawOffset.y));
        }

        /// <summary>
        /// The rect actually drawn, in local space: the rect's edges rounded onto the display grid, then
        /// cut down to <see cref="Reveal"/> of its height. Width or height is 0 when nothing is drawn.
        /// </summary>
        public Rect DrawnRect()
        {
            Rect r = rectTransform.rect;
            Vector2 min = Snap ? Snap.ToGrid(r.min) : r.min;
            Vector2 max = Snap ? Snap.ToGrid(r.max) : r.max;
            float w = Mathf.Max(0f, Mathf.Round(max.x - min.x));
            float h = Mathf.Max(0f, Mathf.Round(max.y - min.y));
            float y1 = min.y + h;
            if (_reveal < 1f)
            {
                float shown = Mathf.Round(h * _reveal);
                float cutTop = Mathf.Round((h - shown) * (1f - rectTransform.pivot.y));
                y1 -= cutTop;
                h = shown;
            }
            return new Rect(min.x, y1 - h, w, h);
        }

        /// <summary>Distance from each outer edge to Content.</summary>
        public int InsetTop => TopBandHeight + padding;
        public int InsetBottom => borderThickness + padding;
        public int InsetLeft => borderThickness + padding;
        public int InsetRight => borderThickness + padding;

        /// <summary>Show a drop shadow. Offset is in simulated pixels, +y down.</summary>
        public void SetShadow(int offsetX = 2, int offsetY = 2, Color? color = null)
        {
            shadow = true;
            shadowOffset = new Vector2Int(offsetX, offsetY);
            shadowColor = color ?? new Color(0f, 0f, 0f, 0.5f);
            SetVerticesDirty();
        }

        /// <summary>Show a title bar with optional text.</summary>
        public void SetTitleBar(string text = "", TitleAlign alignment = TitleAlign.Left, Color? textColor = null,
                                int height = 0, int fontScale = 1, TMP_FontAsset font = null)
        {
            titleBar = true;
            titleFont = font;
            title = text ?? "";
            titleAlignment = alignment;
            titleTextColor = textColor ?? Color.black;
            titleBarHeight = Mathf.Max(0, height);
            titleFontScale = Mathf.Max(1, fontScale);
            Refresh();
        }

        /// <summary>Align this box within its parent. See <see cref="PixelLayout.Place"/>.</summary>
        public void Place(HAlign h, VAlign v, int x, int y, int width, int height)
            => PixelLayout.Place(rectTransform, h, v, x, y, width, height);

        /// <summary>Make this box's height follow its text (adds or reuses a <see cref="PixelAutoHeight"/>).</summary>
        public PixelAutoHeight FitHeightToText(int minLines = 1, int maxLines = 0)
        {
            if (!TryGetComponent(out PixelAutoHeight fit)) fit = gameObject.AddComponent<PixelAutoHeight>();
            fit.MinLines = minLines;
            fit.MaxLines = maxLines;
            return fit;
        }

        /// <summary>Convenience: add text filling the box's content area.</summary>
        public PixelText AddText(string text, Color? color = null, int fontScale = 1,
                                 TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            var pc = GetComponentInParent<PixelCanvas>();
            return pc.CreateText(text, 0, 0, 0, 0, color, fontScale, alignment, Content);
        }

        PixelSnap _snap;
        Vector2 _builtPhase = new Vector2(float.NaN, float.NaN);

        PixelSnap Snap => _snap ? _snap : (_snap = GetComponent<PixelSnap>());

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
            Refresh();
        }

        void LateUpdate()
        {
            // The mesh is snapped for the rect's current sub-pixel position on the grid. If that
            // changed (moved, resized, parent resized), rebuild so the box re-snaps.
            if (CurrentPhase() != _builtPhase) SetVerticesDirty();
        }

        Vector2 CurrentPhase()
        {
            Rect r = rectTransform.rect;
            Vector2 o = Snap ? Snap.LocalToDisplayOffset() : Vector2.zero;
            return new Vector2(Frac(r.xMin + o.x), Frac(r.yMin + o.y)) + new Vector2(Frac(r.width), Frac(r.height)) * 16f;
        }

        static float Frac(float v) { v = Mathf.Round(v * 1024f) / 1024f; return v - Mathf.Floor(v); }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            borderThickness = Mathf.Max(0, borderThickness);
            cornerRadius = Mathf.Max(0, cornerRadius);
            padding = Mathf.Max(0, padding);
            titleBarHeight = Mathf.Max(0, titleBarHeight);
            titlePadding = Mathf.Max(0, titlePadding);
            titleFontScale = Mathf.Max(1, titleFontScale);
            if (title == null) title = "";
            // Defer: hierarchy changes aren't allowed inside OnValidate.
            UnityEditor.EditorApplication.delayCall += () => { if (this) Refresh(); };
        }
#endif

        int ResolvedTitleBarHeight()
        {
            if (titleBarHeight > 0) return titleBarHeight;
            // Capital height of the title font at its native size (7px for m5x7), padded above and below.
            var pc = GetComponentInParent<PixelCanvas>();
            TMP_FontAsset font = titleFont ? titleFont : (pc ? pc.Font : null);
            int cap = font && font.faceInfo.pointSize > 0f
                ? Mathf.RoundToInt(font.faceInfo.capLine * PixelText.UnitScale(font, PixelText.NativePointSize(font)))
                : 7;
            return cap * titleFontScale + 2 * titlePadding;
        }

        void Refresh()
        {
            EnsureContent();
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0f, 1f);
            content.offsetMin = new Vector2(InsetLeft, InsetBottom);
            content.offsetMax = new Vector2(-InsetRight, -InsetTop);
            RefreshTitle();
            SetVerticesDirty();
        }

        void RefreshTitle()
        {
            if (!titleText)
            {
                var existing = transform.Find("Title");
                if (existing) titleText = existing.GetComponent<PixelText>();
            }

            bool show = titleBar && !string.IsNullOrEmpty(title);
            if (!show)
            {
                if (titleText && titleText.gameObject.activeSelf) titleText.gameObject.SetActive(false);
                return;
            }

            if (!titleText)
            {
                var pc = GetComponentInParent<PixelCanvas>();
                if (!pc) return;
                titleText = pc.CreateText(title, 0, 0, 0, 0, titleTextColor, titleFontScale,
                                          TextAlignmentOptions.CaplineLeft, rectTransform, "Title");
            }
            if (!titleText.gameObject.activeSelf) titleText.gameObject.SetActive(true);
            titleText.transform.SetAsLastSibling();

            var tmp = titleText.Text;
            if (titleText.FontOverride != titleFont) titleText.FontOverride = titleFont;
            if (titleText.FontScale != titleFontScale) titleText.FontScale = titleFontScale;

            // Full width minus the side border + padding, vertically centred on the bar. The rect is at
            // least one line tall: TMP's Truncate mode drops a line taller than its rect entirely, and a
            // font's line height can exceed the bar (e.g. at 2×). Capline alignment centres the capitals
            // on the rect's middle, which is the bar's middle, so they stay centred in the bar.
            var rt = (RectTransform)titleText.transform;
            int side = borderThickness + padding;
            int band = TopBandHeight;
            int rectH = Mathf.Max(band, Mathf.CeilToInt(TitleLineHeight(tmp)));
            if ((rectH - band) % 2 != 0) rectH++;   // keep the centre on the bar's centre
            int grow = (rectH - band) / 2;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.offsetMin = new Vector2(side, -band - grow);
            rt.offsetMax = new Vector2(-side, grow);

            if (tmp.text != title) tmp.text = title;
            if (tmp.color != titleTextColor) tmp.color = titleTextColor;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Truncate; // Ellipsis needs '…', which m5x7 lacks
            // Capline alignment centres the capitals vertically in the bar.
            tmp.alignment = titleAlignment == TitleAlign.Center ? TextAlignmentOptions.Capline
                          : titleAlignment == TitleAlign.Right ? TextAlignmentOptions.CaplineRight
                          : TextAlignmentOptions.CaplineLeft;
        }

        static float TitleLineHeight(TextMeshProUGUI tmp)
        {
            TMP_FontAsset f = tmp.font;
            return f ? f.faceInfo.lineHeight * PixelText.UnitScale(f, tmp.fontSize) : 0f;
        }

        void EnsureContent()
        {
            if (content) return;
            var existing = transform.Find("Content");
            if (existing) { content = (RectTransform)existing; return; }
            var go = new GameObject("Content", typeof(RectTransform), typeof(PixelSnap));
            content = (RectTransform)go.transform;
            content.SetParent(transform, false);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            _builtPhase = CurrentPhase();

            // The rect itself may sit on a half pixel (e.g. odd width centred in an even parent), so
            // DrawnRect rounds its edges onto the display grid; it also applies the Reveal animation.
            Rect d = DrawnRect();
            if (_drawOffset != Vector2Int.zero) d.position += new Vector2(_drawOffset.x, -_drawOffset.y);
            Vector2Int so = DrawnShadowOffset();
            float x0 = d.xMin, y0 = d.yMin, x1 = d.xMax, y1 = d.yMax;
            float w = d.width, h = d.height;
            if (w <= 0f || h <= 0f) return;

            float t = Mathf.Min(borderThickness, Mathf.Floor(w * 0.5f), Mathf.Floor(h * 0.5f));
            float top = Mathf.Min(TopBandHeight, h - t);   // solid top band: title bar or top border

            if (cornerRadius > 0)
            {
                PopulateRounded(vh, x0, x1, y1, Mathf.RoundToInt(w), Mathf.RoundToInt(h), (int)t, (int)top, so);
                return;
            }
            float c = cutCorners ? t : 0f;                  // corner notch size

            // 1. Shadow first so everything else draws over it. Only the part not covered by the box
            //    is drawn, so semi-transparent fills don't show a shadow through them.
            if (shadow && shadowColor.a > 0f && so != Vector2Int.zero)
            {
                Color32 sc = shadowColor * color;
                float dx = so.x, dy = -so.y;   // +y down in the API, +y up locally
                var boxRect = Rect.MinMaxRect(x0, y0, x1, y1);
                if (c > 0f)
                {
                    // Same notched outline as the box: a horizontal and a vertical slab.
                    AddQuadMinus(vh, Rect.MinMaxRect(x0 + c + dx, y0 + dy, x1 - c + dx, y1 + dy), boxRect, sc);
                    AddQuadMinus(vh, Rect.MinMaxRect(x0 + dx, y0 + c + dy, x0 + c + dx, y1 - c + dy), boxRect, sc);
                    AddQuadMinus(vh, Rect.MinMaxRect(x1 - c + dx, y0 + c + dy, x1 + dx, y1 - c + dy), boxRect, sc);
                }
                else
                {
                    AddQuadMinus(vh, Rect.MinMaxRect(x0 + dx, y0 + dy, x1 + dx, y1 + dy), boxRect, sc);
                }
            }

            // 2. Fill, below the top band.
            if (fill && fillColor.a > 0f)
                AddQuad(vh, x0 + t, y0 + t, x1 - t, y1 - top, fillColor * color);

            // 3. Border, with the top side replaced by the (possibly taller) top band.
            if (borderColor.a > 0f && (t > 0f || top > 0f))
            {
                Color32 border = borderColor * color;
                if (top > 0f)
                {
                    // Cut corners notch the band's outer corners only, matching the border.
                    AddQuad(vh, x0 + c, y1 - Mathf.Min(c, top), x1 - c, y1, border);
                    if (top > c) AddQuad(vh, x0, y1 - top, x1, y1 - c, border);
                }
                if (t > 0f)
                {
                    AddQuad(vh, x0 + c, y0, x1 - c, y0 + t, border);       // bottom
                    AddQuad(vh, x0, y0 + t, x0 + t, y1 - top, border);     // left
                    AddQuad(vh, x1 - t, y0 + t, x1, y1 - top, border);     // right
                }
            }
        }

        // ------------------------------------------------------------------ rounded corners

        /// <summary>
        /// Draw shadow, fill, border and top band one pixel row at a time, so each row can be inset for the
        /// rounded corners. Rows whose segments match the row above are merged into one quad, so only the
        /// corner rows add geometry.
        /// </summary>
        void PopulateRounded(VertexHelper vh, float x0, float x1, float y1, int w, int h, int t, int top, Vector2Int so)
        {
            int r = Mathf.Min(cornerRadius, w / 2, h / 2);
            int[] ins = CornerInsets(r);
            int Inset(int row) => row < r ? ins[row] : (h - 1 - row) < r ? ins[h - 1 - row] : 0;

            var rows = new RowMerger(vh, y1);

            // 1. Shadow: the box's outline, offset, minus the part the box covers.
            if (shadow && shadowColor.a > 0f && so != Vector2Int.zero)
            {
                Color32 sc = shadowColor * color;
                int dx = so.x, dy = so.y;   // +y down
                for (int k = 0; k < h; k++)
                {
                    float sx0 = x0 + Inset(k) + dx, sx1 = x1 - Inset(k) + dx;
                    int kb = k + dy;   // box row level with this shadow row
                    if (kb >= 0 && kb < h)
                    {
                        float bx0 = x0 + Inset(kb), bx1 = x1 - Inset(kb);
                        rows.Add(sx0, Mathf.Min(sx1, bx0), sc);
                        rows.Add(Mathf.Max(sx0, bx1), sx1, sc);
                    }
                    else rows.Add(sx0, sx1, sc);
                    rows.EndRow(k + dy);
                }
                rows.Flush();
            }

            // 2. Fill and border. The inner edge is the outline eroded by the border thickness (sideways by
            //    t, vertically by up to t rows), which keeps a 1px border connected around the curve.
            Color32 border = borderColor * color;
            Color32 fillCol = fillColor * color;
            bool drawBorder = borderColor.a > 0f, drawFill = fill && fillColor.a > 0f;
            for (int k = 0; k < h; k++)
            {
                int io = Inset(k);
                if (k < top || k >= h - t)
                {
                    if (drawBorder) rows.Add(x0 + io, x1 - io, border);   // top band / bottom border
                }
                else
                {
                    int inner = io + t;
                    for (int d = 1; d <= t; d++) inner = Mathf.Max(inner, Mathf.Max(Inset(k - d), Inset(k + d)));
                    if (drawBorder) rows.Add(x0 + io, x0 + inner, border);
                    if (drawFill) rows.Add(x0 + inner, x1 - inner, fillCol);
                    if (drawBorder) rows.Add(x1 - inner, x1 - io, border);
                }
                rows.EndRow(k);
            }
            rows.Flush();
        }

        /// <summary>
        /// Pixels to leave out of each row of a corner, outermost row first: those whose centres fall
        /// outside a circle of radius r − ½ centred r pixels in from both edges. r = 1 cuts the corner
        /// pixel; r = 4 gives the classic 4-2-1-1 pixel curve.
        /// </summary>
        static int[] CornerInsets(int r)
        {
            var ins = new int[r];
            float limit = (r - 0.5f) * (r - 0.5f);
            for (int i = 0; i < r; i++)
            {
                float dy = r - i - 0.5f;
                int n = 0;
                for (int j = 0; j < r; j++)
                {
                    float dx = r - j - 0.5f;
                    if (dx * dx + dy * dy > limit) n++;
                }
                ins[i] = n;
            }
            return ins;
        }

        /// <summary>
        /// Collects horizontal segments one pixel row at a time (rows counted downward from y1) and emits
        /// a quad per segment, merging runs of identical consecutive rows.
        /// </summary>
        struct RowMerger
        {
            readonly VertexHelper _vh;
            readonly float _y1;
            readonly System.Collections.Generic.List<(float x0, float x1, Color32 c)> _cur, _run;
            int _runStart, _runEnd;

            public RowMerger(VertexHelper vh, float y1)
            {
                _vh = vh;
                _y1 = y1;
                _cur = new System.Collections.Generic.List<(float, float, Color32)>(4);
                _run = new System.Collections.Generic.List<(float, float, Color32)>(4);
                _runStart = _runEnd = int.MinValue;
            }

            public void Add(float x0, float x1, Color32 c)
            {
                if (x1 > x0) _cur.Add((x0, x1, c));
            }

            /// <summary>Finish the segments added since the last call as pixel row <paramref name="row"/>.</summary>
            public void EndRow(int row)
            {
                if (row == _runEnd + 1 && Same(_cur, _run)) _runEnd = row;
                else
                {
                    Flush();
                    _run.AddRange(_cur);
                    _runStart = _runEnd = row;
                }
                _cur.Clear();
            }

            public void Flush()
            {
                foreach (var s in _run)
                    AddQuad(_vh, s.x0, _y1 - _runEnd - 1, s.x1, _y1 - _runStart, s.c);
                _run.Clear();
                _runStart = _runEnd = int.MinValue;
            }

            static bool Same(System.Collections.Generic.List<(float x0, float x1, Color32 c)> a,
                             System.Collections.Generic.List<(float x0, float x1, Color32 c)> b)
            {
                if (a.Count != b.Count) return false;
                for (int i = 0; i < a.Count; i++)
                {
                    var p = a[i]; var q = b[i];
                    if (p.x0 != q.x0 || p.x1 != q.x1 || p.c.r != q.c.r || p.c.g != q.c.g || p.c.b != q.c.b || p.c.a != q.c.a)
                        return false;
                }
                return true;
            }
        }

        /// <summary>Add rect <paramref name="a"/> minus rect <paramref name="b"/> (up to 4 quads).</summary>
        static void AddQuadMinus(VertexHelper vh, Rect a, Rect b, Color32 col)
        {
            if (a.xMax <= b.xMin || a.xMin >= b.xMax || a.yMax <= b.yMin || a.yMin >= b.yMax)
            {
                AddQuad(vh, a.xMin, a.yMin, a.xMax, a.yMax, col);
                return;
            }
            float midMinY = Mathf.Max(a.yMin, b.yMin), midMaxY = Mathf.Min(a.yMax, b.yMax);
            AddQuad(vh, a.xMin, midMaxY, a.xMax, a.yMax, col);                       // above b
            AddQuad(vh, a.xMin, a.yMin, a.xMax, midMinY, col);                       // below b
            AddQuad(vh, a.xMin, midMinY, Mathf.Min(a.xMax, b.xMin), midMaxY, col);   // left of b
            AddQuad(vh, Mathf.Max(a.xMin, b.xMax), midMinY, a.xMax, midMaxY, col);   // right of b
        }

        static void AddQuad(VertexHelper vh, float xMin, float yMin, float xMax, float yMax, Color32 c)
        {
            if (xMax <= xMin || yMax <= yMin) return;
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(xMin, yMin), c, Vector2.zero);
            vh.AddVert(new Vector3(xMin, yMax), c, Vector2.zero);
            vh.AddVert(new Vector3(xMax, yMax), c, Vector2.zero);
            vh.AddVert(new Vector3(xMax, yMin), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
