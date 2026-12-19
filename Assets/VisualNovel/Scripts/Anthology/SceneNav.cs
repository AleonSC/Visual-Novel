using UnityEngine;
using UnityEngine.SceneManagement;

namespace NightShift.Anthology
{
    /// <summary>Moves between the anthology's scenes (main menu and each scenario).</summary>
    public static class SceneNav
    {
        public const string MainMenuScene = "MainMenu";

        /// <summary>True if the scene is in Build Settings (Tools > Visual Novel > Build All Scenes adds them).</summary>
        public static bool CanLoad(string sceneName) =>
            !string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);

        public static bool HasMenu => CanLoad(MainMenuScene);

        public static void Load(string sceneName)
        {
            if (CanLoad(sceneName)) SceneManager.LoadScene(sceneName);
            else Debug.LogWarning($"[Anthology] Scene '{sceneName}' is not in Build Settings. Run Tools > Visual Novel > Build All Scenes.");
        }

        /// <summary>Back to the main menu. Returns false if there is no menu scene.</summary>
        public static bool ToMenu()
        {
            if (!HasMenu) return false;
            SceneManager.LoadScene(MainMenuScene);
            return true;
        }
    }
}
