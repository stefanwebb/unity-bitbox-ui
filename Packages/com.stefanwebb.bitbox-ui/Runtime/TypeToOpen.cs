using UnityEngine;
using UnityEngine.InputSystem;

namespace BitboxUI
{
    /// <summary>
    /// Opens a <see cref="PixelTextInput"/> as soon as the player starts typing (any visible character,
    /// not with Ctrl/Cmd held), passing that first character in. Ignored while a dialog or other modal
    /// UI is open. Keep this on an always-active object (the input box itself is usually inactive).
    /// </summary>
    [DisallowMultipleComponent]
    public class TypeToOpen : MonoBehaviour
    {
        [SerializeField] PixelTextInput input;

        Keyboard _keyboard;

        public PixelTextInput Input { get => input; set => input = value; }

        void OnEnable() => Subscribe();
        void OnDisable() => Unsubscribe();
        void Update() => Subscribe();   // keyboard may connect or change

        void Subscribe()
        {
            if (_keyboard == Keyboard.current) return;
            Unsubscribe();
            _keyboard = Keyboard.current;
            if (_keyboard != null) _keyboard.onTextInput += OnTextInput;
        }

        void Unsubscribe()
        {
            if (_keyboard != null) _keyboard.onTextInput -= OnTextInput;
            _keyboard = null;
        }

        void OnTextInput(char c)
        {
            if (!input || input.IsOpen || PixelModal.InputBlocked) return;
            if (char.IsControl(c) || char.IsWhiteSpace(c)) return;
            if (PixelTextInput.Shortcut(_keyboard)) return;
            if (PixelConsole.ToggleKeyHeld(_keyboard)) return;   // the character of a console's toggle key
            input.Open(c.ToString());
        }
    }
}
