using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BitboxUI.Samples
{
    /// <summary>
    /// Bitbox UI buttons demo. <see cref="PixelButton"/>s in a few styles (default, primary, danger,
    /// disabled, a wide fixed-width one and a rounded one with a colour-only press) report clicks in a
    /// status line:
    ///   Mouse        — hover (Hand cursor) and click
    ///   Arrow keys   — move the selection between buttons (EventSystem navigation)
    ///   Enter        — press the selected button
    ///
    /// The wide button enables and disables the Disabled button; Reset Count clears the count. Clicking
    /// the background deselects (uGUI's default); the next arrow key or Enter selects the last button again.
    /// </summary>
    public class ButtonsDemo : MonoBehaviour
    {
        [Tooltip("Buttons whose clicks are reported and counted in the status line.")]
        [SerializeField] PixelButton[] buttons;
        [Tooltip("Selected when the scene starts, so the arrow keys and Enter work straight away.")]
        [SerializeField] PixelButton firstSelected;
        [Tooltip("Button that the toggle button enables and disables.")]
        [SerializeField] PixelButton disabledButton;
        [Tooltip("Wide button that enables and disables the Disabled button.")]
        [SerializeField] PixelButton toggleButton;
        [Tooltip("Button that clears the click count.")]
        [SerializeField] PixelButton resetButton;
        [Tooltip("Status line.")]
        [SerializeField] PixelText status;

        [SerializeField] string enableText = "Enable the disabled button";
        [SerializeField] string disableText = "Disable it again";

        int _clicks;
        GameObject _lastSelected;

        void OnEnable()
        {
            // Two ways to listen: the C# Clicked event, and the onClick UnityEvent (also settable in the Inspector).
            if (buttons != null)
                foreach (var b in buttons)
                    if (b) b.Clicked += OnClicked;
            if (toggleButton) toggleButton.onClick.AddListener(ToggleDisabled);
            if (resetButton) resetButton.onClick.AddListener(ResetCount);
        }

        void OnDisable()
        {
            if (buttons != null)
                foreach (var b in buttons)
                    if (b) b.Clicked -= OnClicked;
            if (toggleButton) toggleButton.onClick.RemoveListener(ToggleDisabled);
            if (resetButton) resetButton.onClick.RemoveListener(ResetCount);
        }

        void Start()
        {
            if (firstSelected && EventSystem.current) EventSystem.current.SetSelectedGameObject(firstSelected.gameObject);
            if (toggleButton && disabledButton) toggleButton.Text = disabledButton.interactable ? disableText : enableText;
            Show("Click a button, or use the arrow keys and Enter.");
        }

        void Update()
        {
            var es = EventSystem.current;
            if (!es) return;
            GameObject current = es.currentSelectedGameObject;
            if (current) { _lastSelected = current; return; }

            // Nothing selected (the background was clicked): the next arrow key or Enter selects again.
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame ||
                kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame ||
                kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                GameObject target = _lastSelected && _lastSelected.activeInHierarchy ? _lastSelected
                                  : firstSelected ? firstSelected.gameObject : null;
                if (target) es.SetSelectedGameObject(target);
            }
        }

        void OnClicked(PixelButton button)
        {
            _clicks++;
            Show($"Clicked {button.Text}: {_clicks} click{(_clicks == 1 ? "" : "s")}");
        }

        void ToggleDisabled()
        {
            if (!disabledButton) return;
            disabledButton.interactable = !disabledButton.interactable;
            toggleButton.Text = disabledButton.interactable ? disableText : enableText;
            Show(disabledButton.interactable ? "The Disabled button now works." : "The Disabled button is off again.");
        }

        void ResetCount()
        {
            _clicks = 0;
            Show("Count reset: 0 clicks");
        }

        void Show(string message)
        {
            if (status) status.Value = message;
        }
    }
}
