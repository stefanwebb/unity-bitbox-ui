# Bitbox UI

Pixel-perfect UI for Unity's uGUI: crisp pixel fonts, integer-scaled canvases, pixel-art dialog
boxes and pixel cursors.

## Requirements

- Unity 6 (developed on 6000.6)
- uGUI 2.0+ (includes TextMeshPro) and the Input System package; Package Manager installs both
- **TMP Essential Resources**: the bundled font assets use TextMeshPro's bitmap shader. If the
  project doesn't have an `Assets/TextMesh Pro` folder yet, import them with
  *Window > TextMeshPro > Import TMP Essential Resources*.
- *Player Settings > Active Input Handling* set to **Input System Package** or **Both**

## Installing

- **From disk:** Package Manager > + > *Install package from disk…* and pick `package.json`, or
  add `"com.stefanwebb.bitbox-ui": "file:<path to this folder>"` to `Packages/manifest.json`.
- **From git:** Package Manager > + > *Install package from git URL…* and enter
  `https://github.com/stefanwebb/unity-bitbox-ui.git?path=/Packages/com.stefanwebb.bitbox-ui`.

## Getting started

- *GameObject > UI > Bitbox UI > Pixel Canvas* adds a pixel canvas (the Pixel Canvas prefab), plus an
  EventSystem if the scene has none. Or drag `Prefabs/Pixel Canvas.prefab` into the scene.
- *GameObject > UI > Bitbox UI > Pixel Box / Pixel Text / Pixel Text Box (Auto Height)* add elements.
- *GameObject > UI > Bitbox UI > Dialog / Notice / RPG Text Box* add a ready-made dialog (see Prefabs).
- Add **PixelCursors** to a scene object to use the pixel cursors; add **PixelCursorHover** to a UI
  element to change the cursor while the pointer is over it.
- To use your own pixel font: select a `.ttf`/`.otf` in the Project window. The top of the Inspector
  shows a **Bitbox UI Pixel Font** section with the detected pixel grid; press **Bake Pixel Font Asset**
  to create a crisp `<name> Pixel.asset` next to it (several fonts can be selected and baked at once).
  Press **Rebake** after changing the font: the asset is updated in place, so references keep working.
  *Assets > Create > Bitbox UI > Pixel Font Asset* does the same from the context menu.

All scripts are in the `BitboxUI` namespace (`BitboxUI.Editor` for Editor code).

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
  one, so it isn't part of the canvas prefab. In Bitbox UI only `PixelCursorHover` needs it (dialogs
  and text input read the Input System directly). The Pixel Canvas menu item adds one when missing;
  if you drag the prefab in yourself and use hover cursors, add one with *GameObject > UI > Event System*.

## Prefabs

Ready-made modal dialogs in `Prefabs/`. Each one is a `PixelBox` with auto-height text, a grow-in
animation (`PixelBoxAnimator`), the modal behaviour (`PixelDialog`) and a `PixelDock` that snaps it
to the top, middle or bottom of the screen.

| Prefab | Look | Docked |
|---|---|---|
| **Dialog** | Plain box | Middle |
| **Notice** | Title bar ("Notice") and drop shadow; a variant of Dialog | Middle |
| **RPG Text Box** | Speaker title bar, cut corners, at least three lines; a variant of Dialog | Bottom |

- **Adding one:** use *GameObject > UI > Bitbox UI > Dialog / Notice / RPG Text Box*, which places it
  on the Pixel Canvas (and creates one if needed), or drag the prefab onto the canvas's **Display**
  object. Dialogs must be inside a Pixel Canvas: that's where their font, scale and pixel snapping
  come from.
- **Showing one:** `dialog.Open("Hello!")`. Set `dialog.Title = "Old Man"` first to change the title
  bar text, e.g. the speaker's name. **Hide On Start** (on by default) keeps the dialog visible in
  the Scene view while you edit and hides it when play starts.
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
  dialog, 4 opens all three in turn, and Enter or a click closes it.
- **Dialog Styles**: four looks built as prefab variants of the Dialog prefab (Sierra-style black and
  white, fantasy parchment, green terminal, midnight gold). Press 1 to 4 to open each one. Copy a
  variant to start your own style.

## Fonts

Bundled pixel fonts, each with a ready-made crisp TextMeshPro asset (`* Pixel.asset`) in `Fonts/`:
m5x7 (the default), Pixel Operator, Dogica, Northrup, Atai, Ancient Computer and Alagard.

All can be used in commercial games. Some require credit: see
[Third Party Notices](Third%20Party%20Notices.md) for each font's license and how to credit it.
