using System.IO;
using UnityEditor;
using UnityEngine;

namespace BitboxUI.Editor
{
    /// <summary>
    /// Copies the package's Claude Code skill (Agents/SKILL.md) into this project's
    /// <c>.claude/skills/bitbox-ui/</c>, where Claude Code finds it, so an agent working in the project
    /// knows how to set up and use Bitbox UI. Run it again after updating the package.
    /// </summary>
    public static class ClaudeSkillInstaller
    {
        const string SkillGuid = "ee7788b5203a45d79e90688b77bf2350";   // Agents/SKILL.md

        /// <summary>Where the skill is installed: &lt;project&gt;/.claude/skills/bitbox-ui/SKILL.md.</summary>
        public static string InstallPath =>
            Path.Combine(Directory.GetParent(Application.dataPath).FullName, ".claude", "skills", "bitbox-ui", "SKILL.md");

        [MenuItem("Tools/Bitbox UI/Install Claude Code Skill")]
        static void InstallMenu()
        {
            string current = File.Exists(InstallPath) ? File.ReadAllText(InstallPath) : null;
            string skill = SkillText();
            if (skill == null) return;
            if (current == skill)
            {
                Debug.Log($"[Bitbox UI] The Claude Code skill is already installed and up to date: {InstallPath}");
                return;
            }
            if (current != null && !EditorUtility.DisplayDialog("Install Claude Code Skill",
                    $"Replace the existing skill at\n{InstallPath}\nwith the one from this version of Bitbox UI?",
                    "Replace", "Cancel"))
                return;
            Install();
        }

        /// <summary>Write the skill to <see cref="InstallPath"/>, replacing any existing copy. Returns false if the package's skill is missing.</summary>
        public static bool Install()
        {
            string skill = SkillText();
            if (skill == null) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(InstallPath));
            File.WriteAllText(InstallPath, skill);
            Debug.Log($"[Bitbox UI] Installed the Claude Code skill at {InstallPath}. Claude Code picks it up in new sessions.");
            return true;
        }

        static string SkillText()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(AssetDatabase.GUIDToAssetPath(SkillGuid));
            if (asset) return asset.text;
            Debug.LogError("[Bitbox UI] The package's Agents/SKILL.md is missing; reinstall the Bitbox UI package.");
            return null;
        }
    }
}
