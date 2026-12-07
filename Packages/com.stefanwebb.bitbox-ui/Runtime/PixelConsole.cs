using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace BitboxUI
{
    /// <summary>
    /// An in-game developer console on a <see cref="PixelBox"/>: scrolling output above an input line with a
    /// prompt and a blinking caret. The toggle key (Backquote, the key left of 1, by default) opens and closes
    /// it; Enter runs the line as a command.
    ///
    /// Commands live in a static registry, so they work whether or not a console exists yet: register them
    /// with <see cref="Register(string, string, Func{string[], string})"/>, or mark static methods with
    /// <see cref="PixelCommandAttribute"/>. Built in: <c>help</c>, <c>clear</c> and <c>echo</c>.
    ///
    /// Keys while open: typing, Backspace/Delete (repeat when held), Left/Right (Ctrl or Alt: by word),
    /// Home/End, Up/Down for history, Tab to complete a command name (again to cycle, Shift+Tab back),
    /// Page Up/Down (or Shift+Up/Down, or the wheel) to scroll the output, Ctrl/Cmd+Home/End to jump to its
    /// top or bottom, Ctrl/Cmd+L to clear, Ctrl/Cmd+V to paste, Ctrl/Cmd+U to delete to the line start,
    /// Esc to close.
    ///
    /// While open the console is modal (<see cref="PixelModal"/>), so gameplay checking
    /// <see cref="PixelModal.InputBlocked"/> ignores the keys; the game keeps running unless
    /// <see cref="SuspendGame"/> is on. Keep the console's GameObject active: it listens for its key while
    /// closed (closed, it's just invisible). Build one with <see cref="Create"/> or <i>GameObject &gt; UI &gt;
    /// Bitbox UI &gt; Console</i>.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PixelBox), typeof(CanvasGroup))]
    public partial class PixelConsole : MonoBehaviour
    {
        [Header("Opening")]
        [Tooltip("Key that opens and closes the console. Input System keys are physical positions: Backquote is " +
                 "the key left of 1 on any layout. None = open it from code only.")]
        [SerializeField] Key toggleKey = Key.Backquote;
        [Tooltip("Pause the game (Time.timeScale = 0) while open. Off = the game keeps running so you can watch " +
                 "commands take effect; gameplay input checking PixelModal.InputBlocked is blocked either way.")]
        [SerializeField] bool suspendGame;
        [Tooltip("Open when play starts.")]
        [SerializeField] bool startOpen;

        [Header("Input Line")]
        [Tooltip("Shown before the typed text, and before each command echoed in the output.")]
        [SerializeField] string prompt = "> ";
        [SerializeField] char caret = '_';
        [Tooltip("Seconds the caret stays on, then off.")]
        [SerializeField, Min(0.05f)] float caretBlink = 0.5f;
        [Tooltip("Longest line the player can type.")]
        [SerializeField, Min(1)] int maxLength = 256;
        [Tooltip("Commands remembered for Up/Down. 0 = no history.")]
        [SerializeField, Min(0)] int historySize = 50;

        [Header("Output")]
        [Tooltip("Printed when play starts. Empty = nothing.")]
        [SerializeField, TextArea(1, 3)] string welcome = "Type help for a list of commands.";
        [Tooltip("Oldest lines are dropped past this many.")]
        [SerializeField, Min(1)] int maxLines = 200;
        [Tooltip("Also print Unity's log messages (Debug.Log, warnings, errors and exceptions) here.")]
        [SerializeField] bool mirrorUnityLog;
        [Tooltip("Colour of commands echoed with the prompt. Plain output uses the output text's own colour.")]
        [SerializeField] Color echoColor = new Color32(140, 200, 255, 255);
        [SerializeField] Color warningColor = new Color32(255, 204, 92, 255);
        [SerializeField] Color errorColor = new Color32(255, 104, 104, 255);
        [Tooltip("Colour of help headings and Tab completion lists.")]
        [SerializeField] Color hintColor = new Color32(140, 148, 176, 255);

        [Header("Layout")]
        [Tooltip("Height of the line between the output and the input line, in simulated pixels. 0 = none.")]
        [SerializeField, Min(0)] int separatorThickness = 1;
        [Tooltip("Gap above and below the separator (or between output and input without one), in simulated pixels.")]
        [SerializeField, Min(0)] int spacing = 2;

        [Header("Parts")]
        [Tooltip("The scrolling output. Created with the console.")]
        [SerializeField] PixelScrollText output;
        [Tooltip("The input line text (prompt and typed text).")]
        [SerializeField] PixelText inputText;
        [Tooltip("The caret, drawn over the input line.")]
        [SerializeField] PixelText caretText;
        [Tooltip("The line between the output and the input line (a borderless PixelBox: set its Fill Color).")]
        [SerializeField] PixelBox separator;

        [Tooltip("Fired when the console opens.")]
        public UnityEvent onOpen = new UnityEvent();
        [Tooltip("Fired when the console closes.")]
        public UnityEvent onClose = new UnityEvent();
        [Tooltip("Fired with each line the player enters, after it has run.")]
        public UnityEvent<string> onCommand = new UnityEvent<string>();

        const float RepeatDelay = 0.4f, RepeatInterval = 0.04f;
        const int MaxCharacters = 12000;   // keeps the output text well inside TextMeshProUGUI's mesh limits
        const int CaretBoxWidth = 16;
        const string Sentinel = "|";       // measured after a string so its trailing spaces count

        static readonly List<PixelConsole> s_instances = new List<PixelConsole>();
        static PixelConsole s_executing, s_lastOpened;
        static bool s_suppressMirror;

        PixelBox _box;
        CanvasGroup _group;
        PixelBoxAnimator _animator;
        Keyboard _keyboard;
        bool _logSubscribed;

        // Input line.
        readonly StringBuilder _line = new StringBuilder();
        int _caret, _viewStart;
        float _caretX, _caretStart;
        bool _inputDirty = true;
        float _inputWidth = -1f, _sentinelWidth = -1f, _measuredFontSize;
        TMP_FontAsset _measuredFont;
        string _shownInput;
        KeyControl _heldKey;
        float _repeatAt;
        int _openedFrame = -1, _toggleFrame = -100;

        // History and completion.
        readonly List<string> _history = new List<string>();
        int _historyIndex = -1;
        string _draft = "";
        readonly List<string> _matches = new List<string>();
        int _matchIndex;
        string _completedLine, _completionRest = "";

        // Output.
        readonly List<string> _entries = new List<string>();
        readonly StringBuilder _text = new StringBuilder();
        readonly StringBuilder _removed = new StringBuilder();   // lines dropped since the last rebuild, to keep the reader's place
        bool _removedTooMuch;
        int _entryChars;
        bool _outputDirty;

        DrivenRectTransformTracker _tracker;
        RectTransform _trackedOutput, _trackedSeparator, _trackedInput, _trackedCaret;

        // ------------------------------------------------------------------ properties

        /// <summary>
        /// The console that commands should print to: the one running the current command, else the one opened
        /// last, else any enabled console. Null when there's none.
        /// </summary>
        public static PixelConsole Current
        {
            get
            {
                if (s_executing) return s_executing;
                if (s_lastOpened && s_lastOpened.isActiveAndEnabled) return s_lastOpened;
                foreach (var c in s_instances)
                    if (c && c.isActiveAndEnabled) return c;
                return null;
            }
        }

        /// <summary>True while the console is open (from <see cref="Open"/> until <see cref="Close"/>).</summary>
        public bool IsOpen { get; private set; }

        public PixelBox Box => _box ? _box : (_box = GetComponent<PixelBox>());

        /// <summary>The output: a <see cref="PixelScrollText"/> (style its Box, Text and View).</summary>
        public PixelScrollText Output => output;

        /// <summary>The input line's text element.</summary>
        public PixelText InputText => inputText;

        /// <summary>The caret's text element.</summary>
        public PixelText CaretText => caretText;

        /// <summary>The line between output and input.</summary>
        public PixelBox Separator => separator;

        /// <summary>Key that opens and closes the console (<see cref="Key.None"/> = code only).</summary>
        public Key ToggleKey { get => toggleKey; set => toggleKey = value; }

        /// <summary>Pause the game while open (off by default). Takes effect at once, even while open.</summary>
        public bool SuspendGame
        {
            get => suspendGame;
            set { suspendGame = value; if (IsOpen) PixelModal.SetSuspending(this, value); }
        }

        public bool StartOpen { get => startOpen; set => startOpen = value; }

        public string Prompt { get => prompt; set { prompt = value ?? ""; _inputDirty = true; } }

        public char Caret { get => caret; set { caret = value; _inputDirty = true; } }

        public float CaretBlink { get => caretBlink; set => caretBlink = Mathf.Max(0.05f, value); }

        public int MaxLength { get => maxLength; set => maxLength = Mathf.Max(1, value); }

        public int HistorySize
        {
            get => historySize;
            set { historySize = Mathf.Max(0, value); TrimHistory(); }
        }

        /// <summary>Lines entered, oldest first.</summary>
        public IReadOnlyList<string> History => _history;

        /// <summary>Printed when play starts.</summary>
        public string Welcome { get => welcome; set => welcome = value; }

        public int MaxLines { get => maxLines; set { maxLines = Mathf.Max(1, value); TrimOutput(); } }

        /// <summary>Also print Unity's log messages here.</summary>
        public bool MirrorUnityLog { get => mirrorUnityLog; set { mirrorUnityLog = value; UpdateLogSubscription(); } }

        public Color EchoColor { get => echoColor; set => echoColor = value; }
        public Color WarningColor { get => warningColor; set => warningColor = value; }
        public Color ErrorColor { get => errorColor; set => errorColor = value; }
        public Color HintColor { get => hintColor; set => hintColor = value; }

        /// <summary>Colour of plain output and of the input line.</summary>
        public Color TextColor
        {
            get => output && output.Text ? output.Text.Text.color : Color.white;
            set
            {
                if (output && output.Text) output.Text.Text.color = value;
                if (inputText) inputText.Text.color = value;
                if (caretText) caretText.Text.color = value;
            }
        }

        public int SeparatorThickness { get => separatorThickness; set => separatorThickness = Mathf.Max(0, value); }
        public int Spacing { get => spacing; set => spacing = Mathf.Max(0, value); }

        /// <summary>The line being typed. Setting it puts the caret at the end.</summary>
        public string InputLine { get => _line.ToString(); set => SetLine(value); }

        /// <summary>Where the caret is in <see cref="InputLine"/> (0 = before the first character).</summary>
        public int CaretPosition { get => _caret; set => MoveCaret(value); }

        int InputLineHeight
        {
            get
            {
                float h = inputText ? PixelAutoHeight.LineHeight(inputText.Text) : 0f;
                return h > 0f ? Mathf.Max(1, Mathf.RoundToInt(h)) : 12;
            }
        }

        /// <summary>Height under the output: input line, spacing and separator.</summary>
        int BottomHeight
        {
            get
            {
                int sep = separator ? separatorThickness : 0;
                return InputLineHeight + (sep > 0 ? spacing * 2 + sep : spacing);
            }
        }

        // ------------------------------------------------------------------ opening

        /// <summary>Open the console (unrolling with its <see cref="PixelBoxAnimator"/>, if any). Play mode only.</summary>
        public void Open()
        {
            if (IsOpen || !Application.isPlaying) return;
            IsOpen = true;
            s_lastOpened = this;
            PixelModal.Begin(this, suspendGame);
            _openedFrame = Time.frameCount;
            _caretStart = Time.unscaledTime;
            _heldKey = null;

            if (!_group) _group = GetComponent<CanvasGroup>();
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
            var view = output ? output.View : null;
            if (view) view.enabled = true;   // re-enabling also sticks it to the bottom
            if (_animator && _animator.isActiveAndEnabled) _animator.Show();

            if (_outputDirty) RebuildOutput();
            if (view) view.ScrollToBottom();
            _inputDirty = true;
            onOpen.Invoke();
        }

        /// <summary>Close the console. Its input line and output are kept for next time.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _heldKey = null;
            PixelModal.End(this);
            PixelModal.MarkDismissed();   // the key that closed it shouldn't also act on the game
            if (caretText) caretText.Text.enabled = false;
            if (_animator && _animator.isActiveAndEnabled) _animator.Hide();
            else HideNow();
            onClose.Invoke();
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>Invisible and ignoring the pointer; the scroll view stops reading the wheel and scrollbar.</summary>
        void HideNow()
        {
            if (!_group) _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            var view = output ? output.View : null;
            if (view) view.enabled = false;
            if (caretText) caretText.Text.enabled = false;
        }

        void OnAnimatorHidden()
        {
            if (!IsOpen) HideNow();
        }

        // ------------------------------------------------------------------ output

        /// <summary>Print text (shown literally: rich-text tags aren't interpreted) in the output's text colour.</summary>
        public void Print(string text) => AddText(text, null);

        /// <summary>Print text in <paramref name="color"/>.</summary>
        public void Print(string text, Color color) => AddText(text, color);

        public void PrintWarning(string text) => AddText(text, warningColor);

        public void PrintError(string text) => AddText(text, errorColor);

        /// <summary>Print TextMeshPro rich text (tags such as &lt;color&gt; are interpreted). Escape untrusted parts with <see cref="Escape"/>.</summary>
        public void PrintRich(string richText)
        {
            richText = richText ?? "";
            int start = 0;
            while (true)
            {
                int nl = richText.IndexOf('\n', start);
                string part = nl < 0 ? richText.Substring(start) : richText.Substring(start, nl - start);
                AddEntry(part.TrimEnd('\r'));
                if (nl < 0) break;
                start = nl + 1;
            }
        }

        /// <summary>Remove all output.</summary>
        public void Clear()
        {
            _entries.Clear();
            _entryChars = 0;
            _removed.Clear();
            _removedTooMuch = false;
            _outputDirty = true;
            if (IsOpen) RebuildOutput();
        }

        /// <summary>
        /// Make <paramref name="text"/> show literally in TextMeshPro rich text: every '&lt;' is wrapped in
        /// &lt;noparse&gt;, so no tag in it is interpreted.
        /// </summary>
        public static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('<') < 0) return text ?? "";
            return text.Replace("<", "<noparse><</noparse>");
        }

        static string Colored(string rich, Color color) =>
            "<color=#" + ColorUtility.ToHtmlStringRGBA(color) + ">" + rich + "</color>";

        void AddText(string text, Color? color)
        {
            text = text ?? "";
            int start = 0;
            while (true)
            {
                int nl = text.IndexOf('\n', start);
                string part = nl < 0 ? text.Substring(start) : text.Substring(start, nl - start);
                part = Escape(part.TrimEnd('\r'));
                AddEntry(color.HasValue && part.Length > 0 ? Colored(part, color.Value) : part);
                if (nl < 0) break;
                start = nl + 1;
            }
        }

        void AddEntry(string entry)
        {
            _entries.Add(entry);
            _entryChars += entry.Length + 1;
            _outputDirty = true;
            TrimOutput();
        }

        void TrimOutput()
        {
            int remove = 0;
            while (_entries.Count - remove > 1 &&
                   (_entries.Count - remove > maxLines || _entryChars > MaxCharacters))
            {
                _entryChars -= _entries[remove].Length + 1;
                remove++;
            }
            if (remove == 0) return;

            // While the player reads further up, remember what was dropped so their place can be kept.
            var view = output ? output.View : null;
            if (IsOpen && view && !view.IsStuckToBottom && !_removedTooMuch)
            {
                for (int i = 0; i < remove; i++)
                {
                    if (_removed.Length > 0) _removed.Append('\n');
                    _removed.Append(_entries[i]);
                }
                if (_removed.Length > MaxCharacters) { _removedTooMuch = true; _removed.Clear(); }
            }
            _entries.RemoveRange(0, remove);
            _outputDirty = true;
        }

        void RebuildOutput()
        {
            _outputDirty = false;
            if (!output || !output.Text)
            {
                _removed.Clear();
                return;
            }
            var view = output.View;
            var tmp = output.Text.Text;
            bool keepPlace = view && !view.IsStuckToBottom && _removed.Length > 0;
            int offset = view ? view.ScrollOffset : 0;
            int removedHeight = keepPlace ? MeasureRemoved(tmp) : 0;

            _text.Clear();
            for (int i = 0; i < _entries.Count; i++)
            {
                if (i > 0) _text.Append('\n');
                _text.Append(_entries[i]);
            }
            output.Value = _text.ToString();

            if (keepPlace) view.ScrollTo(offset - removedHeight);
            _removed.Clear();
            _removedTooMuch = false;
        }

        /// <summary>Height of the dropped lines (each line wraps on its own, so it's their share of the old text).</summary>
        int MeasureRemoved(TextMeshProUGUI tmp)
        {
            string removed = _removed.ToString();
            float width = tmp.rectTransform.rect.width;
            if (width <= 0f) return 0;
            string measured = tmp.textPreprocessor != null ? tmp.textPreprocessor.PreprocessText(removed) : removed;
            return Mathf.Max(0, Mathf.CeilToInt(tmp.GetPreferredValues(measured, width, 0f).y - 0.01f));
        }

        void UpdateLogSubscription()
        {
            bool want = mirrorUnityLog && isActiveAndEnabled && Application.isPlaying;
            if (want == _logSubscribed) return;
            if (want) Application.logMessageReceived += OnUnityLog;
            else Application.logMessageReceived -= OnUnityLog;
            _logSubscribed = want;
        }

        void OnUnityLog(string condition, string stackTrace, LogType type)
        {
            if (s_suppressMirror) return;
            switch (type)
            {
                case LogType.Warning: PrintWarning(condition); break;
                case LogType.Error:
                case LogType.Assert:
                case LogType.Exception: PrintError(condition); break;
                default: Print(condition); break;
            }
        }

        // ------------------------------------------------------------------ running commands

        /// <summary>
        /// Run <paramref name="line"/> as if the player had entered it: echo it with the prompt (unless
        /// <paramref name="echo"/> is false), then run the command and print its result. Unknown commands and
        /// exceptions from handlers are printed in the error colour.
        /// </summary>
        public void Execute(string line, bool echo = true)
        {
            line = line ?? "";
            if (echo) Print(prompt + line, echoColor);
            string[] words = ParseArguments(line);
            if (words.Length == 0) return;

            EnsureCommands();
            if (!s_commands.TryGetValue(words[0], out Command command))
            {
                string near = ClosestName(words[0]);
                PrintError($"Unknown command '{words[0]}'." +
                           (near != null ? $" Did you mean {near}?" : " Type help for a list of commands."));
                return;
            }

            var args = new string[words.Length - 1];
            Array.Copy(words, 1, args, 0, args.Length);
            var previous = s_executing;
            s_executing = this;
            try
            {
                string result = command.Run(args);
                if (!string.IsNullOrEmpty(result)) Print(result);
            }
            catch (PixelCommandException e) { PrintError(e.Message); }
            catch (Exception e) when (e is ArgumentException || e is FormatException || e is OverflowException)
            {
                PrintError($"{command.Name}: {e.Message}");
            }
            catch (Exception e)
            {
                PrintError($"{command.Name}: {e.GetType().Name}: {e.Message}");
                s_suppressMirror = true;   // the console already shows it; the full trace goes to Unity's log
                try { Debug.LogException(e, this); }
                finally { s_suppressMirror = false; }
            }
            finally { s_executing = previous; }
        }

        void Submit()
        {
            string line = _line.ToString();
            _line.Clear();
            _caret = 0;
            _viewStart = 0;
            _historyIndex = -1;
            _draft = "";
            _matches.Clear();
            InputChanged();

            if (!string.IsNullOrWhiteSpace(line) && historySize > 0 &&
                (_history.Count == 0 || _history[_history.Count - 1] != line))
            {
                _history.Add(line);
                TrimHistory();
            }

            var view = output ? output.View : null;
            if (view) view.ScrollToBottom();   // follow the new output, even if the player had scrolled up
            Execute(line);
            if (!string.IsNullOrWhiteSpace(line)) onCommand.Invoke(line);
        }

        void TrimHistory()
        {
            int extra = _history.Count - historySize;
            if (extra > 0) _history.RemoveRange(0, extra);
            if (_historyIndex >= _history.Count) _historyIndex = -1;
        }

        // ------------------------------------------------------------------ factory

        /// <summary>
        /// Create a console docked to the top of the screen (the canvas's Display, or <paramref name="parent"/>),
        /// full width, tall enough for <paramref name="visibleLines"/> lines of output plus the input line, with an
        /// unroll animation. It starts closed in Play mode; the toggle key opens it. Restyle it through
        /// <see cref="Box"/>, <see cref="Output"/> and the colour properties.
        /// </summary>
        public static PixelConsole Create(PixelCanvas canvas, int visibleLines = 8, RectTransform parent = null,
                                          string name = "Console")
        {
            var box = canvas.CreateBox(0, 0, 0, 0, 1, new Color32(86, 96, 136, 255), new Color32(10, 12, 24, 235), 2,
                                       parent ? parent : canvas.Display, name);
            var dock = box.gameObject.AddComponent<PixelDock>();
            dock.Margin = 0;
            dock.Width = 0;
            dock.Position = DockPosition.Top;
            var animator = box.gameObject.AddComponent<PixelBoxAnimator>();
            animator.DeactivateWhenHidden = false;   // the console listens for its key while hidden
            var console = box.gameObject.AddComponent<PixelConsole>();
            console.EnsureParts();
            if (console.output && !string.IsNullOrEmpty(console.welcome))
                console.output.Value = Escape(console.welcome);   // a preview in the Editor; replaced in Play mode
            console.SetVisibleLines(visibleLines);
            console.Layout();
            return console;
        }

        /// <summary>
        /// Set the box's height to show exactly <paramref name="lines"/> lines of output above the input line
        /// (plus border, padding and separator). Needs a box whose height isn't stretched by its anchors.
        /// </summary>
        public void SetVisibleLines(int lines)
        {
            var box = Box;
            int lineH = output ? output.LineHeight : 12;
            int h = Mathf.Max(1, lines) * lineH + BottomHeight + box.InsetTop + box.InsetBottom;
            box.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
        }

        /// <summary>Find or create the output, separator, input line and caret under the box's Content.</summary>
        void EnsureParts()
        {
            var box = Box;
            RectTransform content = box.Content;
            if (!output) output = content.GetComponentInChildren<PixelScrollText>(true);
            if (!separator) separator = FindPart<PixelBox>(content, "Separator");
            if (!inputText) inputText = FindPart<PixelText>(content, "Input");
            if (!caretText) caretText = FindPart<PixelText>(content, "Caret");
            if (output && separator && inputText && caretText) return;

            var pc = GetComponentInParent<PixelCanvas>();
            if (!pc)
            {
                Debug.LogWarning("[Bitbox UI] A PixelConsole must be under a Pixel Canvas to build its parts.", this);
                return;
            }

            Color textColor = new Color32(222, 226, 238, 255);
            if (!output)
            {
                var outputBox = pc.CreateBox(0, 0, 0, 0, 0, null, null, 0, content, "Output");
                output = PixelScrollText.AddTo(outputBox, "", textColor);
                StyleView(output.View, box.BorderColor);
            }
            if (!separator) separator = pc.CreateBox(0, 0, 0, 0, 0, null, box.BorderColor, 0, content, "Separator");
            if (!inputText)
                inputText = pc.CreateText(prompt, 0, 0, 0, 0, textColor, 1, TextAlignmentOptions.TopLeft, content, "Input");
            if (!caretText)
                caretText = pc.CreateText(caret.ToString(), 0, 0, 0, 0, textColor, 1, TextAlignmentOptions.TopLeft,
                                          content, "Caret");

            output.transform.SetSiblingIndex(0);
            separator.transform.SetSiblingIndex(1);
            inputText.transform.SetSiblingIndex(2);
            caretText.transform.SetSiblingIndex(3);   // drawn over the input text
            ConfigureTexts();
        }

        static T FindPart<T>(RectTransform content, string name) where T : Component
        {
            var t = content.Find(name);
            return t ? t.GetComponent<T>() : null;
        }

        static void StyleView(PixelScrollView view, Color border)
        {
            if (!view) return;
            view.StickToBottom = true;
            view.SnapToStep = true;
            var bar = view.Scrollbar;
            if (!bar) return;
            bar.Width = 3;
            bar.ThumbInset = 0;
            bar.MinThumbLength = 4;
            bar.TrackColor = new Color(border.r, border.g, border.b, 0.25f);
            bar.ThumbColor = Color.Lerp(border, Color.white, 0.35f);
            bar.HoverColor = Color.Lerp(border, Color.white, 0.75f);
        }

        /// <summary>Typed text shows literally: no rich text, no "\n" escapes, one line.</summary>
        void ConfigureTexts()
        {
            foreach (var pt in new[] { inputText, caretText })
            {
                if (!pt) continue;
                var tmp = pt.Text;
                if (tmp.richText) tmp.richText = false;
                if (tmp.parseCtrlCharacters) tmp.parseCtrlCharacters = false;
                if (tmp.textWrappingMode != TextWrappingModes.NoWrap) tmp.textWrappingMode = TextWrappingModes.NoWrap;
                if (tmp.overflowMode != TextOverflowModes.Overflow) tmp.overflowMode = TextOverflowModes.Overflow;
            }
            // Output is rich text (for colours), but a typed "\n" must stay two characters.
            if (output && output.Text && output.Text.Text.parseCtrlCharacters) output.Text.Text.parseCtrlCharacters = false;
        }

        // ------------------------------------------------------------------ lifecycle

        void Reset() => EnsureParts();

        void Awake()
        {
            if (!Application.isPlaying) return;
            EnsureParts();
            ConfigureTexts();
            if (TryGetComponent(out _animator))
            {
                _animator.DeactivateWhenHidden = false;
                _animator.onHidden.AddListener(OnAnimatorHidden);
            }
            _outputDirty = true;   // replace the Editor preview on first open
            if (!startOpen) HideNow();
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            if (!string.IsNullOrEmpty(welcome)) Print(welcome);
            if (startOpen) Open();
            else if (_animator && _animator.isActiveAndEnabled) _animator.SetShownImmediate(false);
        }

        void OnEnable()
        {
            if (!s_instances.Contains(this)) s_instances.Add(this);
            _inputDirty = true;
            _inputWidth = -1f;
            if (!Application.isPlaying) return;
            Subscribe();
            UpdateLogSubscription();
            if (!IsOpen) HideNow();
        }

        void OnDisable()
        {
            s_instances.Remove(this);
            if (s_lastOpened == this) s_lastOpened = null;
            Unsubscribe();
            UpdateLogSubscription();
            if (IsOpen)
            {
                IsOpen = false;
                PixelModal.End(this);   // never leave the game paused or blocked
            }
            _heldKey = null;
            _tracker.Clear();
            _trackedOutput = _trackedSeparator = _trackedInput = _trackedCaret = null;
        }

        void OnDestroy()
        {
            if (_animator) _animator.onHidden.RemoveListener(OnAnimatorHidden);
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            maxLength = Mathf.Max(1, maxLength);
            historySize = Mathf.Max(0, historySize);
            maxLines = Mathf.Max(1, maxLines);
            caretBlink = Mathf.Max(0.05f, caretBlink);
            separatorThickness = Mathf.Max(0, separatorThickness);
            spacing = Mathf.Max(0, spacing);
            prompt = prompt ?? "";
            _inputDirty = true;
            if (Application.isPlaying)
            {
                UpdateLogSubscription();
                if (IsOpen) PixelModal.SetSuspending(this, suspendGame);
            }
        }
