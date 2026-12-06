using UnityEngine;

namespace BitboxUI
{
    /// <summary>
    /// Places a box above a point in the world, such as a speaking character's head, LucasArts style.
    ///
    /// Each frame (after characters and cameras have moved) the target is projected onto the screen and
    /// the box's bottom centre is put <see cref="Gap"/> pixels above it, so the box grows upward as text
    /// is added. <see cref="Mode"/> chooses which axes keep tracking; by default (Pinned) neither, so the box
    /// stays where it appeared. The position is whole simulated pixels and only changes once the target has moved a full
    /// pixel, so slow movement doesn't make the text shimmer. The box is kept <see cref="Margin"/> pixels
    /// inside its parent (pinned to the top edge if there's no room above) and hidden while the target
    /// is behind the camera.
    ///
    /// While it has a target it takes over from a <see cref="PixelDock"/> on the same object; clear the
    /// target to hand the box back to the dock. Only runs in Play mode.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]   // after gameplay and camera LateUpdates, and PixelCanvas's layout
    [RequireComponent(typeof(RectTransform))]
    public class PixelFollow : MonoBehaviour
    {
        /// <summary>
        /// Which axes keep tracking the target after the box is placed. A pinned axis keeps the position
        /// from when the box appeared or the target last changed.
        /// </summary>
        public enum FollowMode
        {
            /// <summary>Track the target sideways and up and down.</summary>
            Following,
            /// <summary>Keep the horizontal position; follow up and down (e.g. a character climbing).</summary>
            PinX,
            /// <summary>Keep the height; follow sideways, so a walking character's bob doesn't move the text.</summary>
            PinY,
            /// <summary>Keep both: place the box when it appears, then leave it there.</summary>
            Pinned,
        }

        [Tooltip("What to stand above, e.g. the speaking character. Empty = don't follow (any PixelDock places the box).")]
        [SerializeField] Transform target;
        [Tooltip("Added to the target's position, in world units, e.g. the height of the character's head.")]
        [SerializeField] Vector3 worldOffset = new Vector3(0f, 2f, 0f);
        [Tooltip("Camera that sees the target. Empty = the main camera.")]
        [SerializeField] Camera worldCamera;
        [Tooltip("Which axes keep tracking the target. Pinned (default) places the box when it appears and " +
                 "leaves it there; Pin Y follows sideways only, so a walking character's bob doesn't move the " +
                 "text. Pinned axes are set when the box appears or the target changes.")]
        [SerializeField] FollowMode mode = FollowMode.Pinned;
        [Tooltip("Pixels between the point and the bottom of the box.")]
        [SerializeField, Min(0)] int gap = 4;
        [Tooltip("Keep the box at least this many pixels inside its parent's edges.")]
        [SerializeField, Min(0)] int margin = 4;

        [Header("Width")]
        [Tooltip("Size the box's width to its text, so short lines get a narrow box. Off = keep the current width.")]
        [SerializeField] bool fitWidthToText = true;
        [Tooltip("Widest the box gets when fitting its text; longer text wraps. 0 = the parent's width minus margins.")]
        [SerializeField, Min(0)] int maxWidth = 200;

        DrivenRectTransformTracker _tracker;
        PixelDock _dock;
        bool _dockWasEnabled;
        bool _placed;
        Vector2 _pos;          // bottom-centre in the parent, whole pixels
        CanvasGroup _group;
        PixelBox _box;
        PixelText _text;

        public Transform Target { get => target; set { target = value; _placed = false; } }
        public Vector3 WorldOffset { get => worldOffset; set { worldOffset = value; _placed = false; } }
        public FollowMode Mode { get => mode; set { mode = value; _placed = false; } }
        public int Gap { get => gap; set { gap = Mathf.Max(0, value); _placed = false; } }
        public int Margin { get => margin; set { margin = Mathf.Max(0, value); _placed = false; } }
        public int MaxWidth { get => maxWidth; set => maxWidth = Mathf.Max(0, value); }

        /// <summary>Follow <paramref name="newTarget"/>, optionally with a new offset above it.</summary>
        public void Follow(Transform newTarget, Vector3? offset = null)
        {
            target = newTarget;
            if (offset.HasValue) worldOffset = offset.Value;
            _placed = false;
        }

        void OnEnable() => _placed = false;   // shown again: Pin On Show places it afresh

