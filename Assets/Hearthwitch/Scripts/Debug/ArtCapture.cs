#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hearthwitch
{
    /// <summary>
    /// Development builds only: a scripted run that screenshots the character art.
    /// Start the player with: --art-capture &lt;dir&gt; [--art-look nohat] [--art-powers]
    /// With --art-powers it instead gives her each power alone at max level, then its evolution, and screenshots them.
    /// It walks her right, stops (settle, idle), lets the horde close in, calls the Stag in early,
    /// circles while it chases and charges, then quits. Level-up cards are taken automatically.
    /// </summary>
    public class ArtCapture : MonoBehaviour
    {
        string dir;
        int shot;
        bool powers;
        Weapon only; // powers mode: the one weapon she holds

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            string d = null; bool noHat = false, pw = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--art-capture" && i + 1 < args.Length) d = args[i + 1];
                if (args[i] == "--art-look" && i + 1 < args.Length) noHat = args[i + 1] == "nohat";
                if (args[i] == "--art-powers") pw = true;
            }
            if (d == null) return;
            Directory.CreateDirectory(d);
            var go = new GameObject("ArtCapture");
            DontDestroyOnLoad(go);
            var c = go.AddComponent<ArtCapture>();
            c.dir = d;
            c.powers = pw;
            var db = GameServices.Instance != null ? GameServices.Instance.Database : null;
            if (db != null && db.balance != null) db.balance.witchLook = noHat ? WitchLook.NoHat : WitchLook.Hat;
            c.StartCoroutine(pw ? c.Powers() : c.Script());
        }

        void Update()
        {
            if (RunContext.Run != null && RunContext.Run.State == RunState.LevelUp) RunContext.Run.DebugPickFirstCard();
            // powers mode: cards may have added weapons; keep only the one on show
            var inv = RunContext.Inventory;
            if (powers && only != null && inv != null && (inv.Weapons.Count != 1 || inv.Weapons[0] != only))
            {
                foreach (var w in inv.Weapons) if (w != only) w.OnRemoved();
                inv.Weapons.Clear(); inv.Weapons.Add(only);
            }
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

        void Give(WeaponDef def)
        {
            var inv = RunContext.Inventory;
            foreach (var w in inv.Weapons) w.OnRemoved();
            inv.Weapons.Clear();
            only = Weapon.Create(def);
            while (!only.IsMaxLevel) only.LevelUp();
            inv.Weapons.Add(only);
        }

        IEnumerator Powers()
        {
            while (SceneManager.GetActiveScene().name != SceneNames.Menu) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            SceneManager.LoadScene(SceneNames.Run);
            while (RunContext.Run == null || RunContext.Run.State != RunState.Playing) yield return null;
            RunContext.Health.GrantInvulnerability(9999f);
            // let the horde gather first
            yield return Walk(Vector2.zero, 8f);
            string[] ids = { "thorn_bolt", "spore_flask", "moonlight_wisps", "dawn_nova", "frostdew_vial", "bramble_ball", "ember_cat" };
            foreach (var id in ids)
            {
                WeaponDef def = null;
                foreach (var w in RunContext.Db.weapons) if (w != null && w.id == id) def = w;
                if (def == null) continue;
                var forms = def.evolvesInto != null ? new[] { def, def.evolvesInto } : new[] { def };
                foreach (var f in forms)
                {
                    // empty-handed for a moment so the last power's clouds clear
                    foreach (var w in RunContext.Inventory.Weapons) w.OnRemoved();
                    RunContext.Inventory.Weapons.Clear();
                    only = null;
                    yield return Walk(Vector2.zero, 4.2f);
                    Give(f);
                    yield return Walk(new Vector2(0.6f, 0.3f), 1.2f, $"{f.id}_a", 1.0f);
                    yield return Walk(Vector2.zero, 1.6f, $"{f.id}_b", 0.5f);
                    yield return Walk(new Vector2(-0.5f, -0.5f), 1.4f, $"{f.id}_c", 1.25f);
                }
            }
            PlayerController.DebugInput = null;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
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
