using UnityEngine;

namespace BitboxUI
{
    /// <summary>Where a <see cref="PixelDock"/> snaps its box.</summary>
    public enum DockPosition { Top, Middle, Bottom }

    /// <summary>
    /// Snaps a box to the top, middle or bottom of its parent (usually the <see cref="PixelCanvas"/>'s
    /// Display, i.e. the whole screen), centred horizontally, and keeps it there as the screen resizes.
    ///
    /// The pivot follows the position, so a <see cref="PixelBoxAnimator"/> unrolls the box from the edge
    /// it's docked to and <see cref="PixelAutoHeight"/> grows it away from that edge. Anchors, pivot,
    /// position and width are driven by this component; height is left alone (set it, or let
    /// PixelAutoHeight fit it to the text).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class PixelDock : MonoBehaviour
    {
        [Tooltip("Edge of the parent to snap to. Middle centres the box vertically.")]
        [SerializeField] DockPosition position = DockPosition.Bottom;

        [Tooltip("Gap in simulated pixels between the box and the edge it's docked to (Top/Bottom), " +
                 "and on both sides when Width is 0.")]
        [SerializeField, Min(0)] int margin = 4;

        [Tooltip("Width in simulated pixels. 0 = the parent's full width, minus Margin on each side.")]
        [SerializeField, Min(0)] int width = 272;

        DrivenRectTransformTracker _tracker;

        public DockPosition Position { get => position; set { position = value; Apply(); } }
        public int Margin { get => margin; set { margin = Mathf.Max(0, value); Apply(); } }
        public int Width { get => width; set { width = Mathf.Max(0, value); Apply(); } }

        void OnEnable() => Apply();

        void OnDisable() => _tracker.Clear();

#if UNITY_EDITOR
        void OnValidate()
        {
            margin = Mathf.Max(0, margin);
            width = Mathf.Max(0, width);
            // RectTransform changes aren't allowed inside OnValidate.
            UnityEditor.EditorApplication.delayCall += () => { if (this && isActiveAndEnabled) Apply(); };
        }
#endif

        /// <summary>Snap the box into place now. Runs automatically when enabled or when a setting changes.</summary>
        public void Apply()
        {
            var rt = (RectTransform)transform;

            _tracker.Clear();
            _tracker.Add(this, rt, DrivenTransformProperties.Anchors | DrivenTransformProperties.Pivot |
                                   DrivenTransformProperties.AnchoredPosition | DrivenTransformProperties.SizeDeltaX);

            VAlign v = position == DockPosition.Top ? VAlign.Top
                     : position == DockPosition.Middle ? VAlign.Middle
                     : VAlign.Bottom;
            int y = position == DockPosition.Middle ? 0 : margin;
            int height = Mathf.RoundToInt(rt.rect.height);   // keep the current height (PixelAutoHeight may drive it)

            if (width > 0) PixelLayout.Place(rt, HAlign.Center, v, 0, y, width, height);
            else PixelLayout.Place(rt, HAlign.Stretch, v, margin, y, 0, height);
        }
    }
}
