# Bitbox UI

Documentation: https://bitbox-ui.mintlify.site/

Pixel-perfect UI for Unity's uGUI: crisp pixel fonts, integer-scaled canvases, pixel-art dialog
boxes, buttons, dropdowns, scrolling text, log boxes, an in-game console, rows and columns, and pixel
cursors.

## Requirements

- Unity 6 (developed on 6000.6)
- uGUI 2.0+ (includes TextMeshPro) and the Input System package; Package Manager installs both
- **TMP Essential Resources**: the bundled font assets use TextMeshPro's bitmap shader. If the
  project doesn't have an `Assets/TextMesh Pro` folder yet, import them with
  *Window > TextMeshPro > Import TMP Essential Resources*.
- *Player Settings > Active Input Handling* set to **Input System Package** or **Both**

## Installing

- **From the Unity Asset Store:** add Bitbox UI to your assets, then install it from
  *Package Manager > My Assets*.
- **From disk:** Package Manager > + > *Install package from disk…* and pick `package.json`, or
  add `"com.stefanwebb.bitbox-ui": "file:<path to this folder>"` to `Packages/manifest.json`.
- **From git:** Package Manager > + > *Install package from git URL…* and enter
  `https://github.com/stefanwebb/unity-bitbox-ui.git?path=/Packages/com.stefanwebb.bitbox-ui`.

## Getting started

- *GameObject > UI > Bitbox UI > Pixel Canvas* adds a pixel canvas (the Pixel Canvas prefab), plus an
  EventSystem if the scene has none. Or drag `Prefabs/Pixel Canvas.prefab` into the scene.
- *GameObject > UI > Bitbox UI > Pixel Box / Pixel Text / Pixel Text Box (Auto Height)* add elements.
- *GameObject > UI > Bitbox UI > Row / Column* add a centred `PixelStack` that lines up its children
  (buttons side by side, menus, toolbars); `PixelAnchor` keeps an element centred or at an edge.
- *GameObject > UI > Bitbox UI > Dialog / Notice / RPG Text Box* add a ready-made dialog (see Prefabs).
- *GameObject > UI > Bitbox UI > Button* adds a `PixelButton`: a clickable box with a centred label that
  sizes itself to the text, with hover, pressed, selected and disabled looks, keyboard and gamepad
  navigation, and `onClick` / `Clicked`. From code: `PixelButton.Create(parent, "Play", onClick)`.
- *GameObject > UI > Bitbox UI > Scroll Text Box* adds a scrollable text box with a pixel scrollbar;
  *Scroll View* adds an empty scroll view for your own content.
- *GameObject > UI > Bitbox UI > Log Box* adds a log of coloured, tagged messages (`PixelLog`).
- *GameObject > UI > Bitbox UI > Console* adds an in-game developer console (Backquote opens it); add
  commands with `PixelConsole.Register` or `[PixelCommand]`.
- *GameObject > UI > Bitbox UI > Dropdown* adds a dropdown box (`PixelDropdown`) whose list of options
  opens on top of other UI and scrolls when it's long.
- *GameObject > UI > Bitbox UI > Pixel Cursors* adds the pixel cursors (Arrow by default). Add
  **PixelCursorHover** to a UI element to change the cursor while the pointer is over it, e.g. Text on
  an input box. It checks the element's rect by default, so it works on a `PixelBox` with no EventSystem.
- To use your own pixel font: select a `.ttf`/`.otf` in the Project window. The top of the Inspector
  shows a **Bitbox UI Pixel Font** section with the detected pixel grid; press **Bake Pixel Font Asset**
  to create a crisp `<name> Pixel.asset` next to it (several fonts can be selected and baked at once).
  Press **Rebake** after changing the font: the asset is updated in place, so references keep working.
  *Assets > Create > Bitbox UI > Pixel Font Asset* does the same from the context menu.

All scripts are in the `BitboxUI` namespace (`BitboxUI.Editor` for Editor code).

## Using Claude Code

