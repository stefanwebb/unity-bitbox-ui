using UnityEngine;
using UnityEngine.InputSystem;

namespace BitboxUI.Samples
{
    /// <summary>
    /// Bitbox UI dialog styles demo. Each style is a prefab variant of the package's Dialog prefab
    /// (in this sample's folder) that only changes how the box looks: colours, border thickness,
    /// corners, drop shadow, title bar and fonts.
    ///   1 – 4               — open a style
    ///   Enter or left-click — close it
    /// </summary>
    public class DialogStylesDemo : MonoBehaviour
    {
        [System.Serializable]
        public class Style
        {
            public PixelDialog dialog;
            [TextArea(2, 6)] public string message;
        }

        [SerializeField] Style[] styles = new Style[0];

        [Tooltip("Open the first style when the scene starts.")]
        [SerializeField] bool openFirstOnStart = true;

        void Start()
        {
            if (openFirstOnStart) Open(0);
        }

        void Update()
        {
            // Ignore keys while a dialog is open, and on the frame one was dismissed.
            if (PixelModal.InputBlocked) return;

            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Open(0);
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Open(1);
            else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Open(2);
            else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) Open(3);
        }

        /// <summary>Open style <paramref name="index"/> (0-based).</summary>
        public void Open(int index)
        {
            if (index < 0 || index >= styles.Length || !styles[index].dialog) return;
            styles[index].dialog.Open(styles[index].message);
        }
    }
}
