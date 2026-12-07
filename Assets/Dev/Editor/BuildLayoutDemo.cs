using BitboxUI.Editor;
using BitboxUI.Samples;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BitboxUI.Dev
{
    /// <summary>
    /// Builds the Layout sample scene from scratch: a Pixel Canvas (+EventSystem), Pixel Cursors, the
    /// controls and a status line, and four stacks: a live framed row of three buttons in the middle
    /// (changed by keys, wired to <see cref="LayoutDemo"/>), a menu column on the left whose buttons
    /// stretch to the widest, a column of rows on the right, and a toolbar along the bottom with Space
    /// Between. Overwrites the scene on every run. Run with <c>BitboxUI.Dev.BuildLayoutDemo.Run()</c>.
    /// </summary>
    public static class BuildLayoutDemo
    {
        const string Folder = "Assets/Samples/Bitbox UI/1.0.0/Layout";
        const string ScenePath = Folder + "/Layout.unity";

        static readonly Color32 Gold = new Color32(242, 179, 61, 255);
        static readonly Color32 Cream = new Color32(255, 236, 170, 255);
        static readonly Color32 Dim = new Color32(120, 128, 170, 255);
        static readonly Color32 PanelFill = new Color32(22, 26, 50, 255);
        static readonly Color32 Teal = new Color32(110, 206, 170, 255);

        public static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var cam = Camera.main;
            if (cam)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(10, 12, 22, 255);
            }

            PixelCanvas pc = BitboxUIMenu.CreateCanvas();
            BitboxUIMenu.CreateCursorsMenu(new MenuCommand(null));
            RectTransform area = pc.SafeArea;

            // Controls and status, centred along the top.
            pc.CreateText("1 Row/Column   2 Justify   3 Align   4 Add   5 Remove   6 Fit to content",
                          0, 4, 0, 12, Cream, 1, TextAlignmentOptions.Top, area, "Controls");
            PixelText status = pc.CreateText("Row   Justify: Center   Align: Center   Fit: Off   Buttons: 3", 0, 16, 0, 12, Dim, 1, TextAlignmentOptions.Top, area, "Status");

            // Live: three buttons side by side in the middle of the screen, in a frame big enough to show
            // Justify and Align. PixelAnchor centres the frame; PixelStack lines up its children.
            PixelBox frame = pc.CreateBox(HAlign.Center, VAlign.Middle, 0, 0, 256, 112, 1, Dim, null, 3, area, "Live Stack");
            frame.SetTitleBar("PixelStack", TitleAlign.Left, PanelFill);
            frame.gameObject.AddComponent<PixelAnchor>().Set(HAlign.Center, VAlign.Middle);
            PixelStack live = frame.gameObject.AddComponent<PixelStack>();
            live.Direction = StackDirection.Row;
            live.Spacing = 4;
            live.Justify = StackJustify.Center;
            live.Align = StackAlign.Center;
            live.FitWidth = false;
            live.FitHeight = false;
            // An empty stack doesn't fit itself, but set the frame size explicitly anyway: Fit was on while
            // the settings above were applied, and turning it off keeps whatever size the stack had.
            frame.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 256);
            frame.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 112);
            foreach (string label in new[] { "Play", "Options", "Quit" })
                CreateButton(frame.rectTransform, label);

            // Menu: a column in a box on the left. Stretch makes every button as wide as the widest.
            PixelBox menu = pc.CreateBox(HAlign.Left, VAlign.Middle, 8, 0, 64, 64, 1, Gold, PanelFill, 3, area, "Menu");
            menu.SetTitleBar("Menu", TitleAlign.Left, PanelFill);
            menu.gameObject.AddComponent<PixelAnchor>().Set(HAlign.Left, VAlign.Middle, 8, 0);
            PixelStack menuStack = menu.gameObject.AddComponent<PixelStack>();
            menuStack.Direction = StackDirection.Column;
            menuStack.Spacing = 3;
            menuStack.Align = StackAlign.Stretch;
            foreach (string label in new[] { "New Game", "Continue", "Settings", "Credits" })
                CreateButton(menu.rectTransform, label);

            // Nested: a column of rows on the right. Each row is a stack inside the column's stack.
            PixelBox items = pc.CreateBox(HAlign.Right, VAlign.Middle, 8, 0, 64, 64, 1, Teal, PanelFill, 3, area, "Items");
            items.SetTitleBar("Items", TitleAlign.Left, PanelFill);
            items.gameObject.AddComponent<PixelAnchor>().Set(HAlign.Right, VAlign.Middle, 8, 0);
            PixelStack column = items.gameObject.AddComponent<PixelStack>();
            column.Direction = StackDirection.Column;
            column.Spacing = 2;
            column.Align = StackAlign.Center;
            Color32[] gems =
            {
                new Color32(232, 96, 96, 255), new Color32(242, 179, 61, 255),
                new Color32(110, 206, 170, 255), new Color32(120, 150, 240, 255),
            };
            int[] perRow = { 4, 3, 2 };
            for (int r = 0; r < perRow.Length; r++)
            {
                PixelStack row = PixelStack.Create(items.rectTransform, StackDirection.Row, 2, "Row " + (r + 1));
                for (int i = 0; i < perRow[r]; i++)
                    pc.CreateBox(0, 0, 12, 12, 1, gems[(r + i) % gems.Length], new Color32(12, 14, 28, 255), 1,
                                 row.GetComponent<RectTransform>(), "Slot");
            }

            // Toolbar: stretched along the bottom; Space Between spreads the buttons to the edges.
            PixelBox bar = pc.CreateBox(HAlign.Stretch, VAlign.Bottom, 4, 4, 0, 23, 1, Dim, PanelFill, 3, area, "Toolbar");
            bar.gameObject.AddComponent<PixelAnchor>().Set(HAlign.Stretch, VAlign.Bottom, 4, 4);
            PixelStack barStack = bar.gameObject.AddComponent<PixelStack>();
            barStack.Direction = StackDirection.Row;
            barStack.Justify = StackJustify.SpaceBetween;
            barStack.Align = StackAlign.Center;
            barStack.FitWidth = false;   // the anchor stretches it across the screen
            barStack.FitHeight = true;
            foreach (string label in new[] { "Map", "Bag", "Quests", "Save", "Quit" })
                CreateButton(bar.rectTransform, label);

            // Buttons that key 4 copies into the live stack, kept under an inactive object.
            var templatesRt = (RectTransform)new GameObject("Button Templates", typeof(RectTransform)).transform;
            templatesRt.SetParent(area, false);
            string[] extra = { "Load", "Help", "Shop" };
            var templates = new PixelBox[extra.Length];
            for (int i = 0; i < extra.Length; i++) templates[i] = CreateButton(templatesRt, extra[i]);
            templatesRt.gameObject.SetActive(false);

            // Demo controller.
            var demoGo = new GameObject("Layout Demo");
            var demo = demoGo.AddComponent<LayoutDemo>();
            var so = new SerializedObject(demo);
            so.FindProperty("liveStack").objectReferenceValue = live;
            so.FindProperty("status").objectReferenceValue = status;
            var templatesProp = so.FindProperty("buttonTemplates");
            templatesProp.arraySize = templates.Length;
            for (int i = 0; i < templates.Length; i++)
                templatesProp.GetArrayElementAtIndex(i).objectReferenceValue = templates[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            // Lay everything out now so the saved scene looks right before it's played.
            foreach (PixelStack s in new[] { live, menuStack, column, barStack }) s.Layout();
            Canvas.ForceUpdateCanvases();
            foreach (var t in pc.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Debug.Log("[Bitbox UI] Built " + ScenePath);
        }

        static readonly Color32 ButtonBorder = new Color32(228, 232, 245, 255);
        static readonly Color32 ButtonFill = new Color32(38, 46, 92, 255);

        /// <summary>
        /// A button-like box: a PixelBox with a centred one-line label, sized to fit the label. (Not a real
        /// button: the sample is about layout, so it doesn't depend on a button component.)
        /// </summary>
        static PixelBox CreateButton(RectTransform parent, string label, int height = 15)
        {
            var pc = parent.GetComponentInParent<PixelCanvas>(true);
            PixelBox box = pc.CreateBox(0, 0, 40, height, 1, ButtonBorder, ButtonFill, 2, parent, label);

            // Capline alignment centres the capitals on the box's middle (15 px tall: 4 px above and below).
            PixelText text = box.AddText(label, Color.white, 1, TextAlignmentOptions.Capline);
            TextMeshProUGUI tmp = text.Text;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;

            float measured = tmp.GetPreferredValues(label).x;
            int textWidth = measured > 0f ? Mathf.CeilToInt(measured - 0.01f) : label.Length * 6;
            box.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                                                       textWidth + box.InsetLeft + box.InsetRight + 6);
            return box;
        }
    }
}