*Tools > Bitbox UI > Install Claude Code Skill* copies `Agents/SKILL.md` into the project's
`.claude/skills/bitbox-ui/`, so Claude Code knows how to set up and use Bitbox UI and avoids its
common mistakes. Run it again after updating the package.

## Pixel Canvas

All Bitbox UI lives under a **Pixel Canvas**, which simulates a low-resolution screen: one canvas unit
is one simulated pixel, scaled up by a whole number so pixels stay crisp.

- **Resolution** is the *safe area*: the smallest area that's always fully visible. The default,
  426×240, is 16:9, so on 16:9 screens it's exactly the screen (3× at 1280×720, 6× at 2560×1440,
  9× at 3840×2160; at 1920×1080, 4× with a 480×270 display). With the default **Expand** fit mode the
  canvas grows on the spare axis to fill other shapes, such as 16:10, 21:9 or phones. Keep important
  UI inside the SafeArea; dialogs dock to the Display (the whole screen).
- **One canvas setup for your whole game:** right-click `Prefabs/Pixel Canvas.prefab` and choose
  *Create > Prefab Variant*, set your resolution, fit mode and font on the variant, and use it in
  every scene. Changing the variant then changes every scene.
- **Don't use *Apply All* on a canvas instance.** UI you add under the canvas in a scene (dialogs,
  menus) shows up as added objects on the canvas instance; *Apply All* would copy one scene's UI
  into your canvas variant, and so into every scene. Apply only the canvas settings you mean to share.
- **EventSystem:** Unity's dispatcher for pointer and keyboard events on UI. A scene needs exactly
  one, so it isn't part of the canvas prefab. In Bitbox UI only `PixelButton`, `PixelDropdown` and `PixelCursorHover` in Pointer Events mode need it (dialogs
  and text input read the Input System directly). The Pixel Canvas menu item adds one when missing;
  if you drag the prefab in yourself and use buttons, dropdowns or hover cursors, add one with *GameObject > UI > Event System*.

## Prefabs

Ready-made modal dialogs in `Prefabs/`. Each one is a `PixelBox` with auto-height text, a grow-in
animation (`PixelBoxAnimator`), the modal behaviour (`PixelDialog`) and a `PixelDock` that snaps it
to the top, middle or bottom of the screen.

| Prefab | Look | Docked |
|---|---|---|
| **Dialog** | Plain box | Middle |
| **Notice** | Title bar ("Notice") and drop shadow; a variant of Dialog | Middle |
| **RPG Text Box** | Speaker title bar, cut corners, typewriter text, three to four lines; a variant of Dialog | Bottom |

- **Adding one:** use *GameObject > UI > Bitbox UI > Dialog / Notice / RPG Text Box*, which places it
  on the Pixel Canvas (and creates one if needed), or drag the prefab onto the canvas's **Display**
  object. Dialogs must be inside a Pixel Canvas: that's where their font, scale and pixel snapping
  come from.
- **Showing one:** `dialog.Open("Hello!")`. Set `dialog.Title = "Old Man"` first to change the title
  bar text, e.g. the speaker's name. **Hide On Start** (on by default) keeps the dialog visible in
  the Scene view while you edit and hides it when play starts.
- **Typewriter:** add `PixelTypewriter` to type the text out (the RPG Text Box has one). `Open` types a
  new message; `dialog.Append(more)` types just the added text, e.g. a streamed reply from a language
  model or speech-to-text. The box fits all text received so far and, at its Max Lines, scrolls to keep
  the line being typed in view. The first Enter or click finishes the typing; the next closes.
