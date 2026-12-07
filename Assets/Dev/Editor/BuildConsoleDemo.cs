using BitboxUI.Samples;
using BitboxUI.Editor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BitboxUI.Dev
{
    /// <summary>
    /// Builds the Console sample scene from scratch: a slime pen (a few bouncing slimes), a title, a status line
    /// and the controls hint on a Pixel Canvas, a <see cref="PixelConsole"/> docked to the top (made with
    /// <see cref="PixelConsole.Create"/>, like the menu item), Pixel Cursors and the <see cref="ConsoleDemo"/>
    /// driver. Overwrites the scene on every run. Run with <c>BitboxUI.Dev.BuildConsoleDemo.Run()</c>.
    /// </summary>
    public static class BuildConsoleDemo
    {
        const string Folder = "Assets/Samples/Bitbox UI/1.0.0/Console";
        const string ScenePath = Folder + "/Console.unity";
        const string CursorsPrefabGuid = "a3243fd5f865245c88eb32b78a02343c";   // Prefabs/Pixel Cursors.prefab

        const string Welcome =
            "Welcome to the slime pen. Type help for the commands, or try: spawn 5, color pink, speed 2, kill all.";

        static readonly (ConsoleDemo.SlimeColor color, int x, int y)[] Slimes =
        {
            (ConsoleDemo.SlimeColor.Green, 60, 150),
            (ConsoleDemo.SlimeColor.Blue, 140, 70),
            (ConsoleDemo.SlimeColor.Pink, 250, 170),
            (ConsoleDemo.SlimeColor.Yellow, 330, 90),
            (ConsoleDemo.SlimeColor.Purple, 200, 40),
        };

        public static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(18, 26, 22, 255);
            }

            PixelCanvas pc = BitboxUIMenu.CreateCanvas();
            var cursors = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(CursorsPrefabGuid));
            if (cursors) PrefabUtility.InstantiatePrefab(cursors);
            else Debug.LogWarning("[Bitbox UI] Pixel Cursors prefab not found; the demo will use the OS cursor.");

            // Title in the lower half, so it stays visible (and the title command shows) while the console is open.
            var title = pc.CreateText("SLIME PEN", 0, 132, 0, 24, new Color32(200, 236, 190, 255), 2,
                                      TextAlignmentOptions.Top, pc.SafeArea, "Title");

            // The pen: slimes bounce inside the SafeArea, behind the texts and the console.
            var penGo = new GameObject("Pen", typeof(RectTransform), typeof(PixelSnap));
            var pen = (RectTransform)penGo.transform;
            pen.SetParent(pc.SafeArea, false);
            PixelCanvas.SetRect(pen, 0, 0, 0, 0);
            pen.SetAsFirstSibling();
            foreach (var (color, x, y) in Slimes)
                ConsoleDemo.CreateSlime(pc, pen, ConsoleDemo.ColorOf(color), new Vector2Int(x, y));

            var muted = new Color32(150, 170, 150, 255);
            var status = pc.CreateText("Slimes 5   Speed x1   Time x1", 6, 226, 200, 12, muted, name: "Status");
            pc.CreateText("Press ` (left of 1) to open the console", 6, 226, 0, 12, muted,
                          alignment: TextAlignmentOptions.TopRight, name: "Hint")
              .Place(HAlign.Right, VAlign.Bottom, 6, 2, 220, 12);

            // The console, made like GameObject > UI > Bitbox UI > Console.
            PixelConsole console = PixelConsole.Create(pc, 8);
            console.Welcome = Welcome;
            console.MirrorUnityLog = true;   // the log command's Debug.Log shows up in the console
            console.Output.Value = PixelConsole.Escape(Welcome);   // Editor preview

            var demoGo = new GameObject("Console Demo");
            var demo = demoGo.AddComponent<ConsoleDemo>();
            var so = new SerializedObject(demo);
            so.FindProperty("canvas").objectReferenceValue = pc;
            so.FindProperty("pen").objectReferenceValue = pen;
            so.FindProperty("title").objectReferenceValue = title;
            so.FindProperty("status").objectReferenceValue = status;
            so.ApplyModifiedPropertiesWithoutUndo();

            console.Output.Fit(true);
            console.Output.View.ContentChanged();
            foreach (var tmp in Object.FindObjectsByType<TextMeshProUGUI>())
                tmp.ForceMeshUpdate();

            EditorSceneManager.MarkSceneDirty(scene);
            if (EditorSceneManager.SaveScene(scene, ScenePath))
                Debug.Log($"[Bitbox UI] Built {ScenePath}");
            else
                Debug.LogError($"[Bitbox UI] Couldn't save {ScenePath}");
        }
    }
}
