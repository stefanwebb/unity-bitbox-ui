using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace BitboxUI
{
    /// <summary>When a <see cref="PixelScrollView"/>'s scrollbar is shown, and whether it takes space from the content.</summary>
    public enum ScrollbarMode
    {
        /// <summary>Shown only when the content is taller than the view. Its space is always kept free, so
        /// text never re-wraps when it appears.</summary>
        AutoHide,
        /// <summary>Shown only when the content is taller than the view; while hidden the content gets its
        /// space (text re-wraps once when the bar appears or goes).</summary>
        AutoHideAndExpand,
        /// <summary>Always shown; the thumb fills the track when everything fits.</summary>
        Always,
        /// <summary>Never shown. The view still scrolls with the wheel, keys and code.</summary>
        Never,
    }

    /// <summary>Where a <see cref="PixelScrollView"/>'s content height comes from.</summary>
    public enum ContentSizing
    {
        /// <summary>The lowest bottom edge of the Content's active children.</summary>
        FitChildren,
        /// <summary>Set by the owner through <see cref="PixelScrollView.ContentHeight"/>.</summary>
        Manual,
    }

    /// <summary>
    /// A vertical scroll container on the simulated pixel grid. A <see cref="Viewport"/> (clipped with a
    /// RectMask2D) shows part of a taller <see cref="Content"/> rect; <see cref="ScrollOffset"/> is how many
    /// whole simulated pixels the content is scrolled up. An optional <see cref="PixelScrollbar"/> sits on
    /// the right.
    ///
    /// Put children under <see cref="Content"/>, anchored to its top (not stretched vertically): the content
    /// height is the lowest child bottom edge (or <see cref="ContentHeight"/> when sizing is Manual).
    /// Changes are picked up every frame; call <see cref="ContentChanged"/> to apply them at once, e.g.
    /// before scrolling to something just added.
    ///
    /// Input (Play mode): the mouse wheel over the view, the scrollbar, and the keyboard (Up/Down,
    /// Page Up/Down, Home/End) while <see cref="HasFocus"/>. Input is ignored while a <see cref="PixelModal"/>
    /// is open, unless the view is part of it. With <see cref="StickToBottom"/> the view follows the end of
    /// growing content, like a log, until the player scrolls up, and again once they scroll back down.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(PixelSnap))]
    public class PixelScrollView : MonoBehaviour
    {
        [Header("Content")]
        [Tooltip("Fit Children: the content is as tall as its children reach (anchor them to the top, don't " +
                 "stretch them vertically). Manual: set Content Height yourself.")]
        [SerializeField] ContentSizing contentSizing = ContentSizing.FitChildren;
        [Tooltip("Content height in simulated pixels when Content Sizing is Manual.")]
        [SerializeField, Min(0)] int contentHeight;

        [Header("Scrolling")]
        [Tooltip("Pixels per wheel notch, arrow button or arrow key. 0 = one line of the first PixelText in the " +
                 "content (12 with m5x7), or 12 if there is none.")]
        [SerializeField, Min(0)] int scrollStep;
        [Tooltip("Steps per mouse-wheel notch.")]
        [SerializeField, Min(1)] int wheelSteps = 1;
        [Tooltip("Keep the scroll offset on whole steps (whole text lines), except at the very bottom, so lines " +
                 "are never cut off at the top edge.")]
        [SerializeField] bool snapToStep;
        [Tooltip("Follow the end of the content as it grows, like a log. Scrolling up stops following; " +
                 "scrolling back to the bottom resumes it.")]
        [SerializeField] bool stickToBottom;

        [Header("Scrollbar")]
        [Tooltip("The scrollbar. Empty = no scrollbar.")]
        [SerializeField] PixelScrollbar scrollbar;
        [Tooltip("Auto Hide: shown when the content overflows, its space always kept. Auto Hide And Expand: the " +
                 "content takes the space while it's hidden. Always or Never.")]
        [SerializeField] ScrollbarMode scrollbarMode = ScrollbarMode.AutoHide;
        [Tooltip("Gap between the content and the scrollbar, in simulated pixels.")]
        [SerializeField, Min(0)] int scrollbarGap = 2;
        [Tooltip("Extend the scrollbar this many pixels past the view's top, right and bottom edges, e.g. into " +
                 "a box's padding so it sits against the border.")]
        [SerializeField, Min(0)] int scrollbarOutset;

        [Header("Input")]
        [Tooltip("Scroll with the mouse wheel (or trackpad) while the pointer is over the view.")]
        [SerializeField] bool mouseWheel = true;
        [Tooltip("Up/Down, Page Up/Down and Home/End scroll this view.")]
        [SerializeField] bool hasFocus;
        [Tooltip("Clicking the view gives it the keyboard focus; clicking anywhere else takes it away.")]
        [SerializeField] bool focusOnClick;
        [Tooltip("Ignore input while a dialog or other modal UI is open (PixelModal), unless this view is inside it.")]
        [SerializeField] bool ignoreInputWhileModal = true;

        [Tooltip("Fired with the new scroll offset (pixels) whenever it changes.")]
        public UnityEvent<int> onScroll = new UnityEvent<int>();

        [SerializeField, HideInInspector] RectTransform viewport;
        [SerializeField, HideInInspector] RectTransform content;

        /// <summary>
        /// Raised during layout when the viewport's width changes (the view was resized, or the scrollbar
        /// appeared or went in <see cref="ScrollbarMode.AutoHideAndExpand"/>), before the content is measured.
        /// Resize width-dependent children (e.g. re-wrap text) here.
        /// </summary>
        public event Action ViewportResized;

        const float RepeatDelay = 0.4f, RepeatInterval = 0.05f, WheelIdleReset = 0.25f;
        const int FallbackStep = 12;

        static PixelScrollView s_wheelOwner;
        static int s_wheelFrame = -1;
        static readonly Vector3[] Corners = new Vector3[4];

        DrivenRectTransformTracker _tracker;
        RectTransform _trackedViewport, _trackedContent, _trackedBar;
        int _offset;
        bool _pinned = true;
        int _contentH, _viewportH;
        float _viewportW = -1f;
        bool _barShown;
        bool _refreshing;
        Canvas _canvas;
        PixelText _stepText;
        int _stepTextChildren = -1;
        float _wheelPx, _wheelTime;
        KeyControl _heldKey;
        float _keyRepeatAt;

        // ------------------------------------------------------------------ properties

        /// <summary>The clipped window onto the content. Driven: fills the view, minus the scrollbar's column.</summary>
        public RectTransform Viewport { get { EnsureParts(); return viewport; } }

        /// <summary>Parent scrolling children here. Driven: full viewport width, top-anchored, moved by the scroll offset.</summary>
        public RectTransform Content { get { EnsureParts(); return content; } }

        /// <summary>The scrollbar (null for none). See <see cref="AddScrollbar"/>.</summary>
        public PixelScrollbar Scrollbar { get => scrollbar; set { scrollbar = value; Refresh(); } }

        /// <summary>How many whole simulated pixels the content is scrolled up (0 = top).</summary>
        public int ScrollOffset { get => _offset; set => ScrollTo(value); }

        /// <summary>Largest scroll offset: content height minus viewport height, or 0 when everything fits.</summary>
        public int MaxScroll => Mathf.Max(0, _contentH - _viewportH);

        /// <summary>Height of the visible window in simulated pixels.</summary>
        public int ViewportHeight => _viewportH;

        /// <summary>
        /// Content height in simulated pixels. Setting it switches <see cref="Sizing"/> to Manual.
        /// </summary>
        public int ContentHeight
        {
            get => _contentH;
            set { contentHeight = Mathf.Max(0, value); contentSizing = ContentSizing.Manual; Refresh(); }
        }

        public ContentSizing Sizing { get => contentSizing; set { contentSizing = value; Refresh(); } }

        /// <summary>True when the content is taller than the viewport.</summary>
        public bool CanScroll => MaxScroll > 0;
        public bool IsAtTop => _offset <= 0;
        public bool IsAtBottom => _offset >= MaxScroll;

        /// <summary>
        /// Pixels per wheel notch, arrow button and arrow key. Set 0 for automatic: one line of the first
        /// PixelText in the content, else 12.
        /// </summary>
        public int ScrollStep
        {
            get
            {
                if (scrollStep > 0) return scrollStep;
                var t = StepText();
                if (!t) return FallbackStep;
                return Mathf.Max(1, Mathf.RoundToInt(PixelAutoHeight.LineHeight(t.Text)));
            }
            set { scrollStep = Mathf.Max(0, value); Refresh(); }
        }

        /// <summary>Pixels per page (Page Up/Down, clicking the track): as many whole steps as fit in the viewport.</summary>
        public int PageSize => StepsPerPage * ScrollStep;

        public int WheelSteps { get => wheelSteps; set => wheelSteps = Mathf.Max(1, value); }

        /// <summary>Keep the offset on whole steps (except at the bottom). See the Inspector tooltip.</summary>
        public bool SnapToStep { get => snapToStep; set { snapToStep = value; if (value) ScrollTo(_offset); } }

        /// <summary>Follow the end of growing content. Turning it on while at the bottom starts following.</summary>
        public bool StickToBottom
        {
            get => stickToBottom;
            set { stickToBottom = value; _pinned = _offset >= MaxScroll; }
        }

        /// <summary>True while <see cref="StickToBottom"/> is on and the view is following the end.</summary>
        public bool IsStuckToBottom => stickToBottom && _pinned;

        public ScrollbarMode ScrollbarVisibility { get => scrollbarMode; set { scrollbarMode = value; Refresh(); } }
        public int ScrollbarGap { get => scrollbarGap; set { scrollbarGap = Mathf.Max(0, value); Refresh(); } }
        public int ScrollbarOutset { get => scrollbarOutset; set { scrollbarOutset = Mathf.Max(0, value); Refresh(); } }

        /// <summary>True while the scrollbar is drawn.</summary>
        public bool IsScrollbarShown => _barShown;

        public bool MouseWheel { get => mouseWheel; set => mouseWheel = value; }

        /// <summary>Whether the arrow, page and Home/End keys scroll this view.</summary>
        public bool HasFocus { get => hasFocus; set { hasFocus = value; if (!value) _heldKey = null; } }

        public bool FocusOnClick { get => focusOnClick; set => focusOnClick = value; }
        public bool IgnoreInputWhileModal { get => ignoreInputWhileModal; set => ignoreInputWhileModal = value; }

        /// <summary>
        /// True when the view may react to the player: in Play mode, enabled, and not blocked by a modal it
        /// isn't part of. The scrollbar checks this too.
        /// </summary>
        public bool InputAllowed =>
            Application.isPlaying && isActiveAndEnabled &&
            !(ignoreInputWhileModal && PixelModal.InputBlocked && !PixelModal.IsInOpenModal(transform));

        int StepsPerPage => Mathf.Max(1, _viewportH / Mathf.Max(1, ScrollStep));

        // ------------------------------------------------------------------ scrolling API

        /// <summary>Scroll so the content is <paramref name="px"/> pixels up (clamped; rounded to a step with Snap To Step).</summary>
        public void ScrollTo(int px)
        {
            Refresh();
            SetOffset(Quantize(px, 0), true);
        }

        /// <summary>Scroll by <paramref name="px"/> pixels; positive scrolls down (towards the end).</summary>
        public void ScrollBy(int px) => ScrollTo(_offset + px);

        /// <summary>Scroll by whole steps (lines); positive scrolls down. With Snap To Step, a partly scrolled
        /// line counts as one step.</summary>
        public void ScrollBySteps(int steps)
        {
            if (steps == 0) return;
            Refresh();
            int step = ScrollStep;
            int target;
            if (snapToStep)
            {
                int index = _offset / step;
                bool aligned = _offset % step == 0;
                target = (steps < 0 && !aligned ? index + 1 : index) + steps;
                target *= step;
            }
            else target = _offset + steps * step;
            SetOffset(Quantize(target, 0), true);
        }

        /// <summary>Scroll by whole pages (as many steps as fit in the viewport); positive scrolls down.</summary>
        public void ScrollByPages(int pages)
        {
            Refresh();
            ScrollBySteps(pages * StepsPerPage);
        }

        public void ScrollToTop()
        {
            Refresh();
            SetOffset(0, true);
        }

        /// <summary>Scroll to the end. With <see cref="StickToBottom"/>, the view follows the end again.</summary>
        public void ScrollToBottom()
        {
            Refresh();
            SetOffset(MaxScroll, true);
        }

        /// <summary>Scroll the least amount that shows <paramref name="child"/> (any descendant of Content) whole,
        /// or its top if it's taller than the viewport.</summary>
        public void ScrollIntoView(RectTransform child)
        {
            if (!child) return;
            var c = Content;
            child.GetWorldCorners(Corners);
            float top = float.MinValue, bottom = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                float y = c.InverseTransformPoint(Corners[i]).y;
                top = Mathf.Max(top, y);
                bottom = Mathf.Min(bottom, y);
            }
            // Content's pivot is its top-left, so local y is 0 at the top and negative below it.
            ScrollIntoView(Mathf.FloorToInt(-top + 0.01f), Mathf.CeilToInt(-bottom - 0.01f));
        }

        /// <summary>Scroll the least amount that shows content pixels <paramref name="top"/> to
        /// <paramref name="bottom"/> (measured down from the content's top edge).</summary>
        public void ScrollIntoView(int top, int bottom)
        {
            Refresh();
            if (top < _offset) SetOffset(Quantize(top, -1), true);
            else if (bottom > _offset + _viewportH)
                SetOffset(Quantize(Mathf.Min(top, bottom - _viewportH), 1), true);
        }

        /// <summary>
        /// Re-measure the content and re-apply the layout now (it also happens every frame). Call it after
        /// changing the content when you need <see cref="MaxScroll"/> or Stick To Bottom up to date at once.
        /// </summary>
        public void ContentChanged() => Refresh();

        /// <summary>Add a <see cref="PixelScrollbar"/> child (or adopt an existing "Scrollbar" child) and use it.</summary>
        public PixelScrollbar AddScrollbar()
        {
            if (!scrollbar)
            {
                var existing = transform.Find("Scrollbar");
                if (!existing || !existing.TryGetComponent(out scrollbar))
                {
                    var go = new GameObject("Scrollbar", typeof(RectTransform), typeof(CanvasRenderer));
                    go.transform.SetParent(transform, false);
                    scrollbar = go.AddComponent<PixelScrollbar>();
                }
            }
            scrollbar.transform.SetAsLastSibling();
            Refresh();
            return scrollbar;
        }

        /// <summary>
        /// Create a scroll view (with a scrollbar) that fills <paramref name="parent"/>, e.g. a PixelBox's Content.
        /// Put children under its <see cref="Content"/>.
        /// </summary>
        public static PixelScrollView Create(RectTransform parent, string name = "Scroll View")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(PixelSnap));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0f, 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var view = go.AddComponent<PixelScrollView>();
            view.EnsureParts();
            view.AddScrollbar();
            return view;
        }

        // ------------------------------------------------------------------ lifecycle

        void Reset() => AddScrollbar();

        void OnEnable()
        {
            _pinned = true;
            _viewportW = -1f;
            Refresh();
        }

        void OnDisable()
        {
            _tracker.Clear();
            _trackedViewport = _trackedContent = _trackedBar = null;
            if (s_wheelOwner == this) s_wheelOwner = null;
            _heldKey = null;
            _wheelPx = 0f;
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            contentHeight = Mathf.Max(0, contentHeight);
            scrollStep = Mathf.Max(0, scrollStep);
            wheelSteps = Mathf.Max(1, wheelSteps);
            scrollbarGap = Mathf.Max(0, scrollbarGap);
            scrollbarOutset = Mathf.Max(0, scrollbarOutset);
            // RectTransform changes aren't allowed inside OnValidate.
            UnityEditor.EditorApplication.delayCall += () => { if (this && isActiveAndEnabled) Refresh(); };
        }