- **Following a character:** add `PixelFollow` to place the box above a point in the world, such as a
  speaker's head (`follow.Follow(speaker, offset)`). **Mode** picks which axes keep tracking: Pinned
  (default: stays where it appeared), Pin Y (sideways only, so a walking bob doesn't move the text),
  Pin X or Following.
  It moves in whole pixels without shimmer, stays on screen, can fit its width to the text, and takes
  over from `PixelDock` while it has a target.
- **Not pausing:** turn off **Suspend Game** on `PixelDialog` or `PixelTextInput` (or set
  `SuspendGame` from code, even while open) to keep the game running behind the box.
- **Moving one:** change **Position** (Top / Middle / Bottom), **Margin** and **Width** on its
  `PixelDock`. Width 0 spans the screen, less the margin on each side.
- **Look:** on the `PixelBox`, set border thickness and colour, fill colour, padding, **Corner Radius**
  (pixel-stepped rounded corners) or **Cut Corners**, drop shadow, and the title bar's text, colour,
  alignment and font. Set the body text's colour and font on its `PixelText` (Content > PixelText).
- **Restyling:** prefabs inside an installed package are read-only. Right-click one and choose
  *Create > Prefab Variant*, then change the variant's colours, font, padding and so on. Variants
  keep getting fixes from package updates.
- **Prefab Mode:** when you open a dialog prefab on its own, Unity shows it on a plain Canvas, not a
  Pixel Canvas, so it appears small and not pixel-snapped. Edit it in context (in a scene, on a
  Pixel Canvas), or set *Project Settings > Editor > Prefab Mode > UI Environment* to a scene that
  contains a Pixel Canvas.

## Samples

- **Dialog Demo**: modal dialogs snapped to the top, middle and bottom of the screen. Import it from
  *Package Manager > Bitbox UI > Samples*, open `Dialog Demo.unity` and press Play: 1, 2 or 3 opens a
  dialog, 4 opens all three in turn, 5 streams a reply into the bottom dialog, and Enter or a click closes it.
- **Dialog Styles**: five looks built as prefab variants of the Dialog prefab (Sierra-style black and
  white, fantasy parchment, green terminal, midnight gold, and LucasArts-style text with no box).
  Press 1 to 5 to open each one. Copy a variant to start your own style.
- **Text Input**: start typing and a centred input box opens with what you type. Enter prints it to
  the Console; Esc closes it. Built from `PixelTextInput` and `TypeToOpen`, with no code.
- **Speech Follow**: LucasArts-style speech that follows a walking character (`PixelFollow`). Click or
  press Enter for the next line; P cycles the follow modes (Pinned, Pin Y, Following, Pin X).
- **Buttons**: pixel buttons in several styles with hover, pressed and selected looks and a click
  counter. Use the mouse, or the arrow keys and Enter.
- **Dropdown**: a settings panel whose dropdowns restyle a preview box live (theme, corners, text
  size, margin), a 16-colour list that scrolls and a language list near the bottom of the screen that
  opens upward.
- **Scroll Box**: a quest journal with scrollbar arrows, a terminal that sticks to the bottom as lines
  arrive, and a message box. Wheel or drag the scrollbars; click a box for Up/Down, Page Up/Down and
  Home/End; Space posts a message.
- **Log Box**: a game event log with timestamps and a see-through combat log in the corner. 1 to 5 add
  each level, Shift+1 to 5 show or hide it, T cycles timestamps, U captures the Unity log.
- **Console**: an in-game console that commands bouncing slimes (`spawn`, `color`, `speed`,
  `timescale`, `kill all`...). Press ` (left of 1) to open it; Tab completes and Up/Down recalls history.
- **Layout**: rows and columns with `PixelStack` and `PixelAnchor`: three buttons centred on the
  screen, a menu column, a toolbar with Space Between and a column of rows. Keys 1 to 6 change the
  middle stack live (direction, justify, align, add, remove, fit to content).

## Fonts

Bundled pixel fonts, each with a ready-made crisp TextMeshPro asset (`* Pixel.asset`) in `Fonts/`:
m5x7 (the default), Pixel Operator, Dogica, Northrup, Atai, Ancient Computer and Alagard.

All can be used in commercial games. Some require credit: see
[Third-Party Notices](Third-Party%20Notices.txt) for each font's license and how to credit it.

## License

MIT (see [LICENSE.md](LICENSE.md)). The bundled fonts keep their own licenses: see
[Third-Party Notices](Third-Party%20Notices.txt).
