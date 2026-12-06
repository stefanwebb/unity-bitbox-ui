using UnityEngine;

namespace BitboxUI
{
    public enum HAlign { Left, Center, Right, Stretch }
    public enum VAlign { Top, Middle, Bottom, Stretch }

    /// <summary>
    /// Places RectTransforms relative to their parent with per-axis alignment, in simulated pixels.
    /// Placement is done with anchors/pivots, so it keeps holding when the parent resizes
    /// (e.g. the Display in Expand mode). <see cref="PixelSnap"/> keeps the result on the grid.
    ///
    /// Offsets always point "inward / natural reading direction":
    ///   x — Left: gap from left edge.  Right: gap from right edge.  Center: shift right of centre.  Stretch: inset on both sides.
    ///   y — Top: gap from top edge.    Bottom: gap from bottom edge. Middle: shift down from centre. Stretch: inset on both sides.
    /// width/height are ignored on a Stretch axis.
    /// </summary>
    public static class PixelLayout
    {
        public static void Place(RectTransform rt, HAlign h, VAlign v, int x, int y, int width, int height)
        {
            Vector2 aMin, aMax, pivot, pos, size;

            switch (h)
            {
                case HAlign.Left:   aMin.x = aMax.x = 0f;   pivot.x = 0f;   pos.x = x;  size.x = width; break;
                case HAlign.Center: aMin.x = aMax.x = 0.5f; pivot.x = 0.5f; pos.x = x;  size.x = width; break;
                case HAlign.Right:  aMin.x = aMax.x = 1f;   pivot.x = 1f;   pos.x = -x; size.x = width; break;
                default:            aMin.x = 0f; aMax.x = 1f; pivot.x = 0.5f; pos.x = 0f; size.x = -2 * x; break;
            }

            switch (v)
            {
                case VAlign.Top:    aMin.y = aMax.y = 1f;   pivot.y = 1f;   pos.y = -y; size.y = height; break;
                case VAlign.Middle: aMin.y = aMax.y = 0.5f; pivot.y = 0.5f; pos.y = -y; size.y = height; break;
                case VAlign.Bottom: aMin.y = aMax.y = 0f;   pivot.y = 0f;   pos.y = y;  size.y = height; break;
                default:            aMin.y = 0f; aMax.y = 1f; pivot.y = 0.5f; pos.y = 0f; size.y = -2 * y; break;
            }

            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            // Normalise scale/rotation now; position/size are kept exactly (snapping happens at draw time).
            if (rt.TryGetComponent(out PixelSnap snap)) snap.Snap();
        }

        /// <summary>Round half up, so centred items with a half-pixel leftover always go the same way.</summary>
        public static float RoundPixel(float v) => Mathf.Floor(v + 0.5f);
    }
}
