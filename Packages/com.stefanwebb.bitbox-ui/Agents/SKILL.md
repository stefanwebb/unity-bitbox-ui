---
name: bitbox-ui
description: Use when building or changing pixel-art UI in a Unity project that uses the Bitbox UI package (com.stefanwebb.bitbox-ui, namespace BitboxUI) - Pixel Canvas, dialogs and RPG text boxes, typewriter or streamed text, scrolling text boxes and scroll views, dropdowns, speech that follows characters, text input, pixel fonts or pixel cursors. Covers setup, the API and common mistakes.
---

# Bitbox UI

Crisp pixel-art UI for Unity 6, built on uGUI and TextMeshPro. Runtime code is in the `BitboxUI`
namespace and Editor code is in `BitboxUI.Editor`. Written for Bitbox UI 1.0.3. Full docs:
https://bitbox-ui.mintlify.site/

## Setup checklist

1. TMP Essential Resources are imported (`Assets/TextMesh Pro` exists). If not: *Window > TextMeshPro >
   Import TMP Essential Resources*. The bundled fonts use its bitmap shader.
2. *Player Settings > Active Input Handling* is **Input System Package** or **Both**. Bitbox UI reads
   input through the Input System.
3. The scene has a **Pixel Canvas**: *GameObject > UI > Bitbox UI > Pixel Canvas*, or in Editor code
   `BitboxUI.Editor.BitboxUIMenu.CreateCanvas()`. It instantiates `Prefabs/Pixel Canvas.prefab` and adds
   an EventSystem if needed. **All Bitbox UI must be under a Pixel Canvas**, which provides the font, the
   whole-number scale and the pixel snapping.

## The pieces

| Component | Role |
|---|---|
| `PixelCanvas` | Low-res virtual screen (default 426×240), integer-scaled. Children: `Display` (whole screen) and `SafeArea` (always-visible base resolution). One unit = one simulated pixel. |
| `PixelBox` | The box: border, fill, padding, `CornerRadius` or `CutCorners`, drop shadow, title bar. Text goes in its `Content`. |
| `PixelText` | Pixel-snapped TextMeshPro text. Set size with `FontScale` (whole numbers). Font comes from the canvas unless `FontOverride` is set. |
| `PixelAutoHeight` | Sizes the box's height to its text, between `MinLines` and `MaxLines` (0 = unlimited). |
| `PixelBoxAnimator` | Grow-in and shrink-out animation. |
| `PixelDialog` | Modal message: `Open`, `Append`, `Close`. Closes on Enter or left-click. |
| `PixelTypewriter` | Types the text out. Used automatically by a `PixelDialog` on the same object. |
| `PixelDock` | Snaps a box to the Top, Middle or Bottom of its parent, with `Margin` and `Width` (0 = full width). |
| `PixelFollow` | Keeps a box above a world point, such as a speaker's head. Overrides `PixelDock` while it has a target. |
| `PixelTextInput` + `TypeToOpen` | Single-line input box. `TypeToOpen` opens it when the player starts typing. |
| `PixelCursors` + `PixelCursorHover` | Pixel-art mouse cursors at the canvas's pixel size (`Prefabs/Pixel Cursors.prefab`: Arrow, Text, Hand, Zoom). `PixelCursorHover` switches shape over an element; its default Rect Bounds detection works on a `PixelBox`. |
| `PixelModal` | Shared modal state: `InputBlocked`, pausing, `IsInOpenModal(transform)`. |
| `PixelScrollView` | Vertical scroll container: clipped `Viewport`, `Content` moved by whole pixels. Wheel, keys, Stick To Bottom. |
| `PixelScrollbar` | The view's pixel-drawn scrollbar: track, thumb, optional arrow buttons. |
| `PixelScrollText` | Scrollable word-wrapped text box (a `PixelBox` + scroll view + one `PixelText`): `Value`, `Append`, `AppendLine`. |
| `PixelDropdown` | Dropdown box (a `Selectable` on a `PixelBox`): shows the choice, opens a list of options on top of other UI. `Options`, `Value`, `SelectedText`, `onValueChanged`. |
| `PixelIcon` | Tiny pixel-drawn arrow or check mark (no glyph needed), centred in its rect. |

## Prefabs

In `Packages/com.stefanwebb.bitbox-ui/Prefabs/`: **Pixel Canvas**, **Dialog** (plain, middle),
**Notice** (title bar and shadow, middle), **RPG Text Box** (speaker title, typewriter, max 4 lines,
bottom). Add them with *GameObject > UI > Bitbox UI > Dialog / Notice / RPG Text Box*, which puts them
on the canvas's `Display`. From Editor code, use `PrefabUtility.InstantiatePrefab(prefab, pixelCanvas.Display)`.

## Common tasks

