#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hearthwitch
{
    /// <summary>
    /// Development builds only: a scripted run that screenshots the character art.
    /// Start the player with: --art-capture &lt;dir&gt; [--art-look nohat]
    /// It walks her right, stops (settle, idle), lets the horde close in, calls the Stag in early,
    /// circles while it chases and charges, then quits. Level-up cards are taken automatically.
    /// </summary>
    public class ArtCapture : MonoBehaviour
    {
        string dir;
        int shot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            string d = null; bool noHat = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--art-capture" && i + 1 < args.Length) d = args[i + 1];
                if (args[i] == "--art-look" && i + 1 < args.Length) noHat = args[i + 1] == "nohat";
            }
            if (d == null) return;
            Directory.CreateDirectory(d);
            var go = new GameObject("ArtCapture");
            DontDestroyOnLoad(go);
            var c = go.AddComponent<ArtCapture>();
            c.dir = d;
            var db = GameServices.Instance != null ? GameServices.Instance.Database : null;
            if (db != null && db.balance != null) db.balance.witchLook = noHat ? WitchLook.NoHat : WitchLook.Hat;
            c.StartCoroutine(c.Script());
        }

        void Update()
        {
            if (RunContext.Run != null && RunContext.Run.State == RunState.LevelUp) RunContext.Run.DebugPickFirstCard();
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{shot++:00}_{name}.png"));
            yield return null;
        }

        IEnumerator Walk(Vector2 input, float seconds, string name = null, float shotAt = -1f)
        {
            PlayerController.DebugInput = input;
            float t = 0f; bool taken = false;
            while (t < seconds)
            {
                t += Time.deltaTime;
                if (!taken && name != null && t >= shotAt) { taken = true; yield return Shot(name); }
                yield return null;
            }
        }

        IEnumerator Script()
        {
            while (SceneManager.GetActiveScene().name != SceneNames.Menu) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            SceneManager.LoadScene(SceneNames.Run);
            while (RunContext.Run == null || RunContext.Run.State != RunState.Playing) yield return null;
            yield return new WaitForSeconds(0.5f);

            // her: walk right, down, left; then stop (settle) and stand (idle)
            yield return Walk(Vector2.right, 1.2f, "walk_right", 1.0f);
            yield return Walk(new Vector2(0.7f, -0.7f), 0.8f, "walk_downright", 0.6f);
            yield return Walk(Vector2.down, 0.8f, "walk_down", 0.6f);
            yield return Walk(Vector2.left, 0.8f, "walk_left", 0.6f);
            yield return Walk(Vector2.up, 0.8f, "walk_up", 0.6f);
            yield return Walk(Vector2.zero, 0.2f, "settle", 0.12f);
            yield return Walk(Vector2.zero, 1.2f, "idle", 1.0f);

            // the horde closes in while she stands, then she kites them in a circle
            yield return Walk(Vector2.zero, 6f, "horde_close", 5.8f);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI / 2f;
                yield return Walk(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 1.5f, $"kite_{k}", 1.2f);
            }

            // the Stag, early, a few u away; she can't die from here on
            RunContext.Health.GrantInvulnerability(999f);
            var boss = RunContext.Enemies.Spawn(RunContext.Db.spawnTable.boss, RunContext.Player.Position + new Vector2(0f, 4.5f), 4f);
            BossController.Attach(boss);
            for (int k = 0; k < 12; k++)
            {
                float a = -k * Mathf.PI / 6f;
                yield return Walk(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 0.9f, $"stag_{k:00}", 0.7f);
            }
            PlayerController.DebugInput = null;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
#endif