#endif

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

        void LateUpdate()
        {
            Layout();
            if (Application.isPlaying && IsOpen && _outputDirty) RebuildOutput();
            if (!Application.isPlaying || IsOpen) UpdateInputLine();
            UpdateCaret();
        }

        // ------------------------------------------------------------------ keyboard

        /// <summary>The toggle key's control on <paramref name="kb"/>, or null for None or a key it doesn't have.</summary>
        KeyControl ToggleControl(Keyboard kb)
        {
            if (kb == null || toggleKey == Key.None) return null;
            int i = (int)toggleKey - 1;
            return i >= 0 && i < kb.allKeys.Count ? kb.allKeys[i] : null;
        }

        /// <summary>True while any enabled console's toggle key is held. <see cref="TypeToOpen"/> ignores typing then.</summary>
        internal static bool ToggleKeyHeld(Keyboard kb)
        {
            foreach (var c in s_instances)
            {
                if (!c || !c.isActiveAndEnabled) continue;
                var key = c.ToggleControl(kb);
                if (key != null && key.isPressed) return true;
            }
            return false;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            Subscribe();   // the keyboard may have connected or changed
            var kb = _keyboard;
            if (kb == null) return;

            // A dialog or other modal opened over the console (e.g. by a command) gets the keys until it closes.
            if (Covered) { _heldKey = null; return; }

            var toggle = ToggleControl(kb);
            if (toggle != null && toggle.wasPressedThisFrame && Time.frameCount != _openedFrame)
            {
                if (IsOpen) { Close(); _toggleFrame = Time.frameCount; return; }
                if (!PixelModal.InputBlocked) { Open(); _toggleFrame = Time.frameCount; return; }
            }

            // Not on the frame it opened, nor on the frame a dialog over it was dismissed (by Enter, say).
            if (!IsOpen || Time.frameCount == _openedFrame || PixelModal.DismissFrame == Time.frameCount) return;
            HandleKeys(kb);
        }

        /// <summary>True while the console is open but another modal UI is open too (opened over it).</summary>
        bool Covered => IsOpen && PixelModal.OpenCount > 1;

        void OnTextInput(char c)
        {
            if (!IsOpen || Covered) return;
            if (char.IsControl(c)) return;                        // Enter, Backspace, Tab, Esc... are keys
            if (PixelTextInput.Shortcut(_keyboard)) return;       // Ctrl/Cmd held: a shortcut, not typing
            if (IsToggleCharacter(c)) return;
            Insert(c.ToString());
        }

        /// <summary>The character the toggle key types. A quick tap can be released before it arrives.</summary>
        bool IsToggleCharacter(char c)
        {
            var key = ToggleControl(_keyboard);
            if (key == null) return false;
            if (key.isPressed) return true;
            if (Time.frameCount - _toggleFrame > 2) return false;
            string label = key.displayName;
            return label != null && label.Length == 1 && label[0] == c;
        }

        void HandleKeys(Keyboard kb)
        {
            bool cmd = kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed;
            bool shortcut = kb.ctrlKey.isPressed || cmd;
            var view = output ? output.View : null;

            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { Submit(); return; }
            if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (kb.tabKey.wasPressedThisFrame) Complete(kb.shiftKey.isPressed);

            if (kb.homeKey.wasPressedThisFrame)
            {
                if (shortcut) { if (view) view.ScrollToTop(); }
                else MoveCaret(0);
            }
            if (kb.endKey.wasPressedThisFrame)
            {
                if (shortcut) { if (view) view.ScrollToBottom(); }
                else MoveCaret(_line.Length);
            }
            if (shortcut)
            {
                if (kb.lKey.wasPressedThisFrame) Clear();
                if (kb.vKey.wasPressedThisFrame) Paste();
                if (kb.uKey.wasPressedThisFrame) DeleteRange(0, _caret);
            }

            float now = Time.unscaledTime;
            KeyControl pressed =
                kb.backspaceKey.wasPressedThisFrame ? kb.backspaceKey :
                kb.deleteKey.wasPressedThisFrame ? kb.deleteKey :
                kb.leftArrowKey.wasPressedThisFrame ? kb.leftArrowKey :
                kb.rightArrowKey.wasPressedThisFrame ? kb.rightArrowKey :
                kb.upArrowKey.wasPressedThisFrame ? kb.upArrowKey :
                kb.downArrowKey.wasPressedThisFrame ? kb.downArrowKey :
                kb.pageUpKey.wasPressedThisFrame ? kb.pageUpKey :
                kb.pageDownKey.wasPressedThisFrame ? kb.pageDownKey : null;

            if (pressed != null)
            {
                _heldKey = pressed;
                _repeatAt = now + RepeatDelay;
                KeyAction(kb, pressed);
            }
            else if (_heldKey != null)
            {
                if (!_heldKey.isPressed) _heldKey = null;
                else if (now >= _repeatAt)
                {
                    _repeatAt = now + RepeatInterval;
                    KeyAction(kb, _heldKey);
                }
            }
        }

        void KeyAction(Keyboard kb, KeyControl key)
        {
            bool cmd = kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed;
            bool word = kb.ctrlKey.isPressed || kb.altKey.isPressed;
            var view = output ? output.View : null;

            if (key == kb.backspaceKey)
            {
                if (cmd) DeleteRange(0, _caret);
                else DeleteRange(word ? WordLeft(_caret) : PrevIndex(_caret), _caret);
            }
            else if (key == kb.deleteKey) DeleteRange(_caret, word ? WordRight(_caret) : NextIndex(_caret));
            else if (key == kb.leftArrowKey) MoveCaret(cmd ? 0 : word ? WordLeft(_caret) : PrevIndex(_caret));
            else if (key == kb.rightArrowKey) MoveCaret(cmd ? _line.Length : word ? WordRight(_caret) : NextIndex(_caret));
            else if (key == kb.upArrowKey)
            {
                if (kb.shiftKey.isPressed) { if (view) view.ScrollBySteps(-1); }
                else HistoryStep(-1);
            }
            else if (key == kb.downArrowKey)
            {
                if (kb.shiftKey.isPressed) { if (view) view.ScrollBySteps(1); }
                else HistoryStep(1);
            }
            else if (key == kb.pageUpKey) { if (view) view.ScrollByPages(-1); }
            else if (key == kb.pageDownKey) { if (view) view.ScrollByPages(1); }
        }

        // ------------------------------------------------------------------ line editing

        void SetLine(string text)
        {
            _line.Clear();
            if (!string.IsNullOrEmpty(text))
            {
                foreach (char c in text)
                    if (!char.IsControl(c) && _line.Length < maxLength) _line.Append(c);
            }
            _caret = _line.Length;
            InputChanged();
        }

        void Insert(string s)
        {
            int room = maxLength - _line.Length;
            if (room <= 0 || string.IsNullOrEmpty(s)) return;
            if (s.Length > room) s = s.Substring(0, room);
            _line.Insert(_caret, s);
            _caret += s.Length;
            InputChanged();
        }

        void DeleteRange(int from, int to)
        {
            from = Mathf.Clamp(from, 0, _line.Length);
            to = Mathf.Clamp(to, 0, _line.Length);
            if (to <= from) return;
            _line.Remove(from, to - from);
            _caret = from;
            InputChanged();
        }

        void MoveCaret(int index)
        {
            index = Mathf.Clamp(index, 0, _line.Length);
            if (index == _caret) return;
            _caret = index;
            InputChanged();
        }

        void InputChanged()
        {
            _inputDirty = true;
            _caretStart = Time.unscaledTime;   // caret solid while typing
        }

        int PrevIndex(int i)
        {
            if (i <= 0) return 0;
            return i >= 2 && char.IsLowSurrogate(_line[i - 1]) && char.IsHighSurrogate(_line[i - 2]) ? i - 2 : i - 1;
        }

        int NextIndex(int i)
        {
            if (i >= _line.Length) return _line.Length;
            return i + 1 < _line.Length && char.IsHighSurrogate(_line[i]) && char.IsLowSurrogate(_line[i + 1]) ? i + 2 : i + 1;
        }

        int WordLeft(int i)
        {
            while (i > 0 && _line[i - 1] == ' ') i--;
            while (i > 0 && _line[i - 1] != ' ') i--;
            return i;
        }

        int WordRight(int i)
        {
            while (i < _line.Length && _line[i] == ' ') i++;
            while (i < _line.Length && _line[i] != ' ') i++;
            return i;
        }

        void Paste()
        {
            string s = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrEmpty(s)) return;
            int nl = s.IndexOfAny(new[] { '\r', '\n' });
            if (nl >= 0) s = s.Substring(0, nl);   // first line only: Enter runs it
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) sb.Append(c == '\t' ? ' ' : c);
            for (int i = sb.Length - 1; i >= 0; i--)
                if (char.IsControl(sb[i])) sb.Remove(i, 1);
            Insert(sb.ToString());
        }

        void HistoryStep(int direction)
        {
            if (_history.Count == 0) return;
            if (_historyIndex < 0)
            {
                if (direction > 0) return;
                _draft = _line.ToString();
                _historyIndex = _history.Count - 1;
            }
            else
            {
                int i = _historyIndex + direction;
                if (i < 0) return;   // already at the oldest
                if (i >= _history.Count)
                {
                    _historyIndex = -1;
                    SetLine(_draft);   // back to what was being typed
                    return;
                }
                _historyIndex = i;
            }
            SetLine(_history[_historyIndex]);
        }

        // ------------------------------------------------------------------ tab completion

        /// <summary>
        /// Complete the command name before the caret. One match: complete it and add a space. Several: list
        /// them, complete their common start, and cycle through them on the next presses.
        /// </summary>
        void Complete(bool backwards)
        {
            string line = _line.ToString();
            int n = _matches.Count;
            if (n > 0 && line == _completedLine)
            {
                if (n == 1) return;
                _matchIndex = _matchIndex < 0 ? (backwards ? n - 1 : 0) : (_matchIndex + (backwards ? -1 : 1) + n) % n;
                ApplyCompletion(_matches[_matchIndex], false);
                return;
            }

            _matches.Clear();
            int start = 0;
            while (start < line.Length && line[start] == ' ') start++;
            if (_caret < start) return;
            string prefix = line.Substring(start, _caret - start);
            if (prefix.IndexOf(' ') >= 0) return;   // only the command name completes
            int end = line.IndexOf(' ', start);
            if (end < 0) end = line.Length;
            _completionRest = line.Substring(end);

            foreach (string name in CommandNames)
                if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) _matches.Add(name);
            n = _matches.Count;
            if (n == 0) return;
            if (n == 1)
            {
                ApplyCompletion(_matches[0], true);
                return;
            }

            Print(string.Join("  ", _matches), hintColor);
            string common = CommonPrefix(_matches);
            if (common.Length > prefix.Length)
            {
                _matchIndex = -1;   // next Tab starts cycling
                ApplyCompletion(common, false);
            }
            else
            {
                _matchIndex = backwards ? n - 1 : 0;
                ApplyCompletion(_matches[_matchIndex], false);
            }
        }

        void ApplyCompletion(string word, bool addSpace)
        {
            string rest = _completionRest;
            bool space = addSpace && (rest.Length == 0 || rest[0] != ' ');
            string text = word + (space ? " " : "") + rest;
            int caretAt = word.Length + (addSpace ? 1 : 0);
            _line.Clear();
            _line.Append(text.Length > maxLength ? text.Substring(0, maxLength) : text);
            _caret = Mathf.Min(caretAt, _line.Length);
            _completedLine = _line.ToString();
            InputChanged();
        }

        static string CommonPrefix(List<string> words)
        {
            string first = words[0];
            int len = first.Length;
            for (int i = 1; i < words.Count; i++)
            {
                string w = words[i];
                len = Mathf.Min(len, w.Length);
                for (int j = 0; j < len; j++)
                    if (char.ToLowerInvariant(w[j]) != char.ToLowerInvariant(first[j])) { len = j; break; }
            }
            return first.Substring(0, len);
        }

        // ------------------------------------------------------------------ layout and drawing

        /// <summary>Output fills the box's Content above the separator and the one-line input at the bottom.</summary>
        void Layout()
        {
            RectTransform outRt = output ? output.Box.rectTransform : null;
            RectTransform sepRt = separator ? separator.rectTransform : null;
            RectTransform inRt = inputText ? (RectTransform)inputText.transform : null;
            RectTransform caretRt = caretText ? (RectTransform)caretText.transform : null;
            Track(outRt, sepRt, inRt, caretRt);

            int lineH = InputLineHeight;
            int sep = separator ? separatorThickness : 0;
            int bottom = BottomHeight;
            if (outRt) SetRect(outRt, Vector2.zero, Vector2.one, new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, -bottom));
            if (sepRt) SetRect(sepRt, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, lineH + spacing), new Vector2(0f, sep));
            if (inRt) SetRect(inRt, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, Vector2.zero, new Vector2(0f, lineH));
            if (caretRt) SetRect(caretRt, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(_caretX, 0f), new Vector2(CaretBoxWidth, lineH));
        }

        void Track(RectTransform outRt, RectTransform sepRt, RectTransform inRt, RectTransform caretRt)
        {
            if (outRt == _trackedOutput && sepRt == _trackedSeparator && inRt == _trackedInput && caretRt == _trackedCaret) return;
            const DrivenTransformProperties props =
                DrivenTransformProperties.Anchors | DrivenTransformProperties.Pivot |
                DrivenTransformProperties.AnchoredPosition | DrivenTransformProperties.SizeDelta;
            _tracker.Clear();
            if (outRt) _tracker.Add(this, outRt, props);
            if (sepRt) _tracker.Add(this, sepRt, props);
            if (inRt) _tracker.Add(this, inRt, props);
            if (caretRt) _tracker.Add(this, caretRt, props);
            _trackedOutput = outRt;
            _trackedSeparator = sepRt;
            _trackedInput = inRt;
            _trackedCaret = caretRt;
        }

        static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            if (rt.anchorMin != anchorMin) rt.anchorMin = anchorMin;
            if (rt.anchorMax != anchorMax) rt.anchorMax = anchorMax;
            if (rt.pivot != pivot) rt.pivot = pivot;
            if (rt.sizeDelta != size) rt.sizeDelta = size;
            if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
        }

        /// <summary>
        /// Show the part of the line around the caret that fits after the prompt, and put the caret under its
        /// character. Re-measured only when the text, caret, width or font changes.
        /// </summary>
        void UpdateInputLine()
        {
            if (!inputText) return;
            var tmp = inputText.Text;
            float width = tmp.rectTransform.rect.width;
            if (width != _inputWidth || tmp.font != _measuredFont || tmp.fontSize != _measuredFontSize)
            {
                _inputWidth = width;
                _measuredFont = tmp.font;
                _measuredFontSize = tmp.fontSize;
                _sentinelWidth = -1f;
                _inputDirty = true;
            }
            if (!_inputDirty) return;
            _inputDirty = false;

            string line = _line.ToString();
            int len = line.Length;
            _caret = Mathf.Clamp(_caret, 0, len);
            float promptW = Width(prompt);
            float textArea = Mathf.Max(0f, width - promptW);
            float avail = Mathf.Max(0f, textArea - Width(caret.ToString()));   // room for the caret after the last character

            int start = Mathf.Clamp(_viewStart, 0, _caret);
            if (Width(line, start, _caret) > avail) start = MinStart(line, start + 1, _caret, _caret, avail);
            if (start > 0 && Width(line, start, len) <= avail) start = MinStart(line, 0, start, len, avail);   // fill from the left
            if (start > 0 && start < len && char.IsLowSurrogate(line[start])) start++;
            int end = MaxEnd(line, start, _caret, len, textArea);
            if (end < len && end > start && char.IsLowSurrogate(line[end])) end--;
            _viewStart = start;

            string shown = prompt + line.Substring(start, end - start);
            if (shown != _shownInput || tmp.text != shown)
            {
                _shownInput = shown;
                inputText.Value = shown;
            }
            _caretX = Mathf.Round(promptW + Width(line, start, _caret));
            if (caretText)
            {
                string c = caret.ToString();
                if (caretText.Value != c) caretText.Value = c;
                var rt = (RectTransform)caretText.transform;
                var pos = new Vector2(_caretX, 0f);
                if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
            }
        }

        void UpdateCaret()
        {
            if (!caretText) return;
            bool on = !Application.isPlaying ||
                      (IsOpen && ((Time.unscaledTime - _caretStart) / caretBlink) % 2f < 1f);
            if (caretText.Text.enabled != on) caretText.Text.enabled = on;
        }

        /// <summary>Smallest s in [lo, hi] whose text up to <paramref name="end"/> fits in <paramref name="limit"/> (hi if none).</summary>
        int MinStart(string line, int lo, int hi, int end, float limit)
        {
            if (lo >= hi) return hi;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (Width(line, mid, end) <= limit) hi = mid;
                else lo = mid + 1;
            }
            return lo;
        }

        /// <summary>Largest e in [lo, hi] whose text from <paramref name="start"/> fits in <paramref name="limit"/> (lo if none).</summary>
        int MaxEnd(string line, int start, int lo, int hi, float limit)
        {
            if (lo >= hi) return lo;
            if (Width(line, start, hi) <= limit) return hi;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (Width(line, start, mid) <= limit) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }

        float Width(string line, int from, int to) => to > from ? Width(line.Substring(from, to - from)) : 0f;

        /// <summary>Advance width of <paramref name="s"/> in the input font, trailing spaces included.</summary>
        float Width(string s)
        {
            if (string.IsNullOrEmpty(s) || !inputText) return 0f;
            var tmp = inputText.Text;
            if (_sentinelWidth < 0f) _sentinelWidth = RawWidth(tmp, Sentinel);
            return Mathf.Max(0f, RawWidth(tmp, s + Sentinel) - _sentinelWidth);
        }

        static float RawWidth(TextMeshProUGUI tmp, string s)
        {
            if (tmp.textPreprocessor != null) s = tmp.textPreprocessor.PreprocessText(s);
            return tmp.GetPreferredValues(s).x;
        }

        // Statics survive entering Play mode when domain reload is disabled; start each session clean.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ResetCommands();
            s_instances.Clear();
            s_executing = null;
            s_lastOpened = null;
            s_suppressMirror = false;
        }
    }
}
