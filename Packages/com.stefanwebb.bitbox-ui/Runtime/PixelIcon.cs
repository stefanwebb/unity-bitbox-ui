using UnityEngine;
using UnityEngine.UI;

namespace BitboxUI
{
    /// <summary>Shapes a <see cref="PixelIcon"/> can draw.</summary>
    public enum PixelIconShape
    {
        /// <summary>A triangle pointing down (▼), e.g. a dropdown's arrow.</summary>
        ArrowDown,
        ArrowUp,
        ArrowLeft,
        ArrowRight,
        /// <summary>A 7×5 check mark (✓).</summary>
        Check,
    }

    /// <summary>
    /// A tiny pixel-art icon (arrow or check mark) drawn as solid quads on whole simulated pixels, centred in
    /// its rect, so it needs no sprite and no glyph from the pixel font. The colour is the Graphic's
    /// <see cref="Graphic.color"/>. Used for <see cref="PixelDropdown"/>'s arrow and check mark.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(CanvasRenderer), typeof(PixelSnap))]
    public class PixelIcon : MaskableGraphic
    {
        [SerializeField] PixelIconShape shape = PixelIconShape.ArrowDown;
        [Tooltip("Arrows: width of the triangle's base in pixels (made odd, so the tip is one pixel). " +
                 "The arrow is (Size + 1) / 2 pixels deep. Ignored by the check mark.")]
        [SerializeField, Min(1)] int size = 5;
        [Tooltip("Simulated pixels per icon pixel.")]
        [SerializeField, Min(1)] int scale = 1;

        // The check mark, top row first.
        static readonly string[] CheckRows =
        {
            "......#",
            ".....#.",
            "#...#..",
            ".#.#...",
            "..#....",
        };

        PixelSnap _snap;
        Vector2 _builtPhase = new Vector2(float.NaN, float.NaN);

        public PixelIconShape Shape { get => shape; set { shape = value; SetVerticesDirty(); } }
        public int Size { get => size; set { size = Mathf.Max(1, value); SetVerticesDirty(); } }
        public int Scale { get => scale; set { scale = Mathf.Max(1, value); SetVerticesDirty(); } }

        /// <summary>Width and height of the drawn shape in simulated pixels.</summary>
        public Vector2Int ShapeSize
        {
            get
            {
                int b = OddSize, depth = (b + 1) / 2;
                switch (shape)
                {
                    case PixelIconShape.Check: return new Vector2Int(CheckRows[0].Length, CheckRows.Length) * scale;
                    case PixelIconShape.ArrowLeft:
                    case PixelIconShape.ArrowRight: return new Vector2Int(depth, b) * scale;
                    default: return new Vector2Int(b, depth) * scale;
                }
            }
        }

        int OddSize => size % 2 == 0 ? size - 1 : Mathf.Max(1, size);

        PixelSnap Snap => _snap ? _snap : (_snap = GetComponent<PixelSnap>());

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            size = Mathf.Max(1, size);
            scale = Mathf.Max(1, scale);
        }
#endif

        void LateUpdate()
        {
            // Re-snap if the rect moved by a fraction of a pixel or was resized.
            if (CurrentPhase() != _builtPhase) SetVerticesDirty();
        }

        Vector2 CurrentPhase()
        {
            Rect r = rectTransform.rect;
            Vector2 o = Snap ? Snap.LocalToDisplayOffset() : Vector2.zero;
            return new Vector2(Frac(r.xMin + o.x), Frac(r.yMin + o.y)) + new Vector2(r.width, r.height) * 16f;
        }

        static float Frac(float v) { v = Mathf.Round(v * 1024f) / 1024f; return v - Mathf.Floor(v); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            _builtPhase = CurrentPhase();
            Color32 c = color;
            if (c.a == 0) return;

            // The rect's edges rounded onto the display grid, then the shape centred in it on whole pixels.
            Rect r = rectTransform.rect;
            Vector2 min = Snap ? Snap.ToGrid(r.min) : r.min;
            Vector2 max = Snap ? Snap.ToGrid(r.max) : r.max;
            int w = Mathf.RoundToInt(max.x - min.x), h = Mathf.RoundToInt(max.y - min.y);
            Vector2Int s = ShapeSize;
            float left = min.x + Mathf.Floor((w - s.x) * 0.5f);
            float top = min.y + h - Mathf.Floor((h - s.y) * 0.5f);
            int k = scale;

            if (shape == PixelIconShape.Check)
            {
                for (int row = 0; row < CheckRows.Length; row++)
                {
                    string bits = CheckRows[row];
                    for (int col = 0; col < bits.Length; col++)
                    {
                        if (bits[col] != '#') continue;
                        int run = 1;
                        while (col + run < bits.Length && bits[col + run] == '#') run++;
                        AddQuad(vh, left + col * k, top - (row + 1) * k, left + (col + run) * k, top - row * k, c);
                        col += run - 1;
                    }
                }
                return;
            }

            int b = OddSize, depth = (b + 1) / 2;
            for (int i = 0; i < depth; i++)
            {
                // i counts from the base; each step in narrows the line by a pixel at both ends.
                int len = b - 2 * i;
                switch (shape)
                {
                    case PixelIconShape.ArrowDown:
                        AddQuad(vh, left + i * k, top - (i + 1) * k, left + (i + len) * k, top - i * k, c);
                        break;
                    case PixelIconShape.ArrowUp:
                        AddQuad(vh, left + i * k, top - (depth - i) * k, left + (i + len) * k, top - (depth - i - 1) * k, c);
                        break;
                    case PixelIconShape.ArrowRight:
                        AddQuad(vh, left + i * k, top - (i + len) * k, left + (i + 1) * k, top - i * k, c);
                        break;
                    case PixelIconShape.ArrowLeft:
                        AddQuad(vh, left + (depth - i - 1) * k, top - (i + len) * k, left + (depth - i) * k, top - i * k, c);
                        break;
                }
            }
        }

        static void AddQuad(VertexHelper vh, float xMin, float yMin, float xMax, float yMax, Color32 c)
        {
            if (xMax <= xMin || yMax <= yMin) return;
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(xMin, yMin), c, Vector2.zero);
            vh.AddVert(new Vector3(xMin, yMax), c, Vector2.zero);
            vh.AddVert(new Vector3(xMax, yMax), c, Vector2.zero);
            vh.AddVert(new Vector3(xMax, yMin), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
