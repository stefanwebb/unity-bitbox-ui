# Bitbox UI

![Bitbox UI dialogs in three styles](docs/images/hero.png)

Crisp pixel-art dialogs, fonts and cursors for Unity 6 (uGUI + TextMeshPro).

- **Dialogs:** Dialog, Notice and RPG Text Box prefabs that dock to the top, middle or bottom of the
  screen, grow in, pause the game and close on Enter or a click.
- **Styling:** colours, border thickness, rounded or cut corners, drop shadows, title bars and fonts.
- **Pixel Canvas:** a low-resolution virtual screen (426×240 by default), integer-scaled and pixel-snapped.
- **Fonts:** seven bundled pixel fonts as crisp TextMeshPro assets, plus one-click baking for your own.
- **Cursors:** pixel-art cursors drawn at the canvas's pixel size.

## Install

In Unity, open *Window > Package Manager*, click **+**, choose **Install package from git URL…** and enter:

```text
https://github.com/stefanwebb/unity-bitbox-ui.git?path=/Packages/com.stefanwebb.bitbox-ui
```

Then follow the [quickstart](docs/quickstart.mdx). Using Claude Code? Choose
*Tools > Bitbox UI > Install Claude Code Skill* so it knows how to use the package.

## Repository layout

| Path | What it is |
|---|---|
| `Packages/com.stefanwebb.bitbox-ui/` | The package. See its [README](Packages/com.stefanwebb.bitbox-ui/README.md) and [Third Party Notices](Packages/com.stefanwebb.bitbox-ui/Third%20Party%20Notices.md) for font licenses. |
| `Assets/Samples/` | Working copies of the package samples. After editing one, copy it to the package's `Samples~` folder (with its `.meta` files). |
| `docs/` | The [Mintlify](https://mintlify.com) documentation site. |
| Everything else | The Unity 6 project used to develop the package. |
