using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BitboxUI
{
    /// <summary>
    /// Modal message box: <see cref="Open"/> shows the text in this box (growing in with its
    /// <see cref="PixelBoxAnimator"/>, if any) and suspends the game (<c>Time.timeScale = 0</c>) until
    /// the player presses Enter or left-clicks anywhere; the game resumes once the box has shrunk away.
    ///
    /// Put it on a PixelBox with a PixelText in its Content, and ideally PixelAutoHeight so the box fits
    /// the message. With Hide On Start the box can stay visible in the scene while you lay it out; it
    /// hides itself when play starts and appears on <see cref="Open"/>. The prefabs in the package's
    /// Prefabs folder are ready-made dialogs.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PixelBox))]
    public class PixelDialog : MonoBehaviour
    {
        [Tooltip("Where the message goes. Empty = first PixelText in the box's Content.")]
        [SerializeField] PixelText text;
        [Tooltip("Pause the game (Time.timeScale = 0) while the dialog is open.")]
        [SerializeField] bool suspendGame = true;
        [Tooltip("Hide the mouse cursor when the dialog opens, until the mouse is next moved (needs PixelCursors).")]
        [SerializeField] bool hideCursor = true;
        [Tooltip("Hide the box when play starts (unless it's being opened), so it can stay visible in the " +
                 "scene while you edit it.")]
        [SerializeField] bool hideOnStart = true;

        /// <summary>True from Open until the box has finished closing.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>True while any modal UI (dialog, text input) is open. See <see cref="PixelModal"/>.</summary>
        public static bool AnyOpen => PixelModal.AnyOpen;

        /// <summary>Frame on which a modal last consumed a dismiss click/key. See <see cref="PixelModal"/>.</summary>
        public static int DismissFrame => PixelModal.DismissFrame;

        /// <summary>
        /// The box's title bar text, e.g. the speaker's name in an RPG text box. Has no visible effect
        /// unless the box has a title bar.
        /// </summary>
        public string Title
        {
            get => GetComponent<PixelBox>().Title;
            set => GetComponent<PixelBox>().Title = value;
        }

        PixelBoxAnimator _animator;
        Action _onClosed;
        int _openedFrame;
        bool _closing;

        PixelText Target
        {
            get
            {
                if (text) return text;
                var box = GetComponent<PixelBox>();
                return box.Content ? box.Content.GetComponentInChildren<PixelText>(true) : null;
            }
        }

        /// <summary>Show <paramref name="message"/> and suspend the game until dismissed.</summary>
        public void Open(string message, Action onClosed = null)
        {
            var t = Target;
            if (t) t.Value = message;
            _onClosed = onClosed;
            _openedFrame = Time.frameCount;
            _closing = false;

            if (!IsOpen)
            {
                IsOpen = true;
                PixelModal.Begin(this, suspendGame);
            }

            if (hideCursor) PixelCursors.HideUntilMoved();

            if (!_animator) TryGetComponent(out _animator);
            if (_animator)
            {
                _animator.onHidden.RemoveListener(Finish);
                _animator.onHidden.AddListener(Finish);
                _animator.Show();
            }
            else gameObject.SetActive(true);
        }

        /// <summary>Close (as if the player dismissed it).</summary>
        public void Close()
        {
            if (!IsOpen || _closing) return;
            _closing = true;
            if (hideCursor) PixelCursors.ShowIfHidden();   // back as soon as it's dismissed, moved or not
            if (_animator && _animator.isActiveAndEnabled) _animator.Hide();
            else Finish();
        }

        void Awake()
        {
            // First activation: hide unless Open() is what activated it.
            if (hideOnStart && !IsOpen) gameObject.SetActive(false);
        }

        void Update()
        {
            if (!IsOpen || _closing || Time.frameCount == _openedFrame) return;   // not the click that opened it

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
            bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (enter || click)
            {
                PixelModal.MarkDismissed();
                Close();
            }
        }

        void Finish()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _closing = false;
            PixelModal.End(this);
            if (hideCursor) PixelCursors.ShowIfHidden();   // also when closed some other way (e.g. deactivated)
            if (!_animator) gameObject.SetActive(false);
            var cb = _onClosed;
            _onClosed = null;
            cb?.Invoke();
        }

        void OnDisable()
        {
            // Deactivated by the animator after hiding, or by something else mid-dialog: never leave the game paused.
            if (IsOpen) Finish();
        }
    }
}
