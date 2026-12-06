using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BitboxUI
{
    /// <summary>Cursor shapes. Add values here (and an entry on <see cref="PixelCursors"/>) for more.</summary>
    public enum PixelCursorShape { Arrow, Text, Hand, Zoom }

    /// <summary>
    /// Pixel art mouse cursors drawn at the same pixel size as the <see cref="PixelCanvas"/>: one art
    /// pixel = one simulated pixel = <see cref="PixelCanvas.Scale"/> screen pixels. Cursor art may be
    /// pre-scaled (e.g. drawn at 3 screen pixels per art pixel); that scale is detected and undone first.
    ///
    /// Switch shapes from code with <c>PixelCursors.Set(PixelCursorShape.Text)</c> and back with
    /// <c>PixelCursors.Clear()</c>, or put a <see cref="PixelCursorHover"/> on a UI element (e.g. a text
    /// input) to switch while the pointer is over it.
    /// </summary>
    [DisallowMultipleComponent]
    public class PixelCursors : MonoBehaviour
    {
        public enum Mode
        {
            [Tooltip("OS cursor: lag-free, but macOS may resize it on Retina displays (inconsistently, e.g. after the cursor changes).")] Hardware,
            [Tooltip("Drawn by Unity at exact screen pixels, so it always matches the canvas. Up to a frame of lag.")] Software,
        }

        [Serializable]
        public class Entry
        {
            public PixelCursorShape shape;
            [Tooltip("Cursor art. Put it under a Cursors folder so it imports readable and point-filtered.")]
            public Texture2D texture;
            [Tooltip("Screen pixels per art pixel in the texture. 0 = detect.")]
            [Min(0)] public int sourcePixelSize;
            [Tooltip("Click point in art pixels from the top-left (e.g. the arrow's tip).")]
            public Vector2Int hotspot;
        }

        [Tooltip("Software = always the exact pixel size. Hardware = OS cursor, lag-free, but macOS can draw it at double size on Retina displays.")]
        [SerializeField] Mode mode = Mode.Software;
        [Tooltip("Screen pixels per cursor-image texel the OS uses for hardware cursors. macOS sizes cursors in " +
                 "points, so on Retina displays each texel covers 2×2 screen pixels. 0 = auto (2 on Retina Macs, else 1). " +
                 "If the canvas scale isn't a multiple of this, the software cursor is used so pixels stay exact.")]
        [SerializeField, Min(0)] int osCursorScale;
        [SerializeField] PixelCursorShape defaultShape = PixelCursorShape.Arrow;
        [SerializeField] List<Entry> cursors = new List<Entry>();
        [Tooltip("Canvas whose pixel size the cursor matches. Empty = the PixelCanvas on this object or its parents, else the first one found.")]
        [SerializeField] PixelCanvas pixelCanvas;

        /// <summary>The active instance (the most recently enabled one).</summary>
        public static PixelCursors Instance { get; private set; }

        readonly Dictionary<PixelCursorShape, Texture2D> _native = new Dictionary<PixelCursorShape, Texture2D>();
        readonly Dictionary<PixelCursorShape, Texture2D> _scaled = new Dictionary<PixelCursorShape, Texture2D>();
        PixelCursorShape? _override;
        object _overrideOwner;
        PixelCursorShape _appliedShape;
        int _appliedCanvasScale = -1;
        int _appliedScale = -1;
        bool _hiddenUntilMoved;
        Vector2 _hiddenAt;
        bool _appliedSoftware;

        /// <summary>Shape currently shown (the override if set, else the default).</summary>
        public PixelCursorShape Current => _override ?? defaultShape;

        public PixelCursorShape DefaultShape { get => defaultShape; set { defaultShape = value; Apply(); } }
        public Mode CursorMode { get => mode; set { mode = value; Apply(); } }

        /// <summary>Show <paramref name="shape"/> until <see cref="Clear"/>. <paramref name="owner"/> (optional)
        /// lets Clear(owner) only undo its own change, e.g. two hover areas overlapping.</summary>
        public static void Set(PixelCursorShape shape, object owner = null)
        {
            if (!Instance) return;
            Instance._override = shape;
            Instance._overrideOwner = owner;
            Instance.Apply();
        }

        /// <summary>
        /// Hide the cursor until the mouse next moves (e.g. while reading a dialog). Clicks and keys
        /// don't bring it back; only movement does.
        /// </summary>
        public static void HideUntilMoved()
        {
            if (!Instance) return;
            Instance._hiddenUntilMoved = true;
            Instance._hiddenAt = CurrentPointerPosition();
            Cursor.visible = false;
        }

        /// <summary>Show the cursor again now if <see cref="HideUntilMoved"/> hid it.</summary>
        public static void ShowIfHidden()
        {
            if (!Instance || !Instance._hiddenUntilMoved) return;
            Instance._hiddenUntilMoved = false;
            Cursor.visible = true;
        }

        /// <summary>True while hidden by <see cref="HideUntilMoved"/>.</summary>
        public static bool IsHiddenUntilMoved => Instance && Instance._hiddenUntilMoved;

        static Vector2 CurrentPointerPosition() => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

        /// <summary>Back to the default shape. With an owner, only if that owner made the last Set.</summary>
        public static void Clear(object owner = null)
        {
            if (!Instance) return;
            if (owner != null && !ReferenceEquals(owner, Instance._overrideOwner)) return;
            Instance._override = null;
            Instance._overrideOwner = null;
            Instance.Apply();
        }

        void OnEnable()
        {
            Instance = this;
            _appliedScale = -1;
            _appliedCanvasScale = -1;
            Apply();
        }

        void OnDisable()
        {
            if (_hiddenUntilMoved) { _hiddenUntilMoved = false; Cursor.visible = true; }
            if (Instance == this) Instance = null;
            Cursor.SetCursor(null, Vector2.zero, UnityEngine.CursorMode.Auto);
        }

        void OnDestroy()
        {
            foreach (var t in _native.Values) Destroy(t);
            foreach (var t in _scaled.Values) Destroy(t);
        }

        void OnValidate()
        {
            // Settings edited in Play mode: rebuild.
            if (!Application.isPlaying || !isActiveAndEnabled) return;
            foreach (var t in _native.Values) Destroy(t);
            foreach (var t in _scaled.Values) Destroy(t);
            _native.Clear();
            _scaled.Clear();
            _appliedScale = -1;
            Apply();
        }

        void LateUpdate()
        {
            // The canvas scale changes with the window size.
            if (CanvasScale() != _appliedCanvasScale) Apply();

            if (_hiddenUntilMoved && (CurrentPointerPosition() - _hiddenAt).sqrMagnitude > 0.25f)
            {
                _hiddenUntilMoved = false;
                Cursor.visible = true;
            }
        }

        /// <summary>Screen pixels per hardware-cursor texel: 2 on Retina Macs (cursors are sized in points).</summary>
        int OsCursorScale()
        {
            if (osCursorScale > 0) return osCursorScale;
#if UNITY_EDITOR
            return Mathf.Max(1, Mathf.RoundToInt(UnityEditor.EditorGUIUtility.pixelsPerPoint));
#elif UNITY_STANDALONE_OSX
            // No backing-scale API in the player; Retina panels report ~220+ dpi, non-Retina ~110.
            return Screen.dpi >= 160f ? 2 : 1;
#else
            return 1;
#endif
        }

        int CanvasScale()
        {
            if (!pixelCanvas) pixelCanvas = GetComponentInParent<PixelCanvas>();
            if (!pixelCanvas) pixelCanvas = FindAnyObjectByType<PixelCanvas>();
            return Mathf.Max(1, Mathf.RoundToInt(pixelCanvas ? pixelCanvas.Scale : 1f));
        }

        void Apply()
        {
            if (!isActiveAndEnabled) return;
            int scale = CanvasScale();
            PixelCursorShape shape = Current;
            // Hardware cursors are magnified by the OS (Retina), so build the texture smaller to match; if
            // that isn't a whole number of texels per art pixel, draw it in software at exact size instead.
            int os = OsCursorScale();
            bool software = mode == Mode.Software || scale % os != 0;
            int texScale = software ? scale : scale / os;
            if (texScale == _appliedScale && shape == _appliedShape && software == _appliedSoftware) return;
            scale = texScale;

            Entry e = Find(shape) ?? Find(defaultShape);
            if (e == null || !e.texture)
            {
                Cursor.SetCursor(null, Vector2.zero, UnityEngine.CursorMode.Auto);
            }
            else
            {
                if (scale != _appliedScale)
                {
                    foreach (var t in _scaled.Values) Destroy(t);
                    _scaled.Clear();
                }
                Texture2D tex = Scaled(e, scale);
                // Hotspot at the top-left of the art pixel, in screen pixels from the texture's top-left.
                Vector2 hot = new Vector2(Mathf.Clamp(e.hotspot.x * scale, 0, tex.width - 1),
                                          Mathf.Clamp(e.hotspot.y * scale, 0, tex.height - 1));
                Cursor.SetCursor(tex, hot, software ? UnityEngine.CursorMode.ForceSoftware : UnityEngine.CursorMode.Auto);
            }
            _appliedScale = scale;
            _appliedCanvasScale = CanvasScale();
            _appliedShape = shape;
            _appliedSoftware = software;
        }

        /// <summary>
        /// The cursor image for <paramref name="shape"/> at the canvas's pixel size (as the software cursor
        /// draws it), with its hotspot in screen pixels from the image's top-left. For drawing the cursor
        /// yourself, e.g. into a recording (screen captures don't include it).
        /// </summary>
        public bool TryGetImage(PixelCursorShape shape, out Texture2D image, out Vector2 hotspot)
        {
            image = null;
            hotspot = default;
            Entry e = Find(shape) ?? Find(defaultShape);
            if (e == null || !e.texture) return false;
            int scale = CanvasScale();
            image = ImageAtScale(e, scale);
            hotspot = new Vector2(e.hotspot.x * scale, e.hotspot.y * scale);
            return true;
        }

        /// <summary>Like <see cref="Scaled"/>, but with its own cache (never destroyed by cursor changes).</summary>
        Texture2D ImageAtScale(Entry e, int scale)
        {
            if (_images.TryGetValue((e.shape, scale), out var t) && t) return t;
            Texture2D native = Native(e);
            int w = native.width * scale, h = native.height * scale;
            var src = native.GetPixels32();
            var dst = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) dst[y * w + x] = src[(y / scale) * native.width + x / scale];
            t = NewTexture(w, h, $"{e.texture.name} x{scale}");
            t.SetPixels32(dst);
            t.Apply(false, false);
            _images[(e.shape, scale)] = t;
            return t;
        }

        readonly Dictionary<(PixelCursorShape, int), Texture2D> _images = new Dictionary<(PixelCursorShape, int), Texture2D>();

        Entry Find(PixelCursorShape shape)
        {
            foreach (var e in cursors) if (e != null && e.shape == shape) return e;
            return null;
        }

        Texture2D Scaled(Entry e, int scale)
        {
            if (_scaled.TryGetValue(e.shape, out var cached) && cached) return cached;
            Texture2D native = Native(e);
            int w = native.width * scale, h = native.height * scale;
            var src = native.GetPixels32();
            var dst = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                int sy = y / scale;
                for (int x = 0; x < w; x++) dst[y * w + x] = src[sy * native.width + x / scale];
            }
            var tex = NewTexture(w, h, $"{e.texture.name} x{scale}");
            tex.SetPixels32(dst);
            tex.Apply(false, false);
            _scaled[e.shape] = tex;
            return tex;
        }

        /// <summary>The art at one texel per art pixel.</summary>
        Texture2D Native(Entry e)
        {
            if (_native.TryGetValue(e.shape, out var cached) && cached) return cached;
            Texture2D t = e.texture;
            if (!t.isReadable)
                Debug.LogError($"[Bitbox UI] Cursor texture {t.name} isn't readable. Enable Read/Write in its import " +
                               "settings, or put it under a Cursors folder.", t);
            Color32[] px = t.GetPixels32();
            int k = e.sourcePixelSize > 0 ? e.sourcePixelSize : DetectPixelSize(px, t.width, t.height);
            int w = Mathf.Max(1, t.width / k), h = Mathf.Max(1, t.height / k);
            var dst = new Color32[w * h];
            // Sample each art pixel's block centre. Rows count from the bottom; keep the top row aligned
            // so a texture that isn't an exact multiple loses its bottom rows, not the hotspot's.
            int top = t.height - h * k;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color32 c = px[(top + y * k + k / 2) * t.width + x * k + k / 2];
                    dst[y * w + x] = c.a == 0 ? new Color32(0, 0, 0, 0) : c;
                }
            var tex = NewTexture(w, h, $"{t.name} native");
            tex.SetPixels32(dst);
            tex.Apply(false, false);
            _native[e.shape] = tex;
            return tex;
        }

        static Texture2D NewTexture(int w, int h, string name) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave, alphaIsTransparency = true,
            };

        /// <summary>
        /// Largest block size (≤ 8) where all but a few blocks are a single colour: the art's pixel size.
        /// Fully transparent pixels count as one colour whatever their RGB.
        /// </summary>
        public static int DetectPixelSize(Color32[] px, int w, int h)
        {
            for (int k = 8; k >= 2; k--)
            {
                if (w % k != 0 || h % k != 0) continue;
                int bad = 0, total = 0;
                for (int by = 0; by < h; by += k)
                    for (int bx = 0; bx < w; bx += k)
                    {
                        total++;
                        Color32 c0 = px[by * w + bx];
                        for (int i = 0; i < k * k; i++)
                        {
                            Color32 c = px[(by + i / k) * w + bx + i % k];
                            bool same = (c.a == 0 && c0.a == 0) || c.Equals(c0);
                            if (!same) { bad++; break; }
                        }
                    }
                if (bad <= total / 100) return k;
            }
            return 1;
        }
    }
}
