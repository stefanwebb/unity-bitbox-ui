using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BitboxUI
{
    /// <summary>
    /// Types a box's text out a character at a time. <see cref="Play"/> replaces the text and types it from
    /// the start; <see cref="Append"/> adds to the end and types just the new part, for text that arrives
    /// in pieces (an LLM stream, speech-to-text, a log).
    ///
    /// The whole text is laid out up front and only the typed part is drawn, so words never jump to the
    /// next line mid-word, and a <see cref="PixelAutoHeight"/> box is sized for all the text received so
    /// far: a new message sets the final size at once, and appended text grows the box a line at a time.
    /// Once the box reaches its Max Lines it stops growing and the text scrolls to keep the line being
    /// typed in view.
    ///
    /// <see cref="PixelDialog"/> uses this automatically when it's on the same object: Open types the
    /// message, and the first Enter or click finishes the typing instead of closing.
    /// </summary>
    [DisallowMultipleComponent]
    public class PixelTypewriter : MonoBehaviour
    {
        [Tooltip("Text to type. Empty = first PixelText in this box's Content (or in this object's children).")]
        [SerializeField] PixelText text;

        [Tooltip("Typing speed.")]
        [SerializeField, Min(1f)] float charactersPerSecond = 40f;

        [Tooltip("Extra pause after . ! and ? (seconds).")]
        [SerializeField, Min(0f)] float sentencePause = 0.25f;

        [Tooltip("Extra pause after , ; and : (seconds).")]
        [SerializeField, Min(0f)] float clausePause = 0.08f;

        [Tooltip("When text arrives faster than it's typed (e.g. streamed), speed up so the typing is never " +
                 "more than this many seconds behind. 0 = always type at the normal speed.")]
        [SerializeField, Min(0f)] float maxLag = 1.5f;

        [Tooltip("Fired for each character as it appears, e.g. to play a blip sound.")]
        public UnityEvent<char> onCharacterTyped = new UnityEvent<char>();

        [Tooltip("Fired when all the text received so far has been typed.")]
        public UnityEvent onCaughtUp = new UnityEvent();

        float _shown;          // characters revealed, fractional between frames
        float _wait;           // seconds left of a punctuation pause or start delay
        int _total;            // characters in the laid-out text
        bool _typing;
        bool _dirty;           // text changed while inactive: lay out when next active
        float _window = -1f;   // text rect height last scrolled for
        RectMask2D _mask;

        public float CharactersPerSecond { get => charactersPerSecond; set => charactersPerSecond = Mathf.Max(1f, value); }

        /// <summary>True while there's text left to type.</summary>
        public bool IsTyping => _typing;

        /// <summary>The full text, typed or not.</summary>
        public string Text => Target ? Target.Value : "";

        PixelText Target
        {
            get
            {
                if (text) return text;
                var box = GetComponent<PixelBox>();
                text = box && box.Content ? box.Content.GetComponentInChildren<PixelText>(true)
                                          : GetComponentInChildren<PixelText>(true);
                return text;
            }
        }

        /// <summary>Replace the text and type it from the start, after <paramref name="delay"/> seconds.</summary>
        public void Play(string value, float delay = 0f)
        {
            var t = Target;
            if (!t) return;
            t.Value = value ?? "";
            _shown = 0f;
            _wait = Mathf.Max(0f, delay);
            _typing = true;
            Relayout();
        }

        /// <summary>Add <paramref name="more"/> to the end and type it, continuing from where typing is.</summary>
        public void Append(string more)
        {
            var t = Target;
            if (!t || string.IsNullOrEmpty(more)) return;
            t.Value += more;
            _typing = true;
            Relayout();
        }

        /// <summary>Show all the text received so far at once.</summary>
        public void Complete()
        {
            if (!Target) return;
            _shown = _total;
            _wait = 0f;
            Apply();
        }

        void Relayout()
        {
            var tmp = Target.Text;
            if (!isActiveAndEnabled || !tmp.isActiveAndEnabled)
            {
                // TMP can't lay out inactive text (e.g. a dialog not shown yet): hide it, finish in Update.
                tmp.maxVisibleCharacters = Mathf.FloorToInt(_shown);
                _dirty = true;
                return;
            }
            _dirty = false;
            tmp.ForceMeshUpdate();
            _total = tmp.textInfo.characterCount;
            if (_shown > _total) _shown = _total;
            Apply();
        }

        void Update()
        {
            if (_dirty) Relayout();
            if (!_typing)
            {
                // The box may finish growing after typing catches up: keep the last line in view.
                if (Target && !Mathf.Approximately(Target.Text.rectTransform.rect.height, _window)) Apply();
                return;
            }
            float dt = Time.unscaledDeltaTime;   // dialogs pause the game, so ignore timeScale

            if (_wait > 0f)
            {
                _wait -= dt;
                if (_wait > 0f) return;
                dt = -_wait;
                _wait = 0f;
            }

            float rate = charactersPerSecond;
            float backlog = _total - _shown;
            if (maxLag > 0f && backlog / rate > maxLag) rate = backlog / maxLag;

            int before = Mathf.FloorToInt(_shown);
            _shown = Mathf.Min(_total, _shown + rate * dt);
            int after = Mathf.FloorToInt(_shown);

            var info = Target.Text.textInfo;
            for (int i = before; i < after && i < info.characterCount; i++)
            {
                char c = info.characterInfo[i].character;
                onCharacterTyped.Invoke(c);
                float pause = c == '.' || c == '!' || c == '?' ? sentencePause
                            : c == ',' || c == ';' || c == ':' ? clausePause : 0f;
                // Pause after punctuation that ends a word (not "3.5" or "...").
                bool endsWord = i + 1 >= info.characterCount || char.IsWhiteSpace(info.characterInfo[i + 1].character);
                if (pause > 0f && endsWord && i + 1 < _total)
                {
                    _shown = i + 1;
                    _wait = pause;
                    break;
                }
            }
            Apply();
        }

        /// <summary>Show the typed characters and scroll so the last of them is in view.</summary>
        void Apply()
        {
            var t = Target;
            var tmp = t.Text;
            int shown = Mathf.FloorToInt(_shown);
            tmp.maxVisibleCharacters = shown;

            bool wasTyping = _typing;
            _typing = shown < _total;
            Scroll(tmp, shown);
            if (wasTyping && !_typing) onCaughtUp.Invoke();
        }

        void Scroll(TextMeshProUGUI tmp, int shown)
        {
            float lineHeight = PixelAutoHeight.LineHeight(tmp);
            var info = tmp.textInfo;
            float window = tmp.rectTransform.rect.height;
            _window = window;
            float shift = 0f;
            if (lineHeight > 0f && shown > 0 && info.lineCount * lineHeight > window + 0.5f)
            {
                int lastLine = info.characterInfo[Mathf.Min(shown, info.characterCount) - 1].lineNumber;
                int visibleLines = Mathf.Max(1, Mathf.FloorToInt((window + 0.5f) / lineHeight));
                shift = Mathf.Max(0, lastLine - (visibleLines - 1)) * lineHeight;
            }

            // Shift the text area up by whole lines (same height, so wrapping is unchanged) and clip it.
            var m = tmp.margin;
            if (!Mathf.Approximately(m.y, -shift) || !Mathf.Approximately(m.w, shift))
                tmp.margin = new Vector4(m.x, -shift, m.z, shift);
            if (shift > 0f && !_mask)
            {
                var clip = tmp.rectTransform.parent;
                if (clip && !clip.TryGetComponent(out _mask)) _mask = clip.gameObject.AddComponent<RectMask2D>();
            }
            if (_mask)
            {
                // Only clip while scrolled, and only vertically: TMP fades glyphs within ~2 screen pixels
                // of a clip edge, which would eat the first pixel column of left-aligned text. The sides
                // are extended far past the box, so lines are only cut off above and below the window.
                if (_mask.enabled != shift > 0f) _mask.enabled = shift > 0f;
                var pad = new Vector4(-4096f, 0f, -4096f, 0f);
                if (_mask.padding != pad) _mask.padding = pad;
            }
        }

        void OnDisable()
        {
            // Closed or hidden mid-typing: next time starts clean.
            _typing = false;
        }
    }
}
