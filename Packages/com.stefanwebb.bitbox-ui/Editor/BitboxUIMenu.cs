using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BitboxUI.Editor
{
    public static class BitboxUIMenu
    {
        [MenuItem("GameObject/UI/Bitbox UI/Pixel Canvas", false, 2000)]
        public static void CreateCanvasMenu(MenuCommand cmd)
        {
            var pc = CreateCanvas();
            Selection.activeGameObject = pc.gameObject;
        }

        [MenuItem("GameObject/UI/Bitbox UI/Pixel Box", false, 2001)]
        public static void CreateBoxMenu(MenuCommand cmd)
        {
            var (pc, parent) = ResolveParent(cmd);
            var box = pc.CreateBox(8, 8, 120, 40, 1, Color.white, new Color(0.1f, 0.1f, 0.2f, 1f), 2, parent);
            Undo.RegisterCreatedObjectUndo(box.gameObject, "Create Pixel Box");
            Selection.activeGameObject = box.gameObject;
        }

        [MenuItem("GameObject/UI/Bitbox UI/Pixel Text Box (Auto Height)", false, 2002)]
        public static void CreateAutoHeightBoxMenu(MenuCommand cmd)
        {
            var (pc, parent) = ResolveParent(cmd);
            // Top-anchored with a top pivot, so extra lines push the bottom edge down.
            var box = pc.CreateBox(BitboxUI.HAlign.Left, BitboxUI.VAlign.Top, 8, 8, 160, 0,
                                   1, Color.white, new Color(0.1f, 0.1f, 0.2f, 1f), 2, parent, "PixelTextBox");
            box.AddText("Type here. The box grows a line at a time as the text wraps.");
            box.FitHeightToText();
            Undo.RegisterCreatedObjectUndo(box.gameObject, "Create Pixel Text Box");
            Selection.activeGameObject = box.gameObject;
        }

        [MenuItem("GameObject/UI/Bitbox UI/Pixel Text", false, 2003)]
        public static void CreateTextMenu(MenuCommand cmd)
        {
            var (pc, parent) = ResolveParent(cmd);
            var text = pc.CreateText("Pixel text", 0, 0, 0, 0, Color.white, 1, TextAlignmentOptions.TopLeft, parent);
            Undo.RegisterCreatedObjectUndo(text.gameObject, "Create Pixel Text");
            Selection.activeGameObject = text.gameObject;
        }

        /// <summary>Add a PixelButton (built in code by <see cref="PixelButton.Create(RectTransform, string, UnityEngine.Events.UnityAction, string)"/>).</summary>
        [MenuItem("GameObject/UI/Bitbox UI/Button", false, 2040)]
        public static void CreateButtonMenu(MenuCommand cmd)
        {
            var (_, parent) = ResolveParent(cmd);
            var button = PixelButton.Create(parent, "Button", BitboxUI.HAlign.Left, BitboxUI.VAlign.Top, 8, 8);
            GameObjectUtility.EnsureUniqueNameForSibling(button.gameObject);
            Undo.RegisterCreatedObjectUndo(button.gameObject, "Create Pixel Button");
            // Buttons get their clicks and keys through the EventSystem.
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                Undo.RegisterCreatedObjectUndo(es, "Create EventSystem");
            }
            Selection.activeGameObject = button.gameObject;
        }

        // Dialog prefabs, looked up by GUID so they're found wherever the package is installed.
        const string DialogPrefabGuid = "f44a0a8bee4b24c6a924de889d1e00a7";        // Prefabs/Dialog.prefab
        const string NoticePrefabGuid = "25117054e75f14562918836439ee057e";        // Prefabs/Notice.prefab
        const string RpgTextBoxPrefabGuid = "6da55a6ac628740b1be60cfc15876f03";    // Prefabs/RPG Text Box.prefab

        [MenuItem("GameObject/UI/Bitbox UI/Dialog", false, 2020)]
        public static void CreateDialogMenu(MenuCommand cmd) => CreateFromPrefab(cmd, DialogPrefabGuid, "Dialog");

        [MenuItem("GameObject/UI/Bitbox UI/Notice", false, 2021)]
        public static void CreateNoticeMenu(MenuCommand cmd) => CreateFromPrefab(cmd, NoticePrefabGuid, "Notice");

        [MenuItem("GameObject/UI/Bitbox UI/RPG Text Box", false, 2022)]
        public static void CreateRpgTextBoxMenu(MenuCommand cmd) => CreateFromPrefab(cmd, RpgTextBoxPrefabGuid, "RPG Text Box");

        const string ScrollTextSample =
            "A scroll text box. Its text wraps to the box's width and scrolls when it's longer than the box: " +
            "use the mouse wheel over it, drag the scrollbar's thumb or click its track.\n\n" +
            "Set the text with PixelScrollText.Value, or add to it with Append and AppendLine. Turn on Stick To " +
            "Bottom on the Scroll View to follow new lines as they arrive, like a log.";

        /// <summary>
        /// Add a scroll text box (<see cref="PixelScrollText"/>: a PixelBox with a scrolling, word-wrapped
        /// PixelText and a scrollbar) to the selected box's Content or the canvas's SafeArea.
        /// </summary>
        [MenuItem("GameObject/UI/Bitbox UI/Scroll Text Box", false, 2050)]
        public static void CreateScrollTextBoxMenu(MenuCommand cmd)
        {
            var (pc, parent) = ResolveParent(cmd);
            var st = PixelScrollText.Create(pc, 8, 8, 160, 5, ScrollTextSample, parent);
            GameObjectUtility.EnsureUniqueNameForSibling(st.gameObject);
            Undo.RegisterCreatedObjectUndo(st.gameObject, "Create Scroll Text Box");
            Selection.activeGameObject = st.gameObject;
        }

        /// <summary>
        /// Add an empty <see cref="PixelScrollView"/> (with a scrollbar) for your own content: it fills the
        /// selected box's Content, or is 160×80 in the canvas's SafeArea.
        /// </summary>
        [MenuItem("GameObject/UI/Bitbox UI/Scroll View", false, 2051)]
        public static void CreateScrollViewMenu(MenuCommand cmd)
        {
            var (pc, parent) = ResolveParent(cmd);
            var view = PixelScrollView.Create(parent);
            if (parent == pc.SafeArea) PixelCanvas.SetRect((RectTransform)view.transform, 8, 8, 160, 80);
            GameObjectUtility.EnsureUniqueNameForSibling(view.gameObject);
            Undo.RegisterCreatedObjectUndo(view.gameObject, "Create Scroll View");
            Selection.activeGameObject = view.gameObject;
        }

        /// <summary>
        /// Add a log box (<see cref="PixelLog"/>: a scroll text box that sticks to the bottom, with coloured,
        /// prefixed entries) to the selected box's Content or the canvas's SafeArea. The entries shown in the
        /// Editor are a preview; the log starts empty in Play mode.
        /// </summary>
        [MenuItem("GameObject/UI/Bitbox UI/Log Box", false, 2070)]
        public static void CreateLogBoxMenu(MenuCommand cmd)
        {
            var (pc, parent) = ResolveParent(cmd);
            var log = PixelLog.Create(pc, 8, 8, 200, 6, parent);
            log.Info("Log box. New entries appear at the bottom.");
            log.Event("Picked up 3 coins");
            log.Warning("Low health");
            log.Error("Save failed: disk full");
            log.Debug("Preview entries; the log starts empty in Play mode.");
            GameObjectUtility.EnsureUniqueNameForSibling(log.gameObject);
            Undo.RegisterCreatedObjectUndo(log.gameObject, "Create Log Box");
            Selection.activeGameObject = log.gameObject;
        }

        /// <summary>
        /// Add a <see cref="PixelConsole"/>: a developer console docked to the top of the Pixel Canvas's Display
        /// (the whole screen), full width, 8 lines of output. It starts closed in Play mode; Backquote opens it.
        /// </summary>
        [MenuItem("GameObject/UI/Bitbox UI/Console", false, 2080)]
        public static void CreateConsoleMenu(MenuCommand cmd)
        {
            var (pc, _) = ResolveParent(cmd);
            var console = PixelConsole.Create(pc);
            GameObjectUtility.EnsureUniqueNameForSibling(console.gameObject);
            Undo.RegisterCreatedObjectUndo(console.gameObject, "Create Console");
            Selection.activeGameObject = console.gameObject;
        }

        /// <summary>
        /// Add a <see cref="PixelDropdown"/> with three sample options to the selected box's Content, or at the
        /// top left of the canvas's SafeArea. Its width fits the longest option.
        /// </summary>
        [MenuItem("GameObject/UI/Bitbox UI/Dropdown", false, 2090)]
        public static void CreateDropdownMenu(MenuCommand cmd)
        {
            var (pc, parent) = ResolveParent(cmd);
            var dd = PixelDropdown.Create(parent, new[] { "Option A", "Option B", "Option C" });
            dd.Place(BitboxUI.HAlign.Left, BitboxUI.VAlign.Top, parent == pc.SafeArea ? 8 : 0, parent == pc.SafeArea ? 8 : 0);
            GameObjectUtility.EnsureUniqueNameForSibling(dd.gameObject);
            Undo.RegisterCreatedObjectUndo(dd.gameObject, "Create Dropdown");
            Selection.activeGameObject = dd.gameObject;
        }

        const string CursorsPrefabGuid = "a3243fd5f865245c88eb32b78a02343c";        // Prefabs/Pixel Cursors.prefab

        /// <summary>
        /// Add the package's Pixel Cursors prefab (Arrow, Text, Hand and Zoom cursors, Arrow by default) to
        /// the scene, or select the existing PixelCursors if there is one: a scene should have just one.
        /// </summary>
        [MenuItem("GameObject/UI/Bitbox UI/Pixel Cursors", false, 2030)]
        public static void CreateCursorsMenu(MenuCommand cmd)
        {
            var existing = Object.FindAnyObjectByType<PixelCursors>();
            if (existing)
            {
                Debug.Log("[Bitbox UI] The scene already has a PixelCursors; selected it.", existing);
                Selection.activeGameObject = existing.gameObject;
                return;
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(CursorsPrefabGuid));
            if (!prefab)
            {
                Debug.LogError("[Bitbox UI] The Pixel Cursors prefab is missing; reinstall the Bitbox UI package.");
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(go, "Create Pixel Cursors");
            Selection.activeGameObject = go;
        }

        /// <summary>
        /// Add an empty row: a <see cref="PixelStack"/> that lines its children up side by side, fitted to
        /// them and centred by a <see cref="PixelAnchor"/>. Created under the selected object, or the
        /// canvas's SafeArea. Add children (e.g. boxes) to it.
        /// </summary>
        [MenuItem("GameObject/UI/Bitbox UI/Row", false, 2060)]
        public static void CreateRowMenu(MenuCommand cmd) => CreateStackMenu(cmd, StackDirection.Row);

        /// <summary>Add an empty column: like Row, but its children go one above the other.</summary>
        [MenuItem("GameObject/UI/Bitbox UI/Column", false, 2061)]
        public static void CreateColumnMenu(MenuCommand cmd) => CreateStackMenu(cmd, StackDirection.Column);

        static void CreateStackMenu(MenuCommand cmd, StackDirection direction)
        {
            var (_, parent) = ResolveParent(cmd);
            var stack = PixelStack.Create(parent, direction, BitboxUI.HAlign.Center, BitboxUI.VAlign.Middle);
            GameObjectUtility.EnsureUniqueNameForSibling(stack.gameObject);
            Undo.RegisterCreatedObjectUndo(stack.gameObject, "Create " + direction);
            Selection.activeGameObject = stack.gameObject;
        }

        /// <summary>
        /// Add an instance of one of the package's dialog prefabs to the Pixel Canvas's Display (the whole
        /// screen, so its PixelDock snaps to the real screen edges), creating a canvas if there isn't one.
        /// </summary>
        public static GameObject CreateFromPrefab(MenuCommand cmd, string prefabGuid, string label)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(prefabGuid));
            if (!prefab)
            {
                Debug.LogError($"[Bitbox UI] The {label} prefab is missing; reinstall the Bitbox UI package.");
                return null;
            }

            var (pc, _) = ResolveParent(cmd);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pc.Display);
            GameObjectUtility.EnsureUniqueNameForSibling(go);
            Undo.RegisterCreatedObjectUndo(go, "Create " + label);
            Selection.activeGameObject = go;
            return go;
        }

        const string CanvasPrefabGuid = "6677967319d7049128796e4fb9b2008b";        // Prefabs/Pixel Canvas.prefab

        /// <summary>
        /// Add a Pixel Canvas (an instance of the package's Pixel Canvas prefab) to the active scene, plus
        /// an EventSystem if the scene has none.
        /// </summary>
        public static PixelCanvas CreateCanvas()
        {
            PixelCanvas pc;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(CanvasPrefabGuid));
            if (prefab)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                GameObjectUtility.EnsureUniqueNameForSibling(go);
                pc = go.GetComponent<PixelCanvas>();
            }
            else
            {
                Debug.LogWarning("[Bitbox UI] The Pixel Canvas prefab is missing; creating a canvas without it.");
                var go = new GameObject("Pixel Canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                var canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.pixelPerfect = true;
                pc = go.AddComponent<PixelCanvas>();
            }

            if (!pc.Font)
            {
                var so = new SerializedObject(pc);
                so.FindProperty("font").objectReferenceValue = LoadOrBuildFont();
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // Only needed for pointer events on UI (e.g. PixelCursorHover); dialogs read the Input System directly.
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                Undo.RegisterCreatedObjectUndo(es, "Create EventSystem");
            }

            Undo.RegisterCreatedObjectUndo(pc.gameObject, "Create Pixel Canvas");
            return pc;
        }

        static TMP_FontAsset LoadOrBuildFont()
        {
            var font = PixelFontImporter.DefaultFont;
            if (!font)
            {
                PixelFontImporter.Rebuild();
                font = PixelFontImporter.DefaultFont;
            }
            return font;
        }

        static (PixelCanvas, RectTransform) ResolveParent(MenuCommand cmd)
        {
            var ctx = cmd.context as GameObject ?? Selection.activeGameObject;
            PixelCanvas pc = ctx ? ctx.GetComponentInParent<PixelCanvas>() : null;
            if (!pc) pc = Object.FindAnyObjectByType<PixelCanvas>();
            if (!pc) pc = CreateCanvas();

            RectTransform parent = pc.SafeArea;
            if (ctx && ctx.GetComponentInParent<PixelCanvas>() == pc && ctx.transform != pc.transform)
            {
                var box = ctx.GetComponent<PixelBox>();
                parent = box ? box.Content : (RectTransform)ctx.transform;
            }
            return (pc, parent);
        }
    }
}
