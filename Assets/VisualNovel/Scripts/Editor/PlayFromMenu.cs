using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NightShift.EditorTools
{
    /// <summary>
    /// Makes Play in the Editor always start at the anthology's main menu, whatever scene is open
    /// (like a real build does). Toggle with Tools > Visual Novel > Play Starts at Main Menu.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromMenu
    {
        private const string MenuScenePath = "Assets/VisualNovel/Scenes/MainMenu.unity";
        private const string ToggleMenuPath = "Tools/Visual Novel/Play Starts at Main Menu";
        private const string PrefKey = "NightShift.PlayFromMenu";

        static PlayFromMenu() => EditorApplication.delayCall += Apply;

        private static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        [MenuItem(ToggleMenuPath)]
        private static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
        }

        [MenuItem(ToggleMenuPath, true)]
        private static bool ToggleValidate()
        {
            UnityEditor.Menu.SetChecked(ToggleMenuPath, Enabled);
            return true;
        }

        /// <summary>Points Play at MainMenu.unity (if it exists and the option is on), otherwise at the open scene.</summary>
        public static void Apply()
        {
            var menu = AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath);
            EditorSceneManager.playModeStartScene = Enabled ? menu : null;
            if (Enabled && menu == null)
                Debug.Log("[VN] No MainMenu scene yet: run Tools > Visual Novel > Build All Scenes.");
        }
    }
}
