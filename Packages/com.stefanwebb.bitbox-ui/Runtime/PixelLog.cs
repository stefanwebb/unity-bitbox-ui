using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace BitboxUI
{
    /// <summary>How important a <see cref="PixelLog"/> entry is. Each level has its own colour and prefix.</summary>
    public enum LogLevel
    {
        /// <summary>Developer detail. Messages captured from <c>Debug.Log</c> use this level.</summary>
        Debug,
        /// <summary>General information.</summary>
        Info,
        /// <summary>Something happened in the game: an item picked up, a door opened.</summary>
        Event,
        /// <summary>Something the player (or developer) should notice.</summary>
        Warning,
        /// <summary>Something went wrong. Captured errors, exceptions and failed asserts use this level.</summary>
        Error,
    }

    /// <summary>A set of <see cref="LogLevel"/>s, e.g. the levels a <see cref="PixelLog"/> shows.</summary>
    [Flags]
    public enum LogLevels
    {
        None = 0,
        Debug = 1,
        Info = 2,
        Event = 4,
        Warning = 8,
        Error = 16,
        All = Debug | Info | Event | Warning | Error,
    }

    /// <summary>What time a <see cref="PixelLog"/> shows in front of each entry.</summary>
    public enum LogTimestamp
    {
        /// <summary>No timestamp.</summary>
        None,
        /// <summary>Real time since the game started (unscaled, so it keeps counting while paused), as mm:ss
        /// (h:mm:ss after an hour).</summary>
        GameTime,
        /// <summary>The computer's clock, as HH:mm:ss.</summary>
        WallClock,
    }

    /// <summary>How one <see cref="LogLevel"/> looks in a <see cref="PixelLog"/>.</summary>
    [Serializable]
    public struct LogLevelStyle
    {
        [Tooltip("Text colour of the entry.")]
        public Color color;
        [Tooltip("Tag in front of the message, e.g. [!] or ERR, so the level doesn't rely on colour alone. " +
                 "Empty = none.")]
        public string prefix;

        public LogLevelStyle(Color color, string prefix = "")
        {
            this.color = color;
            this.prefix = prefix;
        }
    }

    /// <summary>One message in a <see cref="PixelLog"/>.</summary>
    public sealed class PixelLogEntry
    {
        public LogLevel Level { get; }

        /// <summary>The message, exactly as logged (shown literally: rich-text tags aren't applied).</summary>
        public string Message { get; }

        /// <summary>How many times the message was logged in a row (above 1 only with Collapse Repeats).</summary>
        public int Count { get; internal set; } = 1;

        /// <summary>Unscaled game time (<c>Time.unscaledTime</c>, seconds since the game started) of the latest
        /// occurrence. 0 for entries added in Edit mode.</summary>
        public float GameTime { get; internal set; }

        /// <summary>The computer's clock at the latest occurrence.</summary>
        public DateTime WallClock { get; internal set; }

        internal string line;           // formatted rich text, null when it must be rebuilt
        internal int lineVersion;       // the log's style version the line was formatted with
        internal int renderedLength = -1;   // length of the line in the log's current text, -1 if not shown

        internal PixelLogEntry(LogLevel level, string message)
        {
            Level = level;
            Message = message;
        }

        public override string ToString() => Count > 1 ? $"{Message} (x{Count})" : Message;
    }

    /// <summary>
    /// A log box: a scrolling list of messages (debug, info, events, warnings, errors) in a
    /// <see cref="PixelBox"/>, built on <see cref="PixelScrollText"/> and its <see cref="PixelScrollView"/>, which
    /// sticks to the bottom so the newest message stays in view until the player scrolls up.
    ///
    /// Write to it with <see cref="Log"/> or <see cref="Info"/>, <see cref="Event"/>, <see cref="Warning"/>,
    /// <see cref="Error"/>, <see cref="Debug"/>; from anywhere with <c>PixelLog.Main?.Warning("Low health")</c>.
    /// Each level has a colour and an optional prefix tag. Entries can show a timestamp, identical messages
    /// in a row collapse into "message (x3)", the oldest entries are dropped past <see cref="MaxEntries"/>
    /// (without moving what the player is reading) and <see cref="ShowLevels"/> filters what's shown.
    /// With <see cref="CaptureUnityLog"/> it also shows <c>Debug.Log</c>, warnings, errors and exceptions.
    ///
    /// Messages are shown literally (rich-text tags in them aren't applied). The log is redrawn at most once a
    /// frame, after all the messages of that frame. It never pauses the game or blocks input.
    /// Call it from the main thread; messages from other threads can go through <c>Debug.Log</c> with
    /// <see cref="CaptureUnityLog"/> on.
    ///
    /// Build one with <see cref="Create"/> or <see cref="AddTo"/>, or <i>GameObject &gt; UI &gt; Bitbox UI &gt;
    /// Log Box</i>.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]   // redraw after ordinary scripts have logged this frame
    [RequireComponent(typeof(PixelBox), typeof(PixelScrollText))]
    public class PixelLog : MonoBehaviour
    {
        [Header("Entries")]
        [Tooltip("Oldest entries are removed past this many. 0 = keep everything (the whole log is one text, " +
                 "so keep it to a few hundred).")]
        [SerializeField, Min(0)] int maxEntries = 200;
        [Tooltip("The same message at the same level several times in a row becomes one entry: \"message (x3)\".")]
        [SerializeField] bool collapseRepeats = true;
        [Tooltip("Levels shown. Hidden entries are kept, and appear again when their level is shown.")]
        [SerializeField] LogLevels showLevels = LogLevels.All;

        [Header("Format")]
        [Tooltip("Time in front of each entry: none, game time (mm:ss, unscaled) or the wall clock (HH:mm:ss).")]
        [SerializeField] LogTimestamp timestamps = LogTimestamp.None;
        [SerializeField] Color timestampColor = new Color32(120, 128, 150, 255);
        [SerializeField] LogLevelStyle debugStyle = new LogLevelStyle(new Color32(130, 138, 160, 255), "dbg");
        [SerializeField] LogLevelStyle infoStyle = new LogLevelStyle(new Color32(225, 228, 240, 255));
        [SerializeField] LogLevelStyle eventStyle = new LogLevelStyle(new Color32(120, 220, 140, 255), "*");
        [SerializeField] LogLevelStyle warningStyle = new LogLevelStyle(new Color32(255, 200, 70, 255), "[!]");
        [SerializeField] LogLevelStyle errorStyle = new LogLevelStyle(new Color32(255, 96, 88, 255), "ERR");

        [Header("Unity Console")]
        [Tooltip("Also show Debug.Log (Debug level), Debug.LogWarning (Warning), and Debug.LogError, exceptions " +
                 "and failed asserts (Error), from any thread. Play mode only.")]
        [SerializeField] bool captureUnityLog;

        [Tooltip("The scroll text box the log draws in. Empty = the PixelScrollText on this box.")]
        [SerializeField] PixelScrollText scrollText;

        [Tooltip("Fired for every message logged, including a repeat folded into the previous entry (its Count " +
                 "went up), and for hidden levels.")]
        public UnityEvent<PixelLogEntry> onEntryAdded = new UnityEvent<PixelLogEntry>();

        struct Pending
        {
            public string message;
            public LogType type;
        }

        static readonly List<PixelLog> s_enabled = new List<PixelLog>();

        // Set while a log is adding entries, running listeners or redrawing, on that thread: Unity log messages
        // raised meanwhile (by an onEntryAdded listener, or a warning from the text) aren't captured, so a
        // listener that calls Debug.Log can't feed itself.
        [ThreadStatic] static bool t_writing;

        readonly List<PixelLogEntry> _entries = new List<PixelLogEntry>();
        readonly StringBuilder _sb = new StringBuilder(4096);
        readonly StringBuilder _lineSb = new StringBuilder(128);
        readonly string[] _levelHex = new string[5];
        string _timestampHex;
        int _styleVersion = 1, _hexVersion;
        bool _dirty;
        int _trimmedChars;   // characters of the current text that belong to entries removed since it was built

        readonly object _pendingLock = new object();
        readonly Queue<Pending> _pending = new Queue<Pending>();
        readonly List<Pending> _drain = new List<Pending>();
        volatile bool _hasPending;
        int _dropped;
        int _pendingCap = 200;
        bool _subscribed;

        // ------------------------------------------------------------------ properties

        /// <summary>
        /// The most recently enabled log (null if none is enabled), for game code that just wants to write to
        /// "the" log: <c>PixelLog.Main?.Event("Door unlocked")</c>.
        /// </summary>
        public static PixelLog Main => s_enabled.Count > 0 ? s_enabled[s_enabled.Count - 1] : null;

        public PixelBox Box => ScrollText ? ScrollText.Box : GetComponent<PixelBox>();

        /// <summary>The scroll text box the log draws in (on the same GameObject).</summary>
        public PixelScrollText ScrollText
        {
            get => scrollText ? scrollText : (scrollText = GetComponent<PixelScrollText>());
            set { scrollText = value; MarkDirty(); }
        }

        /// <summary>The scroll view: <c>StickToBottom</c>, <c>ScrollbarVisibility</c>, <c>ScrollToBottom()</c>...</summary>
        public PixelScrollView View => ScrollText ? ScrollText.View : null;

        /// <summary>The text all entries are drawn in. Set its font and scale here; colours come from the level styles.</summary>
        public PixelText Text => ScrollText ? ScrollText.Text : null;

        /// <summary>All entries, oldest first, including those whose level is hidden. Read-only.</summary>
        public IReadOnlyList<PixelLogEntry> Entries => _entries;

        /// <summary>Oldest entries are removed past this many (0 = unlimited). Applied at once.</summary>
        public int MaxEntries
        {
            get => maxEntries;
            set { maxEntries = Mathf.Max(0, value); UpdatePendingCap(); if (Trim()) MarkDirty(); }
        }

        /// <summary>Fold identical consecutive messages into one entry with a count. Affects new messages only.</summary>
        public bool CollapseRepeats { get => collapseRepeats; set => collapseRepeats = value; }

        /// <summary>Levels shown; the log redraws when this changes. Hidden entries are kept.</summary>
        public LogLevels ShowLevels
        {
            get => showLevels;
            set { if (showLevels == value) return; showLevels = value; MarkDirty(); }
        }

        public LogTimestamp Timestamps
        {
            get => timestamps;
            set { if (timestamps == value) return; timestamps = value; StyleChanged(); }
        }

        public Color TimestampColor { get => timestampColor; set { timestampColor = value; StyleChanged(); } }

        /// <summary>
        /// Mirror the Unity Console into this log (Play mode): Debug.Log as Debug, warnings as Warning, errors,
        /// exceptions and asserts as Error. Messages logged by this log's own listeners aren't captured.
        /// </summary>
        public bool CaptureUnityLog
        {
            get => captureUnityLog;
            set { captureUnityLog = value; UpdateSubscription(); }
        }

        // ------------------------------------------------------------------ logging API

        /// <summary>
        /// Add a message. With Collapse Repeats, the same message at the same level as the last entry raises
        /// that entry's count instead. Returns the entry. The log redraws once at the end of the frame.
        /// </summary>
        public PixelLogEntry Log(string message, LogLevel level = LogLevel.Info)
        {
            message = Clean(message);
            bool wasWriting = t_writing;
            t_writing = true;
            try
            {
                PixelLogEntry entry;
                var last = _entries.Count > 0 ? _entries[_entries.Count - 1] : null;
                if (collapseRepeats && last != null && last.Level == level && last.Message == message)
                {
                    entry = last;
                    entry.Count++;
                    entry.line = null;
                }
                else
                {
                    entry = new PixelLogEntry(level, message);
                    _entries.Add(entry);
                    Trim();
                }
                entry.GameTime = Application.isPlaying ? UnityEngine.Time.unscaledTime : 0f;   // Edit-mode previews: 00:00
                entry.WallClock = DateTime.Now;
                MarkDirty();
                onEntryAdded.Invoke(entry);
                return entry;
            }
            finally
            {
                t_writing = wasWriting;
            }
        }

        public PixelLogEntry Debug(string message) => Log(message, LogLevel.Debug);
        public PixelLogEntry Info(string message) => Log(message, LogLevel.Info);
        public PixelLogEntry Event(string message) => Log(message, LogLevel.Event);
        public PixelLogEntry Warning(string message) => Log(message, LogLevel.Warning);
        public PixelLogEntry Error(string message) => Log(message, LogLevel.Error);

        /// <summary>Remove every entry (and any captured messages not shown yet).</summary>
        public void Clear()
        {
            _entries.Clear();
            _trimmedChars = 0;
            lock (_pendingLock)
            {
                _pending.Clear();
                _dropped = 0;
                _hasPending = false;
            }
            MarkDirty();
        }

        public bool IsLevelShown(LogLevel level) => (showLevels & ToMask(level)) != 0;

        public void SetLevelShown(LogLevel level, bool shown) =>
            ShowLevels = shown ? showLevels | ToMask(level) : showLevels & ~ToMask(level);

        /// <summary>The flag of <paramref name="level"/> in a <see cref="LogLevels"/> set.</summary>
        public static LogLevels ToMask(LogLevel level) => (LogLevels)(1 << (int)level);

        /// <summary>The colour and prefix of a level.</summary>
        public LogLevelStyle GetStyle(LogLevel level)
        {
            switch (level)
            {
                case LogLevel.Debug: return debugStyle;
                case LogLevel.Event: return eventStyle;
                case LogLevel.Warning: return warningStyle;
                case LogLevel.Error: return errorStyle;
                default: return infoStyle;
            }
        }

        /// <summary>Set the colour and prefix of a level; every entry is re-formatted.</summary>
        public void SetStyle(LogLevel level, LogLevelStyle style)
        {
            switch (level)
            {
                case LogLevel.Debug: debugStyle = style; break;
                case LogLevel.Event: eventStyle = style; break;
                case LogLevel.Warning: warningStyle = style; break;
                case LogLevel.Error: errorStyle = style; break;
                default: infoStyle = style; break;
            }
            StyleChanged();
        }

        public void SetColor(LogLevel level, Color color)
        {
            var s = GetStyle(level);
            s.color = color;
            SetStyle(level, s);
        }

        public void SetPrefix(LogLevel level, string prefix)
        {
            var s = GetStyle(level);
            s.prefix = prefix;
            SetStyle(level, s);
        }

        /// <summary>
        /// Redraw the log now instead of at the end of the frame, e.g. before reading the view's
        /// <c>MaxScroll</c>. Changes are otherwise batched into one redraw per frame.
        /// </summary>
        public void Rebuild()
        {
            _dirty = false;
            var st = ScrollText;
            PixelText pt = st ? st.Text : null;
            if (!pt)
            {
                _trimmedChars = 0;
                return;
            }
            var tmp = pt.Text;
            if (!tmp.richText) tmp.richText = true;
            var view = st.View;

            bool wasWriting = t_writing;
            t_writing = true;
            try
            {
                // Removing old entries from the top would shift the text under a player who has scrolled up to
                // read: measure the height removed, and scroll up by it once the new text is in.
                int removed = 0, offset = view ? view.ScrollOffset : 0;
                if (_trimmedChars > 0 && view && !view.IsStuckToBottom && offset > 0)
                {
                    string old = tmp.text ?? "";
                    float width = tmp.rectTransform.rect.width;
                    int cut = Mathf.Min(_trimmedChars, old.Length);
                    removed = Measure(tmp, old, width) - Measure(tmp, old.Substring(cut), width);
                }
                _trimmedChars = 0;

                EnsureHex();
                _sb.Clear();
                bool first = true;
                for (int i = 0; i < _entries.Count; i++)
                {
                    var e = _entries[i];
                    if (!IsLevelShown(e.Level))
                    {
                        e.renderedLength = -1;
                        continue;
                    }
                    string line = LineOf(e);
                    if (!first) _sb.Append('\n');
                    first = false;
                    _sb.Append(line);
                    e.renderedLength = line.Length;
                }

                st.Value = _sb.ToString();   // re-wraps, re-measures and lays out the view at once
                if (removed > 0 && view) view.ScrollTo(offset - removed);
            }
            finally
            {
                t_writing = wasWriting;
            }
        }

        /// <summary>
        /// <paramref name="text"/> made safe to show literally in a rich-text TextMeshPro text: tags such as
        /// &lt;color&gt; or &lt;b&gt; and escapes such as \n are shown as typed instead of being applied.
        /// </summary>
        public static string EscapeRichText(string text)
        {
            if (string.IsNullOrEmpty(text) || (text.IndexOf('<') < 0 && text.IndexOf('\\') < 0)) return text ?? "";
            var sb = new StringBuilder(text.Length + 32);
            AppendEscaped(sb, text);
            return sb.ToString();
        }

        // ------------------------------------------------------------------ factory

        /// <summary>
        /// Create a log box: a box at <paramref name="x"/>,<paramref name="y"/> (top-left, simulated pixels, in
        /// <paramref name="parent"/> or the canvas's SafeArea) <paramref name="width"/> wide and
        /// <paramref name="lines"/> lines tall, with a white 1px border, a dark fill and padding 2, whose scroll
        /// view sticks to the bottom. Restyle it through <see cref="Box"/>, <see cref="Text"/> and <see cref="View"/>.
        /// </summary>
        public static PixelLog Create(PixelCanvas canvas, int x, int y, int width, int lines,
                                      RectTransform parent = null, string name = "Log Box")
        {
            var st = PixelScrollText.Create(canvas, x, y, width, lines, "", parent, name);
            return Setup(st);
        }

        /// <summary>
        /// Turn <paramref name="box"/> into a log box: add a <see cref="PixelScrollText"/> (scroll view, scrollbar
        /// and text) if it hasn't one, and this component. The box keeps its size; the view sticks to the bottom.
        /// </summary>
        public static PixelLog AddTo(PixelBox box)
        {
            if (!box.TryGetComponent(out PixelScrollText st) || !st.View || !st.Text)
                st = PixelScrollText.AddTo(box, "");
            return Setup(st);
        }

        static PixelLog Setup(PixelScrollText st)
        {
            if (st.View) st.View.StickToBottom = true;
            if (!st.TryGetComponent(out PixelLog log)) log = st.gameObject.AddComponent<PixelLog>();
            log.scrollText = st;
            log.Rebuild();
            return log;
        }

        // ------------------------------------------------------------------ lifecycle

        void Reset()
        {
            // Added in the Inspector to a plain box: build the scroll view and text.
            EnsureParts();
            var v = View;
            if (v) v.StickToBottom = true;
        }

        void Awake() => EnsureParts();

        void OnEnable()
        {
            s_enabled.Remove(this);
            s_enabled.Add(this);
            UpdatePendingCap();
            UpdateSubscription();
            // At Play the log starts from its entries (none), replacing any preview text saved with the scene.
            MarkDirty();
        }

        void OnDisable()
        {
            s_enabled.Remove(this);
            UpdateSubscription();
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            maxEntries = Mathf.Max(0, maxEntries);
            _styleVersion++;
            if (!Application.isPlaying) return;   // in the Editor the text is a preview: leave it
            UpdatePendingCap();
            Trim();
            UpdateSubscription();
            _dirty = true;
        }
#endif

        void LateUpdate()
        {
            if (_hasPending) DrainCaptured();
            if (_dirty) Rebuild();
        }

        // ------------------------------------------------------------------ internals

        void EnsureParts()
        {
            var st = ScrollText;
            if (st && (!st.View || !st.Text) && st.TryGetComponent(out PixelBox box) &&
                box.GetComponentInParent<PixelCanvas>())
                PixelScrollText.AddTo(box, "");
        }

        void MarkDirty()
        {
            _dirty = true;
            // No LateUpdate in Edit mode (e.g. a menu item or builder adding preview entries): draw now.
            if (!Application.isPlaying) Rebuild();
        }

        void StyleChanged()
        {
            _styleVersion++;
            MarkDirty();
        }

        /// <summary>Drop the oldest entries past the limit. True if any were removed.</summary>
        bool Trim()
        {
            int excess = maxEntries > 0 ? _entries.Count - maxEntries : 0;
            if (excess <= 0) return false;
            for (int i = 0; i < excess; i++)
                if (_entries[i].renderedLength >= 0) _trimmedChars += _entries[i].renderedLength + 1;   // + '\n'
            _entries.RemoveRange(0, excess);
            return true;
        }

        void EnsureHex()
        {
            if (_hexVersion == _styleVersion) return;
            _hexVersion = _styleVersion;
            for (int i = 0; i < _levelHex.Length; i++)
                _levelHex[i] = ColorUtility.ToHtmlStringRGBA(GetStyle((LogLevel)i).color);
            _timestampHex = ColorUtility.ToHtmlStringRGBA(timestampColor);
        }

        string LineOf(PixelLogEntry e)
        {
            if (e.line != null && e.lineVersion == _styleVersion) return e.line;
            var sb = _lineSb;
            sb.Clear();
            if (timestamps != LogTimestamp.None)
            {
                sb.Append("<color=#").Append(_timestampHex).Append('>');
                AppendTime(sb, e);
                sb.Append("</color> ");
            }
            sb.Append("<color=#").Append(_levelHex[(int)e.Level]).Append('>');
            string prefix = GetStyle(e.Level).prefix;
            if (!string.IsNullOrEmpty(prefix))
            {
                AppendEscaped(sb, prefix);
                sb.Append(' ');
            }
            AppendEscaped(sb, e.Message);
            if (e.Count > 1) sb.Append(" (x").Append(e.Count).Append(')');
            sb.Append("</color>");
            e.line = sb.ToString();
            e.lineVersion = _styleVersion;
            return e.line;
        }

        void AppendTime(StringBuilder sb, PixelLogEntry e)
        {
            if (timestamps == LogTimestamp.WallClock)
            {
                sb.Append(e.WallClock.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
                return;
            }
            int s = Mathf.Max(0, Mathf.FloorToInt(e.GameTime));
            int h = s / 3600, m = s / 60 % 60;
            s %= 60;
            if (h > 0) sb.Append(h).Append(':');
            Append2(sb, m).Append(':');
            Append2(sb, s);
        }

        static StringBuilder Append2(StringBuilder sb, int v) => sb.Append((char)('0' + v / 10)).Append((char)('0' + v % 10));

        /// <summary>
        /// Append <paramref name="s"/> so TMP shows it literally. Text with '&lt;' or '\' goes in a &lt;noparse&gt;
        /// block. Inside one, TMP still ends the block at "&lt;/noparse" (whatever follows) and still applies
        /// \uXXXX escapes, so those are broken up with an empty &lt;/noparse&gt;&lt;noparse&gt; pair; a '&lt;'
        /// directly before another '&lt;' never starts a tag, which shows the broken "&lt;/noparse" literally.
        /// </summary>
        static void AppendEscaped(StringBuilder sb, string s)
        {
            if (s.IndexOf('<') < 0 && s.IndexOf('\\') < 0)
            {
                sb.Append(s);
                return;
            }
            const string Close = "</noparse>", Open = "<noparse>";
            sb.Append(Open);
            int n = s.Length;
            for (int i = 0; i < n; i++)
            {
                char c = s[i];
                if (c == '<' && string.Compare(s, i, "</noparse", 0, 9, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    sb.Append('<').Append(Close).Append(Open);   // "<" then "/noparse" in a fresh block
                    continue;
                }
                sb.Append(c);
                if (c == '\\' && i + 1 < n) sb.Append(Close).Append(Open);
            }
            sb.Append(Close);
        }

        static string Clean(string message)
        {
            if (string.IsNullOrEmpty(message)) return "";
            if (message.IndexOf('\r') >= 0) message = message.Replace("\r\n", "\n").Replace('\r', '\n');
            return message.TrimEnd('\n');
        }

        /// <summary>Height of <paramref name="text"/> in <paramref name="tmp"/>'s settings, wrapped at <paramref name="width"/>.</summary>
        static int Measure(TextMeshProUGUI tmp, string text, float width)
        {
            if (string.IsNullOrEmpty(text) || width <= 0f) return 0;
            string measured = tmp.textPreprocessor != null ? tmp.textPreprocessor.PreprocessText(text) : text;
            return Mathf.Max(0, Mathf.CeilToInt(tmp.GetPreferredValues(measured, width, 0f).y - 0.01f));
        }

        // ------------------------------------------------------------------ Unity log capture

        void UpdateSubscription()
        {
            bool want = captureUnityLog && isActiveAndEnabled && Application.isPlaying;
            if (want == _subscribed) return;
            _subscribed = want;
            if (want) Application.logMessageReceivedThreaded += OnUnityLog;
            else
            {
                Application.logMessageReceivedThreaded -= OnUnityLog;
                lock (_pendingLock)
                {
                    _pending.Clear();
                    _dropped = 0;
                    _hasPending = false;
                }
            }
        }

        void UpdatePendingCap() => _pendingCap = maxEntries > 0 ? Mathf.Max(maxEntries, 16) : 1000;

        /// <summary>Any thread. Queues the message; it's added on the main thread in LateUpdate.</summary>
        void OnUnityLog(string condition, string stackTrace, LogType type)
        {
            if (t_writing) return;
            lock (_pendingLock)
            {
                _pending.Enqueue(new Pending { message = condition, type = type });
                // Only the last MaxEntries can be shown anyway; don't let a flood of messages grow the queue.
                while (_pending.Count > _pendingCap)
                {
                    _pending.Dequeue();
                    _dropped++;
                }
                _hasPending = true;
            }
        }

        void DrainCaptured()
        {
            int dropped;
            lock (_pendingLock)
            {
                _drain.Clear();
                while (_pending.Count > 0) _drain.Add(_pending.Dequeue());
                dropped = _dropped;
                _dropped = 0;
                _hasPending = false;
            }
            if (dropped > 0) Warning($"{dropped} Unity log messages skipped");
            for (int i = 0; i < _drain.Count; i++)
            {
                var p = _drain[i];
                LogLevel level = p.type == LogType.Log ? LogLevel.Debug
                               : p.type == LogType.Warning ? LogLevel.Warning
                               : LogLevel.Error;   // Error, Assert, Exception
                Log(p.message, level);
            }
            _drain.Clear();
        }

        // Statics survive entering Play mode when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_enabled.Clear();
    }
}
