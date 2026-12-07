using System.Collections.Generic;
using UnityEngine;

namespace BitboxUI.Samples
{
    /// <summary>
    /// Bitbox UI console demo: slimes bounce around a pen, and the <see cref="PixelConsole"/> (Backquote, the
    /// key left of 1) controls them. It shows both ways to add commands:
    ///   - <see cref="PixelCommandAttribute"/> on static methods (spawn, color, speed): found automatically,
    ///     with the arguments converted to the parameters' types (int, float, an enum) and usage errors printed.
    ///   - <see cref="PixelConsole.Register(string, string, System.Func{string[], string})"/> in OnEnable for
    ///     commands that use this object (kill, timescale, pause, title, log, boom), removed in OnDisable.
    /// Built in: help, clear, echo. The console doesn't pause the game, so you can watch commands take effect.
    /// </summary>
    public class ConsoleDemo : MonoBehaviour
    {
        public enum SlimeColor { Green, Red, Blue, Yellow, Purple, Pink, Rainbow }

        public const int SlimeWidth = 14, SlimeHeight = 10;
        const float HopHeight = 3f;

        [Tooltip("Used to create new slimes.")]
        [SerializeField] PixelCanvas canvas;
        [Tooltip("The slimes' parent: they bounce inside its rect, and the ones already in it join in.")]
        [SerializeField] RectTransform pen;
        [Tooltip("Text that the title command changes.")]
        [SerializeField] PixelText title;
        [Tooltip("Shows the slime count, speed and time scale.")]
        [SerializeField] PixelText status;
        [SerializeField, Min(1)] int maxSlimes = 60;
        [Tooltip("Slime speed in simulated pixels per second, before the speed command's multiplier.")]
        [SerializeField, Min(0f)] float baseSpeed = 36f;

        class Slime
        {
            public PixelBox box;
            public RectTransform rt;
            public Vector2 pos, velocity;   // pos: top-left corner, y down
            public float phase;
        }

        static readonly Color32[] Palette =
        {
            new Color32(104, 208, 96, 255),   // green
            new Color32(232, 88, 88, 255),    // red
            new Color32(92, 148, 244, 255),   // blue
            new Color32(244, 212, 84, 255),   // yellow
            new Color32(176, 108, 228, 255),  // purple
            new Color32(252, 136, 196, 255),  // pink
        };

        static ConsoleDemo s_pen;

        readonly List<Slime> _slimes = new List<Slime>();
        SlimeColor _color = SlimeColor.Green;
        float _speed = 1f, _timeScaleBeforePause = 1f;
        bool _paused;
        string _defaultTitle;
        int _shownCount = -1;
        float _shownSpeed = -1f, _shownTimeScale = -1f;

        // ------------------------------------------------------------------ commands: attribute form

        [PixelCommand("spawn", "Add slimes: spawn [count]")]
        static string Spawn(int count = 1)
        {
            var demo = Pen();
            if (count < 1) throw new PixelCommandException("count must be 1 or more.");
            int made = 0;
            while (made < count && demo._slimes.Count < demo.maxSlimes)
            {
                Vector2 pos = RandomPosition(demo.pen.rect.size);
                demo.AddSlime(demo.NewSlime(pos, demo.PickColor()), pos);
                made++;
            }
            if (made == 0) throw new PixelCommandException($"The pen is full ({demo.maxSlimes} slimes).");
            return $"Spawned {made}. Slimes in the pen: {demo._slimes.Count}.";
        }

        [PixelCommand("color", "Paint the slimes: color <green|red|blue|yellow|purple|pink|rainbow>")]
        static string Paint(SlimeColor color)
        {
            var demo = Pen();
            demo._color = color;
            foreach (var s in demo._slimes) SetColor(s.box, demo.PickColor());
            return color == SlimeColor.Rainbow ? "Every slime a different colour." : $"All slimes are {color.ToString().ToLowerInvariant()}.";
        }

