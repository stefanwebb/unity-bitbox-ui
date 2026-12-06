using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BitboxUI
{
    /// <summary>
    /// A UI canvas that simulates a low-resolution pixel display (426×240 by default, 16:9).
    ///
    /// One canvas unit == one simulated pixel. The canvas scale factor is set so a simulated pixel
    /// covers a whole number of screen pixels. "Display" is the whole simulated screen; "SafeArea" is a
    /// centred rect of exactly <see cref="Resolution"/> inside it. In <see cref="FitMode.Expand"/> the
    /// Display grows past the base resolution to cover the screen; in <see cref="FitMode.Letterbox"/>
    /// Display and SafeArea are the same and bars are left around them. Children with
    /// <see cref="PixelSnap"/> (all boxes and text created through this API) stay on the simulated grid.
    ///
    /// Coordinates passed to the Create* methods are top-left origin, x right, y down, in simulated pixels.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Canvas))]
    public class PixelCanvas : MonoBehaviour
    {
        public enum FitMode
        {
            /// <summary>Display is exactly the base resolution; bars fill the leftover screen.</summary>
            Letterbox,
            /// <summary>Display grows on the spare axis to cover the screen; base resolution stays visible as SafeArea.</summary>
            Expand,
        }

        public const int DefaultWidth = 426;
        public const int DefaultHeight = 240;

        [Tooltip("Base simulated resolution: always fully visible (the SafeArea).")]
        [SerializeField] Vector2Int resolution = new Vector2Int(DefaultWidth, DefaultHeight);

        [Tooltip("Expand: grow the simulated display to cover the whole screen. Letterbox: show exactly the base resolution.")]
        [SerializeField] FitMode fitMode = FitMode.Expand;

        [Tooltip("Keep simulated pixels an exact whole number of screen pixels (crisp, may letterbox). " +
                 "Off = fill the screen with fractional pixels (uneven pixel sizes).")]
        [SerializeField] bool integerScaling = true;

        [Tooltip("Pixel font for PixelText and title bars that have no font of their own. Default: m5x7 Pixel. Use a bitmap " +
                 "\"<name> Pixel\" asset; bake your own by selecting a .ttf and pressing Bake in its Inspector.")]
        [SerializeField, PixelFont(null)] TMP_FontAsset font;

        [Tooltip("Full-screen colour behind the display (also covers letterbox bars and any sub-pixel edge). Alpha 0 shows the game behind it.")]
        [SerializeField] Color background = new Color(0f, 0f, 0f, 0f);

        [Tooltip("Clip children to the simulated display bounds.")]
        [SerializeField] bool clipToDisplay = true;

        [SerializeField, HideInInspector] RectTransform backdrop;
        [SerializeField, HideInInspector] RectTransform display;
        [SerializeField, HideInInspector] RectTransform safeArea;

        Canvas _canvas;
        DrivenRectTransformTracker _tracker;
        RectTransform _trackedBackdrop, _trackedDisplay, _trackedSafeArea;
        float _scale = 1f;
        Vector2Int _displaySize;

        public Vector2Int Resolution => resolution;
        public FitMode Fit { get => fitMode; set { fitMode = value; UpdateLayout(); } }
        public TMP_FontAsset Font => font;
        /// <summary>The whole simulated screen (≥ Resolution), every pixel fully visible. Parent full-screen boxes and edge-anchored UI here.</summary>
        public RectTransform Display { get { EnsureDisplay(); return display; } }
        /// <summary>Centred rect of exactly Resolution, always visible. Default parent for Create*.</summary>
        public RectTransform SafeArea { get { EnsureDisplay(); return safeArea; } }
        /// <summary>Current size of the whole simulated screen in simulated pixels.</summary>
        public Vector2Int DisplaySize => _displaySize;
        /// <summary>Screen pixels per simulated pixel.</summary>
        public float Scale => _scale;

        // ------------------------------------------------------------------ factory API

        /// <summary>
        /// Create a box. x/y are the top-left corner in simulated pixels relative to <paramref name="parent"/> (SafeArea by default).
        /// width/height of 0 stretch to the parent's right/bottom edge, so (0,0,0,0) fills the parent.
        /// </summary>
        public PixelBox CreateBox(int x, int y, int width, int height,
                                  int borderThickness = 1, Color? borderColor = null, Color? fillColor = null,
                                  int padding = 1, RectTransform parent = null, string name = "PixelBox")
        {
            var box = NewBox(parent, name, borderThickness, borderColor, fillColor, padding);
            SetRect(box.rectTransform, x, y, width, height);
            return box;
        }

        /// <summary>
        /// Create a box aligned within <paramref name="parent"/> (SafeArea by default), e.g.
        /// <c>CreateBox(HAlign.Center, VAlign.Bottom, 0, 4, 200, 40)</c> = 200×40, centred, 4px above the bottom.
        /// See <see cref="PixelLayout.Place"/> for how x/y offsets work per alignment.
        /// </summary>
        public PixelBox CreateBox(HAlign h, VAlign v, int x, int y, int width, int height,
                                  int borderThickness = 1, Color? borderColor = null, Color? fillColor = null,
                                  int padding = 1, RectTransform parent = null, string name = "PixelBox")
        {
            var box = NewBox(parent, name, borderThickness, borderColor, fillColor, padding);
            box.Place(h, v, x, y, width, height);
            return box;
        }

        PixelBox NewBox(RectTransform parent, string name, int borderThickness, Color? borderColor,
                        Color? fillColor, int padding)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent ? parent : SafeArea, false);

            var box = go.AddComponent<PixelBox>();
            box.BorderThickness = borderThickness;
            box.BorderColor = borderColor ?? Color.white;
            box.Fill = fillColor.HasValue;          // no colour given = hollow box
            box.FillColor = fillColor ?? Color.black;
            box.Padding = padding;
            return box;
        }

        /// <summary>
        /// Create text. x/y are the top-left corner in simulated pixels relative to <paramref name="parent"/>.
        /// width/height of 0 fill the parent from (x,y) to its right/bottom edge.
        /// fontScale: simulated pixels per font pixel (1 = native m5x7, 7px caps).
        /// </summary>
        public PixelText CreateText(string text, int x = 0, int y = 0, int width = 0, int height = 0,
                                    Color? color = null, int fontScale = 1,
                                    TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft,
                                    RectTransform parent = null, string name = "PixelText")
        {
            parent = parent ? parent : SafeArea;
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);

            SetRect(rt, x, y, width, height);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            var pt = go.AddComponent<PixelText>();
            pt.FontScale = fontScale;
            tmp.text = text;
            tmp.color = color ?? Color.white;
            tmp.alignment = alignment;
            return pt;
        }

        /// <summary>
        /// Place a rect by its top-left corner in simulated pixels (y down). An axis with size 0
        /// stretches from x/y to the parent's far edge and follows the parent when it resizes.
        /// </summary>
        public static void SetRect(RectTransform rt, int x, int y, int width, int height)
        {
            bool stretchX = width <= 0, stretchY = height <= 0;
            rt.pivot = new Vector2(0f, 1f);
            rt.anchorMin = new Vector2(0f, stretchY ? 0f : 1f);
            rt.anchorMax = new Vector2(stretchX ? 1f : 0f, 1f);
            rt.offsetMin = new Vector2(x, stretchY ? 0f : -y - height);
            rt.offsetMax = new Vector2(stretchX ? 0f : x + width, -y);
        }

        /// <summary>Place a fixed-size rect by its top-left corner in simulated pixels (y down).</summary>
        public static void SetTopLeftRect(RectTransform rt, int x, int y, int width, int height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(width, height);
        }

        /// <summary>Convert a screen position to a simulated pixel (top-left origin of SafeArea). May be outside it.</summary>
        public Vector2Int ScreenToPixel(Vector2 screenPos)
        {
            Camera cam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(SafeArea, screenPos, cam, out Vector2 local);
            return new Vector2Int(Mathf.FloorToInt(local.x), Mathf.FloorToInt(resolution.y - local.y));
        }

        // ------------------------------------------------------------------ lifecycle

        void Reset()
        {
            _canvas = GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        void OnEnable()
        {
            _canvas = GetComponent<Canvas>();
            EnsureDisplay();
            UpdateLayout();
        }

        void OnValidate()
        {
            resolution = Vector2Int.Max(resolution, Vector2Int.one);
#if UNITY_EDITOR
            // Rect changes aren't allowed inside OnValidate; apply on the next editor tick.
            UnityEditor.EditorApplication.delayCall += () => { if (this && isActiveAndEnabled) UpdateLayout(); };
#endif
        }

        void OnDisable()
        {
            _tracker.Clear();
            _trackedBackdrop = _trackedDisplay = _trackedSafeArea = null;
        }

        void LateUpdate() => UpdateLayout();

        /// <summary>
        /// Mark the Backdrop, Display and SafeArea rects as driven by this canvas: they're laid out from
        /// the screen size every frame, so they're read-only in the Inspector, aren't recorded as prefab
        /// overrides and don't mark the scene as changed when the Game view is resized.
        /// </summary>
        void TrackChildren()
        {
            if (backdrop == _trackedBackdrop && display == _trackedDisplay && safeArea == _trackedSafeArea) return;
            const DrivenTransformProperties all =
                DrivenTransformProperties.Anchors | DrivenTransformProperties.Pivot |
                DrivenTransformProperties.AnchoredPosition | DrivenTransformProperties.SizeDelta |
                DrivenTransformProperties.Scale | DrivenTransformProperties.Rotation;
            _tracker.Clear();
            _tracker.Add(this, backdrop, all);
            _tracker.Add(this, display, all);
            _tracker.Add(this, safeArea, all);
            _trackedBackdrop = backdrop;
            _trackedDisplay = display;
            _trackedSafeArea = safeArea;
        }

        void EnsureDisplay()
        {
            if (!backdrop)
            {
                var existing = transform.Find("Backdrop");
                if (existing) backdrop = (RectTransform)existing;
                else
                {
                    var go = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
                    backdrop = (RectTransform)go.transform;
                    backdrop.SetParent(transform, false);
                }
                backdrop.SetAsFirstSibling();
            }

            if (!display)
            {
                var existing = transform.Find("Display");
                if (existing) display = (RectTransform)existing;
                else
                {
                    display = (RectTransform)new GameObject("Display", typeof(RectTransform)).transform;
                    display.SetParent(transform, false);
                    display.SetSiblingIndex(backdrop.GetSiblingIndex() + 1);
                }
            }

            if (!safeArea)
            {
                var existing = display.Find("SafeArea");
                if (existing) safeArea = (RectTransform)existing;
                else
                {
                    safeArea = (RectTransform)new GameObject("SafeArea", typeof(RectTransform)).transform;
                    safeArea.SetParent(display, false);
                    safeArea.SetAsFirstSibling();
                }
            }
        }

        void UpdateLayout()
        {
            if (!_canvas) _canvas = GetComponent<Canvas>();
            EnsureDisplay();
            TrackChildren();

            if (GetComponent<CanvasScaler>() is CanvasScaler scaler && scaler.enabled)
            {
                // CanvasScaler would fight over scaleFactor.
                scaler.enabled = false;
                Debug.LogWarning("[Bitbox UI] Disabled CanvasScaler: PixelCanvas controls the canvas scale.", this);
            }

            Vector2 screen = ScreenSize();
            // Largest scale at which the whole base resolution still fits on screen.
            float fit = Mathf.Min(screen.x / resolution.x, screen.y / resolution.y);
            _scale = integerScaling ? Mathf.Max(1f, Mathf.Floor(fit)) : Mathf.Max(fit, 0.0001f);

            if (_canvas.renderMode != RenderMode.WorldSpace && !Mathf.Approximately(_canvas.scaleFactor, _scale))
                _canvas.scaleFactor = _scale;
            _canvas.pixelPerfect = true;

            // Expand: as many whole simulated pixels as fit on screen, so edge pixels (and borders of
            // boxes stretched to the display) are never cut off. The leftover sliver, under one
            // simulated pixel per axis, is covered by the backdrop.
            _displaySize = fitMode == FitMode.Expand
                ? Vector2Int.Max(resolution, new Vector2Int(Mathf.FloorToInt(screen.x / _scale + 0.001f),
                                                            Mathf.FloorToInt(screen.y / _scale + 0.001f)))
                : resolution;

            // Centre the display, with its bottom-left corner on a whole screen pixel.
            Vector2 offsetPx = new Vector2(
                Mathf.Floor((screen.x - _displaySize.x * _scale) * 0.5f),
                Mathf.Floor((screen.y - _displaySize.y * _scale) * 0.5f));

            PlaceBottomLeft(display, offsetPx / _scale, _displaySize);

            // SafeArea: the base resolution, centred on whole simulated pixels.
            Vector2 safePos = new Vector2(
                Mathf.Floor((_displaySize.x - resolution.x) * 0.5f),
                Mathf.Floor((_displaySize.y - resolution.y) * 0.5f));
            PlaceBottomLeft(safeArea, safePos, resolution);

            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            var img = backdrop.GetComponent<Image>();
            if (img)
            {
                img.color = background;
                img.enabled = background.a > 0f;
                img.raycastTarget = false;
            }
            // Older canvases drew the background on Display itself; the backdrop does that now.
            if (display.GetComponent<Image>() is Image oldImg && oldImg.enabled) oldImg.enabled = false;

            var mask = display.GetComponent<RectMask2D>();
            if (clipToDisplay && !mask) display.gameObject.AddComponent<RectMask2D>();
            else if (mask && mask.enabled != clipToDisplay) mask.enabled = clipToDisplay;
        }

        static void PlaceBottomLeft(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
            if (rt.sizeDelta != size) rt.sizeDelta = size;
        }

        Vector2 ScreenSize()
        {
            Vector2 size = _canvas.renderingDisplaySize;
            if (size.x < 1f || size.y < 1f) size = new Vector2(Screen.width, Screen.height);
            return size;
        }
    }
}
