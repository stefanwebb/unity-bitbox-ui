# Asset Store

Everything needed to publish Bitbox UI on the Unity Asset Store as a **hybrid (UPM) package**: buyers
install it through Package Manager (*My Assets*), and it keeps its package layout, samples and
package-relative features.

| File | What it is |
|---|---|
| `icon_160x160.png`, `card_420x280.png`, `cover_1950x1300.png` | Key images, built by `source/build_key_images.py` |
| `thumbnail_1920x1080.png` | Video thumbnail: the announcement video's first frame |
| `bitbox-ui-<version>.unitypackage` | The upload, built by `source/ast_export.cs` (not in git) |
| `source/ast_list.cs` | Signs in and lists your Asset Store packages and drafts |
| `source/ast_validate.cs` | Runs the Asset Store validator on the package |
| `source/ast_export.cs` | Exports the package with the Asset Store Tools exporter |
| `source/ast_upload.cs` | Uploads the export to the "Bitbox UI" draft (does not submit for review) |

The `.cs` scripts drive the Asset Store Tools (`com.unity.asset-store-tools`, installed locally and
not committed) in the open Editor with the Unity CLI. Each reads the version from `package.json`.

## Publishing a version

1. Update `version` in `Packages/com.stefanwebb.bitbox-ui/package.json` and the CHANGELOG (the release
   skills in `.claude/skills/` do this), and copy the samples from `Assets/Samples/Bitbox UI/<folder>/`
   to the package's `Samples~` with their `.meta` files.
2. Key images (only when the art changes):
   `python3 AssetStore/source/build_key_images.py Packages/com.stefanwebb.bitbox-ui AssetStore`
3. Validate: `unity command script eval -- --code "$(cat AssetStore/source/ast_validate.cs)"`.
   Expected warnings: TextMeshPro's bitmap shader isn't SRP Batcher compatible, static fields
   (`PixelModal` resets them on entering Play mode), and non-power-of-2 pixel-art textures.
4. Export: `unity command script eval -- --code "$(cat AssetStore/source/ast_export.cs)"`
5. On the [Publisher Portal](https://publisher.unity.com), create a draft named **Bitbox UI** (or a new
   version of it), set it as a hybrid package, and fill in the listing below.
6. Upload: `unity command script eval -- --code "$(cat AssetStore/source/ast_upload.cs)"`, then
   submit the draft for review on the Publisher Portal.

## Announcement video

Recorded from the dev-only Showcase scene (`Assets/Showcase/`): in Play mode, call
`ShowcaseRecorder.StartRecording(System.IO.Path.GetFullPath("Recordings/bitbox-ui-announcement"))`, wait for
`ShowcaseDirector.Finished`, then call `ShowcaseRecorder.StopRecording()`. The video opens on a fully drawn
thumbnail (real dialogs, title and speech), so LinkedIn and X preview it. Export that frame as the thumbnail:

```bash
ffmpeg -y -i Recordings/bitbox-ui-announcement.mp4 -frames:v 1 -pix_fmt rgb24 AssetStore/thumbnail_1920x1080.png
```

The Asset Store's main video must be a YouTube or Vimeo link: upload the MP4 there, with
`thumbnail_1920x1080.png` as its custom thumbnail.

## Listing

- **Name:** Bitbox UI
- **Category:** Tools / GUI
- **Price:** set on the Publisher Portal
- **Short description:** Crisp pixel-art dialogs, fonts and cursors for uGUI and TextMeshPro.
- **Keywords:** pixel art, pixel perfect, retro, dialog, text box, RPG, typewriter, pixel font, cursor, UI

**Description:**

Bitbox UI is pixel-perfect UI for retro games. Drop in a ready-made dialog, call `Open("Hello!")`,
and get a crisp box that snaps to the screen edge, grows in, pauses the game and closes on Enter or a
click. Every edge and glyph lands on a whole pixel at any screen size.

- Dialog, Notice and RPG Text Box prefabs that dock to the top, middle or bottom of the screen
- Typewriter text, including text streamed from a language model or speech-to-text
- Speech that follows characters, LucasArts style, with fit-to-text width
- Styling with no art: colours, borders, rounded or cut corners, drop shadows, title bars and fonts
- A Pixel Canvas that scales by whole numbers and keeps a guaranteed safe area
- Seven bundled pixel fonts and one-click baking for your own
- Pixel-art cursors at the canvas's pixel size, with hover cursors
- Text input, and a Claude Code skill that teaches the agent the API
- Four samples: docking and streaming, five dialog styles, text input, and speech following

Requires Unity 6, uGUI (TextMeshPro) and the Input System. Full source included (MIT).
