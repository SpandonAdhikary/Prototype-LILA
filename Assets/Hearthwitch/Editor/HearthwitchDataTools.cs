using UnityEditor;
using UnityEngine.SceneManagement;

namespace Hearthwitch.Editor
{
    /// <summary>Editor-only save tools. Lives in the Editor assembly, so it is never part of a build.</summary>
    public static class HearthwitchDataTools
    {
        // Priority 1001 places it right under Setup Project (default 1000).
        [MenuItem("Hearthwitch/Clear Data", false, 1001)]
        public static void ClearData()
        {
            if (!EditorUtility.DisplayDialog("Clear Data",
                    "Erase all saved progress (ingredients, villagers, staffing, buildings and stats)?\nThis cannot be undone.",
                    "Clear Data", "Cancel"))
                return;

            if (EditorApplication.isPlaying && GameServices.Instance != null)
            {
                // Wipe the live profile too, then reload the scene so every screen shows the fresh state.
                GameServices.Instance.Meta.ResetProgress();
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
            else
            {
                SaveSystem.Delete();
            }
            UnityEngine.Debug.Log("Hearthwitch: saved progress cleared.");
        }
    }
}