        [PixelCommand("speed", "Slime speed multiplier: speed <x>, e.g. speed 2 (1 = normal)")]
        static string Speed(float multiplier)
        {
            var demo = Pen();
            if (multiplier < 0f || multiplier > 20f) throw new PixelCommandException("Pick a speed from 0 to 20.");
            demo._speed = multiplier;
            return $"Speed x{multiplier:0.##}.";
        }

        static ConsoleDemo Pen() =>
            s_pen ? s_pen : throw new PixelCommandException("There's no slime pen in this scene.");

        // ------------------------------------------------------------------ commands: Register form

        void OnEnable()
        {
            s_pen = this;
            PixelConsole.Register("kill", "Remove slimes: kill all, or kill <count>", Kill);
            PixelConsole.Register("timescale", "Set Time.timeScale: timescale <x>, e.g. timescale 0.25", TimeScale);
            PixelConsole.Register("pause", "Pause or resume the game", args => TogglePause());
            PixelConsole.Register("title", "Change the title: title <text> (no text = reset)", SetTitle);
            PixelConsole.Register("log", "Debug.Log some text; the console mirrors Unity's log: log <text>", args =>
            {
                if (args.Length == 0) throw new PixelCommandException("Usage: log <text>");
                Debug.Log(string.Join(" ", args));
            });
            PixelConsole.Register("boom", "Throw an exception, to see how errors look", args =>
            {
                throw new System.InvalidOperationException("The slimes have unionised.");
            });
        }

        void OnDisable()
        {
            foreach (string name in new[] { "kill", "timescale", "pause", "title", "log", "boom" })
                PixelConsole.Unregister(name);
            if (s_pen == this) s_pen = null;
        }

        string Kill(string[] args)
        {
            int count = _slimes.Count;
            if (args.Length == 1 && !string.Equals(args[0], "all", System.StringComparison.OrdinalIgnoreCase) && (!int.TryParse(args[0], out count) || count < 1))
                throw new PixelCommandException("Usage: kill all, or kill <count>");
            if (args.Length > 1) throw new PixelCommandException("Usage: kill all, or kill <count>");
            count = Mathf.Min(count, _slimes.Count);
            for (int i = 0; i < count; i++)
            {
                var s = _slimes[_slimes.Count - 1];
                _slimes.RemoveAt(_slimes.Count - 1);
                Destroy(s.box.gameObject);
            }
            return count == 0 ? "The pen is already empty." : $"Removed {count}. Slimes left: {_slimes.Count}.";
        }

        string TimeScale(string[] args)
        {
            if (args.Length != 1 || !float.TryParse(args[0], System.Globalization.NumberStyles.Float,
                                                    System.Globalization.CultureInfo.InvariantCulture, out float x))
                throw new PixelCommandException("Usage: timescale <x>, e.g. timescale 0.5");
            Time.timeScale = Mathf.Clamp(x, 0f, 10f);
            _paused = false;
            return $"Time scale {Time.timeScale:0.##}.";
        }

        void TogglePause()
        {
            var console = PixelConsole.Current;
            if (!_paused)
            {
                _timeScaleBeforePause = Time.timeScale > 0f ? Time.timeScale : 1f;
                Time.timeScale = 0f;
                _paused = true;
                if (console) console.PrintWarning("Paused. Type pause again to resume.");
            }
            else
            {
                Time.timeScale = _timeScaleBeforePause;
                _paused = false;
                if (console) console.Print("Resumed.");
            }
        }

        void SetTitle(string[] args)
        {
            if (!title) return;
            // Shown literally: Escape stops typed rich-text tags from being interpreted.
            title.Value = args.Length == 0 ? _defaultTitle : PixelConsole.Escape(string.Join(" ", args));
        }

        // ------------------------------------------------------------------ slimes

        void Start()
        {
            if (title) _defaultTitle = title.Value;
            if (!pen) return;
            foreach (Transform child in pen)
                if (child.TryGetComponent(out PixelBox box))
                {
                    var ap = ((RectTransform)child).anchoredPosition;
                    AddSlime(box, new Vector2(ap.x, Mathf.Max(HopHeight, -ap.y)));
                }
        }

