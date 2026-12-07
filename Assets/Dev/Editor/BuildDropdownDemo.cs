using System.Collections.Generic;
using BitboxUI.Editor;
using BitboxUI.Samples;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BitboxUI.Dev
{
    /// <summary>
    /// Builds the Dropdown sample scene from scratch: a settings panel of dropdowns (Theme, Corners, Text Size,
    /// Margin, Difficulty, Accent), a preview box they change, a Language dropdown near the bottom that opens upward,
    /// a status line, the controls text, Pixel Cursors and the <see cref="DropdownDemo"/> driver. Overwrites
    /// the scene on every run. Run with <c>BitboxUI.Dev.BuildDropdownDemo.Run()</c>.
    /// </summary>
    public static class BuildDropdownDemo
    {
        const string Folder = "Assets/Samples/Bitbox UI/1.0.0/Dropdown";
        const string ScenePath = Folder + "/Dropdown.unity";
        const string CursorsPrefabGuid = "a3243fd5f865245c88eb32b78a02343c";   // Prefabs/Pixel Cursors.prefab

        const int RowStep = 19;            // header (15) + gap
        const int LabelWidth = 70, DropdownX = 72, DropdownWidth = 104;
        const int PanelContentX = 8 + 1 + 4;   // panel x + border + padding

        static readonly Color32 Navy = new Color32(14, 17, 34, 255);
        static readonly Color32 Frame = new Color32(96, 108, 160, 255);
        static readonly Color32 Ink = new Color32(220, 224, 240, 255);
        static readonly Color32 Dim = new Color32(150, 156, 180, 255);

        const string PreviewText = "Hola, traveller! The river is high tonight. Mind the rocks.";

        const string ControlsText =
            "Click, or Enter/Space: open. Mouse, arrows, Home/End or a letter: move.\n" +
            "Click or Enter: pick. Esc or click outside: close. Wheel: scroll.";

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

            // Settings panel.
            int contentH = 5 * RowStep + 15;
            var panel = pc.CreateBox(8, 8, 200, 40, 1, Frame, Navy, 4, name: "Settings Panel");
            panel.CutCorners = true;
            panel.SetShadow(2, 2, new Color(0f, 0f, 0f, 0.5f));
            panel.SetTitleBar("Settings", TitleAlign.Left, Navy);
            panel.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, panel.InsetTop + contentH + panel.InsetBottom);

            PixelDropdown theme = Row(pc, panel, 0, "Theme", DropdownDemo.ThemeNames, 0, DropdownWidth);
            PixelDropdown corners = Row(pc, panel, 1, "Corners", DropdownDemo.CornerNames, 0, DropdownWidth);
            PixelDropdown textSize = Row(pc, panel, 2, "Text Size", DropdownDemo.TextSizeNames, 0, 0);   // fits its options
            PixelDropdown margin = Row(pc, panel, 3, "Margin", DropdownDemo.MarginNames, DropdownDemo.DefaultMargin, DropdownWidth);
            PixelDropdown difficulty = Row(pc, panel, 4, "Difficulty", DropdownDemo.DifficultyNames, -1, DropdownWidth);
            difficulty.Placeholder = "Choose...";
            PixelDropdown accent = Row(pc, panel, 5, "Accent", DropdownDemo.AccentNames, DropdownDemo.DefaultAccent, DropdownWidth - 14);
            var swatch = pc.CreateBox(DropdownX + DropdownWidth - 10, 5 * RowStep + 3, 9, 9, 1, Ink, new Color32(255, 163, 0, 255), 0,
                                      panel.Content, "Accent Swatch");

            // Preview box: grows with its text.
            var preview = pc.CreateBox(216, 8, 202, 40, 1, new Color32(230, 180, 80, 255), new Color32(20, 24, 46, 255), 3,
                                       name: "Preview");
            preview.SetShadow(2, 2, new Color(0f, 0f, 0f, 0.5f));
            preview.SetTitleBar("Ferryman", TitleAlign.Left, new Color32(20, 24, 46, 255));
            var previewText = preview.AddText(PreviewText, Color.white);   // the demo colours it with a <color> tag
            previewText.Text.textWrappingMode = TextWrappingModes.Normal;
            preview.FitHeightToText(1);

            // Language: near the bottom of the screen, so its list opens upward. A green terminal style.
            const int languageY = 172;
            pc.CreateText("Language", PanelContentX, languageY, LabelWidth, 15, Ink, 1, TextAlignmentOptions.CaplineLeft, name: "Language Label");
            var language = PixelDropdown.Create(pc.SafeArea, DropdownDemo.LanguageNames, 2, 0, "Language Dropdown");
            language.Place(HAlign.Left, VAlign.Top, PanelContentX + DropdownX, languageY);   // lined up with the panel
            var green = new Color32(90, 230, 120, 255);
            language.SetColors(new Color32(6, 14, 8, 255), green, green, new Color32(210, 255, 220, 255));
            language.ListBox.CutCorners = false;
            language.ListBox.Shadow = false;

            var status = pc.CreateText("Last change: none yet", 8, 196, 410, 12, new Color32(255, 214, 92, 255), name: "Status");
            var controls = pc.CreateText(ControlsText, 8, 212, 410, 0, Dim, name: "Controls");
            controls.Text.textWrappingMode = TextWrappingModes.Normal;

            // Demo driver.
            var demoGo = new GameObject("Dropdown Demo");
            var demo = demoGo.AddComponent<DropdownDemo>();
            var so = new SerializedObject(demo);
            so.FindProperty("theme").objectReferenceValue = theme;
            so.FindProperty("corners").objectReferenceValue = corners;
            so.FindProperty("textSize").objectReferenceValue = textSize;
            so.FindProperty("margin").objectReferenceValue = margin;
            so.FindProperty("difficulty").objectReferenceValue = difficulty;
            so.FindProperty("accent").objectReferenceValue = accent;
            so.FindProperty("language").objectReferenceValue = language;
            so.FindProperty("preview").objectReferenceValue = preview;
            so.FindProperty("previewText").objectReferenceValue = previewText;
            so.FindProperty("accentSwatch").objectReferenceValue = swatch;
            var targets = so.FindProperty("accentTargets");
            var settings = new[] { theme, corners, textSize, margin, difficulty, accent };
            targets.arraySize = settings.Length;
            for (int i = 0; i < settings.Length; i++) targets.GetArrayElementAtIndex(i).objectReferenceValue = settings[i];
            so.FindProperty("status").objectReferenceValue = status;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Start with the first dropdown selected, so the arrow keys and Enter work straight away.
            var es = Object.FindAnyObjectByType<EventSystem>();
            if (es)
            {
                var eso = new SerializedObject(es);
                eso.FindProperty("m_FirstSelected").objectReferenceValue = theme.gameObject;
                eso.ApplyModifiedPropertiesWithoutUndo();
            }

            foreach (var dd in Object.FindObjectsByType<PixelDropdown>(FindObjectsInactive.Include))
                dd.RefreshShownValue();
            preview.GetComponent<PixelAutoHeight>().Fit(true);
            foreach (var tmp in Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include))
                tmp.ForceMeshUpdate();

            EditorSceneManager.MarkSceneDirty(scene);
            if (EditorSceneManager.SaveScene(scene, ScenePath))
                Debug.Log($"[Bitbox UI] Built {ScenePath}");
            else
                Debug.LogError($"[Bitbox UI] Couldn't save {ScenePath}");
        }

        /// <summary>A label and a dropdown on row <paramref name="index"/> of the panel. Width 0 fits the options.</summary>
        static PixelDropdown Row(PixelCanvas pc, PixelBox panel, int index, string label, IEnumerable<string> options,
                                 int value, int width)
        {
            int y = index * RowStep;
            pc.CreateText(label, 0, y, LabelWidth, 15, Ink, 1, TextAlignmentOptions.CaplineLeft, panel.Content, label + " Label");
            var dd = PixelDropdown.Create(panel.Content, options, value, width, label + " Dropdown");
            dd.Place(HAlign.Left, VAlign.Top, DropdownX, y);
            return dd;
        }
    }
}
