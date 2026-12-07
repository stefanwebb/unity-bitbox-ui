# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/).

## [1.1.0] - 2026-12-06

### Added
- PixelButton: a clickable button drawn as a PixelBox with a centred PixelText label. It's a uGUI
  Selectable, so it works with the mouse, arrow keys and Enter, and gamepads through the EventSystem.
  Normal, Highlighted, Pressed, Selected and Disabled each have border, fill and label colours
  (`SetColors` derives them all from one look); pressed buttons move down a pixel onto their shadow
  (Press Offset). Fits its width and height to the label on whole pixels, shows the Hand cursor on
  hover, and ignores input while a dialog or other modal UI it isn't part of is open. Fires `onClick`
  and `Clicked`. *GameObject > UI > Bitbox UI > Button*, `PixelButton.Create`, and a Buttons sample.
- `PixelBox.DrawOffset` shifts what's drawn without moving the rect (the shadow stays put), and
  `PixelModal.InputBlockedFor(transform)` tells UI whether it's blocked by modal UI it isn't inside.
- `PixelColorSet`, `PixelControlState` and `PixelColors`: the state colours and colour helpers shared
  by `PixelButton` and `PixelDropdown` (`NormalColors`... and `CurrentState` use them), so your own
  controls can derive hover, pressed, selected and disabled looks the same way.
- Rows and columns: `PixelStack` lines up its children side by side or one above the other on whole
  pixels, with spacing, padding, justify (Start, Center, End, Space Between), align (Start, Center,
  End, Stretch), Fit To Content and Same Width / Same Height. It re-lays out when children change, in
  the Editor too, frames its children when it's on a `PixelBox`, and nests. `PixelAnchor` keeps an
  element at an aligned position in its parent (e.g. centred on the screen) without half pixels.
  *GameObject > UI > Bitbox UI > Row / Column* menu items and a Layout sample.
- Scrolling: `PixelScrollView` (a vertical scroll container that moves its content by whole pixels,
  with mouse wheel and trackpad, keyboard, Snap To Step and Stick To Bottom for logs), `PixelScrollbar`
  (a pixel-drawn track, thumb and optional arrow buttons) and `PixelScrollText` (a scrollable,
  word-wrapped text box with `Append` and `AppendLine`). New menu items *GameObject > UI > Bitbox UI >
  Scroll Text Box* and *Scroll View*, a Scroll Box sample, and a Scrolling docs page.
- Log box: `PixelLog` turns a box into a scrolling log of Debug, Info, Event, Warning and Error
  entries, each with its own colour and tag, optional timestamps, collapsed repeats, a level filter and
  a Max Entries limit that doesn't move what the player is reading. `PixelLog.Main` for writing from
  anywhere, and Capture Unity Log to mirror the Unity Console. New menu item *GameObject > UI > Bitbox
  UI > Log Box*, a Log Box sample, and a Log Box docs page.
- Console: `PixelConsole`, an in-game developer console docked to the top of the screen. Backquote
  opens it; Enter runs a command, with Up/Down history, Tab completion, line editing and scrolling
  output. Commands are registered globally with `PixelConsole.Register` or `[PixelCommand]` on static
  methods (arguments converted to int, float, bool, enum and string parameters, with usage errors), plus
  built-in `help`, `clear` and `echo`. Coloured `Print`, `PrintWarning` and `PrintError`, and an option to
  mirror Unity's log. New menu item *GameObject > UI > Bitbox UI > Console*, a Console sample and a
  Console docs page. `PixelBoxAnimator.DeactivateWhenHidden` and `PixelModal.OpenCount` are now public.
- Dropdown: `PixelDropdown`, a Selectable box showing the current choice that opens a list of options
  (below, or above when there isn't room), drawn on top of other UI. Mouse, keyboard (arrows, Home/End,
  type a letter to jump) and gamepad; long lists scroll in a `PixelScrollView`; a click outside closes
  it and doesn't reach the UI underneath; registers with `PixelModal` while open without pausing.
  `Options`, `Value`, `SelectedText`, `onValueChanged`, a placeholder, per-state colours and
  `SetColors`. Also `PixelIcon`, a small pixel-drawn arrow or check mark. New menu item *GameObject >
  UI > Bitbox UI > Dropdown*, a Dropdown sample, and a Dropdown docs page.

