using UnityEngine;
using UnityEngine.InputSystem;

namespace BitboxUI.Samples
{
    /// <summary>
    /// Bitbox UI dialog demo. Opens modal <see cref="PixelDialog"/>s snapped to the top, middle and
    /// bottom of the screen:
    ///   1 / 2 / 3 — open the top / middle / bottom dialog
    ///   4         — open all three in turn
    ///   Enter or left-click — close the open dialog
    ///
    /// The dialogs are instances of the package's prefabs (Dialog, Notice and RPG Text Box), each a
    /// <see cref="PixelBox"/> under the canvas's Display (the whole screen) with a <see cref="PixelDock"/>
    /// that snaps it to an edge. The pivot follows the dock position, so the
    /// <see cref="PixelBoxAnimator"/> unrolls it from that edge and <see cref="PixelAutoHeight"/> grows it
    /// away from that edge as the text gets longer.
    /// </summary>
    public class DialogDemo : MonoBehaviour
    {
        [SerializeField] PixelDialog topDialog;
        [SerializeField] PixelDialog middleDialog;
        [SerializeField] PixelDialog bottomDialog;

        [TextArea(2, 6)]
        [SerializeField] string topMessage =
            "TOP: snapped to the top edge of the screen. It unrolls downward from that edge, " +
            "and grows downward to fit longer messages.";

        [TextArea(2, 6)]
        [SerializeField] string middleMessage =
            "MIDDLE: centred on the screen, so it opens outward from its centre line. " +
            "While a dialog is open the game is paused (Time.timeScale = 0).";

        [TextArea(2, 6)]
        [SerializeField] string bottomMessage =
            "BOTTOM: snapped to the bottom edge, like a classic RPG text box. It grows upward, " +
            "so long messages never run off the screen.";

        [Tooltip("Shown in the bottom dialog's title bar, like a speaker's name in an RPG.")]
        [SerializeField] string bottomSpeaker = "Narrator";

        [Tooltip("Show a welcome message in the middle dialog when the scene starts.")]
        [SerializeField] bool welcomeOnStart = true;

        [TextArea(2, 6)]
        [SerializeField] string welcomeMessage =
            "Welcome to Bitbox UI! Press 1, 2 or 3 to open a dialog snapped to the top, middle " +
            "or bottom of the screen, or 4 to see all three in turn. Press Enter or click to close.";

        void Start()
        {
            if (welcomeOnStart && middleDialog) middleDialog.Open(welcomeMessage);
        }

        void Update()
        {
            // Ignore keys while a dialog is open, and on the frame one was dismissed.
            if (PixelModal.InputBlocked) return;

            var kb = Keyboard.current;
            if (kb == null) return;

            if (Pressed(kb.digit1Key, kb.numpad1Key)) Open(topDialog, topMessage);
            else if (Pressed(kb.digit2Key, kb.numpad2Key)) Open(middleDialog, middleMessage);
            else if (Pressed(kb.digit3Key, kb.numpad3Key)) OpenBottom();
            else if (Pressed(kb.digit4Key, kb.numpad4Key)) OpenInTurn();
        }

        /// <summary>Top, then middle, then bottom: each opens once the previous one has closed.</summary>
        public void OpenInTurn()
        {
            Open(topDialog, topMessage, () =>
                Open(middleDialog, middleMessage, OpenBottom));
        }

        void OpenBottom()
        {
            if (bottomDialog) bottomDialog.Title = bottomSpeaker;   // e.g. who's speaking
            Open(bottomDialog, bottomMessage);
        }

        static void Open(PixelDialog dialog, string message, System.Action onClosed = null)
        {
            if (dialog) dialog.Open(message, onClosed);
        }

        static bool Pressed(UnityEngine.InputSystem.Controls.KeyControl a, UnityEngine.InputSystem.Controls.KeyControl b) =>
            a.wasPressedThisFrame || b.wasPressedThisFrame;
    }
}
