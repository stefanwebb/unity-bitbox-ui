using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace BitboxUI.Editor
{
    /// <summary>
    /// Dropdown of every pixel font asset in the project, grouped by folder ("Northrup/NorthrupLarge"),
    /// plus a small object field for drag-and-drop or picking any other font asset.
    /// </summary>
    [CustomPropertyDrawer(typeof(PixelFontAttribute))]
    public class PixelFontDrawer : PropertyDrawer
    {
        const float ObjectFieldWidth = 18f;   // just the picker/ping button; also a drop target

        static List<TMP_FontAsset> _fonts;
        static string[] _labels;

        /// <summary>Forget the cached font list when assets change.</summary>
        class Invalidator : AssetPostprocessor
        {
            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                if (imported.Concat(deleted).Concat(moved).Any(p => p.EndsWith(".asset"))) _fonts = null;
            }
        }

        static void LoadFonts()
        {
            if (_fonts != null) return;
            var entries = new List<(string label, TMP_FontAsset font)>();
            foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (!font || !PixelText.IsBitmap(font)) continue;
                string folder = Path.GetFileName(Path.GetDirectoryName(path));
                string name = font.name.EndsWith(" Pixel") ? font.name.Substring(0, font.name.Length - 6) : font.name;
                // Fonts loose in the Fonts folder stay at the top level of the menu.
                string label = folder == "Fonts" ? name : $"{folder}/{name}";
                entries.Add((label, font));
            }
            entries.Sort((a, b) => string.Compare(a.label, b.label, System.StringComparison.OrdinalIgnoreCase));
            _fonts = entries.Select(e => e.font).ToList();
            _labels = entries.Select(e => e.label).ToArray();
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.ObjectReference)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            LoadFonts();
            var attr = (PixelFontAttribute)attribute;
            var current = property.objectReferenceValue as TMP_FontAsset;
            bool allowNone = attr.NoneLabel != null;

            var labels = new List<GUIContent>();
            var values = new List<TMP_FontAsset>();
            if (allowNone) { labels.Add(new GUIContent(attr.NoneLabel)); values.Add(null); }
            for (int i = 0; i < _fonts.Count; i++) { labels.Add(new GUIContent(_labels[i])); values.Add(_fonts[i]); }
            if (current && !values.Contains(current))
            {
                // e.g. an SDF font picked through the object field: still show it, flagged.
                labels.Add(new GUIContent($"{current.name} (not pixel)"));
                values.Add(current);
            }

            int index = values.IndexOf(current);
            if (index < 0) index = 0;

            // A box's title text gets its font from the box (Title Font), so don't offer a choice here.
            bool driven = property.serializedObject.targetObject is PixelText pt && pt.IsDrivenByBox();
            if (driven) label = new GUIContent(label.text, "Set by the parent PixelBox's Title Font.");

            label = EditorGUI.BeginProperty(position, label, property);
            using var disabled = new EditorGUI.DisabledScope(driven);
            Rect popupRect = new Rect(position.x, position.y, position.width - ObjectFieldWidth - 2f, position.height);
            Rect objRect = new Rect(position.xMax - ObjectFieldWidth, position.y, ObjectFieldWidth, position.height);

            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            int chosen = values.Count > 0 ? EditorGUI.Popup(popupRect, label, index, labels.ToArray()) : -1;
            if (EditorGUI.EndChangeCheck() && chosen >= 0) property.objectReferenceValue = values[chosen];

            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            EditorGUI.BeginChangeCheck();
            var picked = EditorGUI.ObjectField(objRect, GUIContent.none, current, typeof(TMP_FontAsset), false);
            if (EditorGUI.EndChangeCheck()) property.objectReferenceValue = picked;
            EditorGUI.indentLevel = indent;
            EditorGUI.showMixedValue = false;
            EditorGUI.EndProperty();
        }
    }
}
