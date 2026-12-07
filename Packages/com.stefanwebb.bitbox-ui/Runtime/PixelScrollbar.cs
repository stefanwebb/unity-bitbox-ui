using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BitboxUI
{
    /// <summary>
    /// The vertical scrollbar of a <see cref="PixelScrollView"/>: a track, a thumb and optional arrow buttons,
    /// drawn as solid quads on whole simulated pixels. The view places it (on its right edge), tells it the
    /// sizes and offset, and hides it when it isn't needed; this component draws it and handles the mouse:
    /// drag the thumb, click the track to page up or down, click the arrows to step a line. Holding the
    /// mouse button on the track or an arrow repeats.
    ///
    /// The thumb's length depends only on the content and viewport heights and its position is rounded on
    /// its own, so it keeps a constant length while scrolling.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(CanvasRenderer), typeof(PixelSnap))]
    public class PixelScrollbar : MaskableGraphic
    {
        enum Part { None, UpArrow, DownArrow, TrackAbove, Thumb, TrackBelow }

        [Tooltip("Width in simulated pixels.")]
        [SerializeField, Min(1)] int width = 5;
        [Tooltip("Shortest the thumb gets, in simulated pixels, however long the content.")]
        [SerializeField, Min(1)] int minThumbLength = 6;
        [Tooltip("Gap between the thumb and the track's sides, in simulated pixels.")]
        [SerializeField, Min(0)] int thumbInset = 1;
        [Tooltip("Square buttons with arrows at both ends of the track that scroll a step (a line).")]
        [SerializeField] bool arrowButtons;

        [Header("Colours")]
        [SerializeField] Color trackColor = new Color(1f, 1f, 1f, 0.15f);
        [SerializeField] Color thumbColor = new Color(1f, 1f, 1f, 0.7f);
        [Tooltip("Thumb while hovered or dragged, and arrows while hovered or held.")]
        [SerializeField] Color hoverColor = Color.white;
        [Tooltip("Background of the arrow buttons.")]
        [SerializeField] Color buttonColor = new Color(1f, 1f, 1f, 0.15f);
        [SerializeField] Color arrowColor = new Color(1f, 1f, 1f, 0.7f);

        [Header("Input")]
        [Tooltip("Show the Hand cursor over the scrollbar (needs PixelCursors).")]
        [SerializeField] bool handCursor = true;
        [Tooltip("The scroll view this scrollbar scrolls. Empty = the PixelScrollView on a parent.")]
        [SerializeField] PixelScrollView view;

        const float RepeatDelay = 0.4f, RepeatInterval = 0.05f;

        int _viewportH, _contentH, _offset;
        bool _shown;
        Part _hover, _pressed;
        float _grab;            // pointer distance below the thumb's top when the drag started
        float _repeatAt;
        bool _cursorSet;
        PixelSnap _snap;
        Vector2 _builtPhase = new Vector2(float.NaN, float.NaN);

        public int Width
        {
            get => width;
            set { width = Mathf.Max(1, value); SetVerticesDirty(); if (View) View.ContentChanged(); }
        }
        public int MinThumbLength { get => minThumbLength; set { minThumbLength = Mathf.Max(1, value); SetVerticesDirty(); } }
        public int ThumbInset { get => thumbInset; set { thumbInset = Mathf.Max(0, value); SetVerticesDirty(); } }
        public bool ArrowButtons { get => arrowButtons; set { arrowButtons = value; SetVerticesDirty(); } }
        public Color TrackColor { get => trackColor; set { trackColor = value; SetVerticesDirty(); } }
        public Color ThumbColor { get => thumbColor; set { thumbColor = value; SetVerticesDirty(); } }
        public Color HoverColor { get => hoverColor; set { hoverColor = value; SetVerticesDirty(); } }
        public Color ButtonColor { get => buttonColor; set { buttonColor = value; SetVerticesDirty(); } }
        public Color ArrowColor { get => arrowColor; set { arrowColor = value; SetVerticesDirty(); } }
        public bool HandCursor { get => handCursor; set { handCursor = value; if (!value) SetCursor(false); } }

        /// <summary>The scroll view this scrollbar scrolls (the one on a parent unless set).</summary>
        public PixelScrollView View
        {
            get => view ? view : (view = GetComponentInParent<PixelScrollView>());
            set => view = value;
        }

        /// <summary>True while drawn (the view hides it when the content fits, depending on its mode).</summary>
        public bool IsShown => _shown;

        /// <summary>True while the player is dragging the thumb.</summary>
        public bool IsDragging => _pressed == Part.Thumb;

        /// <summary>Set by the owning <see cref="PixelScrollView"/> on every layout.</summary>
        public void SetState(int viewportHeight, int contentHeight, int offset, bool shown)
        {
            if (viewportHeight == _viewportH && contentHeight == _contentH && offset == _offset && shown == _shown) return;
            _viewportH = viewportHeight;
            _contentH = contentHeight;
            _offset = offset;
            _shown = shown;
            if (!shown) { _pressed = Part.None; SetHover(Part.None); }
            SetVerticesDirty();
        }

        PixelSnap Snap => _snap ? _snap : (_snap = GetComponent<PixelSnap>());

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
        }

        protected override void OnDisable()
        {
            _pressed = Part.None;
            _hover = Part.None;
            SetCursor(false);
            base.OnDisable();
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            width = Mathf.Max(1, width);
            minThumbLength = Mathf.Max(1, minThumbLength);
            thumbInset = Mathf.Max(0, thumbInset);
            UnityEditor.EditorApplication.delayCall += () => { if (this && View) View.ContentChanged(); };
        }
#endif

        // ------------------------------------------------------------------ geometry

        /// <summary>The scrollbar's parts along its length, in whole pixels from the top.</summary>
        struct Geometry
        {
            public int height, arrow, trackLength, thumbLength, thumbPos;
            public int ThumbTop => arrow + thumbPos;
            public int ThumbBottom => arrow + thumbPos + thumbLength;
        }

        Geometry Measure(int height)
        {
            var g = new Geometry { height = height };
            // Arrow buttons are squares; dropped if they'd leave less than a 3px track.
            g.arrow = arrowButtons && height >= 2 * width + 3 ? width : 0;
            g.trackLength = Mathf.Max(0, height - 2 * g.arrow);
            int maxScroll = _contentH - _viewportH;
            if (maxScroll <= 0 || _contentH <= 0)
            {
                g.thumbLength = g.trackLength;
                g.thumbPos = 0;
                return g;
            }
            // Integer maths, rounding half up: the length only changes with the content or viewport height,
            // so it never jitters by a pixel while the position changes.
            long len = (2L * g.trackLength * _viewportH + _contentH) / (2L * _contentH);
            g.thumbLength = Mathf.Clamp((int)len, Mathf.Min(minThumbLength, g.trackLength), g.trackLength);
            int range = g.trackLength - g.thumbLength;
            int offset = Mathf.Clamp(_offset, 0, maxScroll);
            g.thumbPos = range > 0 ? (int)((2L * range * offset + maxScroll) / (2L * maxScroll)) : 0;
            return g;
        }

        /// <summary>The rect drawn: this rect's edges rounded onto the display grid.</summary>
        Rect DrawnRect()
        {
            Rect r = rectTransform.rect;
            Vector2 min = Snap ? Snap.ToGrid(r.min) : r.min;
            Vector2 max = Snap ? Snap.ToGrid(r.max) : r.max;
            return new Rect(min.x, min.y, Mathf.Max(0f, Mathf.Round(max.x - min.x)), Mathf.Max(0f, Mathf.Round(max.y - min.y)));
        }

        void LateUpdate()
        {
            // Re-snap if the rect moved by a fraction of a pixel or was resized.
            if (CurrentPhase() != _builtPhase) SetVerticesDirty();
        }

        Vector2 CurrentPhase()
        {
            Rect r = rectTransform.rect;
            Vector2 o = Snap ? Snap.LocalToDisplayOffset() : Vector2.zero;
            return new Vector2(Frac(r.xMin + o.x), Frac(r.yMin + o.y)) + new Vector2(r.width, r.height) * 16f;
        }

        static float Frac(float v) { v = Mathf.Round(v * 1024f) / 1024f; return v - Mathf.Floor(v); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            _builtPhase = CurrentPhase();
            if (!_shown) return;

            Rect d = DrawnRect();
            int w = Mathf.RoundToInt(d.width), h = Mathf.RoundToInt(d.height);
            if (w <= 0 || h <= 0) return;
            float x0 = d.xMin, x1 = d.xMin + w, top = d.yMax;
            var g = Measure(h);

            // Track.
            if (trackColor.a > 0f && g.trackLength > 0)
                AddQuad(vh, x0, top - g.arrow - g.trackLength, x1, top - g.arrow, trackColor * color);

            // Thumb.
            int inset = Mathf.Min(thumbInset, (w - 1) / 2);
            bool hot = _pressed == Part.Thumb || (_pressed == Part.None && _hover == Part.Thumb);
            Color thumb = (hot ? hoverColor : thumbColor) * color;
            if (thumb.a > 0f && g.thumbLength > 0)
                AddQuad(vh, x0 + inset, top - g.ThumbBottom, x1 - inset, top - g.ThumbTop, thumb);

            // Arrow buttons.
            if (g.arrow > 0)
            {
                AddButton(vh, x0, top, w, g.arrow, true, IsHot(Part.UpArrow));
                AddButton(vh, x0, top - h + g.arrow, w, g.arrow, false, IsHot(Part.DownArrow));
            }
        }

        bool IsHot(Part part) => _pressed == part || (_pressed == Part.None && _hover == part);

        /// <summary>A square button whose top edge is at <paramref name="top"/>, with a pixel triangle on it.</summary>
        void AddButton(VertexHelper vh, float x0, float top, int w, int size, bool up, bool hot)
        {
            if (buttonColor.a > 0f) AddQuad(vh, x0, top - size, x0 + w, top, buttonColor * color);

            Color32 c = (hot ? hoverColor : arrowColor) * color;
            if (c.a == 0) return;
            // Base width: odd, one pixel in from each side, so the tip is a single centred pixel.
            int b = w - 2;
            if (b % 2 == 0) b--;
            if (b < 1) b = 1;
            int rows = (b + 1) / 2;
            int gapAbove = up ? (size - rows) / 2 : size - rows - (size - rows) / 2;   // mirror image
            for (int r = 0; r < rows; r++)
            {
                int rowWidth = 2 * (up ? r : rows - 1 - r) + 1;
                float rx = x0 + (w - rowWidth) / 2;
                float ry = top - gapAbove - r;
                AddQuad(vh, rx, ry - 1, rx + rowWidth, ry, c);
            }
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

        // ------------------------------------------------------------------ input

        void Update()
        {
            if (!Application.isPlaying) return;
            var v = View;
            var mouse = Mouse.current;
            if (!_shown || !v || mouse == null || !v.InputAllowed)
            {
                _pressed = Part.None;
                SetHover(Part.None);
                return;
            }

            Rect d = DrawnRect();
            var g = Measure(Mathf.RoundToInt(d.height));
            bool hit = Pointer(mouse.position.ReadValue(), d, out float y, out bool inside);
            Part part = hit && inside ? HitTest(g, y) : Part.None;

            var button = mouse.leftButton;
            if (button.wasPressedThisFrame && part != Part.None) Press(v, g, part, y);
            else if (_pressed != Part.None)
            {
                if (!button.isPressed) { _pressed = Part.None; SetVerticesDirty(); }
                else if (hit) Hold(v, g, part, y);
            }
            SetHover(part);
        }

        /// <summary>Pointer position as pixels down from the drawn top edge; <paramref name="inside"/> if within the bar.</summary>
        bool Pointer(Vector2 screen, Rect d, out float y, out bool inside)
        {
            var c = canvas ? canvas.rootCanvas : null;
            Camera cam = c && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
            y = 0f;
            inside = false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, cam, out Vector2 local))
                return false;
            y = d.yMax - local.y;
            inside = local.x >= d.xMin && local.x < d.xMax && y >= 0f && y < d.height;
            return true;
        }

        static Part HitTest(Geometry g, float y)
        {
            if (y < g.arrow) return Part.UpArrow;
            if (y >= g.height - g.arrow) return Part.DownArrow;
            if (y < g.ThumbTop) return Part.TrackAbove;
            if (y < g.ThumbBottom) return Part.Thumb;
            return Part.TrackBelow;
        }

        void Press(PixelScrollView v, Geometry g, Part part, float y)
        {
            _pressed = part;
            _repeatAt = Time.unscaledTime + RepeatDelay;
            switch (part)
            {
                case Part.Thumb: _grab = y - g.ThumbTop; break;
                case Part.UpArrow: v.ScrollBySteps(-1); break;
                case Part.DownArrow: v.ScrollBySteps(1); break;
                case Part.TrackAbove: v.ScrollByPages(-1); break;
                case Part.TrackBelow: v.ScrollByPages(1); break;
            }
            SetVerticesDirty();
        }

        void Hold(PixelScrollView v, Geometry g, Part over, float y)
        {
            if (_pressed == Part.Thumb)
            {
                int range = g.trackLength - g.thumbLength;
                int maxScroll = v.MaxScroll;
                if (range <= 0 || maxScroll <= 0) return;
                float pos = Mathf.Clamp(y - _grab - g.arrow, 0f, range);
                v.ScrollTo(Mathf.RoundToInt(pos * maxScroll / range));
                return;
            }

            float now = Time.unscaledTime;
            if (now < _repeatAt) return;
            _repeatAt = now + RepeatInterval;
            switch (_pressed)
            {
                // Arrows repeat while the pointer stays on them.
                case Part.UpArrow: if (over == Part.UpArrow) v.ScrollBySteps(-1); break;
                case Part.DownArrow: if (over == Part.DownArrow) v.ScrollBySteps(1); break;
                // The track pages towards the pointer until the thumb reaches it.
                case Part.TrackAbove: if (over == Part.TrackAbove) v.ScrollByPages(-1); break;
                case Part.TrackBelow: if (over == Part.TrackBelow) v.ScrollByPages(1); break;
            }
        }

        void SetHover(Part part)
        {
            bool cursor = part != Part.None || _pressed != Part.None;
            SetCursor(cursor && handCursor);
            if (part == _hover) return;
            _hover = part;
            SetVerticesDirty();
        }

        void SetCursor(bool on)
        {
            if (on == _cursorSet) return;
            _cursorSet = on;
            if (on) PixelCursors.Set(PixelCursorShape.Hand, this);
            else PixelCursors.Clear(this);
        }
    }
}