### Changed
- `PixelModal.IsInOpenModal` now also counts UI under a GameObject passed to `PixelModal.Begin` (it
  only recognised Components before), matching `InputBlockedFor`.
- `TypeToOpen` ignores the character of a `PixelConsole`'s toggle key, so opening the console doesn't
  also open a text input.

## [1.0.3] - 2026-12-06

### Fixed
- The Notice prefab and the Dialog Styles sample's Sierra, Fantasy, Terminal and LucasArts variants
  now store their one-line height too, finishing 1.0.2's fix: every dialog prefab matches its text in
  the Scene view as soon as it's added, instead of showing an extra line until it refits.

## [1.0.2] - 2026-12-05

### Fixed
- The Dialog prefab and the Dialog Styles sample's Midnight variant now store the one-line height that
  1.0.1's Min Lines change gives them, so a newly added dialog matches its text in the Scene view
  straight away instead of showing an extra line until it refits.

## [1.0.1] - 2026-12-05

### Fixed
- Dialogs no longer show an empty line under short messages. The Dialog prefab's Min Lines is now 1
  (it was 2), so it and everything built on it (the Notice prefab and the Dialog Styles sample's
  variants) fit one-line messages exactly. The RPG Text Box keeps its 3-line minimum, like a classic
  RPG text box. Scenes that override Min Lines on these prefabs keep their own value.

## [1.0.0] - 2026-12-05

### Added
- First release.
- Pixel Canvas, Pixel Box, Pixel Text, auto-height text boxes, dialogs, modals, text input and type-to-open.
- Pixel font importer that bakes TTFs into crisp bitmap TextMeshPro font assets. The bundled m5x7 always bakes with hand-tuned metrics.
- Bake / Rebake button in the Inspector of font files, showing the detected pixel grid.
- Pixel cursors (Arrow, Hand, Text, Zoom) with integer scaling for Retina displays, a Pixel Cursors prefab and menu item, and PixelCursorHover with Rect Bounds detection (no EventSystem needed). All samples use the pixel cursors.
- Dialog prefabs: Dialog, plus Notice and RPG Text Box variants, with *GameObject > UI > Bitbox UI* menu items.
- Pixel Canvas prefab; the *Pixel Canvas* menu item places it. The canvas's layout-driven rects are
  marked as driven, so instances don't record them as overrides or dirty the scene on resize.
- PixelDock: snaps a box to the top, middle or bottom of the screen.
- PixelFollow: keeps a box above a point in the world, such as a speaking character, with fit-to-text width. Mode: Pinned (default), Pin Y, Pin X or Following.
- Claude Code skill (Agents/SKILL.md) and *Tools > Bitbox UI > Install Claude Code Skill*.
- PixelBox: Corner Radius for pixel-stepped rounded corners (the drop shadow follows the curve).
- PixelDialog: Hide On Start option, a Title property (e.g. for a speaker's name) and Append.
- SuspendGame property on PixelDialog and PixelTextInput, changeable while open (PixelModal.SetSuspending).
- PixelTypewriter: types dialog text out, including text appended while streaming; the RPG Text Box uses it.
- Dialog Demo sample: dialogs snapped to the top, middle and bottom of the screen, built from the prefabs, including the canvas.
- Dialog Styles sample: five dialog looks made as prefab variants, including LucasArts-style text with no box.
- Speech Follow sample: LucasArts-style text following a walking character.
- Text Input sample: type to open an input box; Enter prints to the Console, Esc closes.
- Pixel Canvas default resolution is 426×240 (16:9).
- Bundled pixel fonts: m5x7, Pixel Operator, Dogica, Northrup, Atai, Ancient Computer, Alagard, with their licenses.
