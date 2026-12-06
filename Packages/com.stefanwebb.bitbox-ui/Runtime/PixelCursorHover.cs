using UnityEngine;
using UnityEngine.EventSystems;

namespace BitboxUI
{
    /// <summary>
    /// Shows a <see cref="PixelCursors"/> shape while the pointer is over this UI element, e.g. Text on a
    /// text input or Hand on a button. Needs a Graphic with Raycast Target on this object or a child
    /// (input fields and buttons have one; PixelBox and PixelText don't by default).
    /// </summary>
    [DisallowMultipleComponent]
    public class PixelCursorHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] PixelCursorShape shape = PixelCursorShape.Hand;

        bool _over;

        public PixelCursorShape Shape
        {
            get => shape;
            set { shape = value; if (_over) PixelCursors.Set(shape, this); }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _over = true;
            PixelCursors.Set(shape, this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _over = false;
            PixelCursors.Clear(this);
        }

        void OnDisable()
        {
            if (_over) PixelCursors.Clear(this);
            _over = false;
        }
    }
}