#endif

        void Update()
        {
            if (!Application.isPlaying) return;
            if (!InputAllowed) { _heldKey = null; return; }

            var mouse = Mouse.current;
            bool over = mouse != null && PointerOver(mouse.position.ReadValue());

            if (focusOnClick && mouse != null && mouse.leftButton.wasPressedThisFrame) HasFocus = over;

            // Claim this frame's wheel input; the claim is used in LateUpdate, after every view has had its
            // say, so only one view (the innermost or front-most that can scroll) moves.
            if (mouseWheel && over && mouse.scroll.ReadValue().y != 0f &&
                (s_wheelFrame != Time.frameCount || !s_wheelOwner || TakesWheelFrom(s_wheelOwner)))
            {
                s_wheelOwner = this;
                s_wheelFrame = Time.frameCount;
            }

            if (hasFocus) HandleKeys(Keyboard.current);
        }

        void LateUpdate()
        {
            Refresh();
            if (Application.isPlaying) HandleWheel();
        }

        // ------------------------------------------------------------------ input

        bool PointerOver(Vector2 screen)
        {
            if (!_canvas) { _canvas = GetComponentInParent<Canvas>(); if (_canvas) _canvas = _canvas.rootCanvas; }
            Camera cam = _canvas && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, screen, cam)) return true;
            return _barShown && scrollbar &&
                   RectTransformUtility.RectangleContainsScreenPoint(scrollbar.rectTransform, screen, cam);
        }

        /// <summary>Whether this view should get the wheel rather than <paramref name="other"/>, both under the pointer.</summary>
        bool TakesWheelFrom(PixelScrollView other)
        {
            if (CanScroll != other.CanScroll) return CanScroll;     // let a view that can't scroll pass it on
            return DrawsAfter(transform, other.transform);          // nested or in front wins
        }

        /// <summary>True if <paramref name="a"/> is under <paramref name="b"/> or later in the hierarchy (drawn on top).</summary>
        static bool DrawsAfter(Transform a, Transform b)
        {
            if (a.IsChildOf(b)) return true;
            if (b.IsChildOf(a)) return false;
            int da = Depth(a), db = Depth(b);
            for (; da > db; da--) a = a.parent;
            for (; db > da; db--) b = b.parent;
            while (a.parent != b.parent)
            {
                a = a.parent;
                b = b.parent;
            }
            return a.parent && a.GetSiblingIndex() > b.GetSiblingIndex();
        }

        static int Depth(Transform t)
        {
            int d = 0;
            for (; t.parent; t = t.parent) d++;
            return d;
        }

        void HandleWheel()
        {
            float now = Time.unscaledTime;
            var mouse = Mouse.current;
            bool mine = s_wheelOwner == this && s_wheelFrame == Time.frameCount && mouse != null;
            float notches = mine ? mouse.scroll.ReadValue().y / WheelUnit() : 0f;
            if (notches == 0f)
            {
                if (now - _wheelTime > WheelIdleReset) _wheelPx = 0f;
                return;
            }

            // Trackpads send many small deltas: bank them and scroll by whole pixels (or whole steps).
            // Wheel up (positive) scrolls towards the top.
            float px = -notches * wheelSteps * ScrollStep;
            if (_wheelPx != 0f && Mathf.Sign(px) != Mathf.Sign(_wheelPx)) _wheelPx = 0f;   // changed direction
            _wheelPx += px;
            _wheelTime = now;

            if (snapToStep)
            {
                int step = ScrollStep;
                int steps = (int)(_wheelPx / step);
                if (steps != 0)
                {
                    ScrollBySteps(steps);
                    _wheelPx -= steps * step;
                }
            }
            else
            {
                int whole = (int)_wheelPx;
                if (whole != 0)
                {
                    ScrollBy(whole);
                    _wheelPx -= whole;
                }
            }
            // Don't bank movement past either end.
            if ((_wheelPx < 0f && IsAtTop) || (_wheelPx > 0f && IsAtBottom)) _wheelPx = 0f;
        }

        /// <summary>Scroll delta of one wheel notch: 1 normally, 120 on Windows when the Input System keeps the
        /// platform's own range.</summary>
        static float WheelUnit()
        {
            var settings = InputSystem.settings;
            bool raw = settings && settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange;
            bool windows = Application.platform == RuntimePlatform.WindowsPlayer ||
                           Application.platform == RuntimePlatform.WindowsEditor;
            return raw && windows ? 120f : 1f;
        }

        void HandleKeys(Keyboard kb)
        {
            if (kb == null) { _heldKey = null; return; }
            float now = Time.unscaledTime;
            KeyControl pressed =
                kb.upArrowKey.wasPressedThisFrame ? kb.upArrowKey :
                kb.downArrowKey.wasPressedThisFrame ? kb.downArrowKey :
                kb.pageUpKey.wasPressedThisFrame ? kb.pageUpKey :
                kb.pageDownKey.wasPressedThisFrame ? kb.pageDownKey :
                kb.homeKey.wasPressedThisFrame ? kb.homeKey :
                kb.endKey.wasPressedThisFrame ? kb.endKey : null;

            if (pressed != null)
            {
                _heldKey = pressed;
                _keyRepeatAt = now + RepeatDelay;
                KeyAction(kb, pressed);
            }
            else if (_heldKey != null)
            {
                if (!_heldKey.isPressed) _heldKey = null;
                else if (now >= _keyRepeatAt)
                {
                    _keyRepeatAt = now + RepeatInterval;
                    KeyAction(kb, _heldKey);
                }
            }
        }

        void KeyAction(Keyboard kb, KeyControl key)
        {
            if (key == kb.upArrowKey) ScrollBySteps(-1);
            else if (key == kb.downArrowKey) ScrollBySteps(1);
            else if (key == kb.pageUpKey) ScrollByPages(-1);
            else if (key == kb.pageDownKey) ScrollByPages(1);
            else if (key == kb.homeKey) ScrollToTop();
            else if (key == kb.endKey) ScrollToBottom();
        }

        // ------------------------------------------------------------------ layout

        /// <summary>Clamp to [0, MaxScroll]; with Snap To Step round to a step (dir: -1 up, 1 down, 0 nearest).</summary>
        int Quantize(int px, int dir)
        {
            int max = MaxScroll;
            px = Mathf.Clamp(px, 0, max);
            if (!snapToStep || px == max) return px;
            int step = Mathf.Max(1, ScrollStep);
            int q = dir < 0 ? px / step * step
                  : dir > 0 ? (px + step - 1) / step * step
                  : (px + step / 2) / step * step;
            return Mathf.Min(q, max);
        }

        void SetOffset(int value, bool byUser)
        {
            value = Mathf.Clamp(value, 0, MaxScroll);
            if (byUser) _pinned = value >= MaxScroll;
            ApplyOffset(value);
        }

        void ApplyOffset(int value)
        {
            var c = content;
            if (c)
            {
                var pos = new Vector2(0f, value);
                if (c.anchoredPosition != pos) c.anchoredPosition = pos;
            }
            if (scrollbar) scrollbar.SetState(_viewportH, _contentH, value, _barShown);
            if (value != _offset)
            {
                _offset = value;
                onScroll.Invoke(value);
            }
        }

        void Refresh()
        {
            if (_refreshing) return;
            _refreshing = true;
            try
            {
                EnsureParts();
                TrackParts();
                ConfigureMask();

                bool barAvailable = scrollbar && scrollbarMode != ScrollbarMode.Never;
                int barW = scrollbar ? scrollbar.Width : 0;

                LayoutViewport(barAvailable && (scrollbarMode != ScrollbarMode.AutoHideAndExpand || _barShown), barW);
                MeasureContent();

                bool show = barAvailable && (scrollbarMode == ScrollbarMode.Always || _contentH > _viewportH);
                if (show != _barShown)
                {
                    _barShown = show;
                    if (scrollbarMode == ScrollbarMode.AutoHideAndExpand)
                    {
                        // Showing narrows the content (more lines, still overflowing); hiding widens it (fewer
                        // lines, still fitting), so this settles in one pass.
                        LayoutViewport(show, barW);
                        MeasureContent();
                    }
                }
                LayoutScrollbar(barW);

                int max = MaxScroll;
                ApplyOffset(stickToBottom && _pinned ? max : Mathf.Min(_offset, max));
            }
            finally
            {
                _refreshing = false;
            }
        }

        void LayoutViewport(bool reserveBar, int barW)
        {
            int inset = reserveBar ? Mathf.Max(0, barW + scrollbarGap - scrollbarOutset) : 0;
            SetRect(viewport, Vector2.zero, Vector2.one, new Vector2(0f, 1f), Vector2.zero, new Vector2(-inset, 0f));
            Rect r = viewport.rect;
            _viewportH = Mathf.Max(0, Mathf.RoundToInt(r.height));
            if (!Mathf.Approximately(r.width, _viewportW))
            {
                _viewportW = r.width;
                ViewportResized?.Invoke();
            }
        }

        void MeasureContent()
        {
            int h;
            if (contentSizing == ContentSizing.Manual) h = contentHeight;
            else
            {
                // Content's pivot is its top-left: local y is 0 at the top, negative below.
                float lowest = 0f;
                for (int i = 0; i < content.childCount; i++)
                {
                    if (!(content.GetChild(i) is RectTransform child) || !child.gameObject.activeSelf) continue;
                    lowest = Mathf.Min(lowest, child.localPosition.y + child.rect.yMin);
                }
                h = Mathf.Max(0, Mathf.CeilToInt(-lowest - 0.01f));
            }
            _contentH = h;
            // Full viewport width, top-anchored; the y position (the scroll offset) is set by ApplyOffset.
            SetRect(content, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, 1f),
                    new Vector2(0f, content.anchoredPosition.y), new Vector2(0f, h));
        }

        void LayoutScrollbar(int barW)
        {
            if (!scrollbar) return;
            int o = scrollbarOutset;
            SetRect(scrollbar.rectTransform, new Vector2(1f, 0f), Vector2.one, Vector2.one,
                    new Vector2(o, o), new Vector2(barW, 2 * o));
        }

        static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            if (rt.anchorMin != anchorMin) rt.anchorMin = anchorMin;
            if (rt.anchorMax != anchorMax) rt.anchorMax = anchorMax;
            if (rt.pivot != pivot) rt.pivot = pivot;
            if (rt.sizeDelta != size) rt.sizeDelta = size;
            if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
        }

        void ConfigureMask()
        {
            if (!viewport.TryGetComponent(out RectMask2D mask)) mask = viewport.gameObject.AddComponent<RectMask2D>();
            // Clip only above and below: TMP's shaders fade glyphs within ~2 screen pixels of a clip edge,
            // which would eat the first pixel column of left-aligned text. The sides reach far past the view.
            var pad = new Vector4(-4096f, 0f, -4096f, 0f);
            if (mask.padding != pad) mask.padding = pad;
            if (mask.softness != Vector2Int.zero) mask.softness = Vector2Int.zero;
        }

        PixelText StepText()
        {
            var c = Content;
            if (_stepText && _stepText.transform.IsChildOf(c) && c.childCount == _stepTextChildren) return _stepText;
            _stepTextChildren = c.childCount;
            _stepText = c.GetComponentInChildren<PixelText>(true);
            return _stepText;
        }

        void EnsureParts()
        {
            if (!viewport)
            {
                var existing = transform.Find("Viewport");
                if (existing) viewport = (RectTransform)existing;
                else
                {
                    var go = new GameObject("Viewport", typeof(RectTransform), typeof(PixelSnap), typeof(RectMask2D));
                    viewport = (RectTransform)go.transform;
                    viewport.SetParent(transform, false);
                    viewport.SetAsFirstSibling();
                }
            }
            if (!content)
            {
                var existing = viewport.Find("Content");
                if (existing) content = (RectTransform)existing;
                else
                {
                    var go = new GameObject("Content", typeof(RectTransform), typeof(PixelSnap));
                    content = (RectTransform)go.transform;
                    content.SetParent(viewport, false);
                }
            }
        }

        /// <summary>
        /// Mark the viewport, content and scrollbar rects as driven, so they're read-only in the Inspector and
        /// scrolling or resizing doesn't mark the scene as changed.
        /// </summary>
        void TrackParts()
        {
            RectTransform bar = scrollbar ? scrollbar.rectTransform : null;
            if (viewport == _trackedViewport && content == _trackedContent && bar == _trackedBar) return;
            const DrivenTransformProperties props =
                DrivenTransformProperties.Anchors | DrivenTransformProperties.Pivot |
                DrivenTransformProperties.AnchoredPosition | DrivenTransformProperties.SizeDelta;
            _tracker.Clear();
            _tracker.Add(this, viewport, props);
            _tracker.Add(this, content, props);
            if (bar) _tracker.Add(this, bar, props);
            _trackedViewport = viewport;
            _trackedContent = content;
            _trackedBar = bar;
        }

        // Statics survive entering Play mode when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_wheelOwner = null;
            s_wheelFrame = -1;
        }
    }
}
