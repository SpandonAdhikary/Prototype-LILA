using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hearthwitch
{
    /// <summary>Boot scene: GameServices already exists (created before scene load), so go to Menu.</summary>
    public class Bootstrap : MonoBehaviour
    {
        void Start() => SceneManager.LoadScene(SceneNames.Menu);
    }
}
