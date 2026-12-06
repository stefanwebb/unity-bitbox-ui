using UnityEditor;
using UnityEngine;

namespace BitboxUI.Editor
{
    /// <summary>Show / Hide / Toggle buttons for trying the animation in Play mode.</summary>
    [CustomEditor(typeof(PixelBoxAnimator)), CanEditMultipleObjects]
    public class PixelBoxAnimatorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Show")) foreach (PixelBoxAnimator a in targets) a.Show();
                if (GUILayout.Button("Hide")) foreach (PixelBoxAnimator a in targets) a.Hide();
                if (GUILayout.Button("Toggle")) foreach (PixelBoxAnimator a in targets) a.Toggle();
            }
            if (!Application.isPlaying)
                EditorGUILayout.HelpBox("Enter Play mode to preview the animation.", MessageType.None);
        }
    }
}
