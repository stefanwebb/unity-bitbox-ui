using UnityEngine;

namespace BitboxUI
{
    /// <summary>
    /// Pixel-grid support for an element of a <see cref="PixelCanvas"/>.
    ///
    /// The RectTransform is never moved or resized: whatever anchors, pivot, position and size you
    /// (or an anchor preset, or a layout) set are kept exactly, so a centred box stays centred however
    /// often it is resized. Snapping happens at draw time instead: <see cref="PixelBox"/> and
    /// <see cref="PixelText"/> round their geometry onto the grid using <see cref="ToGrid"/>.
    ///
    /// The only things enforced on the transform are scale 1, no rotation and z = 0, which would
    /// otherwise make simulated pixels non-square or uneven.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class PixelSnap : MonoBehaviour
    {
        PixelCanvas _canvas;
        RectTransform _rt;

        public PixelCanvas Canvas
        {
            get
            {
                if (!_canvas) _canvas = GetComponentInParent<PixelCanvas>(true);
                return _canvas;
            }
        }

        RectTransform Rect => _rt ? _rt : (_rt = (RectTransform)transform);

        void OnEnable() => Snap();
        void OnTransformParentChanged() { _canvas = null; Snap(); }
        void LateUpdate() => Snap();

        /// <summary>Normalise scale/rotation/depth. Never changes position or size. Returns true if anything changed.</summary>
        public bool Snap()
        {
            RectTransform rt = Rect;
            bool changed = false;
            if (rt.localScale != Vector3.one) { rt.localScale = Vector3.one; changed = true; }
            if (rt.localRotation != Quaternion.identity) { rt.localRotation = Quaternion.identity; changed = true; }
            Vector3 lp = rt.localPosition;
            if (lp.z != 0f) { lp.z = 0f; rt.localPosition = lp; changed = true; }
            return changed;
        }

        /// <summary>
        /// Offset from this rect's local space to Display space (where whole numbers are grid lines).
        /// Local point p sits at p + LocalToDisplayOffset() on the display.
        /// </summary>
        public Vector2 LocalToDisplayOffset()
        {
            var pc = Canvas;
            if (!pc) return Vector2.zero;
            RectTransform rt = Rect;
            Vector3 d = pc.Display.InverseTransformPoint(rt.TransformPoint(Vector3.zero));
            return new Vector2(d.x, d.y);
        }

        /// <summary>Round a local-space point onto the nearest grid line (half rounds up/right).</summary>
        public Vector2 ToGrid(Vector2 local)
        {
            Vector2 o = LocalToDisplayOffset();
            return new Vector2(PixelLayout.RoundPixel(local.x + o.x) - o.x,
                               PixelLayout.RoundPixel(local.y + o.y) - o.y);
        }
    }
}