        void OnDisable()
        {
            _tracker.Clear();
            if (_group) _group.alpha = 1f;
        }

        void LateUpdate()
        {
            if (!target)
            {
                ReleaseToDock();
                return;
            }
            TakeFromDock();

            var rt = (RectTransform)transform;
            var parent = rt.parent as RectTransform;
            if (!parent) return;

            _tracker.Clear();
            _tracker.Add(this, rt, DrivenTransformProperties.Anchors | DrivenTransformProperties.Pivot |
                                   DrivenTransformProperties.AnchoredPosition |
                                   (fitWidthToText ? DrivenTransformProperties.SizeDeltaX : DrivenTransformProperties.None));
            rt.anchorMin = rt.anchorMax = Vector2.zero;   // parent's bottom-left corner
            rt.pivot = new Vector2(0.5f, 0f);              // bottom centre: grows upward

            Rect area = parent.rect;
            if (fitWidthToText) FitWidth(rt, area);

            // Project the target into the parent's space.
            Camera cam = worldCamera ? worldCamera : Camera.main;
            bool visible = cam;
            Vector2 local = Vector2.zero;
            if (cam)
            {
                Vector3 screen = cam.WorldToScreenPoint(target.position + worldOffset);
                var canvas = rt.GetComponentInParent<Canvas>();
                Camera uiCam = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                visible = screen.z > 0f &&
                          RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCam, out local);
            }
            SetVisible(visible);
            if (!visible) return;

            Vector2 want = new Vector2(local.x - area.xMin, local.y - area.yMin + gap);
            bool followX = !_placed || mode == FollowMode.Following || mode == FollowMode.PinY;
            bool followY = !_placed || mode == FollowMode.Following || mode == FollowMode.PinX;
            // Move in whole pixels, and only once the target has moved a full pixel (no shimmer).
            if (followX && (!_placed || Mathf.Abs(want.x - _pos.x) >= 1f)) _pos.x = Mathf.Round(want.x);
            if (followY && (!_placed || Mathf.Abs(want.y - _pos.y) >= 1f)) _pos.y = Mathf.Round(want.y);
            _placed = true;

            // Keep the whole box inside the parent (the box may have grown since it was placed).
            Vector2 size = rt.rect.size;
            float halfW = Mathf.Ceil(size.x * 0.5f);
            float x = Mathf.Clamp(_pos.x, margin + halfW, Mathf.Max(margin + halfW, area.width - margin - halfW));
            float y = Mathf.Clamp(_pos.y, margin, Mathf.Max(margin, area.height - margin - size.y));
            rt.anchoredPosition = new Vector2(x, y);
        }

        /// <summary>Box width = the text's unwrapped width plus the box's insets, up to the max width.</summary>
        void FitWidth(RectTransform rt, Rect area)
        {
            if (!_box) _box = GetComponent<PixelBox>();
            if (!_text) _text = _box && _box.Content ? _box.Content.GetComponentInChildren<PixelText>(true)
                                                     : GetComponentInChildren<PixelText>(true);
            if (!_text) return;

            int insets = _box ? _box.InsetLeft + _box.InsetRight : 0;
            float limit = Mathf.Max(insets + 1, (maxWidth > 0 ? Mathf.Min(maxWidth, area.width - 2 * margin) : area.width - 2 * margin));
            var tmp = _text.Text;
            string s = tmp.text ?? "";
            if (tmp.textPreprocessor != null) s = tmp.textPreprocessor.PreprocessText(s);
            float textWidth = string.IsNullOrEmpty(s) ? 0f : Mathf.Ceil(tmp.GetPreferredValues(s).x - 0.01f);
            float width = Mathf.Min(limit, textWidth + insets);
            if (!Mathf.Approximately(rt.rect.width, width))
                rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }

        void SetVisible(bool visible)
        {
            if (visible && !_group) return;   // never hidden yet: no CanvasGroup needed
            if (!_group && !TryGetComponent(out _group)) _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = visible ? 1f : 0f;
        }

        void TakeFromDock()
        {
            if (!_dock) TryGetComponent(out _dock);
            if (_dock && _dock.enabled)
            {
                _dockWasEnabled = true;
                _dock.enabled = false;
            }
        }

        void ReleaseToDock()
        {
            _tracker.Clear();
            SetVisible(true);
            if (_dockWasEnabled && _dock)
            {
                _dockWasEnabled = false;
                _dock.enabled = true;
            }
        }
    }
}
