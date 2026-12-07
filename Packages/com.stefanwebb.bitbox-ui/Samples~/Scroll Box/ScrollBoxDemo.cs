using UnityEngine;
using UnityEngine.InputSystem;

namespace BitboxUI.Samples
{
    /// <summary>
    /// Bitbox UI scroll box demo: three <see cref="PixelScrollText"/> boxes in different styles.
    ///   - Quest journal: a long text with arrow buttons on its scrollbar, scrolling a whole line at a time.
    ///   - Terminal: a narrow green-on-black log that gets a new line every second. Its scroll view has
    ///     Stick To Bottom, so it follows new lines until you scroll up, and again once you scroll back down.
    ///     Old lines are removed past a limit without moving what you're reading.
    ///   - Messages: also sticks to the bottom; Space posts the next message.
    ///
    /// Controls: mouse wheel or trackpad over a box; drag a thumb or click a track; click a box to give it
    /// the keyboard (its border lights up), then Up/Down, Page Up/Page Down, Home/End.
    /// </summary>
    public class ScrollBoxDemo : MonoBehaviour
    {
        [System.Serializable]
        public class FocusHighlight
        {
            public PixelScrollText box;
            [Tooltip("Border colour while the box has the keyboard focus.")]
            public Color focusBorder = new Color32(255, 214, 92, 255);
            [System.NonSerialized] public Color normalBorder;
            [System.NonSerialized] public bool shown;
        }

        [Tooltip("Boxes whose border changes colour while they have the keyboard focus.")]
        [SerializeField] FocusHighlight[] highlights = new FocusHighlight[0];

        [Header("Terminal")]
        [SerializeField] PixelScrollText terminal;
        [Tooltip("Seconds between new terminal lines (real time).")]
        [SerializeField, Min(0.05f)] float terminalInterval = 1f;
        [Tooltip("Oldest lines are removed past this many.")]
        [SerializeField, Min(1)] int terminalMaxLines = 60;
        [SerializeField] string[] terminalLines =
        {
            "PING relay-7 ... 14 ms",
            "SYNC save slot 2: ok",
            "WARN sector 7G temperature high",
            "MAIL 1 new message from DOC",
            "SCAN perimeter: no motion",
            "LOAD map tiles 0x40-0x7f",
            "AUDIO chip reset",
            "NOTE remember to feed the cat",
            "TIME 03:14 local",
            "DOOR airlock B cycled",
        };

        [Header("Messages")]
        [SerializeField] PixelScrollText messages;
        [SerializeField] string[] messageLines =
        {
            "MIRA: Did you get the map?",
            "ODO: Half of it. The rest is in the tower.",
            "MIRA: Of course it is.",
            "ODO: Bring rope. And snacks.",
            "MIRA: Why snacks?",
            "ODO: It's a very tall tower.",
            "KEEPER: The tower is closed on Tuesdays.",
            "MIRA: Today is Tuesday.",
            "ODO: ...bring more snacks.",
        };

        float _nextLine;
        int _terminalIndex, _messageIndex, _terminalLineCount, _tick;

        void Start()
        {
            foreach (var h in highlights)
                if (h != null && h.box) h.normalBorder = h.box.Box.BorderColor;
            if (terminal) _terminalLineCount = CountLines(terminal.Value);
            _nextLine = Time.unscaledTime + terminalInterval;
        }

        void Update()
        {
            // The terminal keeps logging in real time, even if a dialog has paused the game.
            if (terminal && terminalLines.Length > 0 && Time.unscaledTime >= _nextLine)
            {
                _nextLine = Time.unscaledTime + terminalInterval;
                AddTerminalLine($"{++_tick:000} {terminalLines[_terminalIndex++ % terminalLines.Length]}");
            }

            UpdateHighlights();

            // Ignore keys while a dialog is open, and on the frame one was dismissed.
            if (PixelModal.InputBlocked) return;
            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame && messages && messageLines.Length > 0)
                messages.AppendLine(messageLines[_messageIndex++ % messageLines.Length]);
        }

        /// <summary>
        /// Add a line, dropping the oldest past the limit. When the player has scrolled up to read, removing
        /// lines at the top would shift the text under them, so scroll up by the height that was removed.
        /// </summary>
        void AddTerminalLine(string line)
        {
            if (_terminalLineCount >= terminalMaxLines)
            {
                PixelScrollView view = terminal.View;
                bool following = view.IsStuckToBottom;
                int offset = view.ScrollOffset, height = view.ContentHeight;

                string text = terminal.Value;
                int cut = text.IndexOf('\n');
                terminal.Value = cut >= 0 ? text.Substring(cut + 1) : "";
                _terminalLineCount--;

                if (!following) view.ScrollTo(offset - (height - view.ContentHeight));
            }
            terminal.AppendLine(line);
            _terminalLineCount++;
        }

        void UpdateHighlights()
        {
            foreach (var h in highlights)
            {
                if (h == null || !h.box) continue;
                bool focused = h.box.View && h.box.View.HasFocus;
                if (focused == h.shown) continue;
                h.shown = focused;
                h.box.Box.BorderColor = focused ? h.focusBorder : h.normalBorder;
            }
        }

        static int CountLines(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int n = 1;
            foreach (char c in s) if (c == '\n') n++;
            return n;
        }
    }
}
