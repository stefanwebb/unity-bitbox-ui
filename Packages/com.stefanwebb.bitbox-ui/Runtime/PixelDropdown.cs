using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace BitboxUI
{
    /// <summary>
    /// A dropdown box: a <see cref="PixelBox"/> header showing the selected option and a pixel arrow, which
    /// opens a list of options to pick from.
    ///
    /// It's a uGUI <see cref="Selectable"/>, so it has <see cref="Selectable.interactable"/>, EventSystem
    /// navigation and selection; clicking the header needs an EventSystem (the Pixel Canvas menu item adds
    /// one). Click, Enter or Space opens the list. In the list, the mouse highlights and a click picks;
    /// Up/Down, Page Up/Down, Home/End and typing a letter move the highlight, Enter or Space picks, and Esc or
    /// a click anywhere else closes it without changing anything. Long lists scroll in a
    /// <see cref="PixelScrollView"/> (mouse wheel, scrollbar), showing at most <see cref="MaxVisibleOptions"/> rows.
    ///
    /// The list is a child <see cref="PixelBox"/> ("List") with its own Canvas that overrides sorting, so it
    /// draws on top of other UI and isn't clipped by masks above it. It opens below the header, or above it
    /// when there isn't room below on the screen. While it's open, an invisible full-screen "Blocker" stops
    /// clicks reaching UI underneath, and the dropdown registers with <see cref="PixelModal"/> (without pausing
    /// the game) so gameplay checking <see cref="PixelModal.InputBlocked"/> ignores that input.
    ///
    /// Each header state (Normal, Highlighted, Pressed/open, Selected, Disabled) has its own border, fill and
    /// label colours, which the dropdown writes to its box and label: set colours here, not on the box. Style
    /// the list through <see cref="ListBox"/> and the option colours here, or use <see cref="SetColors"/>.
    /// The options use the header label's font and font scale.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PixelBox))]
    public class PixelDropdown : Selectable, IPointerClickHandler, ISubmitHandler, ICancelHandler
    {
        /// <summary>How the header currently looks.</summary>
        public enum State { Normal, Highlighted, Pressed, Selected, Disabled }

        /// <summary>Border, fill and label colours for one header state. The arrow uses the label colour.</summary>
        [Serializable]
        public struct ColorSet
        {
            public Color border;
            public Color fill;
            public Color label;

            public ColorSet(Color border, Color fill, Color label)
            {
                this.border = border;
                this.fill = fill;
                this.label = label;
            }
        }

        /// <summary>Default fill: the package's dark blue.</summary>
        public static readonly Color DefaultFill = new Color32(20, 24, 46, 255);
        /// <summary>Default accent (highlight, check mark, selected border): gold.</summary>
        public static readonly Color DefaultAccent = new Color32(242, 179, 61, 255);

        [Header("Options")]
        [Tooltip("The choices, top to bottom. After changing this list from code, call RefreshShownValue() " +
                 "(SetOptions, AddOption and ClearOptions do it for you).")]
        [SerializeField] List<string> options = new List<string>();
        [Tooltip("Index of the selected option; -1 = none (the header shows the placeholder).")]
        [SerializeField] int selectedIndex = -1;
        [Tooltip("Shown in the header while nothing is selected.")]
        [SerializeField] string placeholder = "Choose...";

        [Header("Parts")]
        [Tooltip("The header text. Its font and font scale are used for the options too.")]
        [SerializeField] PixelText label;
        [Tooltip("The arrow at the header's right.")]
        [SerializeField] PixelIcon arrow;
        [Tooltip("The list's box (a child, hidden while closed). Style its border, fill, corners and shadow here.")]
        [SerializeField] PixelBox listBox;
        [Tooltip("The scroll view inside the list.")]
        [SerializeField] PixelScrollView listView;
        [SerializeField, HideInInspector] RectTransform blocker;
        [SerializeField, HideInInspector] PixelBox highlightBar;
        [SerializeField, HideInInspector] PixelIcon checkMark;

        [Header("Size")]
        [Tooltip("Set the header width to fit the longest option (and the placeholder) plus the arrow. Ignored " +
                 "when the horizontal anchors are stretched. Off = the RectTransform's width.")]
        [SerializeField] bool fitWidth = true;
        [Tooltip("Narrowest the fitted header may be, in simulated pixels.")]
        [SerializeField, Min(0)] int minWidth;
        [Tooltip("Space left of the text and right of the arrow, in simulated pixels.")]
        [SerializeField, Min(0)] int paddingX = 4;
        [Tooltip("Gap between the text and the arrow, in simulated pixels.")]
        [SerializeField, Min(0)] int arrowGap = 4;
        [Tooltip("Set the header height to fit the text: capital height + Padding Y above and below + the box's " +
                 "border and padding. Ignored when the vertical anchors are stretched.")]
        [SerializeField] bool fitHeight = true;
        [Tooltip("Space above and below the text's capitals, in simulated pixels, when fitting the height.")]
        [SerializeField, Min(0)] int paddingY = 3;

        [Header("List")]
        [Tooltip("Most rows shown at once; longer lists scroll. Fewer are shown if the screen is too short.")]
        [SerializeField, Min(1)] int maxVisibleOptions = 6;
        [Tooltip("Row height in simulated pixels. 0 = one line of the header's text (12 with m5x7).")]
        [SerializeField, Min(0)] int rowHeight;
        [Tooltip("Space at both ends of each row, in simulated pixels.")]
        [SerializeField, Min(0)] int rowPadding = 2;
        [Tooltip("Gap between the header and the list, in simulated pixels. -1 overlaps their borders.")]
        [SerializeField] int listGap = -1;
        [Tooltip("Mark the current choice with a pixel check mark.")]
        [SerializeField] bool showCheckmark = true;

        [Header("Header Colours")]
        [SerializeField] ColorSet normalColors = new ColorSet(Color.white, DefaultFill, Color.white);
        [Tooltip("Pointer over the header.")]
        [SerializeField] ColorSet highlightedColors = new ColorSet(Color.white, Brighten(DefaultFill, 0.15f), Color.white);
        [Tooltip("Mouse button held on it, and while the list is open.")]
        [SerializeField] ColorSet pressedColors = new ColorSet(DefaultAccent, Brighten(DefaultFill, 0.1f), Color.white);
        [Tooltip("Selected for keyboard or gamepad (and after a click).")]
        [SerializeField] ColorSet selectedColors = new ColorSet(DefaultAccent, Brighten(DefaultFill, 0.1f), Color.white);
        [Tooltip("Not interactable.")]
        [SerializeField] ColorSet disabledColors = DisabledOf(DefaultFill, Color.white, Color.white);
        [Tooltip("Header text colour while nothing is selected.")]
        [SerializeField] Color placeholderColor = new Color32(150, 156, 180, 255);

        [Header("List Colours")]
        [SerializeField] Color optionColor = Color.white;
        [Tooltip("Background of the highlighted row.")]
        [SerializeField] Color highlightColor = DefaultAccent;
        [Tooltip("Text of the highlighted row.")]
        [SerializeField] Color highlightTextColor = DefaultFill;
        [Tooltip("The check mark (on the highlighted row it uses Highlight Text Color).")]
        [SerializeField] Color checkColor = DefaultAccent;

        [Header("Behaviour")]
        [Tooltip("Show the Hand cursor (PixelCursors) over the header and the options.")]
        [SerializeField] bool hoverCursor = true;
        [Tooltip("Ignore the pointer and keys while modal UI is open that this dropdown isn't inside (e.g. a " +
                 "PixelDialog), and on the frame one was dismissed.")]
        [SerializeField] bool respectModals = true;
        [Tooltip("While the list is open, register it with PixelModal (without pausing the game), so gameplay " +
                 "checking PixelModal.InputBlocked and other Bitbox UI ignore the clicks and keys meant for it.")]
        [SerializeField] bool blockGameInput = true;

        /// <summary>Fired with the new index when the player (or <see cref="Value"/>) changes the selection.</summary>
        public UnityEvent<int> onValueChanged = new UnityEvent<int>();

        const int ListSortingOrder = 30000, BlockerSortingOrder = 29999;
        const float RepeatDelay = 0.4f, RepeatInterval = 0.06f;
        static readonly Vector3[] Corners = new Vector3[4];

        PixelBox _box;
        RectTransform _rt;
        PixelCanvas _pixelCanvas;
        Canvas _rootCanvas;
        bool _pointerInside, _selected, _blocked, _cursorSet;
        State _state;

        int _highlight = -1;
        int _visibleRows;
        int _openedFrame = -1, _closedFrame = -1;
        bool _pressInRows;
        Vector2 _lastMouse;
        int _lastScroll;
        ButtonControl _held;
        float _repeatAt;
        Keyboard _textKeyboard;
        readonly List<PixelText> _rows = new List<PixelText>();

        // Last measured text, so options are only re-measured when they change.
        bool _measureDirty = true;
        TMP_FontAsset _measuredFont;
        float _measuredSize = -1f;
        int _textWidth, _capHeight;
        string _fitSource, _fitResult = "";
        int _fitWidth = -1;
        TMP_FontAsset _fitFont;
        float _fitSize = -1f;

        DrivenRectTransformTracker _tracker;
        bool _tracking, _trackedW, _trackedH;
        RectTransform _trackedLabel, _trackedArrow, _trackedList, _trackedBlocker;

        PixelBox Box => _box ? _box : (_box = GetComponent<PixelBox>());
        RectTransform RT => _rt ? _rt : (_rt = (RectTransform)transform);

        PixelCanvas PixelCanvasParent => _pixelCanvas ? _pixelCanvas : (_pixelCanvas = GetComponentInParent<PixelCanvas>());

        Canvas RootCanvas
        {
            get
            {
                if (_rootCanvas) return _rootCanvas;
                var c = GetComponentInParent<Canvas>();
                return _rootCanvas = c ? c.rootCanvas : null;
            }
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// The options, top to bottom. If you change this list directly, call <see cref="RefreshShownValue"/>
        /// afterwards; <see cref="SetOptions"/>, <see cref="AddOption"/> and <see cref="ClearOptions"/> do it for you.
        /// Setting it copies the given options.
        /// </summary>
        public List<string> Options { get => options; set => SetOptions(value); }

        public int OptionCount => options.Count;

        /// <summary>Replace the options. The selection is kept if it's still in range, else the last option is selected.</summary>
        public void SetOptions(IEnumerable<string> items)
        {
            var copy = items != null ? new List<string>(items) : new List<string>();
            options.Clear();
            foreach (var s in copy) options.Add(s ?? "");
            OptionsChanged();
        }

        public void AddOption(string text)
        {
            options.Add(text ?? "");
            OptionsChanged();
        }

        public void AddOptions(IEnumerable<string> items)
        {
            if (items == null) return;
            foreach (var s in items) options.Add(s ?? "");
            OptionsChanged();
        }

        /// <summary>Remove every option; the selection becomes -1 (the placeholder shows). Doesn't fire onValueChanged.</summary>
        public void ClearOptions()
        {
            options.Clear();
            OptionsChanged();
        }

        /// <summary>
        /// Index of the selected option, -1 for none. Setting it fires <see cref="onValueChanged"/> if it
        /// changes; see <see cref="SetValueWithoutNotify"/>. Clamped to the options.
        /// </summary>
        public int Value { get => selectedIndex; set => SetValue(value, true); }

        /// <summary>Change the selection without firing <see cref="onValueChanged"/>.</summary>
        public void SetValueWithoutNotify(int index) => SetValue(index, false);

        /// <summary>The selected option's text, or "" when nothing is selected.</summary>
        public string SelectedText => selectedIndex >= 0 && selectedIndex < options.Count ? options[selectedIndex] ?? "" : "";

        /// <summary>Header text while nothing is selected.</summary>
        public string Placeholder { get => placeholder; set { placeholder = value ?? ""; RefreshShownValue(); } }

        /// <summary>True while the list is showing.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>The row highlighted in the open list (-1 when closed or none).</summary>
        public int HighlightedIndex => IsOpen ? _highlight : -1;

        /// <summary>The header text element.</summary>
        public PixelText Label => label;
        /// <summary>The header's arrow.</summary>
        public PixelIcon Arrow => arrow;
        /// <summary>The list's box (created on first open if missing). Style its border, fill, corners and shadow.</summary>
        public PixelBox ListBox { get { EnsureList(); return listBox; } }
        /// <summary>The list's scroll view (created on first open if missing).</summary>
        public PixelScrollView View { get { EnsureList(); return listView; } }

        public bool FitWidth { get => fitWidth; set { fitWidth = value; Fit(); } }
        public int MinWidth { get => minWidth; set { minWidth = Mathf.Max(0, value); Fit(); } }
        public int PaddingX { get => paddingX; set { paddingX = Mathf.Max(0, value); Fit(); } }
        public int ArrowGap { get => arrowGap; set { arrowGap = Mathf.Max(0, value); Fit(); } }
        public bool FitHeight { get => fitHeight; set { fitHeight = value; Fit(); } }
        public int PaddingY { get => paddingY; set { paddingY = Mathf.Max(0, value); Fit(); } }

        public int MaxVisibleOptions { get => maxVisibleOptions; set { maxVisibleOptions = Mathf.Max(1, value); if (IsOpen) LayoutList(); } }
        /// <summary>Row height in simulated pixels; 0 = one line of the header's text.</summary>
        public int RowHeight { get => rowHeight; set { rowHeight = Mathf.Max(0, value); if (IsOpen) LayoutList(); } }
        public int RowPadding { get => rowPadding; set { rowPadding = Mathf.Max(0, value); if (IsOpen) LayoutList(); } }
        /// <summary>Gap between the header and the list in simulated pixels (-1 overlaps the borders).</summary>
        public int ListGap { get => listGap; set { listGap = value; if (IsOpen) LayoutList(); } }
        public bool ShowCheckmark { get => showCheckmark; set { showCheckmark = value; if (IsOpen) LayoutList(); } }

        public ColorSet NormalColors { get => normalColors; set { normalColors = value; Refresh(); } }
        public ColorSet HighlightedColors { get => highlightedColors; set { highlightedColors = value; Refresh(); } }
        public ColorSet PressedColors { get => pressedColors; set { pressedColors = value; Refresh(); } }
        public ColorSet SelectedColors { get => selectedColors; set { selectedColors = value; Refresh(); } }
        public ColorSet DisabledColors { get => disabledColors; set { disabledColors = value; Refresh(); } }
        public Color PlaceholderColor { get => placeholderColor; set { placeholderColor = value; Refresh(); } }

        public Color OptionColor { get => optionColor; set { optionColor = value; RefreshRows(); } }
        public Color HighlightColor { get => highlightColor; set { highlightColor = value; RefreshRows(); } }
        public Color HighlightTextColor { get => highlightTextColor; set { highlightTextColor = value; RefreshRows(); } }
        public Color CheckColor { get => checkColor; set { checkColor = value; RefreshRows(); } }

        /// <summary>Show the Hand cursor over the header and options (needs a PixelCursors).</summary>
        public bool HoverCursor { get => hoverCursor; set { hoverCursor = value; UpdateCursor(); } }
        /// <summary>Ignore input while modal UI that doesn't contain this dropdown is open.</summary>
        public bool RespectModals { get => respectModals; set { respectModals = value; Refresh(); } }
        /// <summary>Register with <see cref="PixelModal"/> while open (never pauses the game). Applies from the next open.</summary>
        public bool BlockGameInput { get => blockGameInput; set => blockGameInput = value; }

        /// <summary>How the header looks right now.</summary>
        public State CurrentState => _state;

        /// <summary>
        /// Restyle the whole dropdown from a few colours: the header states (Highlighted a brighter fill, Pressed
        /// and Selected an <paramref name="accent"/> border, Disabled dimmed), the placeholder, the list box,
        /// its options and scrollbar, and the highlight (accent background, <paramref name="fill"/>-coloured text).
        /// </summary>
        public void SetColors(Color fill, Color border, Color text, Color accent)
        {
            normalColors = new ColorSet(border, fill, text);
            highlightedColors = new ColorSet(border, Brighten(fill, 0.15f), text);
            pressedColors = new ColorSet(accent, Brighten(fill, 0.1f), text);
            selectedColors = new ColorSet(accent, Brighten(fill, 0.1f), text);
            disabledColors = DisabledOf(fill, border, text);
            placeholderColor = Color.Lerp(text, fill, 0.45f);
            optionColor = text;
            highlightColor = accent;
            highlightTextColor = fill;
            checkColor = accent;

            EnsureList();
            if (listBox)
            {
                listBox.BorderColor = border;
                listBox.FillColor = fill;
            }
            var bar = listView ? listView.Scrollbar : null;
            if (bar)
            {
                bar.TrackColor = WithAlpha(text, 0.15f);
                bar.ThumbColor = WithAlpha(text, 0.7f);
                bar.HoverColor = accent;
                bar.ButtonColor = WithAlpha(text, 0.15f);
                bar.ArrowColor = WithAlpha(text, 0.7f);
            }
            Refresh();
            RefreshRows();
        }

        /// <summary>Show the list (Play mode only; needs at least one option). The current choice is highlighted and scrolled into view.</summary>
        public void Open()
        {
            if (IsOpen || !Application.isPlaying || !isActiveAndEnabled || !IsInteractable() || options.Count == 0) return;
            EnsureList();
            if (!listBox || !listView || !blocker) return;

            IsOpen = true;
            _openedFrame = Time.frameCount;
            _pressInRows = false;
            _held = null;

            blocker.gameObject.SetActive(true);
            listBox.gameObject.SetActive(true);
            ConfigureCanvas(blocker.GetComponent<Canvas>(), BlockerSortingOrder);
            ConfigureCanvas(listBox.GetComponent<Canvas>(), ListSortingOrder);
            CoverScreen();

            _highlight = -1;
            LayoutList();
            int sel = selectedIndex >= 0 && selectedIndex < options.Count ? selectedIndex : 0;
            SetHighlight(sel, false);
            // Show the current choice in the middle of the list where possible.
            listView.ScrollTo((sel - (_visibleRows - 1) / 2) * RowH);

            var mouse = Mouse.current;
            _lastMouse = mouse != null ? mouse.position.ReadValue() : Vector2.zero;   // a still pointer doesn't steal the highlight
            _lastScroll = listView.ScrollOffset;

            if (blockGameInput) PixelModal.Begin(this, false);
            SubscribeText();
            var es = EventSystem.current;
            if (es && es.currentSelectedGameObject != gameObject && !es.alreadySelecting) es.SetSelectedGameObject(gameObject);
            Refresh();
            UpdateCursor();
        }

        /// <summary>Hide the list without changing the selection.</summary>
        public void Close() => CloseList(false);

        /// <summary>Open the list if it's closed, else close it.</summary>
        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>
        /// Update the header from the options and selection, and re-measure the options for the fitted width.
        /// Call it after changing <see cref="Options"/> directly.
        /// </summary>
        public void RefreshShownValue()
        {
            _measureDirty = true;
            Layout(true);
            Refresh();
        }

        /// <summary>Resize the header and lay it out now. Normally automatic every frame when anything changed.</summary>
        public void Fit() => Layout(true);

        /// <summary>
        /// Align the dropdown within its parent at its current (fitted) size. See <see cref="PixelLayout.Place"/>
        /// for how x/y work per alignment.
        /// </summary>
        public void Place(HAlign h, VAlign v, int x, int y)
        {
            Fit();
            Rect r = RT.rect;
            PixelLayout.Place(RT, h, v, x, y, Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height));
            Fit();
        }

        /// <summary>
        /// Create a dropdown under <paramref name="parent"/> (a PixelCanvas's SafeArea if null), top-left at
        /// (0, 0): a header with a 1 px white border, cut corners, the default dark-blue fill and a 1 px drop
        /// shadow, plus its (hidden) list. <paramref name="width"/> 0 fits the header to the longest option;
        /// otherwise it's fixed. <paramref name="value"/> is the selected index (-1 = none). Move it with
        /// <see cref="Place"/>.
        /// </summary>
        public static PixelDropdown Create(RectTransform parent, IEnumerable<string> options = null, int value = 0,
                                           int width = 0, string name = "PixelDropdown")
        {
            PixelCanvas pc = parent ? parent.GetComponentInParent<PixelCanvas>() : null;
            if (!pc) pc = FindAnyObjectByType<PixelCanvas>();
            if (!pc) throw new InvalidOperationException("[Bitbox UI] PixelDropdown.Create needs a PixelCanvas in the scene.");
            if (!parent) parent = pc.SafeArea;

            PixelBox box = pc.CreateBox(0, 0, Mathf.Max(width, 40), 15, 1, Color.white, DefaultFill, 0, parent, name);
            box.CutCorners = true;
            box.SetShadow(0, 1, new Color(0f, 0f, 0f, 0.6f));

            var dd = box.gameObject.AddComponent<PixelDropdown>();   // OnEnable adds the label and arrow
            if (options != null) foreach (var s in options) dd.options.Add(s ?? "");
            dd.selectedIndex = dd.options.Count > 0 ? Mathf.Clamp(value, -1, dd.options.Count - 1) : -1;
            dd.fitWidth = width <= 0;
            // OnEnable (inside AddComponent) already fitted the width to the placeholder, before fitWidth was
            // turned off: put the requested width back.
            if (width > 0) box.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            dd.EnsureList();
            dd.RefreshShownValue();
            return dd;
        }

        /// <summary>Create a dropdown (see <see cref="Create(RectTransform, IEnumerable{string}, int, int, string)"/>) and <see cref="Place"/> it.</summary>
        public static PixelDropdown Create(RectTransform parent, IEnumerable<string> options, HAlign h, VAlign v,
                                           int x, int y, int value = 0, int width = 0, string name = "PixelDropdown")
        {
            var dd = Create(parent, options, value, width, name);
            dd.Place(h, v, x, y);
            return dd;
        }

        // ------------------------------------------------------------------ lifecycle

        protected override void Awake()
        {
            base.Awake();
            if (transition != Transition.None) transition = Transition.None;
        }

        protected override void OnEnable()
        {
            EnsureHeader();
            _selected = EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
            base.OnEnable();
            Box.raycastTarget = true;
            _measureDirty = true;
            Layout(true);
            Refresh();
        }

        protected override void OnDisable()
        {
            CloseList(true);
            // Only the component was disabled (the object is still active): LateUpdate won't run to hide the
            // list and blocker, so do it now. (While the object is being deactivated, SetActive isn't allowed,
            // and they're hidden with it anyway; LateUpdate hides them once it's back.)
            if (gameObject.activeInHierarchy && Application.isPlaying)
            {
                if (listBox && listBox.gameObject.activeSelf) listBox.gameObject.SetActive(false);
                if (blocker && blocker.gameObject.activeSelf) blocker.gameObject.SetActive(false);
            }
            base.OnDisable();   // calls InstantClearState, which clears the cursor
            _tracker.Clear();
            _tracking = false;
            _trackedLabel = _trackedArrow = _trackedList = _trackedBlocker = null;
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            _rootCanvas = null;
            _pixelCanvas = null;
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            _rootCanvas = null;
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            transition = Transition.None;
        }

        protected override void OnValidate()
        {
            minWidth = Mathf.Max(0, minWidth);
            paddingX = Mathf.Max(0, paddingX);
            arrowGap = Mathf.Max(0, arrowGap);
            paddingY = Mathf.Max(0, paddingY);
            maxVisibleOptions = Mathf.Max(1, maxVisibleOptions);
            rowHeight = Mathf.Max(0, rowHeight);
            rowPadding = Mathf.Max(0, rowPadding);
            if (placeholder == null) placeholder = "";
            selectedIndex = options.Count == 0 ? -1 : Mathf.Clamp(selectedIndex, -1, options.Count - 1);
            _measureDirty = true;
            base.OnValidate();
            if (transition != Transition.None) transition = Transition.None;
            // RectTransform changes aren't allowed inside OnValidate.
            UnityEditor.EditorApplication.delayCall += () => { if (this && isActiveAndEnabled) { Layout(true); Refresh(); } };
        }
#endif

        void Update()
        {
            if (!Application.isPlaying) return;
            if (IsOpen)
            {
                if (!IsInteractable()) { CloseList(false); return; }
                HandleOpenInput();
            }
            else HandleClosedKeys();
        }

        void LateUpdate()
        {
            // PixelBox turns raycasting off when it's enabled; the header box is the click target.
            var box = Box;
            if (box && !box.raycastTarget) box.raycastTarget = true;

            if (Application.isPlaying && !IsOpen)
            {
                // The list and blocker stay hidden while closed. The blocker outlives the list by a frame, so the
                // click that closed it can't reach UI underneath, whichever order this and the EventSystem update in.
                if (listBox && listBox.gameObject.activeSelf) listBox.gameObject.SetActive(false);
                if (blocker && blocker.gameObject.activeSelf && Time.frameCount > _closedFrame) blocker.gameObject.SetActive(false);
            }
            if (IsOpen) CoverScreen();

            bool blocked = Blocked;
            if (blocked != _blocked) { _blocked = blocked; Refresh(); }

            Layout(false);
            UpdateCursor();
        }

        // ------------------------------------------------------------------ input: header

        bool Blocked => respectModals && Application.isPlaying && PixelModal.InputBlocked && !PixelModal.IsInOpenModal(transform);

        /// <summary>True if the event was aimed at the open list or its blocker (children of this header), not the header.</summary>
        bool FromList(PointerEventData e) =>
            IsListObject(e.pointerCurrentRaycast.gameObject) || IsListObject(e.pointerPressRaycast.gameObject);

        bool IsListObject(GameObject go) =>
            go && ((blocker && go.transform.IsChildOf(blocker)) || (listBox && go.transform.IsChildOf(listBox.transform)));

        public virtual void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || FromList(eventData)) return;
            if (Blocked || !IsActive() || !IsInteractable() || Time.frameCount == _closedFrame) return;
            Toggle();
        }

        public virtual void OnSubmit(BaseEventData eventData)
        {
            // While open, Enter and Space are read directly (so they also work without an EventSystem).
            if (IsOpen || Blocked || !IsActive() || !IsInteractable() || Time.frameCount == _closedFrame) return;
            Open();
        }

        public virtual void OnCancel(BaseEventData eventData)
        {
            if (IsOpen && Time.frameCount != _openedFrame) Dismiss();
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || FromList(eventData) || Blocked) return;
            base.OnPointerDown(eventData);
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            if (FromList(eventData)) return;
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
            // Arrow keys move the highlight while open, not the selection; and not behind an open dialog.
            if (IsOpen || Blocked) return;
            base.OnMove(eventData);
        }

        protected override void InstantClearState()
        {
            base.InstantClearState();
            _pointerInside = _selected = false;
            UpdateCursor();
        }

        /// <summary>Enter or Space opens the list while the header is selected (also without an EventSystem Submit binding for Space).</summary>
        void HandleClosedKeys()
        {
            if (!_selected || Blocked || !IsInteractable() || Time.frameCount == _closedFrame) return;
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                Open();
        }

        // ------------------------------------------------------------------ input: open list

        void HandleOpenInput()
        {
            var mouse = Mouse.current;
            if (Time.frameCount == _openedFrame)
            {
                // Not the click or key that opened it.
                if (mouse != null) _lastMouse = mouse.position.ReadValue();
                return;
            }

            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
            {
                Dismiss();
                return;
            }
            if ((kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) ||
                (pad != null && pad.buttonSouth.wasPressedThisFrame))
            {
                if (_highlight >= 0 && _highlight < options.Count) Choose(_highlight);
                else Dismiss();
                return;
            }
            HandleNavigation(kb, pad);
            if (mouse != null) HandleMouse(mouse);
        }

        void HandleMouse(Mouse mouse)
        {
            Vector2 pos = mouse.position.ReadValue();
            bool overRows = RowAt(pos, out int row);

            if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
            {
                _pressInRows = overRows && mouse.leftButton.wasPressedThisFrame;
                if (!overRows && !Contains(listBox.rectTransform, pos))
                {
                    Dismiss();   // a click anywhere else (including the header) closes without changing
                    return;
                }
            }
            if (mouse.leftButton.wasReleasedThisFrame)
            {
                bool pressed = _pressInRows;
                _pressInRows = false;
                if (pressed && overRows)
                {
                    Choose(row);
                    return;
                }
            }

            // Hover highlights, but only when the pointer moves or the list scrolls under it, so a still
            // pointer doesn't fight the keyboard.
            int scroll = listView.ScrollOffset;
            if (overRows && (pos != _lastMouse || scroll != _lastScroll)) SetHighlight(row, false);
            _lastMouse = pos;
            _lastScroll = scroll;
        }

        void HandleNavigation(Keyboard kb, Gamepad pad)
        {
            ButtonControl pressed = null;
            if (kb != null)
                pressed = kb.upArrowKey.wasPressedThisFrame ? kb.upArrowKey :
                          kb.downArrowKey.wasPressedThisFrame ? kb.downArrowKey :
                          kb.pageUpKey.wasPressedThisFrame ? kb.pageUpKey :
                          kb.pageDownKey.wasPressedThisFrame ? kb.pageDownKey :
                          kb.homeKey.wasPressedThisFrame ? kb.homeKey :
                          kb.endKey.wasPressedThisFrame ? kb.endKey : null;
            if (pressed == null && pad != null)
                pressed = pad.dpad.up.wasPressedThisFrame ? pad.dpad.up :
                          pad.dpad.down.wasPressedThisFrame ? pad.dpad.down : null;

            float now = Time.unscaledTime;
            if (pressed != null)
            {
                _held = pressed;
                _repeatAt = now + RepeatDelay;
                MoveHighlight(pressed, kb, pad);
            }
            else if (_held != null)
            {
                if (!_held.isPressed) _held = null;
                else if (now >= _repeatAt)
                {
                    _repeatAt = now + RepeatInterval;
                    MoveHighlight(_held, kb, pad);
                }
            }
        }

        void MoveHighlight(ButtonControl key, Keyboard kb, Gamepad pad)
        {
            int n = options.Count;
            if (n == 0) return;
            int page = Mathf.Max(1, _visibleRows - 1);
            int h = _highlight;
            if ((kb != null && key == kb.upArrowKey) || (pad != null && key == pad.dpad.up)) h = h < 0 ? n - 1 : h - 1;
            else if ((kb != null && key == kb.downArrowKey) || (pad != null && key == pad.dpad.down)) h = h + 1;
            else if (kb != null && key == kb.pageUpKey) h -= page;
            else if (kb != null && key == kb.pageDownKey) h += page;
            else if (kb != null && key == kb.homeKey) h = 0;
            else if (kb != null && key == kb.endKey) h = n - 1;
            SetHighlight(Mathf.Clamp(h, 0, n - 1), true);
        }

        /// <summary>Typing a letter jumps to the next option starting with it (wrapping around).</summary>
        void OnTextInput(char c)
        {
            if (!IsOpen || char.IsControl(c) || char.IsWhiteSpace(c) || Time.frameCount == _openedFrame) return;
            int n = options.Count;
            if (n == 0) return;
            char want = char.ToLowerInvariant(c);
            int start = _highlight < 0 ? -1 : _highlight;
            for (int k = 1; k <= n; k++)
            {
                int i = ((start + k) % n + n) % n;
                string s = options[i];
                if (string.IsNullOrEmpty(s)) continue;
                int j = 0;
                while (j < s.Length && char.IsWhiteSpace(s[j])) j++;
                if (j < s.Length && char.ToLowerInvariant(s[j]) == want)
                {
                    SetHighlight(i, true);
                    return;
                }
            }
        }

        void SubscribeText()
        {
            UnsubscribeText();
            _textKeyboard = Keyboard.current;
            if (_textKeyboard != null) _textKeyboard.onTextInput += OnTextInput;
        }

        void UnsubscribeText()
        {
            if (_textKeyboard != null) _textKeyboard.onTextInput -= OnTextInput;
            _textKeyboard = null;
        }

        /// <summary>Close because of the player's click or key, so that input doesn't also act on the game.</summary>
        void Dismiss()
        {
            PixelModal.MarkDismissed();
            CloseList(false);
        }

        void Choose(int index)
        {
            PixelModal.MarkDismissed();
            CloseList(false);
            SetValue(index, true);
        }

        void CloseList(bool disabling)
        {
            if (!IsOpen) return;
            IsOpen = false;
            _closedFrame = Time.frameCount;
            _held = null;
            _pressInRows = false;
            _highlight = -1;
            // Hidden in LateUpdate; SetActive isn't allowed while this object is being deactivated.
            if (!disabling && listBox) listBox.gameObject.SetActive(false);
            PixelModal.End(this);
            UnsubscribeText();
            if (!disabling)
            {
                // Keep the keyboard focus on the header after picking.
                var es = EventSystem.current;
                if (es && es.currentSelectedGameObject != gameObject && !es.alreadySelecting && isActiveAndEnabled)
                    es.SetSelectedGameObject(gameObject);
                Refresh();
            }
            UpdateCursor();
        }

        bool RowAt(Vector2 screen, out int row)
        {
            row = -1;
            if (!listView) return false;
            Camera cam = EventCamera();
            if (!RectTransformUtility.RectangleContainsScreenPoint(listView.Viewport, screen, cam)) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(listView.Content, screen, cam, out Vector2 local)) return false;
            // Content's pivot is its top-left: local y is 0 at the top, negative below.
            row = Mathf.FloorToInt(-local.y / RowH);
            return row >= 0 && row < options.Count;
        }

        bool Contains(RectTransform rt, Vector2 screen) =>
            rt && RectTransformUtility.RectangleContainsScreenPoint(rt, screen, EventCamera());

        Camera EventCamera()
        {
            var c = RootCanvas;
            return c && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
        }

        // ------------------------------------------------------------------ value

        void SetValue(int index, bool notify)
        {
            index = options.Count == 0 ? -1 : Mathf.Clamp(index, -1, options.Count - 1);
            if (index == selectedIndex) return;
            selectedIndex = index;
            Layout(false);
            Refresh();
            if (IsOpen) RefreshRows();
            if (notify) onValueChanged.Invoke(index);
        }

        void OptionsChanged()
        {
            if (IsOpen) CloseList(false);
            selectedIndex = options.Count == 0 ? -1 : Mathf.Clamp(selectedIndex, -1, options.Count - 1);
            RefreshShownValue();
        }

        string ShownText => selectedIndex >= 0 && selectedIndex < options.Count ? options[selectedIndex] ?? "" : placeholder ?? "";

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
            State s;
            if (selection == SelectionState.Disabled) s = State.Disabled;
            else if (IsOpen) s = State.Pressed;
            else if (Blocked) s = _selected ? State.Selected : State.Normal;
            else if (selection == SelectionState.Pressed) s = State.Pressed;
            else if (_pointerInside) s = State.Highlighted;
            else if (_selected) s = State.Selected;
            else s = State.Normal;
            _state = s;

            ColorSet c;
            switch (s)
            {
                case State.Highlighted:
                    c = highlightedColors;
                    if (_selected) c.border = selectedColors.border;   // hovered and selected: show both
                    break;
                case State.Pressed: c = pressedColors; break;
                case State.Selected: c = selectedColors; break;
                case State.Disabled: c = disabledColors; break;
                default: c = normalColors; break;
            }

            var box = Box;
            if (box)
            {
                if (box.BorderColor != c.border) box.BorderColor = c.border;
                if (box.FillColor != c.fill) box.FillColor = c.fill;
            }
            Color text = selectedIndex < 0 && s != State.Disabled ? placeholderColor : c.label;
            if (label && label.Text.color != text) label.Text.color = text;
            if (arrow && arrow.color != c.label) arrow.color = c.label;
            UpdateCursor();
        }

        void UpdateCursor()
        {
            bool want = false;
            if (hoverCursor && Application.isPlaying && isActiveAndEnabled)
            {
                if (IsOpen)
                {
                    var mouse = Mouse.current;
                    if (mouse != null)
                    {
                        Vector2 p = mouse.position.ReadValue();
                        want = RowAt(p, out _) || Contains(RT, p);
                    }
                }
                else want = _pointerInside && IsInteractable() && !Blocked;
            }
            if (want == _cursorSet) return;
            _cursorSet = want;
            if (want) PixelCursors.Set(PixelCursorShape.Hand, this);
            else PixelCursors.Clear(this);
        }

        // ------------------------------------------------------------------ header layout

        void EnsureHeader()
        {
            var box = Box;
            var content = box ? box.Content : null;
            if (!content) return;
            if (!label)
            {
                var existing = content.Find("Label");
                if (existing) label = existing.GetComponent<PixelText>();
            }
            if (!label)
            {
                var pc = PixelCanvasParent;
                if (pc)
                {
                    label = pc.CreateText("", 0, 0, 0, 0, Color.white, 1, TextAlignmentOptions.CaplineLeft, content, "Label");
                    var tmp = label.Text;
                    tmp.raycastTarget = false;
                    tmp.textWrappingMode = TextWrappingModes.NoWrap;
                    tmp.overflowMode = TextOverflowModes.Truncate;   // Ellipsis needs '…', which m5x7 lacks
                }
            }
            if (!arrow)
            {
                var existing = content.Find("Arrow");
                arrow = existing ? existing.GetComponent<PixelIcon>() : CreateIcon(content, "Arrow", PixelIconShape.ArrowDown);
            }
        }

        static PixelIcon CreateIcon(RectTransform parent, string name, PixelIconShape shape)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(PixelSnap));
            go.transform.SetParent(parent, false);
            var icon = go.AddComponent<PixelIcon>();
            icon.Shape = shape;
            return icon;
        }

        void Layout(bool force)
        {
            var box = Box;
            if (!box || !label) return;
            TextMeshProUGUI tmp = label.Text;
            RectTransform content = box.Content;
            RectTransform lrt = tmp.rectTransform;
            RectTransform art = arrow ? arrow.rectTransform : null;
            bool driveLabel = lrt.parent == content;
            bool driveArrow = art && art.parent == content;
            Track(driveLabel ? lrt : null, driveArrow ? art : null);

            // 1. Measure the options (only when they or the font changed).
            if (force || _measureDirty || tmp.font != _measuredFont || tmp.fontSize != _measuredSize)
            {
                _measureDirty = false;
                _measuredFont = tmp.font;
                _measuredSize = tmp.fontSize;
                int w = MeasureWidth(tmp, placeholder);
                foreach (var s in options) w = Mathf.Max(w, MeasureWidth(tmp, s));
                _textWidth = w;
                _capHeight = CapHeight(tmp);
            }

            // 2. Fit the header's size, on whole pixels.
            int arrowW = arrow ? arrow.ShapeSize.x : 0;
            RectTransform rt = RT;
            if (fitWidth && Mathf.Approximately(rt.anchorMin.x, rt.anchorMax.x))
            {
                float w = Mathf.Max(minWidth, box.InsetLeft + box.InsetRight + 2 * paddingX + _textWidth + arrowGap + arrowW);
                if (!Mathf.Approximately(rt.rect.width, w)) rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, w);
            }
            if (fitHeight && Mathf.Approximately(rt.anchorMin.y, rt.anchorMax.y))
            {
                float h = box.InsetTop + box.InsetBottom + 2 * paddingY + _capHeight;
                if (!Mathf.Approximately(rt.rect.height, h)) rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
            }

            // 3. The label fills Content left of the arrow, at least one line tall (TMP can drop a line taller
            //    than its rect), grown evenly so Capline alignment centres the capitals vertically.
            if (driveLabel)
            {
                int grow = Grow(Mathf.RoundToInt(content.rect.height), tmp);
                SetRect(lrt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                        new Vector2(paddingX, -grow), new Vector2(-(paddingX + arrowGap + arrowW), grow), true);
            }
            // 4. The arrow is a column at the right of Content; the icon centres itself in it.
            if (driveArrow)
                SetRect(art, new Vector2(1f, 0f), Vector2.one, new Vector2(1f, 0.5f),
                        new Vector2(-paddingX, 0f), new Vector2(arrowW, 0f), false);

            // 5. The text, shortened with "..." if it doesn't fit (a fixed width, or Min Width on a narrow
            //    parent), rather than cut off mid-letter. Re-measured only when the text, width or font changes.
            string shown = ShownText;
            int labelW = Mathf.RoundToInt(lrt.rect.width);
            if (force || !ReferenceEquals(shown, _fitSource) || labelW != _fitWidth || tmp.font != _fitFont ||
                tmp.fontSize != _fitSize)
            {
                _fitSource = shown;
                _fitWidth = labelW;
                _fitFont = tmp.font;
                _fitSize = tmp.fontSize;
                _fitResult = FitText(tmp, shown, labelW);
            }
            if (tmp.text != _fitResult) tmp.text = _fitResult;
        }

        /// <summary>
        /// <paramref name="s"/> if it fits in <paramref name="width"/> pixels, else as much of it as fits followed
        /// by "..." (three full stops: pixel fonts often lack '…').
        /// </summary>
        static string FitText(TextMeshProUGUI tmp, string s, int width)
        {
            if (string.IsNullOrEmpty(s) || !tmp.font || width <= 0 || MeasureWidth(tmp, s) <= width) return s ?? "";
            const string Dots = "...";
            int lo = 0, hi = s.Length - 1;   // longest prefix (in characters) that fits with the dots
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (MeasureWidth(tmp, s.Substring(0, mid).TrimEnd() + Dots) <= width) lo = mid;
                else hi = mid - 1;
            }
            return lo > 0 ? s.Substring(0, lo).TrimEnd() + Dots : Dots;
        }

        /// <summary>
        /// Pixels to grow a text rect of height <paramref name="height"/> above and below so it's at least one
        /// line tall, keeping its middle in place.
        /// </summary>
        static int Grow(int height, TextMeshProUGUI tmp)
        {
            int lineH = Mathf.CeilToInt(PixelAutoHeight.LineHeight(tmp) - 0.01f);
            int rectH = Mathf.Max(height, lineH);
            if (((rectH - height) & 1) != 0) rectH++;
            return (rectH - height) / 2;
        }

        /// <summary>
        /// Set a rect. With <paramref name="offsets"/>, a and b are offsetMin and offsetMax; otherwise
        /// anchoredPosition and sizeDelta.
        /// </summary>
        static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 a, Vector2 b, bool offsets)
        {
            if (rt.anchorMin != anchorMin) rt.anchorMin = anchorMin;
            if (rt.anchorMax != anchorMax) rt.anchorMax = anchorMax;
            if (rt.pivot != pivot) rt.pivot = pivot;
            if (offsets)
            {
                if (rt.offsetMin != a) rt.offsetMin = a;
                if (rt.offsetMax != b) rt.offsetMax = b;
            }
            else
            {
                if (rt.sizeDelta != b) rt.sizeDelta = b;
                if (rt.anchoredPosition != a) rt.anchoredPosition = a;
            }
        }

        static int MeasureWidth(TextMeshProUGUI tmp, string s)
        {
            if (string.IsNullOrEmpty(s) || !tmp.font) return 0;
            // GetPreferredValues(string) skips TMP's preprocessor; apply it to measure what's drawn.
            if (tmp.textPreprocessor != null) s = tmp.textPreprocessor.PreprocessText(s);
            return Mathf.CeilToInt(tmp.GetPreferredValues(s).x - 0.01f);
        }

        /// <summary>Height of the font's capitals in simulated pixels (7 for m5x7 at FontScale 1).</summary>
        static int CapHeight(TextMeshProUGUI tmp)
        {
            TMP_FontAsset f = tmp.font;
            if (!f || f.faceInfo.pointSize <= 0f)
                return Mathf.Max(1, Mathf.RoundToInt(7f * tmp.fontSize / PixelText.DefaultNativePointSize));
            return Mathf.Max(1, Mathf.RoundToInt(f.faceInfo.capLine * PixelText.UnitScale(f, tmp.fontSize)));
        }

        /// <summary>
        /// Mark the rect values this dropdown drives (label, arrow, list and blocker rects; own width/height
        /// when fitting), so they're read-only in the Inspector, aren't prefab overrides and don't dirty the scene.
        /// </summary>
        void Track(RectTransform labelRect, RectTransform arrowRect)
        {
            RectTransform listRect = listBox ? listBox.rectTransform : null;
            if (_tracking && labelRect == _trackedLabel && arrowRect == _trackedArrow && listRect == _trackedList &&
                blocker == _trackedBlocker && fitWidth == _trackedW && fitHeight == _trackedH) return;
            const DrivenTransformProperties rect =
                DrivenTransformProperties.Anchors | DrivenTransformProperties.Pivot |
                DrivenTransformProperties.AnchoredPosition | DrivenTransformProperties.SizeDelta;
            _tracker.Clear();
            if (labelRect) _tracker.Add(this, labelRect, rect);
            if (arrowRect) _tracker.Add(this, arrowRect, rect);
            if (listRect) _tracker.Add(this, listRect, rect);
            if (blocker) _tracker.Add(this, blocker, rect);
            if (fitWidth) _tracker.Add(this, RT, DrivenTransformProperties.SizeDeltaX);
            if (fitHeight) _tracker.Add(this, RT, DrivenTransformProperties.SizeDeltaY);
            _tracking = true;
            _trackedLabel = labelRect;
            _trackedArrow = arrowRect;
            _trackedList = listRect;
            _trackedBlocker = blocker;
            _trackedW = fitWidth;
            _trackedH = fitHeight;
        }

        // ------------------------------------------------------------------ list

        /// <summary>Row height in simulated pixels.</summary>
        int RowH => rowHeight > 0 ? rowHeight
                  : label ? Mathf.Max(1, Mathf.CeilToInt(PixelAutoHeight.LineHeight(label.Text) - 0.01f)) : 12;

        /// <summary>Clear pixels between the check mark and the option text.</summary>
        const int CheckGap = 3;

        /// <summary>Width of the column left of the option text that holds the check mark, including the gap.</summary>
        int CheckColumn => showCheckmark && checkMark ? checkMark.ShapeSize.x + CheckGap : 0;

        /// <summary>Create the list, its scroll view, highlight, check mark and the blocker if they're missing.</summary>
        void EnsureList()
        {
            var pc = PixelCanvasParent;
            if (!pc) return;
            bool created = false;

            if (!listBox)
            {
                var existing = transform.Find("List");
                if (existing) listBox = existing.GetComponent<PixelBox>();
            }
            if (!listBox)
            {
                listBox = pc.CreateBox(0, 0, 40, 40, 1, normalColors.border, normalColors.fill, 1, RT, "List");
                listBox.CutCorners = true;
                listBox.SetShadow(2, 2, new Color(0f, 0f, 0f, 0.5f));
                created = true;
            }
            if (!listBox.TryGetComponent(out Canvas listCanvas))
            {
                listCanvas = listBox.gameObject.AddComponent<Canvas>();
                if (listBox.gameObject.activeInHierarchy) ConfigureCanvas(listCanvas, ListSortingOrder);
            }

            if (!listView) listView = listBox.Content.GetComponentInChildren<PixelScrollView>(true);
            if (!listView)
            {
                listView = PixelScrollView.Create(listBox.Content);
                listView.ScrollbarVisibility = ScrollbarMode.AutoHideAndExpand;
                listView.SnapToStep = true;
                listView.ScrollbarOutset = listBox.Padding;
                listView.ScrollbarGap = 1;
                var bar = listView.Scrollbar;
                if (bar) bar.Width = 4;
            }

            RectTransform content = listView.Content;
            if (!highlightBar)
            {
                var existing = content.Find("Highlight");
                if (existing) highlightBar = existing.GetComponent<PixelBox>();
            }
            if (!highlightBar)
            {
                highlightBar = pc.CreateBox(0, 0, 0, 0, 0, null, highlightColor, 0, content, "Highlight");
                highlightBar.transform.SetAsFirstSibling();
            }
            if (!checkMark)
            {
                var existing = content.Find("Check");
                checkMark = existing ? existing.GetComponent<PixelIcon>() : CreateIcon(content, "Check", PixelIconShape.Check);
                checkMark.transform.SetSiblingIndex(highlightBar.transform.GetSiblingIndex() + 1);
            }

            if (!blocker)
            {
                var existing = transform.Find("Blocker");
                if (existing) blocker = (RectTransform)existing;
            }
            if (!blocker)
            {
                // Invisible, full screen, under the list: swallows EventSystem clicks meant for UI underneath.
                var go = new GameObject("Blocker", typeof(RectTransform), typeof(CanvasRenderer));
                blocker = (RectTransform)go.transform;
                blocker.SetParent(RT, false);
                blocker.SetSiblingIndex(listBox.transform.GetSiblingIndex());
                go.AddComponent<Canvas>();
                go.AddComponent<GraphicRaycaster>();
                var img = go.AddComponent<Image>();
                img.color = new Color(0f, 0f, 0f, 0f);
                // Keep the transparent quad drawn (not culled), so it's sure to receive raycasts.
                img.canvasRenderer.cullTransparentMesh = false;
                go.SetActive(false);
            }

            if (created && !IsOpen) listBox.gameObject.SetActive(false);
        }

        void ConfigureCanvas(Canvas c, int order)
        {
            if (!c) return;
            // Set after activating: a nested canvas can drop its override while inactive.
            if (!c.overrideSorting) c.overrideSorting = true;
            if (c.sortingOrder != order) c.sortingOrder = order;
            var root = RootCanvas;
            if (root && root != c)
            {
                if (c.sortingLayerID != root.sortingLayerID) c.sortingLayerID = root.sortingLayerID;
                c.additionalShaderChannels |= root.additionalShaderChannels;
            }
        }

        /// <summary>Stretch the blocker over the whole root canvas (the screen).</summary>
        void CoverScreen()
        {
            var root = RootCanvas;
            if (!root || !blocker || !(blocker.parent is RectTransform parent)) return;
            ((RectTransform)root.transform).GetWorldCorners(Corners);
            Vector2 a = parent.InverseTransformPoint(Corners[0]);
            Vector2 b = parent.InverseTransformPoint(Corners[2]);
            Vector2 min = Vector2.Min(a, b), max = Vector2.Max(a, b);
            // Anchored to the parent's bottom-left corner, so the position is relative to rect.min.
            SetRect(blocker, Vector2.zero, Vector2.zero, Vector2.zero, min - parent.rect.min, max - min, false);
        }

        /// <summary>
        /// Build the rows and size and place the list: as many rows as fit (up to Max Visible Options), below
        /// the header or above it when there isn't room below, kept on screen sideways.
        /// </summary>
        void LayoutList()
        {
            if (!listBox || !listView) return;
            int n = options.Count;
            int rowH = RowH;
            BuildRows(rowH);

            var lb = listBox;
            int insets = lb.InsetTop + lb.InsetBottom;
            int rows = Mathf.Clamp(maxVisibleOptions, 1, Mathf.Max(1, n));

            // Room on the Display (the whole simulated screen) below and above the header.
            float roomBelow = float.MaxValue, roomAbove = 0f, left = 0f, displayW = float.MaxValue;
            var pc = PixelCanvasParent;
            if (pc)
            {
                RectTransform display = pc.Display;
                RT.GetWorldCorners(Corners);
                Vector2 bl = display.InverseTransformPoint(Corners[0]);
                Vector2 tr = display.InverseTransformPoint(Corners[2]);
                Rect d = display.rect;
                roomBelow = Mathf.Round(bl.y - d.yMin) - listGap;
                roomAbove = Mathf.Round(d.yMax - tr.y) - listGap;
                left = Mathf.Round(bl.x - d.xMin);
                displayW = d.width;
            }
            bool above = false;
            if (rows * rowH + insets > roomBelow)
            {
                if (rows * rowH + insets <= roomAbove) above = true;
                else
                {
                    above = roomAbove > roomBelow;
                    float room = above ? roomAbove : roomBelow;
                    rows = Mathf.Clamp(Mathf.FloorToInt((room - insets) / rowH), 1, rows);
                }
            }
            _visibleRows = rows;

            // Width: the header's, or wider to fit the longest option (and the scrollbar when it scrolls).
            int barSpace = 0;
            var bar = listView.Scrollbar;
            if (n > rows && bar && listView.ScrollbarVisibility != ScrollbarMode.Never)
                barSpace = Mathf.Max(0, bar.Width + listView.ScrollbarGap - listView.ScrollbarOutset);
            int headerW = Mathf.RoundToInt(RT.rect.width);
            int width = Mathf.Max(headerW, lb.InsetLeft + lb.InsetRight + rowPadding + CheckColumn + _textWidth + rowPadding + barSpace);
            if (width > displayW) width = Mathf.Max(1, Mathf.FloorToInt(displayW));   // never wider than the screen
            int height = rows * rowH + insets;

            int dx = 0;
            if (left + width > displayW) dx = Mathf.FloorToInt(displayW - width - left);
            dx = Mathf.Max(dx, -Mathf.FloorToInt(left));

            Vector2 anchor = new Vector2(0f, above ? 1f : 0f);
            SetRect(lb.rectTransform, anchor, anchor, new Vector2(0f, above ? 0f : 1f),
                    new Vector2(dx, above ? listGap : -listGap), new Vector2(width, height), false);

            // The view scrolls whole rows.
            if (listView.ScrollStep != rowH) listView.ScrollStep = rowH;
            if (!listView.SnapToStep) listView.SnapToStep = true;
            listView.HasFocus = false;          // the dropdown handles the keys
            listView.ContentHeight = n * rowH;  // Manual sizing
            listView.ContentChanged();

            // Options too long for the row (only when the list had to be narrowed to fit the screen) end in "...".
            int rowTextW = Mathf.RoundToInt(listView.Viewport.rect.width) - rowPadding - CheckColumn - rowPadding;
            for (int i = 0; i < n && i < _rows.Count; i++)
            {
                var tmp = _rows[i].Text;
                string fitted = FitText(tmp, options[i] ?? "", rowTextW);
                if (tmp.text != fitted) tmp.text = fitted;
            }
            RefreshRows();
        }

        /// <summary>Make one PixelText per option under the view's Content (reusing old ones) and lay them out.</summary>
        void BuildRows(int rowH)
        {
            RectTransform content = listView.Content;
            _rows.Clear();
            for (int i = 0; i < content.childCount; i++)
                if (content.GetChild(i).TryGetComponent(out PixelText t)) _rows.Add(t);

            var pc = PixelCanvasParent;
            int n = options.Count;
            while (_rows.Count < n && pc)
            {
                var t = pc.CreateText("", 0, 0, 0, 0, optionColor, 1, TextAlignmentOptions.CaplineLeft, content, "Option");
                var tmp = t.Text;
                tmp.raycastTarget = false;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Truncate;
                _rows.Add(t);
            }

            int textLeft = rowPadding + CheckColumn;
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                bool used = i < n;
                if (row.gameObject.activeSelf != used) row.gameObject.SetActive(used);
                if (!used) continue;

                // Same font as the header.
                if (label)
                {
                    if (row.FontOverride != label.FontOverride) row.FontOverride = label.FontOverride;
                    if (row.FontScale != label.FontScale) row.FontScale = label.FontScale;
                    if (row.Text.richText != label.Text.richText) row.Text.richText = label.Text.richText;
                }
                string s = options[i] ?? "";
                if (row.Text.text != s) row.Text.text = s;
                int grow = Grow(rowH, row.Text);
                SetRect((RectTransform)row.transform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, 1f),
                        new Vector2(textLeft, -(i + 1) * rowH - grow), new Vector2(-rowPadding, -i * rowH + grow), true);
            }
        }

        void SetHighlight(int index, bool scrollIntoView)
        {
            if (index != _highlight)
            {
                _highlight = index;
                RefreshRows();
            }
            if (scrollIntoView && index >= 0 && listView)
            {
                int rowH = RowH;
                listView.ScrollIntoView(index * rowH, (index + 1) * rowH);
                // Scrolling for the keyboard mustn't count as the list moving under a still pointer, or the
                // hover would take the highlight straight back to the row under it.
                _lastScroll = listView.ScrollOffset;
            }
        }

        /// <summary>Colour the rows and place the highlight bar and the check mark.</summary>
        void RefreshRows()
        {
            if (!IsOpen) return;
            int rowH = RowH;
            int n = Mathf.Min(options.Count, _rows.Count);
            for (int i = 0; i < n; i++)
            {
                Color c = i == _highlight ? highlightTextColor : optionColor;
                var tmp = _rows[i].Text;
                if (tmp.color != c) tmp.color = c;
            }

            if (highlightBar)
            {
                bool show = _highlight >= 0 && _highlight < options.Count;
                if (highlightBar.gameObject.activeSelf != show) highlightBar.gameObject.SetActive(show);
                if (show)
                {
                    if (highlightBar.FillColor != highlightColor) highlightBar.FillColor = highlightColor;
                    if (!highlightBar.Fill) highlightBar.Fill = true;
                    SetRect(highlightBar.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, 1f),
                            new Vector2(0f, -(_highlight + 1) * rowH), new Vector2(0f, -_highlight * rowH), true);
                }
            }

            if (checkMark)
            {
                bool show = showCheckmark && selectedIndex >= 0 && selectedIndex < options.Count;
                if (checkMark.gameObject.activeSelf != show) checkMark.gameObject.SetActive(show);
                if (show)
                {
                    Color c = selectedIndex == _highlight ? highlightTextColor : checkColor;
                    if (checkMark.color != c) checkMark.color = c;
                    // Centred on the capitals: Capline alignment centres them on the row, and PixelText rounds the
                    // baseline onto the grid (half up), so do the same here.
                    Vector2Int size = checkMark.ShapeSize;
                    int cap = Mathf.Max(1, _capHeight);
                    int baseline = -Mathf.FloorToInt(-(rowH + cap) * 0.5f + 0.5f);   // pixels below the row's top
                    int top = Mathf.Max(0, baseline - cap + (cap - size.y) / 2);
                    SetRect(checkMark.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                            new Vector2(rowPadding, -(selectedIndex * rowH + top)), new Vector2(size.x, size.y), false);
                }
            }
        }

        // ------------------------------------------------------------------ colour helpers

        /// <summary>Raise the brightness; past full brightness, wash toward white instead.</summary>
        static Color Brighten(Color c, float amount)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            float nv = v + amount;
            if (nv > 1f) { s = Mathf.Max(0f, s - (nv - 1f)); nv = 1f; }
            Color r = Color.HSVToRGB(h, s, nv);
            r.a = c.a;
            return r;
        }

        static ColorSet DisabledOf(Color fill, Color border, Color labelColor)
        {
            Color f = Scale(Desaturate(fill, 0.6f), 0.8f);
            return new ColorSet(Color.Lerp(Desaturate(border, 0.6f), f, 0.6f), f,
                                Color.Lerp(Desaturate(labelColor, 0.6f), f, 0.55f));
        }

        static Color Scale(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        static Color Desaturate(Color c, float amount)
        {
            float grey = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
            Color r = Color.Lerp(c, new Color(grey, grey, grey, c.a), amount);
            r.a = c.a;
            return r;
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
