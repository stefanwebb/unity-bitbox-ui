# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/).

## [0.1.0] - 2026-12-05

### Added
- First release, extracted from the prototype-ui project.
- Pixel Canvas, Pixel Box, Pixel Text, auto-height text boxes, dialogs, modals, text input and type-to-open.
- Pixel font importer that bakes TTFs into crisp bitmap TextMeshPro font assets.
- Bake / Rebake button in the Inspector of font files, showing the detected pixel grid.
- Pixel cursors (Arrow, Hand, Text, Zoom) with integer scaling for Retina displays.
- Dialog prefabs: Dialog, plus Notice and RPG Text Box variants, with *GameObject > UI > Bitbox UI* menu items.
- Pixel Canvas prefab; the *Pixel Canvas* menu item places it. The canvas's layout-driven rects are
  marked as driven, so instances don't record them as overrides or dirty the scene on resize.
- PixelDock: snaps a box to the top, middle or bottom of the screen.
- PixelBox: Corner Radius for pixel-stepped rounded corners (the drop shadow follows the curve).
- PixelDialog: Hide On Start option and a Title property (e.g. for a speaker's name).
- Dialog Demo sample: dialogs snapped to the top, middle and bottom of the screen, built from the prefabs, including the canvas.
- Dialog Styles sample: four dialog looks made as prefab variants.
- Pixel Canvas default resolution is 426×240 (16:9).
- Bundled pixel fonts: m5x7, Pixel Operator, Dogica, Northrup, Atai, Ancient Computer, Alagard, with their licenses.
