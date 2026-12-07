using BitboxUI.Editor;
using BitboxUI.Samples;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BitboxUI.Dev
{
    /// <summary>
    /// Builds the Log Box sample scene from scratch: a framed Event Log with timestamps, a borderless combat
    /// log HUD in the top-right corner, a status panel, the controls text, Pixel Cursors and the
    /// <see cref="LogBoxDemo"/> driver. Both logs get a few preview entries so the scene looks right in the
    /// Editor; they start empty in Play mode. Overwrites the scene on every run.
    /// Run with <c>BitboxUI.Dev.BuildLogBoxDemo.Run()</c>.
    /// </summary>
    public static class BuildLogBoxDemo
    {
        const string Folder = "Assets/Samples/Bitbox UI/1.0.0/Log Box";
        const string ScenePath = Folder + "/Log Box.unity";
        const string CursorsPrefabGuid = "a3243fd5f865245c88eb32b78a02343c";   // Prefabs/Pixel Cursors.prefab

        const int Top = 8, Bottom = 196;      // the event log fills this band of the 240px SafeArea
        const int RightX = 258, RightW = 160; // right column: combat HUD and status

        const string ControlsText =
            "1-5: add debug/info/event/warn/error  Shift+1-5: show/hide a level\n" +
            "T: timestamps  R: collapse repeats  U: capture Unity log  L: Debug.LogWarning\n" +
            "P: pause feed  C: clear  Wheel/scrollbar, or click the log + arrows: scroll";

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

            PixelLog eventLog = BuildEventLog(pc);
            PixelLog combatLog = BuildCombatLog(pc);
            int statusY = Top + Mathf.RoundToInt(combatLog.Box.rectTransform.rect.height) + 8;
            var status = pc.CreateText("", RightX, statusY, RightW, Bottom - statusY, new Color32(200, 204, 222, 255),
                                       name: "Status");
            status.Text.textWrappingMode = TextWrappingModes.Normal;
            status.Value = "<color=#9098B8>Shown (Shift+1-5)</color>\ndbg info event warn err\nTimestamps: game\n" +
                           "Collapse: on\nUnity log: off\nFeed: running";

            var controls = pc.CreateText(ControlsText, 8, Bottom + 4, 410, 0, new Color32(150, 156, 180, 255),
                                         name: "Controls");
            controls.Text.textWrappingMode = TextWrappingModes.Normal;

            // Demo driver.
            var demoGo = new GameObject("Log Box Demo");
            var demo = demoGo.AddComponent<LogBoxDemo>();
            var so = new SerializedObject(demo);
            so.FindProperty("eventLog").objectReferenceValue = eventLog;
            so.FindProperty("combatLog").objectReferenceValue = combatLog;
            so.FindProperty("status").objectReferenceValue = status;
            so.ApplyModifiedPropertiesWithoutUndo();

            foreach (var log in new[] { eventLog, combatLog })
            {
                log.Rebuild();
                log.ScrollText.Fit(true);
                log.View.ContentChanged();
            }
            foreach (var tmp in Object.FindObjectsByType<TextMeshProUGUI>())
                tmp.ForceMeshUpdate();

            EditorSceneManager.MarkSceneDirty(scene);
            if (EditorSceneManager.SaveScene(scene, ScenePath))
                Debug.Log($"[Bitbox UI] Built {ScenePath}");
            else
                Debug.LogError($"[Bitbox UI] Couldn't save {ScenePath}");
        }

        /// <summary>A framed log with a title bar and game-time timestamps, made with the PixelLog factory.</summary>
        static PixelLog BuildEventLog(PixelCanvas pc)
        {
            var log = PixelLog.Create(pc, 8, Top, RightX - 8 - 6, 10, name: "Event Log");
            var box = log.Box;
            var border = new Color32(110, 124, 180, 255);
            var fill = new Color32(16, 20, 36, 255);
            box.BorderColor = border;
            box.FillColor = fill;
            box.Padding = 3;
            box.SetTitleBar("Event Log", TitleAlign.Left, fill);
            box.SetShadow(2, 2, new Color(0f, 0f, 0f, 0.5f));

            log.Timestamps = LogTimestamp.GameTime;
            log.MaxEntries = 100;

            var view = log.View;
            view.FocusOnClick = true;                       // click it, then Up/Down, PgUp/PgDn, Home/End
            var bar = view.Scrollbar;
            bar.TrackColor = new Color32(110, 124, 180, 50);
            bar.ThumbColor = border;
            bar.HoverColor = new Color32(190, 200, 240, 255);

            FitLines(log.ScrollText, Bottom - Top);

            // Preview (replaced at Play by the demo's own entries).
            log.Info("Welcome back. The feed below is a simulated game.");
            log.Event("Picked up 3 coins");
            log.Event("Door unlocked");
            log.Debug("Chunk 7,3 loaded");
            log.Warning("Low health");
            log.Event("Picked up 1 coin");
            log.Event("Picked up 1 coin");
            log.Event("Picked up 1 coin");
            log.Error("Save failed: disk full");
            return log;
        }

        /// <summary>A borderless, see-through HUD log in the corner: a few lines, no scrollbar, no prefixes on hits.</summary>
        static PixelLog BuildCombatLog(PixelCanvas pc)
        {
            var box = pc.CreateBox(RightX, Top, RightW, 60, 0, null, new Color(0f, 0f, 0f, 0.55f), 2,
                                   name: "Combat Log");
            var log = PixelLog.AddTo(box);
            log.MaxEntries = 30;
            log.SetStyle(LogLevel.Info, new LogLevelStyle(new Color32(235, 235, 245, 255)));
            log.SetStyle(LogLevel.Event, new LogLevelStyle(new Color32(255, 214, 92, 255), "+"));
            log.SetStyle(LogLevel.Warning, new LogLevelStyle(new Color32(255, 140, 90, 255), "-"));
            log.SetStyle(LogLevel.Error, new LogLevelStyle(new Color32(255, 80, 80, 255), "X"));

            var st = log.ScrollText;
            st.ScrollbarInPadding = false;
            log.View.ScrollbarVisibility = ScrollbarMode.Never;   // wheel still scrolls back through it
            st.SetVisibleLines(7);

            log.Event("Entered the Sunken Cave");
            log.Info("You hit Slime for 4");
            log.Warning("Slime hits you for 2");
            log.Info("You miss");
            log.Event("Critical! Slime takes 12");
            log.Event("Slime defeated (+5 xp)");
            log.Info("You hit Bat for 3");
            return log;
        }

        /// <summary>Make the box as many whole lines tall as fit in <paramref name="maxHeight"/>.</summary>
        static void FitLines(PixelScrollText st, int maxHeight)
        {
            var box = st.Box;
            int lines = Mathf.Max(1, (maxHeight - box.InsetTop - box.InsetBottom) / st.LineHeight);
            st.SetVisibleLines(lines);
        }
    }
}