        void Update()
        {
            if (pen)
            {
                // Scaled time, so timescale and pause affect the slimes.
                float dt = Time.deltaTime;
                Vector2 size = pen.rect.size;
                float maxX = Mathf.Max(0f, size.x - SlimeWidth), maxY = Mathf.Max(HopHeight, size.y - SlimeHeight);
                foreach (var s in _slimes)
                {
                    s.pos += s.velocity * (baseSpeed * _speed * dt);
                    if (s.pos.x < 0f) { s.pos.x = 0f; s.velocity.x = Mathf.Abs(s.velocity.x); }
                    else if (s.pos.x > maxX) { s.pos.x = maxX; s.velocity.x = -Mathf.Abs(s.velocity.x); }
                    if (s.pos.y < HopHeight) { s.pos.y = HopHeight; s.velocity.y = Mathf.Abs(s.velocity.y); }
                    else if (s.pos.y > maxY) { s.pos.y = maxY; s.velocity.y = -Mathf.Abs(s.velocity.y); }

                    s.phase += dt * (4f + 4f * _speed);
                    float hop = Mathf.Abs(Mathf.Sin(s.phase)) * HopHeight;
                    var p = new Vector2(Mathf.Round(s.pos.x), -Mathf.Round(s.pos.y - hop));
                    if (s.rt.anchoredPosition != p) s.rt.anchoredPosition = p;
                }
            }
            UpdateStatus();
        }

        void UpdateStatus()
        {
            if (!status) return;
            if (_slimes.Count == _shownCount && _speed == _shownSpeed && Time.timeScale == _shownTimeScale) return;
            _shownCount = _slimes.Count;
            _shownSpeed = _speed;
            _shownTimeScale = Time.timeScale;
            status.Value = $"Slimes {_shownCount}   Speed x{_speed:0.##}   Time x{Time.timeScale:0.##}";
        }

        void AddSlime(PixelBox box, Vector2 pos)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            _slimes.Add(new Slime
            {
                box = box,
                rt = box.rectTransform,
                pos = pos,
                velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(0.6f, 1.4f),
                phase = Random.Range(0f, Mathf.PI),
            });
        }

        PixelBox NewSlime(Vector2 pos, Color color) =>
            CreateSlime(canvas, pen, color, new Vector2Int(Mathf.RoundToInt(pos.x), Mathf.RoundToInt(pos.y)));

        Color PickColor() => ColorOf(_color);

        static Vector2 RandomPosition(Vector2 size) =>
            new Vector2(Random.Range(0f, Mathf.Max(0f, size.x - SlimeWidth)),
                        Random.Range(HopHeight, Mathf.Max(HopHeight, size.y - SlimeHeight)));

        /// <summary>A slime: a rounded box with a shine and two eyes, top-left at <paramref name="topLeft"/> in <paramref name="parent"/>.</summary>
        public static PixelBox CreateSlime(PixelCanvas canvas, RectTransform parent, Color color, Vector2Int topLeft)
        {
            var box = canvas.CreateBox(topLeft.x, topLeft.y, SlimeWidth, SlimeHeight, 1, Darker(color), color, 0,
                                       parent, "Slime");
            box.CornerRadius = 3;
            var eye = new Color32(24, 20, 36, 255);
            canvas.CreateBox(3, 2, 2, 1, 0, null, new Color(1f, 1f, 1f, 0.75f), 0, box.rectTransform, "Shine");
            canvas.CreateBox(4, 4, 1, 2, 0, null, eye, 0, box.rectTransform, "Eye L");
            canvas.CreateBox(9, 4, 1, 2, 0, null, eye, 0, box.rectTransform, "Eye R");
            return box;
        }

        /// <summary>Palette colour for <paramref name="c"/> (Rainbow: a random one).</summary>
        public static Color ColorOf(SlimeColor c) =>
            c == SlimeColor.Rainbow ? (Color)Palette[Random.Range(0, Palette.Length)] : Palette[(int)c];

        static void SetColor(PixelBox box, Color color)
        {
            box.FillColor = color;
            box.BorderColor = Darker(color);
        }

        static Color Darker(Color c) => new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.55f, 1f);
    }
}