```csharp
using BitboxUI;

// Show a message. The game pauses until Enter or a click; the callback runs once it has closed.
dialog.Title = "Ferryman";                         // title bar text, e.g. the speaker
dialog.Open("The bridge is out.", () => NextLine());

// Streamed text (language model, speech-to-text): open empty, append pieces as they arrive.
dialog.Open("");
dialog.Append(chunk);                              // typed out if the dialog has a PixelTypewriter

// Keep the game running behind a dialog or input box (default: paused).
dialog.SuspendGame = false;                        // takes effect immediately, even while open

// Gameplay input: ignore it while any dialog or input is open, and on the frame one was dismissed.
if (PixelModal.InputBlocked) return;

// Speech above a character.
var follow = speech.GetComponent<PixelFollow>();
follow.Follow(character.transform, new Vector3(0f, 1.5f, 0f));   // offset to the top of the head
follow.Mode = PixelFollow.FollowMode.PinY;         // follow sideways only (no bob jitter). Default is
                                                   // Pinned (stays where it appeared); also PinX, Following

// Text input.
input.onSubmit.AddListener(text => Debug.Log(text));
input.Open();

// Cursors (needs a PixelCursors in the scene, e.g. Prefabs/Pixel Cursors.prefab).
PixelCursors.Set(PixelCursorShape.Hand);
PixelCursors.Clear();
inputBox.gameObject.AddComponent<PixelCursorHover>().Shape = PixelCursorShape.Text;   // text cursor on hover
```

Build UI from code with the canvas's factory methods. Coordinates are in simulated pixels:

```csharp
PixelBox box = pixelCanvas.CreateBox(HAlign.Center, VAlign.Bottom, 0, 4, 272, 0,
                                     borderThickness: 1, borderColor: Color.white,
                                     fillColor: new Color32(20, 24, 46, 255), padding: 3,
                                     parent: pixelCanvas.Display);
box.SetTitleBar("Notice");
box.SetShadow();
box.AddText("Hello!");            // PixelText filling the box's Content
box.FitHeightToText(2);           // PixelAutoHeight, at least two lines
box.gameObject.AddComponent<PixelDock>().Position = DockPosition.Bottom;
```

## Scrolling

```csharp
// A scroll text box: top-left x/y, width, visible lines. Or PixelScrollText.AddTo(existingBox, text).
PixelScrollText log = PixelScrollText.Create(pixelCanvas, 8, 8, 200, 6, "Welcome back.");
log.AppendLine("You found a key.");        // also Append(string), Value = "...", Clear()
log.View.StickToBottom = true;             // follow new lines until the player scrolls up
log.View.ScrollbarVisibility = ScrollbarMode.AutoHideAndExpand;   // default AutoHide keeps the bar's space
log.View.Scrollbar.ArrowButtons = true;    // Width, colours, MinThumbLength on PixelScrollbar

// Your own content: children under view.Content, anchored to its top with a height (not stretched).
PixelScrollView view = PixelScrollView.Create(box.Content);   // fills the parent, with a scrollbar
view.ContentChanged();                     // re-measure now (else next frame), e.g. before ScrollIntoView
view.ScrollIntoView(itemRect);             // also ScrollTo/ScrollBy(px), ScrollBySteps, ScrollByPages,
                                           // ScrollToTop/Bottom; ScrollOffset, MaxScroll, onScroll
view.HasFocus = true;                      // Up/Down, PgUp/PgDn, Home/End scroll it (or FocusOnClick)
```

- Offsets are whole pixels. `ScrollStep` 0 = one line of the first PixelText in Content (12 with m5x7);
  `SnapToStep` keeps the offset on whole lines.
- Content height = lowest child bottom edge (Content Sizing **Fit Children**), or set `view.ContentHeight`
  (switches to **Manual**). A child stretched to Content's full height can never shrink it.
- Width-dependent children (wrapped text) should re-measure on `view.ViewportResized`.
- Input is ignored while a `PixelModal` is open unless the view is inside it (`IgnoreInputWhileModal`).
  A `PixelDialog` closes on any click, including on a scrollbar inside it.
- Don't add a `PixelAutoHeight` to a `PixelScrollText` box: the box has a fixed height; use
  `SetVisibleLines(n)`.
- With a large `CornerRadius`, set `PixelScrollText.ScrollbarInPadding = false` so the bar clears the curve.
- The mask clips only top and bottom (TMP fades glyphs at clip edges); content isn't clipped at the sides.

## Dropdowns

```csharp
// Parent (a box's Content, or null for the SafeArea), options, selected index, width (0 = fit the options).
PixelDropdown dd = PixelDropdown.Create(panel.Content, new[] { "Easy", "Normal", "Hard" }, 1);
dd.Place(HAlign.Left, VAlign.Top, 72, 8);           // after Create: it's sized to fit, so place it like a button
dd.onValueChanged.AddListener(i => Debug.Log(dd.SelectedText));
dd.SetOptions(names); dd.AddOption("More"); dd.ClearOptions();   // these refresh the box
dd.Value = 2;                       // fires onValueChanged if it changes; SetValueWithoutNotify(i) doesn't
dd.Placeholder = "Choose...";       // shown while Value == -1
dd.MaxVisibleOptions = 6;           // longer lists scroll (PixelScrollView)
dd.SetColors(fill, border, text, accent);   // header states, list, highlight, scrollbar in one call
dd.Open(); dd.Close(); bool open = dd.IsOpen;
```

