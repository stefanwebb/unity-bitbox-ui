using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace BitboxUI.Samples
{
    /// <summary>
    /// Bitbox UI layout demo. Rows and columns built from the hierarchy: a parent with a
    /// <see cref="PixelStack"/> lines up its children, and a <see cref="PixelAnchor"/> places that parent
    /// on the screen.
    ///
    /// The framed stack in the middle reacts to keys, so you can watch it re-lay out:
    ///   1 — Row / Column
    ///   2 — cycle Justify (Start, Center, End, Space Between)
    ///   3 — cycle Align (Start, Center, End, Stretch)
    ///   4 — add a button        5 — remove the last button
    ///   6 — Fit To Content on / off (on: the frame wraps the buttons and stays centred)
    ///
    /// Around it: a menu column whose buttons stretch to the widest one, a toolbar with Space Between,
    /// and a column of rows (nested stacks).
    /// </summary>
    public class LayoutDemo : MonoBehaviour
    {
        [Tooltip("The stack the keys change.")]
        [SerializeField] PixelStack liveStack;

        [Tooltip("Shows the live stack's current settings.")]
        [SerializeField] PixelText status;

        [Tooltip("Buttons copied into the live stack with 4, in turn. Kept under an inactive object so they don't show.")]
        [SerializeField] PixelBox[] buttonTemplates;

        [Tooltip("Most buttons the live stack may hold.")]
        [SerializeField, Min(1)] int maxButtons = 5;

        Vector2 _frameSize;
        int _added;

        void Start()
        {
            if (liveStack) _frameSize = ((RectTransform)liveStack.transform).rect.size;
            UpdateStatus();
        }

        void Update()
        {
            if (PixelModal.InputBlocked || !liveStack) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            if (Pressed(kb.digit1Key, kb.numpad1Key))
                liveStack.Direction = liveStack.Direction == StackDirection.Row ? StackDirection.Column : StackDirection.Row;
            else if (Pressed(kb.digit2Key, kb.numpad2Key))
                liveStack.Justify = (StackJustify)(((int)liveStack.Justify + 1) % 4);
            else if (Pressed(kb.digit3Key, kb.numpad3Key))
                liveStack.Align = (StackAlign)(((int)liveStack.Align + 1) % 4);
            else if (Pressed(kb.digit4Key, kb.numpad4Key)) AddButton();
            else if (Pressed(kb.digit5Key, kb.numpad5Key)) RemoveButton();
            else if (Pressed(kb.digit6Key, kb.numpad6Key)) ToggleFit();
            else return;

            UpdateStatus();
        }

        void AddButton()
        {
            if (CountButtons() >= maxButtons || buttonTemplates == null || buttonTemplates.Length == 0) return;
            PixelBox template = buttonTemplates[_added % buttonTemplates.Length];
            _added++;
            if (!template) return;
            // Just parent it to the stack: the stack lays it out automatically.
            PixelBox button = Instantiate(template, liveStack.transform, false);
            button.name = template.name;
            button.gameObject.SetActive(true);
        }

        void RemoveButton()
        {
            if (CountButtons() <= 1) return;
            Transform t = liveStack.transform;
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                GameObject go = t.GetChild(i).gameObject;
                if (!go.activeSelf || !go.GetComponent<PixelBox>()) continue;
                go.SetActive(false);   // leaves the layout now; Destroy only happens at the end of the frame
                Destroy(go);
                return;
            }
        }

        void ToggleFit()
        {
            bool fit = !liveStack.FitWidth;
            liveStack.FitWidth = fit;
            liveStack.FitHeight = fit;
            if (!fit)
            {
                // Fit To Content leaves the stack at its fitted size when turned off: put the frame back.
                var rt = (RectTransform)liveStack.transform;
                rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, _frameSize.x);
                rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _frameSize.y);
            }
        }

        int CountButtons()
        {
            int n = 0;
            Transform t = liveStack.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                GameObject go = t.GetChild(i).gameObject;
                if (go.activeSelf && go.GetComponent<PixelBox>()) n++;
            }
            return n;
        }

        void UpdateStatus()
        {
            if (!status || !liveStack) return;
            status.Value = $"{liveStack.Direction}   Justify: {Name(liveStack.Justify)}   Align: {liveStack.Align}   " +
                           $"Fit: {(liveStack.FitWidth ? "On" : "Off")}   Buttons: {CountButtons()}";
        }

        static string Name(StackJustify j) => j == StackJustify.SpaceBetween ? "Space Between" : j.ToString();

        static bool Pressed(KeyControl a, KeyControl b) => a.wasPressedThisFrame || b.wasPressedThisFrame;
    }
}
