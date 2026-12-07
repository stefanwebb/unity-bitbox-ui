using BitboxUI.Editor;
using BitboxUI.Samples;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BitboxUI.Dev
{
    /// <summary>
    /// Builds the Scroll Box sample scene from scratch: three scroll text boxes (quest journal, terminal log,
    /// messages) on a Pixel Canvas, the controls text, Pixel Cursors and the <see cref="ScrollBoxDemo"/>
    /// driver. Overwrites the scene on every run. Run with <c>BitboxUI.Dev.BuildScrollBoxDemo.Run()</c>.
    /// </summary>
    public static class BuildScrollBoxDemo
    {
        const string Folder = "Assets/Samples/Bitbox UI/1.0.0/Scroll Box";
        const string ScenePath = Folder + "/Scroll Box.unity";
        const string CursorsPrefabGuid = "a3243fd5f865245c88eb32b78a02343c";   // Prefabs/Pixel Cursors.prefab
        const string Fonts = "Packages/com.stefanwebb.bitbox-ui/Fonts/";

        const int Top = 8, Bottom = 200;   // boxes fill this band of the 240px-tall SafeArea; controls go below

        const string JournalText =
            "Day 1. The ferryman would not take coin, only a story, so I told him about the bridge that " +
            "sings when the wind is from the north. He laughed and rowed me across anyway.\n\n" +
            "Day 2. Reached Hollowmere at dusk. The innkeeper says the old lighthouse has been dark for " +
            "nine winters, yet fishermen still see a lamp moving in its top window on moonless nights. " +
            "Nobody goes up there. Nobody will say why.\n\n" +
            "Day 3. Bought rope, a lantern and three days of bread. The smith sold me a key she found in a " +
            "herring's belly. It is cold to the touch and hums faintly near the sea.\n\n" +
            "Day 4. The lighthouse door is locked, but the key fits. Inside, the stairs go down, not up. " +
            "I counted two hundred steps before the lantern began to flicker.\n\n" +
            "Day 5. At the bottom: a dry room under the sea, shelves of maps, and a desk with a journal " +
            "exactly like this one. The last entry is in my handwriting. It is dated tomorrow.\n\n" +
            "QUEST: Find out who keeps the lamp burning.\n" +
            "- Ask the ferryman about the singing bridge\n" +
            "- Read the journal on the desk\n" +
            "- Do NOT go down the stairs at night";

        const string TerminalText =
            "BOOT bitbox os 1.0\n" +
            "MEM  640K ok\n" +
            "DISK 2 drives found\n" +
            "NET  link up\n" +
            "READY.";

        const string MessagesText = "<color=#8890B0>Press Space for the next message.</color>";

        const string ControlsText =
            "Wheel: scroll. Drag a thumb or click a track. Space: post a message.\n" +
            "Click a box, then Up/Down, PgUp/PgDn, Home/End.";

        public static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(12, 14, 24, 255);
            }

            PixelCanvas pc = BitboxUIMenu.CreateCanvas();
            var cursors = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(CursorsPrefabGuid));
            if (cursors) PrefabUtility.InstantiatePrefab(cursors);
            else Debug.LogWarning("[Bitbox UI] Pixel Cursors prefab not found; the demo will use the OS cursor.");

            var alagard = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts + "alagard/alagard Pixel.asset");
            var code = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts + "ancient_computer/AncientComputerCode Pixel.asset");

            PixelScrollText journal = BuildJournal(pc, alagard);
            PixelScrollText terminal = BuildTerminal(pc, code);
            int messagesY = Top + Mathf.RoundToInt(terminal.Box.rectTransform.rect.height) + 6;
            PixelScrollText messages = BuildMessages(pc, messagesY);

            var controls = pc.CreateText(ControlsText, 8, Bottom + 6, 410, 0, new Color32(150, 156, 180, 255),
                                         name: "Controls");
            controls.Text.textWrappingMode = TextWrappingModes.Normal;

            // Demo driver.
            var demoGo = new GameObject("Scroll Box Demo");
            var demo = demoGo.AddComponent<ScrollBoxDemo>();
            var so = new SerializedObject(demo);
            so.FindProperty("terminal").objectReferenceValue = terminal;
            so.FindProperty("messages").objectReferenceValue = messages;
            var highlights = so.FindProperty("highlights");
            highlights.arraySize = 3;
            SetHighlight(highlights.GetArrayElementAtIndex(0), journal, new Color32(176, 58, 30, 255));
            SetHighlight(highlights.GetArrayElementAtIndex(1), terminal, new Color32(210, 255, 220, 255));
            SetHighlight(highlights.GetArrayElementAtIndex(2), messages, new Color32(255, 248, 220, 255));
            so.ApplyModifiedPropertiesWithoutUndo();

            foreach (var st in new[] { journal, terminal, messages })
            {
                st.Fit(true);
                st.View.ContentChanged();
            }
            foreach (var tmp in Object.FindObjectsByType<TextMeshProUGUI>())
                tmp.ForceMeshUpdate();

            EditorSceneManager.MarkSceneDirty(scene);
            if (EditorSceneManager.SaveScene(scene, ScenePath))
                Debug.Log($"[Bitbox UI] Built {ScenePath}");
            else
                Debug.LogError($"[Bitbox UI] Couldn't save {ScenePath}");
        }

        /// <summary>Parchment page with a title bar, a long text, arrow buttons and line-by-line scrolling.</summary>
        static PixelScrollText BuildJournal(PixelCanvas pc, TMP_FontAsset titleFont)
        {
            var ink = new Color32(92, 58, 30, 255);
            var parchment = new Color32(232, 214, 170, 255);
            var box = pc.CreateBox(8, Top, 200, 100, 2, ink, parchment, 3, name: "Quest Journal");
            box.CutCorners = true;
            box.SetShadow(2, 2, new Color(0f, 0f, 0f, 0.5f));
            box.SetTitleBar("Quest Journal", TitleAlign.Left, parchment, 0, 1, titleFont);

            var st = PixelScrollText.AddTo(box, JournalText, new Color32(64, 40, 20, 255));
            var view = st.View;
            view.SnapToStep = true;                        // whole lines, never half a line at the top
            view.ScrollbarVisibility = ScrollbarMode.Always;
            view.FocusOnClick = true;

            var bar = view.Scrollbar;
            bar.Width = 7;
            bar.ArrowButtons = true;
            bar.TrackColor = new Color32(92, 58, 30, 50);
            bar.ButtonColor = new Color32(92, 58, 30, 50);
            bar.ThumbColor = ink;
            bar.ArrowColor = ink;
            bar.HoverColor = new Color32(176, 58, 30, 255);

            FitLines(st, Bottom - Top);
            return st;
        }

        /// <summary>Narrow green-on-black log that sticks to the bottom; its thin bar hides when not needed.</summary>
        static PixelScrollText BuildTerminal(PixelCanvas pc, TMP_FontAsset font)
        {
            var green = new Color32(90, 230, 120, 255);
            var black = new Color32(6, 14, 8, 255);
            var box = pc.CreateBox(216, Top, 202, 60, 1, green, black, 2, name: "Terminal");
            box.SetTitleBar("tty0  system log", TitleAlign.Left, black, 0, 1, font);

            var st = PixelScrollText.AddTo(box, TerminalText, green);
            if (font) st.Text.FontOverride = font;
            var view = st.View;
            view.StickToBottom = true;                     // follows new lines until you scroll up
            view.ScrollbarVisibility = ScrollbarMode.AutoHideAndExpand;
            view.FocusOnClick = true;

            var bar = view.Scrollbar;
            bar.Width = 3;
            bar.ThumbInset = 0;
            bar.MinThumbLength = 4;
            bar.TrackColor = new Color32(90, 230, 120, 40);
            bar.ThumbColor = green;
            bar.HoverColor = new Color32(210, 255, 220, 255);

            FitLines(st, 92);
            return st;
        }

        /// <summary>Rounded midnight box that sticks to the bottom; Space adds messages.</summary>
        static PixelScrollText BuildMessages(PixelCanvas pc, int y)
        {
            var gold = new Color32(230, 180, 80, 255);
            var navy = new Color32(20, 24, 46, 255);
            var box = pc.CreateBox(216, y, 202, 60, 1, gold, navy, 3, name: "Messages");
            box.CornerRadius = 3;
            box.SetTitleBar("Messages", TitleAlign.Center, navy);

            var st = PixelScrollText.AddTo(box, MessagesText, new Color32(235, 235, 245, 255));
            st.ScrollbarInPadding = false;                 // keep the bar clear of the rounded corners
            var view = st.View;
            view.StickToBottom = true;
            view.FocusOnClick = true;

            var bar = view.Scrollbar;
            bar.ArrowButtons = true;
            bar.TrackColor = new Color32(230, 180, 80, 40);
            bar.ButtonColor = new Color32(230, 180, 80, 40);
            bar.ThumbColor = gold;
            bar.ArrowColor = gold;
            bar.HoverColor = new Color32(255, 236, 170, 255);

            FitLines(st, Bottom - y);
            return st;
        }

        /// <summary>Make the box as many whole lines tall as fit in <paramref name="maxHeight"/>.</summary>
        static void FitLines(PixelScrollText st, int maxHeight)
        {
            var box = st.Box;
            int lines = Mathf.Max(1, (maxHeight - box.InsetTop - box.InsetBottom) / st.LineHeight);
            st.SetVisibleLines(lines);
        }

        static void SetHighlight(SerializedProperty element, PixelScrollText box, Color focusBorder)
        {
            element.FindPropertyRelative("box").objectReferenceValue = box;
            element.FindPropertyRelative("focusBorder").colorValue = focusBorder;
        }
    }
}