- Clicking the header needs an **EventSystem** (the Pixel Canvas menu item adds one). Keys and the list
  read the Input System directly.
- Header colours are per state (`NormalColors`, `HighlightedColors`, `PressedColors` = also while open,
  `SelectedColors`, `DisabledColors`: border, fill, label). Set them on the dropdown, not on its
  `PixelBox`, which it overwrites. List box: `dd.ListBox`; rows: `OptionColor`, `HighlightColor`,
  `HighlightTextColor`, `CheckColor`.
- Rows use the header `Label`'s font and font scale: set `FontOverride`/`FontScale` on `dd.Label`.
- After changing `dd.Options` directly, call `dd.RefreshShownValue()`.
- The list is a child "List" with its own override-sorting Canvas (draws on top, escapes RectMask2D), and
  a "Blocker" child catches outside clicks. Don't delete or reparent them; they're hidden while closed.
- While open it registers with `PixelModal` without pausing (`BlockGameInput`), so `PixelModal.InputBlocked`
  is true and other Bitbox UI ignores input. Don't put a dropdown inside a `PixelDialog` (dialogs close on
  any click); use a plain `PixelBox` panel.

## Styling

- **Box:** on `PixelBox`, set `BorderThickness`, `BorderColor`, `Fill`, `FillColor`, `Padding`,
  `CornerRadius` (keep it within border + padding + 1), `CutCorners`, `SetShadow(x, y, color)`, and
  `SetTitleBar(text, alignment, textColor, height, fontScale, font)`. The title bar uses the border colour.
- **Text only (LucasArts style):** `BorderThickness = 0`, `Fill = false`, no shadow, no title bar.
  Centre the text and give each speaker their own colour.
- **Body text:** set colour, font and alignment on the `PixelText` under `Content` (alignment is on its
  `TextMeshProUGUI`).
- **Restyling a prefab:** prefabs in an installed package are read-only. Create a **prefab variant** in
  `Assets/` and change that. The Dialog Styles sample has five example variants.

## Fonts

- Bundled fonts are in `Packages/com.stefanwebb.bitbox-ui/Fonts/`. Use the `<name> Pixel.asset` files:
  bitmap TextMeshPro assets that stay crisp. m5x7 is the default.
- Set the whole canvas's font on `PixelCanvas`, one text's font with `PixelText.FontOverride`, or a
  title's font with `PixelBox.TitleFont`.
- To use another pixel font, bake it: select the `.ttf` and press **Bake Pixel Font Asset** in the
  Inspector, or call `BitboxUI.Editor.PixelFontImporter.BuildAuto(font)`. It writes `<name> Pixel.asset`
  next to the font, so the font must be under `Assets/`.
- Some fonts require credit in a shipped game (Dogica, Alagard). See the package's
  `Third-Party Notices.txt`.

## Rules and common mistakes

- Don't put Bitbox UI outside a Pixel Canvas, and don't add a `CanvasScaler`: the Pixel Canvas sets the scale.
- Size text with `PixelText.FontScale` (1, 2, 3…). Never use TextMeshPro's font size or auto-size;
  `PixelText` overwrites them.
- Don't use SDF font assets. They won't be pixel-crisp. Use a baked `Pixel` asset.
- Don't set anchors or positions on boxes with `PixelDock` or `PixelFollow`, or on the canvas's Display
  and SafeArea. Those are driven. Change the component's settings instead.
- Show dialogs with `Open`, not `SetActive(true)`. **Hide On Start** hides them when play starts.
- While a dialog pauses the game (`Time.timeScale = 0`), use unscaled time
  (`WaitForSecondsRealtime`, `Time.unscaledDeltaTime`) in coroutines that must keep going.
- `TypeToOpen` ignores typing while any dialog is open.
- The EventSystem is only needed for `PixelCursorHover` in Pointer Events mode. Dialogs, text input and
  the default Rect Bounds hover read the Input System directly.
- Add cursors with *GameObject > UI > Bitbox UI > Pixel Cursors*: one `PixelCursors` per scene.
- Opening a Bitbox prefab on its own in Prefab Mode shows it on a plain Canvas, so it looks small and
  unsnapped. Edit it in a scene, on a Pixel Canvas.
- Samples import into `Assets/Samples/Bitbox UI/<version>/` from *Package Manager > Bitbox UI > Samples*:
  Dialog Demo, Dialog Styles, Text Input, Speech Follow, Scroll Box and Dropdown.
