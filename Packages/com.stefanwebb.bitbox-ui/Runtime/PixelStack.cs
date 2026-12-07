using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BitboxUI
{
    /// <summary>Which way a <see cref="PixelStack"/> lines up its children.</summary>
    public enum StackDirection
    {
        /// <summary>Side by side, left to right in hierarchy order.</summary>
        Row,
        /// <summary>One above the other, top to bottom in hierarchy order.</summary>
        Column,
    }

    /// <summary>Where a <see cref="PixelStack"/> puts its children along the stack direction when there's room to spare.</summary>
    public enum StackJustify
    {
        /// <summary>Packed at the left (Row) or top (Column).</summary>
        Start,
        /// <summary>Packed in the middle.</summary>
        Center,
        /// <summary>Packed at the right (Row) or bottom (Column).</summary>
        End,
        /// <summary>First child at the start, last at the end, the spare room shared between the gaps.</summary>
        SpaceBetween,
    }

    /// <summary>How a <see cref="PixelStack"/> lines up each child across the stack direction.</summary>
    public enum StackAlign
    {
        /// <summary>Top (Row) or left (Column).</summary>
        Start,
        /// <summary>Centred.</summary>
        Center,
        /// <summary>Bottom (Row) or right (Column).</summary>
        End,
        /// <summary>Sized to fill the stack: full height in a Row, full width in a Column.</summary>
        Stretch,
    }

    /// <summary>
    /// Lays out its active direct children in a row or a column, on whole simulated pixels: buttons side
    /// by side, a menu, a toolbar. Children keep their own sizes (read from their RectTransforms, so a box
    /// with <see cref="PixelAutoHeight"/> just works) unless Stretch, Same Width or Same Height size them.
    ///
    /// With Fit To Content the stack sizes itself to wrap its children plus padding, so a
    /// <see cref="PixelAnchor"/> on the same object can centre the whole group on the screen. Stacks nest:
    /// a column whose children are rows, and so on.
    ///
    /// On a <see cref="PixelBox"/>, the children go inside the box's border and padding (and below its
    /// title bar), and the box's Content and Title objects are skipped, so the box frames its children.
    ///
    /// Skipped children: inactive ones, ones with a <see cref="PixelAnchor"/> (they place themselves) and
    /// ones with a <c>LayoutElement</c> set to Ignore Layout. Children's anchors and position are driven
    /// by the stack, and their size on any axis the stack sizes; the pivot is left alone.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    [DefaultExecutionOrder(-60)]   // lay out before PixelAnchor places the stack and before boxes and text re-snap
    public class PixelStack : MonoBehaviour, ILayoutGroup, ILayoutElement
    {
        [Tooltip("Row: children side by side, left to right. Column: one above the other, top to bottom. " +
                 "Hierarchy order is layout order.")]
        [SerializeField] StackDirection direction = StackDirection.Row;

        [Tooltip("Gap between neighbouring children in simulated pixels. Negative values overlap them, " +
                 "e.g. -1 so boxes with 1 px borders share a border line.")]
        [SerializeField] int spacing = 4;

        [Tooltip("Space between the stack's edges and its children, in simulated pixels. On a PixelBox this " +
                 "is added to the box's border and padding.")]
        [SerializeField] RectOffset padding = new RectOffset();

        [Tooltip("Where the children go along the stack direction when the stack is bigger than they need. " +
                 "No effect on an axis with Fit To Content.")]
        [SerializeField] StackJustify justify = StackJustify.Start;

        [Tooltip("How each child lines up across the stack direction. Stretch sizes children to fill the stack " +
                 "(full height in a Row, full width in a Column).")]
        [SerializeField] StackAlign align = StackAlign.Center;

        [Tooltip("Size the stack's width to wrap its children plus padding.")]
        [SerializeField] bool fitWidth = true;

        [Tooltip("Size the stack's height to wrap its children plus padding.")]
        [SerializeField] bool fitHeight = true;

        [Tooltip("Make every child as wide as the widest one.")]
        [SerializeField] bool sameWidth;

        [Tooltip("Make every child as tall as the tallest one.")]
        [SerializeField] bool sameHeight;

        // Each child's own size, remembered while the stack drives it (Stretch, Same Width/Height), so it
        // can be measured again and given back when the stack stops driving it.
        struct SizeMemo
        {
            public RectTransform rect;
            public Vector2 natural;
            public Vector2 applied;   // size the stack set per axis; NaN = not driven on that axis
        }

        static readonly List<ILayoutIgnorer> s_Ignorers = new List<ILayoutIgnorer>();
        static readonly Vector2 NotDriven = new Vector2(float.NaN, float.NaN);
        static readonly Vector2 TopLeft = new Vector2(0f, 1f);

        readonly List<RectTransform> _items = new List<RectTransform>();
        readonly List<Vector2> _natural = new List<Vector2>();
        readonly List<SizeMemo> _memos = new List<SizeMemo>();
        DrivenRectTransformTracker _tracker;
        Vector2Int _maxSize;      // largest child size (for Same Width/Height)
        Vector2Int _content;      // children + spacing + padding: the Fit To Content size
        int _version;             // bumped when a setting changes
        int _signature;           // hash of everything layout depends on, as of the last layout
        bool _dirty = true;
        static bool s_LayingOut;  // a layout pass is running (stacks only lay out synchronously, top-down)
        PixelStack _parentStack;
        bool _parentKnown;

        public StackDirection Direction { get => direction; set { direction = value; Changed(); } }
        public int Spacing { get => spacing; set { spacing = value; Changed(); } }
        public StackJustify Justify { get => justify; set { justify = value; Changed(); } }
        public StackAlign Align { get => align; set { align = value; Changed(); } }
        public bool FitWidth { get => fitWidth; set { fitWidth = value; Changed(); } }
        public bool FitHeight { get => fitHeight; set { fitHeight = value; Changed(); } }
        public bool SameWidth { get => sameWidth; set { sameWidth = value; Changed(); } }
        public bool SameHeight { get => sameHeight; set { sameHeight = value; Changed(); } }

        /// <summary>Padding per side in simulated pixels. Edits to the returned object are picked up on the next frame.</summary>
        public RectOffset Padding { get => padding; set { padding = value ?? new RectOffset(); Changed(); } }

        /// <summary>Set the same padding on all four sides.</summary>
        public void SetPadding(int all) => SetPadding(all, all);

        /// <summary>Set left/right and top/bottom padding.</summary>
        public void SetPadding(int horizontal, int vertical)
        {
            padding = new RectOffset(horizontal, horizontal, vertical, vertical);
            Changed();
        }

        /// <summary>Size the stack needs for its children, spacing and padding (what Fit To Content sets).</summary>
        public Vector2Int ContentSize { get { Measure(); return _content; } }

        RectTransform Rect => (RectTransform)transform;

        // ------------------------------------------------------------------ factory

        /// <summary>
        /// Create an empty stack under <paramref name="parent"/>, fitted to its content and placed with a
        /// <see cref="PixelAnchor"/>, e.g. <c>PixelStack.Create(canvas.SafeArea, StackDirection.Row,
        /// HAlign.Center, VAlign.Middle)</c> for a row centred on the screen. Add children to fill it.
        /// </summary>
        public static PixelStack Create(RectTransform parent, StackDirection direction, HAlign h, VAlign v,
                                        int x = 0, int y = 0, int spacing = 4, string name = null)
        {
            var stack = Create(parent, direction, spacing, name);
            stack.gameObject.AddComponent<PixelAnchor>().Set(h, v, x, y);
            return stack;
        }

        /// <summary>
        /// Create an empty stack under <paramref name="parent"/>, fitted to its content, without a
        /// <see cref="PixelAnchor"/>: for a stack inside another stack (e.g. the rows of a column).
        /// </summary>
        public static PixelStack Create(RectTransform parent, StackDirection direction, int spacing = 4,
                                        string name = null)
        {
            var go = new GameObject(name ?? direction.ToString(), typeof(RectTransform), typeof(PixelSnap));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            var stack = go.AddComponent<PixelStack>();
            stack.direction = direction;
            stack.spacing = spacing;
            stack.Changed();
            return stack;
        }

        // ------------------------------------------------------------------ lifecycle

        void OnEnable()
        {
            _parentKnown = false;
            if (padding == null) padding = new RectOffset();
            SetDirty();
            Layout();
        }

        void OnDisable()
        {
            _tracker.Clear();
            var parent = ParentStack;
            if (parent) parent.SetDirty();   // it now lays this object out as a plain child
        }

        void OnTransformParentChanged()
        {
            _parentKnown = false;
            SetDirty();
        }

        void OnTransformChildrenChanged()
        {
            // Forget children that left.
            for (int i = _memos.Count - 1; i >= 0; i--)
                if (!_memos[i].rect || _memos[i].rect.parent != transform) _memos.RemoveAt(i);
            SetDirty();
        }

        void OnRectTransformDimensionsChange()
        {
            if (!s_LayingOut) SetDirty();
        }

        void LateUpdate()
        {
            // Cheap change check (no allocations): children added, removed, shown, hidden, resized or
            // re-ordered, a pivot or setting changed. Catches what no callback reports.
            if (_dirty || Signature() != _signature) Layout();
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            if (padding == null) padding = new RectOffset();
            _version++;
            // RectTransform changes aren't allowed inside OnValidate: lay out on the next tick.
            _dirty = true;
            UnityEditor.EditorApplication.delayCall += () => { if (this && isActiveAndEnabled) Layout(); };
        }
#endif

        void Changed()
        {
            _version++;
            if (isActiveAndEnabled && !CanvasUpdateRegistry.IsRebuildingLayout()) Layout();
            else _dirty = true;
        }

        void SetDirty()
        {
            _dirty = true;
            if (!s_LayingOut && isActiveAndEnabled && !CanvasUpdateRegistry.IsRebuildingLayout())
                LayoutRebuilder.MarkLayoutForRebuild(Rect);   // lay out before this frame is drawn
        }

        /// <summary>
        /// Lay out now. Runs automatically when children or settings change; call it after changing children
        /// from code if you need their new positions in the same frame. In nested stacks it lays out the whole
        /// tree from the outermost stack.
        /// </summary>
        public void Layout()
        {
            if (!isActiveAndEnabled) return;
            PixelStack root = this;
            for (int guard = 0; guard < 64; guard++)
            {
                PixelStack p = root.LayingOutParent();
                if (!p) break;
                root = p;
            }
            root.LayoutTree();
        }

        void LayoutTree()
        {
            if (s_LayingOut) return;
            s_LayingOut = true;
            try
            {
                Measure();
                Arrange();
            }
            finally { s_LayingOut = false; }
        }

        // ------------------------------------------------------------------ uGUI layout hooks

        // As an ILayoutGroup, uGUI calls this before drawing whenever a child box resizes (e.g.
        // PixelAutoHeight fitting new text), so the stack catches up in the same frame.
        void ILayoutController.SetLayoutHorizontal()
        {
            if (!LayingOutParent()) LayoutTree();
        }

        void ILayoutController.SetLayoutVertical() { }

        /// <summary>For uGUI layout: measures the content.</summary>
        public void CalculateLayoutInputHorizontal() => Measure();
        public void CalculateLayoutInputVertical() { }
        public float minWidth => _content.x;
        public float preferredWidth => _content.x;
        public float flexibleWidth => -1f;
        public float minHeight => _content.y;
        public float preferredHeight => _content.y;
        public float flexibleHeight => -1f;
        public float maxWidth => -1f;
        public float maxHeight => -1f;
        public int layoutPriority => 1;

        // ------------------------------------------------------------------ layout

        PixelStack ParentStack
        {
            get
            {
                if (!_parentKnown)
                {
                    _parentStack = null;
                    if (transform.parent) transform.parent.TryGetComponent(out _parentStack);
                    _parentKnown = true;
                }
                return _parentStack;
            }
        }

        /// <summary>The enabled PixelStack this stack is a laid-out child of, or null.</summary>
        PixelStack LayingOutParent()
        {
            PixelStack p = ParentStack;
            return p && p.isActiveAndEnabled && p.IsItem(transform, p.HostBox()) ? p : null;
        }

        bool DrivesChildWidth => sameWidth || (direction == StackDirection.Column && align == StackAlign.Stretch);
        bool DrivesChildHeight => sameHeight || (direction == StackDirection.Row && align == StackAlign.Stretch);

        PixelBox HostBox() => TryGetComponent(out PixelBox box) ? box : null;

        bool IsItem(Transform child, PixelBox box)
        {
            if (!(child is RectTransform) || !child.gameObject.activeSelf) return false;
            if (box && (child == box.Content || (box.TitleText && child == box.TitleText.transform))) return false;
            child.GetComponents(s_Ignorers);
            for (int i = 0; i < s_Ignorers.Count; i++)
            {
                ILayoutIgnorer ig = s_Ignorers[i];
                if (ig is Behaviour b && !b.isActiveAndEnabled) continue;
                if (ig.ignoreLayout) { s_Ignorers.Clear(); return false; }
            }
            s_Ignorers.Clear();
            return true;
        }

        // Padding plus the host box's insets.
        void Insets(out int left, out int right, out int top, out int bottom)
        {
            left = padding.left; right = padding.right; top = padding.top; bottom = padding.bottom;
            PixelBox box = HostBox();
            if (box)
            {
                left += box.InsetLeft; right += box.InsetRight;
                top += box.InsetTop; bottom += box.InsetBottom;
            }
        }

        int FindMemo(RectTransform rt)
        {
            for (int i = 0; i < _memos.Count; i++)
                if (_memos[i].rect == rt) return i;
            return -1;
        }

        /// <summary>The child's own size: its current size, or the size it had before the stack drove it.</summary>
        Vector2 NaturalSize(RectTransform child)
        {
            Vector2 cur = child.rect.size;
            int m = FindMemo(child);
            if (m < 0)
            {
                _memos.Add(new SizeMemo { rect = child, natural = cur, applied = NotDriven });
                return cur;
            }
            SizeMemo e = _memos[m];
            for (int a = 0; a < 2; a++)
            {
                if (float.IsNaN(e.applied[a])) e.natural[a] = cur[a];
                else if (Mathf.Abs(cur[a] - e.applied[a]) > 0.01f)
                {
                    // Something else resized it (e.g. PixelAutoHeight, or you): that's its own size now.
                    e.natural[a] = cur[a];
                    e.applied[a] = float.NaN;
                }
            }
            _memos[m] = e;
            return e.natural;
        }

        /// <summary>Bottom-up: find the children and their sizes, and the size that wraps them.</summary>
        void Measure()
        {
            _items.Clear();
            _natural.Clear();
            PixelBox box = HostBox();
            int maxW = 0, maxH = 0;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform t = transform.GetChild(i);
                if (!IsItem(t, box)) continue;
                var child = (RectTransform)t;
                Vector2 nat = NaturalSize(child);
                if (child.TryGetComponent(out PixelStack cs) && cs.isActiveAndEnabled)
                {
                    cs.Measure();
                    if (cs.fitWidth) nat.x = cs._content.x;
                    if (cs.fitHeight) nat.y = cs._content.y;
                }
                _items.Add(child);
                _natural.Add(nat);
                maxW = Mathf.Max(maxW, Mathf.RoundToInt(nat.x));
                maxH = Mathf.Max(maxH, Mathf.RoundToInt(nat.y));
            }
            _maxSize = new Vector2Int(maxW, maxH);

            bool row = direction == StackDirection.Row;
            int n = _items.Count, main = 0, cross = 0;
            for (int i = 0; i < n; i++)
            {
                Vector2Int s = ItemSize(i);
                main += row ? s.x : s.y;
                cross = Mathf.Max(cross, row ? s.y : s.x);
            }
            if (n > 1) main += spacing * (n - 1);

            Insets(out int left, out int right, out int top, out int bottom);
            int w = (row ? main : cross) + left + right;
            int h = (row ? cross : main) + top + bottom;
            _content = new Vector2Int(Mathf.Max(0, w), Mathf.Max(0, h));
        }

        /// <summary>A child's size in whole pixels before Stretch, after Same Width/Height.</summary>
        Vector2Int ItemSize(int i)
        {
            Vector2 nat = _natural[i];
            return new Vector2Int(sameWidth ? _maxSize.x : Mathf.Max(0, Mathf.RoundToInt(nat.x)),
                                  sameHeight ? _maxSize.y : Mathf.Max(0, Mathf.RoundToInt(nat.y)));
        }

        /// <summary>Half of the spare space, rounded so centring matches PixelSnap (extra pixel right / up).</summary>
        static int Half(int free, bool verticalTopDown)
        {
            int floor = Mathf.FloorToInt(free * 0.5f);
            return verticalTopDown ? floor : free - floor;
        }

        /// <summary>Top-down: size this stack, then place and size the children, then lay out child stacks.</summary>
        void Arrange()
        {
            RectTransform rt = Rect;
            _tracker.Clear();

            // Fit To Content, unless a parent stack sizes this axis or the anchors stretch it.
            PixelStack parent = LayingOutParent();
            bool fitW = fitWidth && !(parent && parent.DrivesChildWidth) &&
                        Mathf.Approximately(rt.anchorMin.x, rt.anchorMax.x);
            bool fitH = fitHeight && !(parent && parent.DrivesChildHeight) &&
                        Mathf.Approximately(rt.anchorMin.y, rt.anchorMax.y);
            DrivenTransformProperties self = 0;
            if (fitW) self |= DrivenTransformProperties.SizeDeltaX;
            if (fitH) self |= DrivenTransformProperties.SizeDeltaY;
            if (self != 0) _tracker.Add(this, rt, self);

            bool resized = false;
            if (fitW && Mathf.Abs(rt.rect.width - _content.x) > 0.001f)
            {
                rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, _content.x);
                resized = true;
            }
            if (fitH && Mathf.Abs(rt.rect.height - _content.y) > 0.001f)
            {
                rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _content.y);
                resized = true;
            }
            if (resized && TryGetComponent(out PixelAnchor anchor)) anchor.Apply();   // re-centre on whole pixels

            Insets(out int left, out int right, out int top, out int bottom);
            bool row = direction == StackDirection.Row;
            Rect r = rt.rect;
            int innerW = Mathf.RoundToInt(r.width) - left - right;
            int innerH = Mathf.RoundToInt(r.height) - top - bottom;
            int innerMain = row ? innerW : innerH;
            int innerCross = Mathf.Max(0, row ? innerH : innerW);

            int n = _items.Count;
            int contentMain = row ? _content.x - left - right : _content.y - top - bottom;
            int free = innerMain - contentMain;
            int pos = 0, gapExtra = 0, gapRem = 0;
            switch (justify)
            {
                case StackJustify.Center: pos = Half(free, !row); break;
                case StackJustify.End: pos = free; break;
                case StackJustify.SpaceBetween:
                    if (n > 1 && free > 0) { gapExtra = free / (n - 1); gapRem = free % (n - 1); }
                    break;
            }

            bool driveW = DrivesChildWidth, driveH = DrivesChildHeight;
            for (int i = 0; i < n; i++)
            {
                RectTransform child = _items[i];
                Vector2Int s = ItemSize(i);
                int main = row ? s.x : s.y;
                int cross = align == StackAlign.Stretch ? innerCross : (row ? s.y : s.x);
                int crossPos = align == StackAlign.Center ? Half(innerCross - cross, row)
                             : align == StackAlign.End ? innerCross - cross
                             : 0;

                int x = left + (row ? pos : crossPos);
                int y = top + (row ? crossPos : pos);
                Vector2 nat = _natural[i];
                var size = new Vector2(driveW ? (row ? main : cross) : nat.x,
                                       driveH ? (row ? cross : main) : nat.y);
                PlaceChild(child, x, y, size, driveW, driveH);

                pos += main + spacing + gapExtra + (i < gapRem ? 1 : 0);
            }

            // Child stacks lay out their own children now that their size is known.
            for (int i = 0; i < n; i++)
                if (_items[i].TryGetComponent(out PixelStack cs) && cs.isActiveAndEnabled) cs.Arrange();

            _signature = Signature();
            _dirty = false;
        }

        /// <summary>Put a child's top-left corner at (x, y) pixels from the stack's top-left corner (y down).</summary>
        void PlaceChild(RectTransform child, int x, int y, Vector2 size, bool driveW, bool driveH)
        {
            var props = DrivenTransformProperties.Anchors | DrivenTransformProperties.AnchoredPosition;
            if (driveW) props |= DrivenTransformProperties.SizeDeltaX;
            if (driveH) props |= DrivenTransformProperties.SizeDeltaY;
            _tracker.Add(this, child, props);

            int m = FindMemo(child);
            if (m >= 0)
            {
                SizeMemo e = _memos[m];
                e.applied = new Vector2(driveW ? size.x : float.NaN, driveH ? size.y : float.NaN);
                _memos[m] = e;
            }

            // Fixed anchors at the stack's top-left corner; the size is then just sizeDelta. Writing it
            // keeps the child's size when its anchors were stretched before, gives a child stack its
            // fitted size, and gives a child back its own size when the stack stops driving it.
            if (child.anchorMin != TopLeft) child.anchorMin = TopLeft;
            if (child.anchorMax != TopLeft) child.anchorMax = TopLeft;
            if (child.sizeDelta != size) child.sizeDelta = size;
            Vector2 pivot = child.pivot;
            var p = new Vector2(x + pivot.x * size.x, -(y + (1f - pivot.y) * size.y));
            if (child.anchoredPosition != p) child.anchoredPosition = p;
        }

        /// <summary>Hash of everything the layout depends on. No allocations.</summary>
        int Signature()
        {
            unchecked
            {
                int h = _version;
                h = h * 31 + Rect.rect.size.GetHashCode();
                h = h * 31 + padding.left; h = h * 31 + padding.right;
                h = h * 31 + padding.top;  h = h * 31 + padding.bottom;
                PixelBox box = HostBox();
                if (box)
                {
                    h = h * 31 + box.InsetLeft; h = h * 31 + box.InsetRight;
                    h = h * 31 + box.InsetTop;  h = h * 31 + box.InsetBottom;
                }
                for (int i = 0; i < transform.childCount; i++)
                {
                    Transform t = transform.GetChild(i);
                    h = h * 31 + t.GetHashCode();
                    if (!IsItem(t, box)) continue;
                    var c = (RectTransform)t;
                    h = h * 31 + 1;
                    h = h * 31 + c.rect.size.GetHashCode();
                    h = h * 31 + c.pivot.GetHashCode();
                    if (c.TryGetComponent(out PixelStack cs) && cs.isActiveAndEnabled) h = h * 31 + cs._version;
                }
                return h;
            }
        }
    }
}
