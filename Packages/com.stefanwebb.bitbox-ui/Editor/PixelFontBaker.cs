using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace BitboxUI.Editor
{
    /// <summary>
    /// Bakes font files into crisp pixel TMP font assets with <see cref="PixelFontImporter.BuildAuto"/>.
    ///
    /// Select one or more .ttf/.otf files in the Project window: the top of the Inspector gets a
    /// "Bitbox UI Pixel Font" section showing the detected pixel grid, the baked asset (if any) and a
    /// Bake / Rebake button. Rebaking updates the asset in place, so references to it survive.
    /// Fonts inside read-only packages are baked into a location you pick under Assets/.
    /// </summary>
    [InitializeOnLoad]
    public static class PixelFontBaker
    {
        static PixelFontBaker() => UnityEditor.Editor.finishedDefaultHeaderGUI += OnHeaderGUI;

        /// <summary>Bake each font next to itself, or (for read-only packages) where the user chooses.</summary>
        public static void Bake(IReadOnlyList<Font> fonts)
        {
            Object last = null;
            try
            {
                for (int i = 0; i < fonts.Count; i++)
                {
                    Font font = fonts[i];
                    if (!font) continue;
                    if (fonts.Count > 1 &&
                        EditorUtility.DisplayCancelableProgressBar("Baking pixel fonts", font.name, (float)i / fonts.Count))
                        break;

                    string dst = PixelFontImporter.DefaultBakePath(font);
                    if (PixelFontImporter.IsReadOnly(dst))
                    {
                        EditorUtility.ClearProgressBar();
                        dst = EditorUtility.SaveFilePanelInProject(
                            "Save Pixel Font Asset", Path.GetFileNameWithoutExtension(dst), "asset",
                            $"{font.name} is in a read-only package. Choose where to save its pixel font asset.",
                            "Assets");
                        if (string.IsNullOrEmpty(dst)) continue;   // cancelled
                    }

                    // The default font keeps its hand-tuned metrics; anything else is detected.
                    TMP_FontAsset asset = PixelFontImporter.IsDefaultFont(font)
                        ? PixelFontImporter.BuildDefault(dst)
                        : PixelFontImporter.BuildAuto(font, dst);
                    if (asset) last = asset;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (last) EditorGUIUtility.PingObject(last);
        }

        // ------------------------------------------------------------------ Inspector section

        struct GridInfo
        {
            public Hash128 hash;     // the font file's import state the grid was detected for
            public string summary;
            public bool found;
        }

        static readonly Dictionary<string, GridInfo> Grids = new Dictionary<string, GridInfo>();
        static readonly List<Font> Selected = new List<Font>();

        static void OnHeaderGUI(UnityEditor.Editor editor)
        {
            Selected.Clear();
            foreach (Object t in editor.targets)
            {
                if (!(t is TrueTypeFontImporter) && !(t is Font)) continue;
                string path = t is AssetImporter ai ? ai.assetPath : AssetDatabase.GetAssetPath(t);
                var font = AssetDatabase.LoadAssetAtPath<Font>(path);
                if (font && !Selected.Contains(font)) Selected.Add(font);
            }
            if (Selected.Count == 0) return;

            EditorGUILayout.Space(2f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Bitbox UI Pixel Font", EditorStyles.boldLabel);
                if (Selected.Count == 1) DrawSingle(Selected[0]);
                else DrawMultiple();
            }
        }

        static void DrawSingle(Font font)
        {
            string src = AssetDatabase.GetAssetPath(font);
            string dst = PixelFontImporter.DefaultBakePath(font);
            bool readOnly = PixelFontImporter.IsReadOnly(dst);
            var baked = readOnly ? null : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(dst);

            GridInfo grid = Grid(src, font);
            EditorGUILayout.LabelField("Pixel grid", grid.summary, EditorStyles.wordWrappedLabel);
            if (PixelFontImporter.IsDefaultFont(font))
                EditorGUILayout.HelpBox("Bitbox UI's default font: baked with hand-tuned metrics (a 12px line) " +
                                        "rather than detected ones.", MessageType.Info);
            else if (!grid.found && grid.hash.isValid)
                EditorGUILayout.HelpBox("No pixel grid found in the glyphs, so this may not be a pixel font. " +
                                        $"It would be baked at {PixelFontImporter.NativePointSize}pt and may look uneven.",
                                        MessageType.Warning);

            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Baked asset", baked, typeof(TMP_FontAsset), false);

            if (readOnly)
                EditorGUILayout.HelpBox("This font is in a read-only package. Baking asks where to save the asset under Assets/.",
                                        MessageType.Info);

            if (GUILayout.Button(baked ? "Rebake Pixel Font Asset" : "Bake Pixel Font Asset"))
                BakeLater(new List<Font> { font });
        }

        static void DrawMultiple()
        {
            int baked = 0;
            foreach (Font f in Selected)
            {
                string dst = PixelFontImporter.DefaultBakePath(f);
                if (!PixelFontImporter.IsReadOnly(dst) && AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(dst)) baked++;
            }
            EditorGUILayout.LabelField($"{Selected.Count} fonts selected, {baked} already baked.");
            if (GUILayout.Button($"Bake {Selected.Count} Pixel Font Assets"))
                BakeLater(new List<Font>(Selected));
        }

        /// <summary>Bake after the Inspector finishes drawing (building assets mid-GUI breaks layout).</summary>
        static void BakeLater(List<Font> fonts)
        {
            EditorApplication.delayCall += () => Bake(fonts);
        }

        /// <summary>Detected pixel grid for the font, cached until the font file or its import settings change.</summary>
        static GridInfo Grid(string path, Font font)
        {
            Hash128 hash = AssetDatabase.GetAssetDependencyHash(path);
            if (Grids.TryGetValue(path, out GridInfo info) && info.hash == hash) return info;

            // Detection needs the font's outline data. Turning that on means a reimport, which mustn't
            // happen while drawing the Inspector, so leave it to the bake.
            if (AssetImporter.GetAtPath(path) is TrueTypeFontImporter importer && !importer.includeFontData)
                return new GridInfo { summary = "Detected when baking (Include Font Data is off)." };

            PixelFontImporter.PixelGrid grid = PixelFontImporter.DetectPixelGrid(font);
            info = new GridInfo { hash = hash, found = grid.Found, summary = grid.Found ? grid.ToString() : "None found" };
            Grids[path] = info;
            return info;
        }
    }
}
