using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BitboxUI
{
    /// <summary>
    /// A clickable pixel button: a <see cref="PixelBox"/> with a centred <see cref="PixelText"/> label.
    ///
    /// It's a uGUI <see cref="Selectable"/>, so it has <see cref="Selectable.interactable"/>, keyboard and
    /// gamepad navigation through the EventSystem (arrow keys move between buttons, Enter presses) and
    /// selection. It needs an EventSystem in the scene (the Pixel Canvas menu item adds one). Clicks and
    /// Submit fire <see cref="onClick"/> and <see cref="Clicked"/>.
    ///
    /// Each state (Normal, Highlighted, Pressed, Selected, Disabled) has its own border, fill and label
    /// colours, which the button writes to its box and label: set colours here, not on the box. While
    /// pressed, the box and label move by <see cref="PressOffset"/> (down a pixel by default) onto the
    /// box's drop shadow. With <see cref="FitWidth"/> / <see cref="FitHeight"/> the button sizes itself
    /// to its label on whole pixels.
    ///
    /// While modal UI is open (a <see cref="PixelDialog"/>, <see cref="PixelTextInput"/> or anything
    /// registered with <see cref="PixelModal.Begin"/>), buttons outside that modal's hierarchy ignore the
    /// pointer and keys (see <see cref="RespectModals"/>); buttons inside it keep working.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PixelBox))]
    public class PixelButton : Selectable, IPointerClickHandler, ISubmitHandler
    {
        [Tooltip("The button's text. Empty = the first PixelText in the box's Content. Use Capline alignment " +
                 "(the default) so the capitals are centred vertically.")]
        [SerializeField] PixelText label;

        [Header("Size")]
        [Tooltip("Set the width to fit the label: label width + Padding X on each side + the box's border and " +
                 "padding. Ignored when the button's horizontal anchors are stretched.")]
        [SerializeField] bool fitWidth = true;
        [Tooltip("Space left and right of the label, in simulated pixels, when fitting the width.")]
        [SerializeField, Min(0)] int paddingX = 6;
        [Tooltip("Narrowest the fitted width may be, in simulated pixels (e.g. to make short buttons match).")]
        [SerializeField, Min(0)] int minWidth;
        [Tooltip("Set the height to fit the label: capital height + Padding Y above and below + the box's " +
                 "border and padding. Ignored when the button's vertical anchors are stretched.")]
        [SerializeField] bool fitHeight = true;
        [Tooltip("Space above and below the label's capitals, in simulated pixels, when fitting the height.")]
        [SerializeField, Min(0)] int paddingY = 3;

        [Header("Look")]
        [Tooltip("How far the box and label move while pressed, in simulated pixels (+x right, +y down). The box's " +
                 "drop shadow stays put, so a (0, 1) shadow disappears under a (0, 1) press. (0, 0) = colours only.")]
        [SerializeField] Vector2Int pressOffset = new Vector2Int(0, 1);
        static readonly PixelColorSet DefaultLook = new PixelColorSet(Color.white, PixelColors.DefaultFill, Color.white);

        [SerializeField] PixelColorSet normalColors = DefaultLook;
        [Tooltip("Pointer over the button.")]
        [SerializeField] PixelColorSet highlightedColors = PixelColors.Highlighted(DefaultLook);
        [Tooltip("Mouse button held on it, or briefly after Submit (Enter).")]
        [SerializeField] PixelColorSet pressedColors = PixelColors.Pressed(DefaultLook);
        [Tooltip("Selected for keyboard or gamepad (and after a click). When also hovered, the Highlighted colours " +
                 "are used with this border.")]
        [SerializeField] PixelColorSet selectedColors = PixelColors.Selected(DefaultLook, PixelColors.DefaultAccent);
        [Tooltip("Not interactable.")]
        [SerializeField] PixelColorSet disabledColors = PixelColors.Disabled(DefaultLook);

        [Header("Behaviour")]
        [Tooltip("Show the Hand cursor (PixelCursors) while the pointer is over the button and it's interactable.")]
        [SerializeField] bool hoverCursor = true;
        [Tooltip("Ignore the pointer and keys while modal UI is open that this button isn't inside (e.g. a " +
                 "PixelDialog), and on the frame one was dismissed, so dismissing a dialog doesn't click a button.")]
        [SerializeField] bool respectModals = true;
        [Tooltip("Seconds the Pressed look shows after Submit (Enter), unscaled time.")]
        [SerializeField, Min(0f)] float submitFlash = 0.1f;

        /// <summary>Fired when the button is clicked or submitted (Enter / gamepad South).</summary>
        public UnityEvent onClick = new UnityEvent();

        /// <summary>C# event fired after <see cref="onClick"/>, with this button.</summary>
        public event Action<PixelButton> Clicked;

        PixelBox _box;
        RectTransform _rt;
        bool _pointerInside, _selected, _downBlocked, _blocked, _cursorSet, _flashing;
        float _flashUntil;
        PixelControlState _state;
        Vector2Int _labelOffset;

        // Last measured label, so text is only re-measured when it changes.
        string _measuredText;
        TMP_FontAsset _measuredFont;
        float _measuredSize = -1f, _measuredSpacing;
        int _textWidth, _capHeight;

        DrivenRectTransformTracker _tracker;
        bool _tracking, _trackedW, _trackedH;
        RectTransform _trackedLabel;

        PixelBox Box => _box ? _box : (_box = GetComponent<PixelBox>());
        RectTransform RT => _rt ? _rt : (_rt = (RectTransform)transform);

        // ------------------------------------------------------------------ public API

        /// <summary>The label text element (the first PixelText in the box's Content unless set).</summary>
        public PixelText Label
        {
            get
            {
                if (label) return label;
                var box = Box;
                return box && box.Content ? box.Content.GetComponentInChildren<PixelText>(true) : null;
            }
            set { label = value; Fit(); Refresh(); }
        }

        /// <summary>The label's text. Setting it refits the button straight away.</summary>
        public string Text
        {
            get { var l = Label; return l ? l.Value : ""; }
            set { var l = Label; if (l) { l.Value = value ?? ""; Fit(); } }
        }

        public bool FitWidth { get => fitWidth; set { fitWidth = value; Fit(); } }
        public int PaddingX { get => paddingX; set { paddingX = Mathf.Max(0, value); Fit(); } }
        public int MinWidth { get => minWidth; set { minWidth = Mathf.Max(0, value); Fit(); } }
        public bool FitHeight { get => fitHeight; set { fitHeight = value; Fit(); } }
        public int PaddingY { get => paddingY; set { paddingY = Mathf.Max(0, value); Fit(); } }

        /// <summary>How far the box and label move while pressed, in simulated pixels (+y down).</summary>
        public Vector2Int PressOffset { get => pressOffset; set { pressOffset = value; Refresh(); } }

        public PixelColorSet NormalColors { get => normalColors; set { normalColors = value; Refresh(); } }
        public PixelColorSet HighlightedColors { get => highlightedColors; set { highlightedColors = value; Refresh(); } }
        public PixelColorSet PressedColors { get => pressedColors; set { pressedColors = value; Refresh(); } }
        public PixelColorSet SelectedColors { get => selectedColors; set { selectedColors = value; Refresh(); } }
        public PixelColorSet DisabledColors { get => disabledColors; set { disabledColors = value; Refresh(); } }

        /// <summary>Show the Hand cursor while hovered and interactable (needs a PixelCursors).</summary>
        public bool HoverCursor { get => hoverCursor; set { hoverCursor = value; UpdateCursor(); } }

        /// <summary>Ignore input while modal UI that doesn't contain this button is open. See <see cref="PixelModal.InputBlockedFor"/>.</summary>
        public bool RespectModals { get => respectModals; set { respectModals = value; Refresh(); } }

        /// <summary>How the button looks right now.</summary>
        public PixelControlState CurrentState => _state;

        /// <summary>
        /// Set all five state colour sets from one base look: Highlighted has a brighter fill, Pressed a
        /// darker one, Selected uses <paramref name="selectedBorder"/> (default gold) and a slightly
        /// brighter fill, and Disabled is dimmed and greyed toward the fill.
        /// </summary>
        public void SetColors(Color fill, Color border, Color labelColor, Color? selectedBorder = null)
        {
            normalColors = new PixelColorSet(border, fill, labelColor);
            highlightedColors = PixelColors.Highlighted(normalColors);
            pressedColors = PixelColors.Pressed(normalColors);
            selectedColors = PixelColors.Selected(normalColors, selectedBorder ?? PixelColors.DefaultAccent);
            disabledColors = PixelColors.Disabled(normalColors);
            Refresh();
        }

        /// <summary>Click from code: fires <see cref="onClick"/> and <see cref="Clicked"/> if the button is active and interactable.</summary>
        public void Click()
        {
            if (!IsActive() || !IsInteractable()) return;
            onClick.Invoke();
            Clicked?.Invoke(this);
        }

        /// <summary>Resize to the label and lay the label out now. Normally automatic every frame when anything changed.</summary>
        public void Fit() => Layout(true);

        /// <summary>
        /// Align the button within its parent at its current (fitted) size. See <see cref="PixelLayout.Place"/>
        /// for how x/y work per alignment. On a Stretch axis the size comes from the parent instead.
        /// </summary>
        public void Place(HAlign h, VAlign v, int x, int y)
        {
            Fit();
            Rect r = RT.rect;
            PixelLayout.Place(RT, h, v, x, y, Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height));
            Fit();
        }

        /// <summary>
        /// Create a button under <paramref name="parent"/> (a PixelCanvas's SafeArea if null), top-left at
        /// (0, 0), sized to its label: 1 px white border with cut corners, the default dark-blue fill, a 1 px
        /// drop shadow that the press covers, and a centred label. Move it with <see cref="Place"/>.
        /// </summary>
        public static PixelButton Create(RectTransform parent, string text, UnityAction onClick = null,
                                         string name = "PixelButton")
        {
            PixelCanvas pc = parent ? parent.GetComponentInParent<PixelCanvas>() : null;
            if (!pc) pc = FindAnyObjectByType<PixelCanvas>();
            if (!pc) throw new InvalidOperationException("[Bitbox UI] PixelButton.Create needs a PixelCanvas in the scene.");
            if (!parent) parent = pc.SafeArea;

            PixelBox box = pc.CreateBox(0, 0, 40, 15, 1, Color.white, PixelColors.DefaultFill, 0, parent, name);
            box.CutCorners = true;
            box.SetShadow(0, 1, new Color(0f, 0f, 0f, 0.6f));
            PixelText labelText = pc.CreateText(text, 0, 0, 0, 0, Color.white, 1, TextAlignmentOptions.Capline,
                                                box.Content, "Label");
            labelText.Text.raycastTarget = false;

            var button = box.gameObject.AddComponent<PixelButton>();
            button.label = labelText;
            if (onClick != null) button.onClick.AddListener(onClick);
            button.Fit();
            button.Refresh();
            return button;
        }

        /// <summary>Create a button (see <see cref="Create(RectTransform, string, UnityAction, string)"/>) and <see cref="Place"/> it.</summary>
        public static PixelButton Create(RectTransform parent, string text, HAlign h, VAlign v, int x, int y,
                                         UnityAction onClick = null, string name = "PixelButton")
        {
            var button = Create(parent, text, onClick, name);
            button.Place(h, v, x, y);
            return button;
        }

        // ------------------------------------------------------------------ lifecycle

        protected override void Awake()
        {
            base.Awake();
            if (transition != Transition.None) transition = Transition.None;
        }

        protected override void OnEnable()
        {
            EnsureLabel();
            _selected = EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
            base.OnEnable();
            Box.raycastTarget = true;
            Layout(true);
            Refresh();
        }

        protected override void OnDisable()
        {
            base.OnDisable();   // calls InstantClearState, which clears the cursor
            if (_box) _box.DrawOffset = Vector2Int.zero;
            _tracker.Clear();
            _tracking = false;
            _trackedLabel = null;
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            transition = Transition.None;
        }

        protected override void OnValidate()
        {
            paddingX = Mathf.Max(0, paddingX);
            paddingY = Mathf.Max(0, paddingY);
            minWidth = Mathf.Max(0, minWidth);
            submitFlash = Mathf.Max(0f, submitFlash);
            base.OnValidate();
            if (transition != Transition.None) transition = Transition.None;
            // RectTransform changes aren't allowed inside OnValidate.
            UnityEditor.EditorApplication.delayCall += () => { if (this && isActiveAndEnabled) { Layout(true); Refresh(); } };
        }
#endif

        void LateUpdate()
        {
            // PixelBox turns raycasting off when it's enabled; the button's box is its click target.
            var box = Box;
            if (box && !box.raycastTarget) box.raycastTarget = true;

            bool refresh = false;
            bool blocked = Blocked;
            if (blocked != _blocked) { _blocked = blocked; refresh = true; }
            if (_flashing && Time.unscaledTime >= _flashUntil) { _flashing = false; refresh = true; }
            if (refresh) Refresh();

            Layout(false);
        }

        // ------------------------------------------------------------------ input

        bool Blocked => respectModals && Application.isPlaying && PixelModal.InputBlockedFor(transform);

        public virtual void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (_downBlocked || Blocked) return;   // the press dismissed a dialog, or a modal is in front
            Click();
        }

        public virtual void OnSubmit(BaseEventData eventData)
        {
            if (Blocked || !IsActive() || !IsInteractable()) return;
            Click();
            if (!IsActive() || !IsInteractable() || submitFlash <= 0f) return;
            _flashing = true;
            _flashUntil = Time.unscaledTime + submitFlash;
            Refresh();
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            _downBlocked = Blocked;
            if (_downBlocked) return;
            base.OnPointerDown(eventData);
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            _pointerInside = true;
            base.OnPointerEnter(eventData);
            UpdateCursor();
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            _pointerInside = false;
            base.OnPointerExit(eventData);
            UpdateCursor();
        }

        public override void OnSelect(BaseEventData eventData)
        {
            _selected = true;
            base.OnSelect(eventData);
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            _selected = false;
            base.OnDeselect(eventData);
        }

        public override void OnMove(AxisEventData eventData)
        {
            if (Blocked) return;   // don't move the selection behind an open dialog
            base.OnMove(eventData);
        }

        protected override void InstantClearState()
        {
            base.InstantClearState();
            _pointerInside = _selected = _downBlocked = _flashing = false;
            UpdateCursor();
        }

        // ------------------------------------------------------------------ states

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (!gameObject.activeInHierarchy) return;
            ApplyState(state);
        }

        void Refresh()
        {
            if (isActiveAndEnabled) ApplyState(currentSelectionState);
        }

        void ApplyState(SelectionState selection)
        {
            bool blocked = Blocked;
            PixelControlState s;
            if (selection == SelectionState.Disabled) s = PixelControlState.Disabled;
            else if (blocked) s = _selected ? PixelControlState.Selected : PixelControlState.Normal;
            else if (selection == SelectionState.Pressed || _flashing) s = PixelControlState.Pressed;
            else if (_pointerInside) s = PixelControlState.Highlighted;
            else if (_selected) s = PixelControlState.Selected;
            else s = PixelControlState.Normal;
            _state = s;

            PixelColorSet c;
            switch (s)
            {
                case PixelControlState.Highlighted:
                    c = highlightedColors;
                    if (_selected) c.border = selectedColors.border;   // hovered and selected: show both
                    break;
                case PixelControlState.Pressed: c = pressedColors; break;
                case PixelControlState.Selected: c = selectedColors; break;
                case PixelControlState.Disabled: c = disabledColors; break;
                default: c = normalColors; break;
            }

            var box = Box;
            if (box)
            {
                if (box.BorderColor != c.border) box.BorderColor = c.border;
                if (box.FillColor != c.fill) box.FillColor = c.fill;
                box.DrawOffset = s == PixelControlState.Pressed ? pressOffset : Vector2Int.zero;
            }
            var l = Label;
            if (l && l.Text.color != c.label) l.Text.color = c.label;
            _labelOffset = s == PixelControlState.Pressed ? pressOffset : Vector2Int.zero;   // applied in Layout (LateUpdate)
            UpdateCursor();
        }

        void UpdateCursor()
        {
            bool want = hoverCursor && _pointerInside && isActiveAndEnabled && IsInteractable() &&
                        Application.isPlaying && !Blocked;
            if (want == _cursorSet) return;
            _cursorSet = want;
            if (want) PixelCursors.Set(PixelCursorShape.Hand, this);
            else PixelCursors.Clear(this);
        }

        // ------------------------------------------------------------------ layout

        void EnsureLabel()
        {
            if (Label) return;
            var box = Box;
            var pc = GetComponentInParent<PixelCanvas>();
            if (!box || !pc) return;
            label = pc.CreateText("Button", 0, 0, 0, 0, Color.white, 1, TextAlignmentOptions.Capline, box.Content, "Label");
            label.Text.raycastTarget = false;
        }

        void Layout(bool force)
        {
            var box = Box;
            PixelText pt = Label;
            if (!box || !pt) return;
            TextMeshProUGUI tmp = pt.Text;
            if (tmp.raycastTarget) tmp.raycastTarget = false;   // the box is the click target
            RectTransform content = box.Content;
            RectTransform lrt = tmp.rectTransform;
            bool driveLabel = lrt.parent == content;
            Track(driveLabel ? lrt : null);

            // 1. Measure the label (only when it changed).
            if (force || !ReferenceEquals(tmp.text, _measuredText) || tmp.font != _measuredFont ||
                tmp.fontSize != _measuredSize || tmp.characterSpacing != _measuredSpacing)
            {
                _measuredText = tmp.text;
                _measuredFont = tmp.font;
                _measuredSize = tmp.fontSize;
                _measuredSpacing = tmp.characterSpacing;
                string s = tmp.text ?? "";
                // GetPreferredValues(string) skips TMP's preprocessor; apply it to measure what's drawn.
                if (s.Length > 0 && tmp.textPreprocessor != null) s = tmp.textPreprocessor.PreprocessText(s);
                _textWidth = s.Length > 0 && tmp.font ? Mathf.CeilToInt(tmp.GetPreferredValues(s).x - 0.01f) : 0;
                _capHeight = CapHeight(tmp);
            }

            // 2. Fit the button's size, on whole pixels.
            RectTransform rt = RT;
            if (fitWidth && Mathf.Approximately(rt.anchorMin.x, rt.anchorMax.x))
            {
                float w = Mathf.Max(minWidth, box.InsetLeft + box.InsetRight + 2 * paddingX + _textWidth);
                if (!Mathf.Approximately(rt.rect.width, w)) rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, w);
            }
            if (fitHeight && Mathf.Approximately(rt.anchorMin.y, rt.anchorMax.y))
            {
                float h = box.InsetTop + box.InsetBottom + 2 * paddingY + _capHeight;
                if (!Mathf.Approximately(rt.rect.height, h)) rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
            }

            // 3. The label fills Content, at least one line tall (TMP can drop a line taller than its rect),
            //    grown evenly so its middle stays on Content's middle: Capline alignment then centres the
            //    capitals. Shifted by the press offset while pressed.
            if (!driveLabel) return;
            int contentH = Mathf.RoundToInt(content.rect.height);
            int lineH = Mathf.CeilToInt(PixelAutoHeight.LineHeight(tmp) - 0.01f);
            int rectH = Mathf.Max(contentH, lineH);
            if (((rectH - contentH) & 1) != 0) rectH++;
            int grow = (rectH - contentH) / 2;
            var offMin = new Vector2(_labelOffset.x, -grow - _labelOffset.y);
            var offMax = new Vector2(_labelOffset.x, grow - _labelOffset.y);
            if (lrt.anchorMin != Vector2.zero) lrt.anchorMin = Vector2.zero;
            if (lrt.anchorMax != Vector2.one) lrt.anchorMax = Vector2.one;
            if (lrt.pivot != new Vector2(0.5f, 0.5f)) lrt.pivot = new Vector2(0.5f, 0.5f);
            if (lrt.offsetMin != offMin) lrt.offsetMin = offMin;
            if (lrt.offsetMax != offMax) lrt.offsetMax = offMax;
        }

        /// <summary>
        /// Mark the rect values this button drives (label rect; own width/height when fitting), so they're
        /// read-only in the Inspector, aren't prefab overrides and don't dirty the scene.
        /// </summary>
        void Track(RectTransform labelRect)
        {
            if (_tracking && labelRect == _trackedLabel && fitWidth == _trackedW && fitHeight == _trackedH) return;
            _tracker.Clear();
            if (labelRect)
                _tracker.Add(this, labelRect, DrivenTransformProperties.Anchors | DrivenTransformProperties.Pivot |
                                              DrivenTransformProperties.AnchoredPosition | DrivenTransformProperties.SizeDelta);
            if (fitWidth) _tracker.Add(this, RT, DrivenTransformProperties.SizeDeltaX);
            if (fitHeight) _tracker.Add(this, RT, DrivenTransformProperties.SizeDeltaY);
            _tracking = true;
            _trackedLabel = labelRect;
            _trackedW = fitWidth;
            _trackedH = fitHeight;
        }

        /// <summary>Height of the font's capitals in simulated pixels (7 for m5x7 at FontScale 1).</summary>
        static int CapHeight(TextMeshProUGUI tmp)
        {
            TMP_FontAsset f = tmp.font;
            if (!f || f.faceInfo.pointSize <= 0f)
                return Mathf.Max(1, Mathf.RoundToInt(7f * tmp.fontSize / PixelText.DefaultNativePointSize));
            return Mathf.Max(1, Mathf.RoundToInt(f.faceInfo.capLine * PixelText.UnitScale(f, tmp.fontSize)));
        }
    }
}
