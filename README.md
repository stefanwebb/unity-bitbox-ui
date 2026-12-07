<h1><img src="https://raw.githubusercontent.com/stefanwebb/unity-bitbox-ui/main/docs/favicon.svg" alt="" width="40" height="40" align="top">&nbsp;Bitbox UI</h1>

<p>
  <a href="https://bitbox-ui.mintlify.site/"><img src="https://img.shields.io/badge/Docs-B7791F?style=for-the-badge" alt="Docs" height="36"></a>
  &nbsp;
  <a href="https://bitbox-ui.mintlify.site/quickstart"><img src="https://img.shields.io/badge/Quickstart-29365F?style=for-the-badge" alt="Quickstart" height="36"></a>
</p>

Crisp pixel-art dialogs, buttons, dropdowns, scrolling text, logs, consoles, fonts and cursors for Unity.

Drop in a ready-made dialog, call `Open("Hello!")`, and get a box that snaps to the screen edge, grows
in, pauses the game and closes on Enter or a click. Every edge and glyph lands on a whole pixel at any
screen size. Built on uGUI and TextMeshPro for Unity 6.

## Demo

A 51-second tour: dialogs docked to the top, middle and bottom of the screen, five styles made with
no art, a reply streamed in from a language model, speech that follows a walking character, LucasArts
style, text input and the documentation. Every frame is drawn by the package itself.

<a href="https://bitbox-ui.mintlify.site/"><img src="docs/images/showcase.gif" alt="Bitbox UI tour: a title card, docked dialogs, five dialog styles, a streamed typewriter reply, speech above a walking character and a text input box" width="100%"></a>

**[▶ Watch the video](https://github.com/stefanwebb/unity-bitbox-ui/blob/main/docs/videos/bitbox-ui.mp4)**

Try the samples yourself:

```bash
git clone https://github.com/stefanwebb/unity-bitbox-ui
```

Open the folder in Unity 6, open `Assets/Samples/Bitbox UI/1.0.0/Dialog Demo/Dialog Demo.unity` and
press Play. The other samples are next to it: Dialog Styles, Text Input, Speech Follow, Buttons, Dropdown,
Scroll Box, Log Box, Console and Layout.

## Use it

Install from the Unity Asset Store (*Package Manager > My Assets*), or in *Package Manager* click **+**,
choose **Install package from git URL…** and enter:

```text
https://github.com/stefanwebb/unity-bitbox-ui.git?path=/Packages/com.stefanwebb.bitbox-ui
```

Add a dialog with *GameObject > UI > Bitbox UI > RPG Text Box*, then open it from code:

```csharp
dialog.Title = "Ferryman";
dialog.Open("The bridge is out. You'll have to find another way across.");
```

The [documentation](https://bitbox-ui.mintlify.site/) has the rest: the
[quickstart](https://bitbox-ui.mintlify.site/quickstart), [dialogs](https://bitbox-ui.mintlify.site/dialogs)
(typewriter and streamed text, docking, following a character, styling and text input),
[buttons](https://bitbox-ui.mintlify.site/buttons), [dropdowns](https://bitbox-ui.mintlify.site/dropdown),
[scrolling](https://bitbox-ui.mintlify.site/scrolling), the [log box](https://bitbox-ui.mintlify.site/log-box),
the [console](https://bitbox-ui.mintlify.site/console), [layout](https://bitbox-ui.mintlify.site/layout)
(rows, columns and centring), the
[Pixel Canvas](https://bitbox-ui.mintlify.site/pixel-canvas), [fonts](https://bitbox-ui.mintlify.site/fonts),
[cursors](https://bitbox-ui.mintlify.site/cursors) and the
[Claude Code skill](https://bitbox-ui.mintlify.site/quickstart#using-claude-code).

MIT licensed. The bundled fonts keep their own licenses: see the
[Third-Party Notices](Packages/com.stefanwebb.bitbox-ui/Third-Party%20Notices.txt).
