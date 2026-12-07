using UnityEngine;
using UnityEngine.UI;

namespace BitboxUI
{
    /// <summary>
    /// Keeps a RectTransform at an aligned position in its parent, such as centred on the screen or
    /// 8 px in from the left edge, and keeps it there when the parent or the element resizes. It is the
    /// component form of <see cref="PixelLayout.Place"/>, with the same meaning for the offsets.
    ///
    /// Typical use: on the parent of a <see cref="PixelStack"/> with Fit To Content, so the row or column
    /// of buttons is centred however many buttons it has.
    ///
    /// Centring never leaves the element on a half pixel: when the leftover space is odd, the extra
    /// pixel goes to the right and to the top, the same way <see cref="PixelSnap"/> rounds.
    ///
    /// Anchors, pivot and position are driven by this component, and the size on a Stretch axis. The
    /// size on other axes is left alone: set it, or let a PixelStack fit it to its children. A
    /// <see cref="PixelStack"/> parent skips elements with an enabled PixelAnchor, so an anchored child
    /// of a stack places itself.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    [DefaultExecutionOrder(-50)]   // after PixelStack has fitted its size, before boxes and text re-snap
    public class PixelAnchor : MonoBehaviour, ILayoutIgnorer
    {
        [Tooltip("Horizontal position in the parent. Stretch spans the parent's width, less X on each side.")]
        [SerializeField] HAlign horizontal = HAlign.Center;

        [Tooltip("Vertical position in the parent. Stretch spans the parent's height, less Y on each side.")]
        [SerializeField] VAlign vertical = VAlign.Middle;

        [Tooltip("Horizontal offset in simulated pixels. Left/Right: gap from that edge. Center: shift right. " +
                 "Stretch: inset on both sides.")]
        [SerializeField] int x;

        [Tooltip("Vertical offset in simulated pixels. Top/Bottom: gap from that edge. Middle: shift down. " +
                 "Stretch: inset on both sides.")]
        [SerializeField] int y;

        DrivenRectTransformTracker _tracker;
        Vector2 _lastSize = new Vector2(float.NaN, float.NaN);
        Vector2 _lastParentSize = new Vector2(float.NaN, float.NaN);

        public HAlign Horizontal { get => horizontal; set { horizontal = value; Apply(); } }
        public VAlign Vertical { get => vertical; set { vertical = value; Apply(); } }
        public int X { get => x; set { x = value; Apply(); } }
        public int Y { get => y; set { y = value; Apply(); } }

        /// <summary>A PixelStack parent leaves this element alone while the component is enabled.</summary>
        public bool ignoreLayout => isActiveAndEnabled;

        /// <summary>Set the alignment and offsets in one go, e.g. <c>Set(HAlign.Center, VAlign.Bottom, 0, 4)</c>.</summary>
        public void Set(HAlign h, VAlign v, int offsetX = 0, int offsetY = 0)
        {
            horizontal = h;
            vertical = v;
            x = offsetX;
            y = offsetY;
            Apply();
        }

        void OnEnable() => Apply();

        void OnDisable() => _tracker.Clear();

        void LateUpdate()
        {
            // Re-place when the element or its parent changed size: centring depends on both.
            var rt = (RectTransform)transform;
            var parent = rt.parent as RectTransform;
            Vector2 parentSize = parent ? parent.rect.size : Vector2.zero;
            if (rt.rect.size != _lastSize || parentSize != _lastParentSize) Apply();
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            // RectTransform changes aren't allowed inside OnValidate.
            UnityEditor.EditorApplication.delayCall += () => { if (this && isActiveAndEnabled) Apply(); };
        }
#endif

        /// <summary>Place the element now. Runs automatically when enabled, when a setting changes and on resize.</summary>
        public void Apply()
        {
            if (!isActiveAndEnabled) return;
            var rt = (RectTransform)transform;

            var props = DrivenTransformProperties.Anchors | DrivenTransformProperties.Pivot |
                        DrivenTransformProperties.AnchoredPosition;
            if (horizontal == HAlign.Stretch) props |= DrivenTransformProperties.SizeDeltaX;
            if (vertical == VAlign.Stretch) props |= DrivenTransformProperties.SizeDeltaY;
            _tracker.Clear();
            _tracker.Add(this, rt, props);

            Vector2 size = rt.rect.size;
            int w = Mathf.RoundToInt(size.x), h = Mathf.RoundToInt(size.y);
            PixelLayout.Place(rt, horizontal, vertical, x, y, w, h);

            // Centred on an axis where the parent and the element differ in parity, the edges would fall
            // on half pixels: shift by half a pixel so they land on whole ones (right and up, like PixelSnap).
            var parent = rt.parent as RectTransform;
            Vector2 parentSize = parent ? parent.rect.size : Vector2.zero;
            if (parent && (horizontal == HAlign.Center || vertical == VAlign.Middle))
            {
                Vector2 pos = rt.anchoredPosition;
                if (horizontal == HAlign.Center)
                {
                    float c = (PixelLayout.RoundPixel(parentSize.x) - w) * 0.5f;   // left edge from parent's left
                    pos.x += PixelLayout.RoundPixel(c) - c;
                }
                if (vertical == VAlign.Middle)
                {
                    float c = (PixelLayout.RoundPixel(parentSize.y) - h) * 0.5f;   // top edge from parent's top
                    pos.y += c - Mathf.Floor(c);
                }
                if (pos != rt.anchoredPosition) rt.anchoredPosition = pos;
            }

            _lastSize = rt.rect.size;
            _lastParentSize = parentSize;
        }
    }
}
