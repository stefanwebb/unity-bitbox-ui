using BitboxUI.Editor;
using BitboxUI.Samples;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BitboxUI.Dev
{
    /// <summary>
    /// Builds the Buttons sample scene from scratch: a Pixel Canvas (+EventSystem), Pixel Cursors, a title,
    /// a row of four buttons (default, primary, danger, disabled), a wide fixed-width toggle button, a
    /// rounded Reset Count button, a status line and the controls, wired to <see cref="ButtonsDemo"/>.
    /// Overwrites the scene on every run. Run with <c>BitboxUI.Dev.BuildButtonsDemo.Run()</c>.
    /// </summary>
    public static class BuildButtonsDemo
    {
        const string Folder = "Assets/Samples/Bitbox UI/1.0.0/Buttons";
        const string ScenePath = Folder + "/Buttons.unity";

        const int RowWidth = 264;   // four 60 px buttons with 8 px gaps
        const int ButtonWidth = 60;
        const int Gap = 8;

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
            int width = pc.Resolution.x;
            int left = (width - RowWidth) / 2;

            // Title and status.
            pc.CreateText("BUTTONS", 0, 14, 0, 24, new Color32(242, 179, 61, 255), 2,
                          TextAlignmentOptions.Top, area, "Title");
            PixelText status = pc.CreateText("Click a button, or use the arrow keys and Enter.", 0, 150, 0, 12,
                                             new Color32(255, 236, 170, 255), 1, TextAlignmentOptions.Top, area, "Status");

            // Row 1: default, primary, danger, disabled.
            PixelButton def = RowButton(area, "Default", left, 0);

            PixelButton primary = RowButton(area, "Primary", left, 1);
            primary.SetColors(new Color32(183, 121, 31, 255), new Color32(242, 179, 61, 255), Color.white,
                              selectedBorder: Color.white);

            PixelButton danger = RowButton(area, "Danger", left, 2);
            danger.SetColors(new Color32(140, 28, 36, 255), new Color32(232, 96, 96, 255), Color.white);

            PixelButton disabled = RowButton(area, "Disabled", left, 3);
            disabled.interactable = false;

            // Row 2: a wide, fixed-width button with a longer label (centred in the box).
            PixelButton toggle = PixelButton.Create(area, "Enable the disabled button", HAlign.Left, VAlign.Top,
                                                    left, 84, null, "Toggle Button");
            toggle.FitWidth = false;
            ((RectTransform)toggle.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, RowWidth);
            toggle.SetColors(new Color32(30, 64, 60, 255), new Color32(120, 220, 180, 255), Color.white);

            // Row 3: rounded corners, no shadow and a colour-only press.
            PixelButton reset = PixelButton.Create(area, "Reset Count", null, "Reset Button");
            var resetBox = reset.GetComponent<PixelBox>();
            resetBox.CutCorners = false;
            resetBox.CornerRadius = 2;
            resetBox.Shadow = false;
            reset.PressOffset = Vector2Int.zero;
            reset.Fit();
            int resetW = Mathf.RoundToInt(((RectTransform)reset.transform).rect.width);
            reset.Place(HAlign.Left, VAlign.Top, (width - resetW) / 2, 112);

            // Controls.
            var grey = new Color32(150, 156, 180, 255);
            pc.CreateText("Arrows: move    Enter: press    Mouse: hover and click", 0, 204, 0, 12, grey, 1,
                          TextAlignmentOptions.Top, area, "Controls");
            pc.CreateText("Click the background to deselect; an arrow key selects again.", 0, 216, 0, 12, grey, 1,
                          TextAlignmentOptions.Top, area, "Controls 2");

            // Demo script.
            var demo = new GameObject("Buttons Demo").AddComponent<ButtonsDemo>();
            var so = new SerializedObject(demo);
            var list = so.FindProperty("buttons");
            PixelButton[] counted = { def, primary, danger, disabled };
            list.arraySize = counted.Length;
            for (int i = 0; i < counted.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = counted[i];
            so.FindProperty("firstSelected").objectReferenceValue = def;
            so.FindProperty("disabledButton").objectReferenceValue = disabled;
            so.FindProperty("toggleButton").objectReferenceValue = toggle;
            so.FindProperty("resetButton").objectReferenceValue = reset;
            so.FindProperty("status").objectReferenceValue = status;
            so.ApplyModifiedPropertiesWithoutUndo();

            foreach (var b in pc.GetComponentsInChildren<PixelButton>(true)) b.Fit();
            foreach (var t in pc.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate();

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[Bitbox UI] Built {ScenePath}");
        }

        static PixelButton RowButton(RectTransform parent, string text, int left, int index)
        {
            var b = PixelButton.Create(parent, text, null, text + " Button");
            b.MinWidth = ButtonWidth;
            b.Place(HAlign.Left, VAlign.Top, left + index * (ButtonWidth + Gap), 56);
            return b;
        }
    }
}
