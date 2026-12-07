using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BitboxUI
{
    /// <summary>
    /// Appear / disappear animation for a <see cref="PixelBox"/>: appearing grows the box from 0 to its
    /// full height, disappearing shrinks it back to 0. The box's pivot sets the direction: pivot y = 1
    /// unrolls downward from the top edge, 0.5 opens from the middle, 0 grows up from the bottom.
    ///
    /// Only the drawn height changes (<see cref="PixelBox.Reveal"/>), in whole simulated pixels; the
    /// rect, layout and text wrapping stay put. Children (Content text, title, nested boxes) are clipped
    /// to the visible part with a RectMask2D that's only enabled while the box is partly shown.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PixelBox))]
    public class PixelBoxAnimator : MonoBehaviour
    {
        [Tooltip("Seconds to grow from nothing to full height.")]
        [SerializeField, Min(0f)] float appearDuration = 0.2f;
        [Tooltip("Seconds to shrink from full height to nothing.")]
        [SerializeField, Min(0f)] float disappearDuration = 0.15f;
        [Tooltip("Shown height (0–1) over normalised time (0–1) while appearing. Disappearing plays it backwards.")]
        [SerializeField] AnimationCurve easing = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 2f), new Keyframe(1f, 1f, 0f, 0f));   // ease-out
        [Tooltip("Height changes in steps of this many simulated pixels. 1 = smooth; larger = chunkier, more retro.")]
        [SerializeField, Min(1)] int pixelStep = 1;

        [Tooltip("Play the appear animation whenever the box is enabled / activated.")]
        [SerializeField] bool appearOnEnable = true;
        [Tooltip("Deactivate the GameObject when the disappear animation finishes (Show() reactivates it).")]
        [SerializeField] bool deactivateWhenHidden = true;
        [Tooltip("Ignore Time.timeScale, so the animation still plays while the game is paused.")]
        [SerializeField] bool unscaledTime = true;

        public UnityEvent onShown = new UnityEvent();
        public UnityEvent onHidden = new UnityEvent();

        PixelBox _box;
        RectMask2D _mask;
        float _progress = 1f;   // 0 = hidden, 1 = shown; position along the easing curve's time axis
        int _direction;         // +1 appearing, -1 disappearing, 0 idle

        PixelBox Box => _box ? _box : (_box = GetComponent<PixelBox>());

        /// <summary>True when the box is shown or appearing (i.e. not hidden or disappearing).</summary>
        public bool IsShown => _direction > 0 || (_direction == 0 && _progress > 0f);
        public bool IsAnimating => _direction != 0;

        public float AppearDuration { get => appearDuration; set => appearDuration = Mathf.Max(0f, value); }
        public float DisappearDuration { get => disappearDuration; set => disappearDuration = Mathf.Max(0f, value); }

        /// <summary>
        /// Deactivate the GameObject when the disappear animation finishes (on by default). Turn it off for a
        /// box whose own scripts must keep running while hidden, such as a <see cref="PixelConsole"/> listening
        /// for its key.
        /// </summary>
        public bool DeactivateWhenHidden { get => deactivateWhenHidden; set => deactivateWhenHidden = value; }

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            if (appearOnEnable && _direction <= 0)
            {
                if (_direction == 0) _progress = 0f;   // start from nothing (keeps progress if re-shown mid-hide)
                _direction = 1;
            }
            else if (_direction == 0) _progress = 1f;   // activated by something else: just show it
            Apply();
        }

        void OnDisable()
        {
            // Leave the box fully drawn if it's disabled mid-animation by something else.
            if (_direction != 0) { _direction = 0; _progress = 1f; }
            Box.Reveal = 1f;
            if (_mask) _mask.enabled = false;
        }

        /// <summary>Grow the box to full height (activating it if needed).</summary>
        [ContextMenu("Show")]
        public void Show()
        {
            if (!gameObject.activeSelf)
            {
                _progress = 0f;
                _direction = 1;
                gameObject.SetActive(true);   // OnEnable keeps the appear running
            }
            else if (_progress < 1f || _direction < 0) _direction = 1;
            Apply();
        }

        /// <summary>Shrink the box to nothing (then deactivate it, if Deactivate When Hidden).</summary>
        [ContextMenu("Hide")]
        public void Hide()
        {
            if (!isActiveAndEnabled) return;
            _direction = -1;
            if (_progress <= 0f) Finish();   // nothing showing yet: hidden right away (reports onHidden)
            Apply();
        }

        /// <summary>Show if hidden or disappearing, hide if shown or appearing.</summary>
        [ContextMenu("Toggle")]
        public void Toggle() { if (IsShown) Hide(); else Show(); }

        /// <summary>Jump straight to shown or hidden, without animating.</summary>
        public void SetShownImmediate(bool shown)
        {
            if (shown && !gameObject.activeSelf) gameObject.SetActive(true);
            _progress = shown ? 1f : 0f;
            _direction = shown ? 1 : -1;
            Finish();
        }

        void Update()
        {
            if (_direction == 0) return;
            float dt = unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float duration = _direction > 0 ? appearDuration : disappearDuration;
            _progress = duration > 0f ? Mathf.Clamp01(_progress + _direction * dt / duration) : (_direction > 0 ? 1f : 0f);
            if ((_direction > 0 && _progress >= 1f) || (_direction < 0 && _progress <= 0f)) Finish();
            else Apply();
        }

        void Finish()
        {
            int dir = _direction;
            _direction = 0;
            Apply();
            if (dir > 0) onShown.Invoke();
            else if (dir < 0)
            {
                onHidden.Invoke();
                if (deactivateWhenHidden && _progress <= 0f) gameObject.SetActive(false);
            }
        }

        void Apply()
        {
            float reveal = Mathf.Clamp01(easing.Evaluate(_progress));
            if (_progress >= 1f) reveal = 1f;
            else if (_progress <= 0f) reveal = 0f;
            else if (pixelStep > 1)
            {
                float h = Box.rectTransform.rect.height;
                if (h > 0f) reveal = Mathf.Min(1f, Mathf.Floor(h * reveal / pixelStep) * pixelStep / h);
            }
            Box.Reveal = reveal;
            UpdateMask(reveal < 1f);
        }

        /// <summary>Clip children to the drawn part of the box while it's partly shown.</summary>
        void UpdateMask(bool clip)
        {
            if (!clip)
            {
                if (_mask) _mask.enabled = false;
                return;
            }
            if (!_mask && !TryGetComponent(out _mask)) _mask = gameObject.AddComponent<RectMask2D>();
            _mask.enabled = true;
            _mask.softness = Vector2Int.zero;

            Rect r = Box.rectTransform.rect;
            Rect d = Box.DrawnRect();
            // RectMask2D padding: inset from each edge of the rect (left, bottom, right, top).
            var pad = d.height > 0f
                ? new Vector4(d.xMin - r.xMin, d.yMin - r.yMin, r.xMax - d.xMax, r.yMax - d.yMax)
                : new Vector4(0f, r.height, 0f, 0f);   // clip everything
            if (_mask.padding != pad) _mask.padding = pad;
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            appearDuration = Mathf.Max(0f, appearDuration);
            disappearDuration = Mathf.Max(0f, disappearDuration);
            pixelStep = Mathf.Max(1, pixelStep);
        }
#endif
    }
}
