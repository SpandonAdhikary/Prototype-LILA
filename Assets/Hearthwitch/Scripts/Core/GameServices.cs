using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Hearthwitch
{
    /// <summary>The only singleton. Created before the first scene loads, so Play works from any scene.</summary>
    public class GameServices : MonoBehaviour
    {
        public static GameServices Instance { get; private set; }

        public GameDatabase Database { get; private set; }
        public MetaProgress Meta { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            GameEvents.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            if (Instance != null) return;
            var db = Resources.Load<GameDatabase>(GameDatabase.ResourcePath);
            if (db == null)
            {
                Debug.LogError("Hearthwitch: no GameDatabase in Resources. Run Hearthwitch > Setup Project.");
                return;
            }
            var go = new GameObject("GameServices");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameServices>();
            Instance.Database = db;
            Instance.Meta = new MetaProgress(db);
            Instance.Meta.LoadSaved(); // progress persists between sessions (PlayerPrefs; IndexedDB on WebGL)

            // Black camera behind everything clears the letterbox bars.
            var bars = new GameObject("LetterboxCamera").AddComponent<Camera>();
            bars.transform.SetParent(go.transform);
            bars.depth = -100;
            bars.clearFlags = CameraClearFlags.SolidColor;
            bars.backgroundColor = Color.black;
            bars.cullingMask = 0;

            // One persistent EventSystem using the Input System UI module.
            var es = new GameObject("EventSystem");
            es.transform.SetParent(go.transform);
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        // Save when the page or app is hidden or closed (WebGL needs the flush before the tab goes away).
        void OnApplicationPause(bool paused) { if (paused) Meta?.Save(); }
        void OnApplicationFocus(bool focus) { if (!focus) Meta?.Save(); }
        void OnApplicationQuit() => Meta?.Save();
    }
}
