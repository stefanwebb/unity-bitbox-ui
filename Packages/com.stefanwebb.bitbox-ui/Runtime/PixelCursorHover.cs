using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BitboxUI
{
    /// <summary>
    /// Shows a <see cref="PixelCursors"/> shape while the pointer is over this UI element, e.g. Text on a
    /// text input or Hand on a button.
    ///
    /// By default (<see cref="Detection.RectBounds"/>) it checks whether the pointer is inside this
    /// element's rect, which works on any element, including a PixelBox, with no EventSystem. Use
    /// <see cref="Detection.PointerEvents"/> when UI in front of the element should block the hover;
    /// that needs an EventSystem and a Graphic with Raycast Target on this object or a child.
    /// </summary>
    [DisallowMultipleComponent]
    public class PixelCursorHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public enum Detection
        {
            /// <summary>Pointer inside this element's rect. No EventSystem needed; ignores UI in front.</summary>
            RectBounds,
            /// <summary>EventSystem pointer events: respects UI in front, needs a Raycast Target Graphic.</summary>
            PointerEvents,
        }

        [SerializeField] PixelCursorShape shape = PixelCursorShape.Hand;
        [Tooltip("Rect Bounds: the pointer is inside this element's rect (works on PixelBox, no EventSystem " +
                 "needed). Pointer Events: uses the EventSystem, so UI in front blocks it, but needs a Graphic " +
                 "with Raycast Target.")]
        [SerializeField] Detection detection = Detection.RectBounds;

        bool _over;
        Canvas _canvas;

        public PixelCursorShape Shape
        {
            get => shape;
            set { shape = value; if (_over) PixelCursors.Set(shape, this); }
        }

        public Detection DetectionMode { get => detection; set { detection = value; SetOver(false); } }

        void Update()
        {
            if (detection != Detection.RectBounds) return;
            var mouse = Mouse.current;
            bool over = false;
            if (mouse != null)
            {
                if (!_canvas) _canvas = GetComponentInParent<Canvas>();
                Camera cam = _canvas && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
                over = RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform,
                                                                          mouse.position.ReadValue(), cam);
            }
            SetOver(over);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (detection == Detection.PointerEvents) SetOver(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (detection == Detection.PointerEvents) SetOver(false);
        }

        void SetOver(bool over)
        {
            if (over == _over) return;
            _over = over;
            if (over) PixelCursors.Set(shape, this);
            else PixelCursors.Clear(this);
        }

        void OnDisable() => SetOver(false);
    }
}
