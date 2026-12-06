using System.Text;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace BitboxUI
{
    /// <summary>
    /// Single-line pixel text input in a <see cref="PixelBox"/>. <see cref="Open"/> shows it (growing in
    /// with its <see cref="PixelBoxAnimator"/>, if any) and suspends the game like a dialog.
    /// Typing appends at the end (with a blinking caret), Backspace deletes (repeats when held),
    /// Enter submits (logs to the Console and fires <see cref="onSubmit"/>), Esc cancels.
    /// Long text scrolls so its end stays in view.
    ///
    /// Typed text is drawn in the pixel font with rich-text tags off, so "&lt;b&gt;" shows literally.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PixelBox))]
    public class PixelTextInput : MonoBehaviour
    {
        [Tooltip("Where the text is shown. Empty = first PixelText in the box's Content.")]
        [SerializeField] PixelText text;
        [Tooltip("Shown before the typed text.")]
        [SerializeField] string prompt = "> ";
        [SerializeField, Min(1)] int maxLength = 200;
        [Tooltip("Pause the game (Time.timeScale = 0) while the input is open. Off = the game keeps running; " +
                 "gameplay input checking PixelModal.InputBlocked is still blocked.")]
        [SerializeField] bool suspendGame = true;
        [Tooltip("Print the text to the Console on Enter.")]
        [SerializeField] bool logToConsole = true;
        [Tooltip("Seconds the caret stays on, then off.")]
        [SerializeField, Min(0.05f)] float caretBlink = 0.5f;
        [SerializeField] char caret = '_';

        public UnityEvent<string> onSubmit = new UnityEvent<string>();
        public UnityEvent onCancel = new UnityEvent();

        /// <summary>True from Open until the box has finished closing.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Pause the game while open (on by default). Takes effect at once, even while open.</summary>
        public bool SuspendGame
        {
            get => suspendGame;
            set { suspendGame = value; if (IsOpen) PixelModal.SetSuspending(this, value); }
        }

        /// <summary>The typed text (without prompt or caret).</summary>
        public string Value => _sb.ToString();

        const float RepeatDelay = 0.45f, RepeatInterval = 0.04f;

        readonly StringBuilder _sb = new StringBuilder();
        PixelBoxAnimator _animator;
        Keyboard _keyboard;
        bool _closing;
        int _openedFrame;
        char _openChar;           // the character that opened the input (it may also arrive as a text event)
        float _caretStart;
        float _nextRepeat;
        string _visibleText = ""; // tail of the text that fits, recomputed when the text changes
        string _shown;

        PixelText Target
        {
            get
            {
                if (text) return text;
                var box = GetComponent<PixelBox>();
                return box.Content ? box.Content.GetComponentInChildren<PixelText>(true) : null;
            }
        }

        /// <summary>Show the input with <paramref name="initial"/> already typed, and suspend the game.</summary>
        public void Open(string initial = "")
        {
            _sb.Clear();
            if (!string.IsNullOrEmpty(initial)) _sb.Append(initial, 0, Mathf.Min(initial.Length, maxLength));
            _openChar = initial != null && initial.Length == 1 ? initial[0] : '\0';
            _openedFrame = Time.frameCount;
            _closing = false;
            _caretStart = Time.unscaledTime;

            if (!IsOpen)
            {
                IsOpen = true;
                PixelModal.Begin(this, suspendGame);
            }

            if (!_animator) TryGetComponent(out _animator);
            if (_animator)
            {
                _animator.onHidden.RemoveListener(Finish);
                _animator.onHidden.AddListener(Finish);
                _animator.Show();
            }
            else gameObject.SetActive(true);

            var t = Target;
            if (t) t.Text.richText = false;
            TextChanged();
        }

        /// <summary>Log/fire onSubmit with the text, then close.</summary>
        public void Submit()
        {
            if (!IsOpen || _closing) return;
            string value = Value;
            if (logToConsole) Debug.Log(value, this);
            Close();
            onSubmit.Invoke(value);
        }

        /// <summary>Close without submitting.</summary>
        public void Cancel()
        {
            if (!IsOpen || _closing) return;
            Close();
            onCancel.Invoke();
        }

        void Close()
        {
            _closing = true;
            PixelModal.MarkDismissed();
            if (_animator && _animator.isActiveAndEnabled) _animator.Hide();
            else Finish();
        }

        void Finish()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _closing = false;
            PixelModal.End(this);
            if (!_animator) gameObject.SetActive(false);
        }

        void OnEnable() => Subscribe();

        void OnDisable()
        {
            Unsubscribe();
            if (IsOpen) Finish();   // never leave the game paused
        }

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
            if (!IsOpen || _closing) return;
            if (char.IsControl(c)) return;   // Enter, Backspace, Esc, Tab... are handled as keys
            if (Shortcut(_keyboard)) return;
            if (c == _openChar && Time.frameCount == _openedFrame) { _openChar = '\0'; return; }   // already added by Open
            if (_sb.Length >= maxLength) return;
            _sb.Append(c);
            TextChanged();
        }

        /// <summary>Ctrl/Cmd held: a shortcut, not typing.</summary>
        internal static bool Shortcut(Keyboard kb) =>
            kb != null && (kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed);

        void Update()
        {
            Subscribe();   // keyboard may have connected/changed
            if (!IsOpen || _closing) return;

            var kb = _keyboard;
            if (kb != null && Time.frameCount != _openedFrame)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { Submit(); return; }
                if (kb.escapeKey.wasPressedThisFrame) { Cancel(); return; }

                var bs = kb.backspaceKey;
                if (bs.wasPressedThisFrame) { Backspace(); _nextRepeat = Time.unscaledTime + RepeatDelay; }
                else if (bs.isPressed && Time.unscaledTime >= _nextRepeat) { Backspace(); _nextRepeat = Time.unscaledTime + RepeatInterval; }
            }

            Redraw();
        }

        void Backspace()
        {
            if (_sb.Length == 0) return;
            int n = _sb.Length >= 2 && char.IsLowSurrogate(_sb[_sb.Length - 1]) ? 2 : 1;
            _sb.Remove(_sb.Length - n, n);
            TextChanged();
        }

        void TextChanged()
        {
            _caretStart = Time.unscaledTime;   // caret solid while typing
            _visibleText = FittingTail();
            Redraw();
        }

        void Redraw()
        {
            var t = Target;
            if (!t) return;
            bool caretOn = ((Time.unscaledTime - _caretStart) / caretBlink) % 2f < 1f;
            string s = prompt + _visibleText + (caretOn ? caret.ToString() : "");
            if (s != _shown) { _shown = s; t.Value = s; }
        }

        /// <summary>The end of the text that fits on one line with the prompt and caret.</summary>
        string FittingTail()
        {
            var t = Target;
            string full = Value;
            if (!t) return full;
            float width = ((RectTransform)t.transform).rect.width;
            if (width <= 0f) return full;
            var tmp = t.Text;
            int start = 0;
            // Drop characters from the front until it fits (binary search: measuring is the slow part).
            if (Width(tmp, full, 0) > width)
            {
                int lo = 1, hi = full.Length;
                while (lo < hi)
                {
                    int mid = (lo + hi) / 2;
                    if (Width(tmp, full, mid) > width) lo = mid + 1; else hi = mid;
                }
                start = lo;
            }
            return full.Substring(start);
        }

        float Width(TMPro.TextMeshProUGUI tmp, string full, int start)
        {
            string s = prompt + full.Substring(start) + caret;
            if (tmp.textPreprocessor != null) s = tmp.textPreprocessor.PreprocessText(s);
            return tmp.GetPreferredValues(s).x;
        }
    }
}
