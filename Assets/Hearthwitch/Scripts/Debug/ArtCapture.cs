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
    /// With --art-stag it jumps to the Stag: the warning, its arrival, charges, each phase, its death.
    /// With --art-core it screenshots the core loop: hits and kill burns, pickups, her light guttering, a spore, healing, level-up.
    /// It walks her right, stops (settle, idle), lets the horde close in, calls the Stag in early,
    /// circles while it chases and charges, then quits. Level-up cards are taken automatically.
    /// </summary>
    public class ArtCapture : MonoBehaviour
    {
        string dir;
        int shot;
        bool powers;
        Weapon only; // powers mode: the one weapon she holds
        bool holdCards; // ui mode: leave the level-up cards up for a shot

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            string d = null; bool noHat = false, pw = false, core = false, stag = false, vil = false, ui = false, icons = false, evolve = false, surge = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--art-capture" && i + 1 < args.Length) d = args[i + 1];
                if (args[i] == "--art-look" && i + 1 < args.Length) noHat = args[i + 1] == "nohat";
                if (args[i] == "--art-powers") pw = true;
                if (args[i] == "--art-core") core = true;
                if (args[i] == "--art-stag") stag = true;
                if (args[i] == "--art-village") vil = true;
                if (args[i] == "--art-ui") ui = true;
                if (args[i] == "--art-icons") icons = true;
                if (args[i] == "--art-evolve") evolve = true;
                if (args[i] == "--art-surge") surge = true;
            }
            if (d == null) return;
            Directory.CreateDirectory(d);
            var go = new GameObject("ArtCapture");
            DontDestroyOnLoad(go);
            var c = go.AddComponent<ArtCapture>();
            c.dir = d;
            c.powers = pw || core || stag;
            var db = GameServices.Instance != null ? GameServices.Instance.Database : null;
            if (db != null && db.balance != null) db.balance.witchLook = noHat ? WitchLook.NoHat : WitchLook.Hat;
            c.StartCoroutine(surge ? c.Surge() : evolve ? c.Evolve() : icons ? c.Icons() : ui ? c.Ui() : vil ? c.Village() : stag ? c.Stag() : core ? c.Core() : pw ? c.Powers() : c.Script());
        }

        void Update()
        {
            if (!holdCards && RunContext.Run != null && RunContext.Run.State == RunState.LevelUp) RunContext.Run.DebugPickFirstCard();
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

        static void Click(string name)
        {
            var go = GameObject.Find(name);
            var b = go != null ? go.GetComponent<UnityEngine.UI.Button>() : null;
            if (b == null) { Debug.LogError($"ArtCapture: no button {name}"); return; }
            b.onClick.Invoke();
        }

        // every screen of the UI (in memory only: saving is off): title, village HUD and cards, intro, Cauldron and its
        // result, the run HUD, level-up cards, pause and its confirm, the boss bar, results
        IEnumerator Ui()
        {
            while (SceneManager.GetActiveScene().name != SceneNames.Menu) yield return null;
            var meta = GameServices.Instance.Meta;
            var db = GameServices.Instance.Database;
            meta.AutoSave = false;
            yield return new WaitForSecondsRealtime(1.8f);
            yield return Shot("title");
            var v = FindFirstObjectByType<VillageWorld>();
            var menu = FindFirstObjectByType<MenuController>();
            var p = meta.Profile;
            p.runsPlayed = 3; p.population = 14; p.infectedWaiting = 5; p.herbs = 140; p.mushrooms = 30; p.crystals = 6;
            int[] lv = { 2, 1, 1, 0, 0 };
            foreach (var b in db.buildings) { int i = (int)b.id; p.buildingLevels[i] = lv[i]; p.buildingStaff[i] = i == 0 ? MetaProgress.RequiredStaff(b, lv[i]) : 0; }
            var title = GameObject.Find("TitleCanvas");
            if (title != null) title.SetActive(false);
            v.Show(false);
            v.SetControls(true);
            v.Refresh();
            yield return new WaitForSeconds(0.5f);
            yield return Shot("village_hud");
            foreach (var (pos, name) in new[] { (new Vector2(0f, -1.6f), "village_cauldron"), (new Vector2(-3.4f, 1.6f), "village_hearth"), (new Vector2(3.4f, 1.6f), "village_herb"), (new Vector2(3.9f, -5.4f), "village_locked"), (new Vector2(0f, -8.6f), "village_gate") })
            {
                v.DebugGoTo(pos);
                yield return new WaitForSeconds(0.5f);
                yield return Shot(name);
            }
            v.DebugGoTo(new Vector2(0f, -3.2f));
            v.PlayIntro();
            yield return new WaitForSeconds(0.8f);
            yield return Shot("intro");
            v.SetControls(false); v.SetControls(true);
            typeof(MenuController).GetMethod("OpenCauldron", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(menu, null);
            yield return new WaitForSeconds(0.9f);
            yield return Shot("cauldron_pre");
            Click("Button_Brew");
            while (v.Brewing) yield return null;
            yield return new WaitForSecondsRealtime(2.2f);
            yield return Shot("cauldron_result");
            Click("Button_Village");
            yield return new WaitForSeconds(0.4f);

            SceneManager.LoadScene(SceneNames.Run);
            while (RunContext.Run == null || RunContext.Run.State != RunState.Playing) yield return null;
            RunContext.Health.GrantInvulnerability(9999f);
            yield return Walk(Vector2.right, 4f);
            yield return Walk(Vector2.zero, 2f, "run_hud", 1.6f);
            holdCards = true;
            RunContext.XP.Add(RunContext.XP.ToNext);
            while (RunContext.Run.State != RunState.LevelUp) yield return null;
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Shot("levelup");
            // an evolution card, white-hot, beside a normal one (the run's own cards are still what gets picked)
            WeaponDef baseW = null;
            foreach (var w in RunContext.Db.weapons) if (w != null && w.evolvesInto != null) { baseW = w; break; }
            if (baseW != null)
            {
                var e = baseW.evolvesInto;
                var evo = new Card { Type = CardType.Evolution, Weapon = e, Title = e.displayName, LevelText = "Evolution", ShortName = e.shortName, Color = e.color,
                                     Description = $"{baseW.displayName} evolves into {e.displayName}." };
                var plain = new Card { Type = CardType.WeaponUpgrade, Weapon = baseW, Title = baseW.displayName, LevelText = "Lv 2 > 3", ShortName = baseW.shortName, Color = baseW.color,
                                       Description = "More damage.", EvoHint = $"Evolves into {e.displayName}", EvoHintActive = true };
                FindFirstObjectByType<LevelUpUI>().Show(new System.Collections.Generic.List<Card> { evo, plain }, 2, _ => { }, 0, () => { });
                yield return new WaitForSecondsRealtime(1.0f);
                yield return Shot("levelup_evo");
            }
            RunContext.Run.DebugPickFirstCard();
            holdCards = false;
            yield return Walk(Vector2.zero, 0.5f);
            RunContext.Run.Pause();
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Shot("pause");
            Click("Button_Quit run");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("pause_confirm");
            Click("Button_Keep playing");
            RunContext.Run.Resume();
            float bossAt = RunContext.Db.spawnTable.bossTime;
            RunContext.Run.DebugSetClock(bossAt - 0.05f);
            while (RunContext.Enemies.Boss == null) yield return null;
            yield return Walk(Vector2.left, 3f, "boss_bar", 2.6f);
            var boss = RunContext.Enemies.Boss;
            if (boss != null) boss.Hp = boss.MaxHp * 0.6f;
            yield return Walk(Vector2.zero, 0.5f, "boss_bar_hurt", 0.3f);
            typeof(RunController).GetMethod("EndRun", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(RunContext.Run, new object[] { true });
            yield return new WaitForSecondsRealtime(2.8f);
            yield return Shot("results");
            Application.Quit();
        }

        // the evolution moment: Thorn Bolt at its evolve level with Might, a level-up, the Evolution card taken,
        // then the reveal frame by frame, and the burst in the world as play resumes
        IEnumerator Evolve()
        {
            while (SceneManager.GetActiveScene().name != SceneNames.Menu) yield return null;
            GameServices.Instance.Meta.AutoSave = false;
            yield return new WaitForSecondsRealtime(0.5f);
            SceneManager.LoadScene(SceneNames.Run);
            while (RunContext.Run == null || RunContext.Run.State != RunState.Playing) yield return null;
            RunContext.Health.GrantInvulnerability(9999f);
            yield return Walk(Vector2.right, 2.5f);
            WeaponDef baseW = null;
            foreach (var w in RunContext.Db.weapons) if (w != null && w.evolvesInto != null && w.evolutionPassive != null) { baseW = w; break; }
            if (baseW == null) { Debug.LogError("ArtCapture: no evolving weapon"); Application.Quit(); yield break; }
            var inv = RunContext.Inventory;
            if (inv.Get(baseW) == null) inv.AddWeapon(baseW);
            var held = inv.Get(baseW);
            while (held != null && held.Level < baseW.EvolveLevel) inv.LevelWeapon(baseW);
            inv.AddPassive(baseW.evolutionPassive);
            holdCards = true;
            RunContext.XP.Add(RunContext.XP.ToNext);
            while (RunContext.Run.State != RunState.LevelUp) yield return null;
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Shot("evo_cards");
            var reveal = Object.FindAnyObjectByType<EvolutionReveal>();
            if (reveal != null) reveal.DebugHoldAt = 0f;
            RunContext.Run.DebugPickFirstCard();
            // the reveal's own clock is stepped to each moment and held there for the shot, so short beats are caught exactly
            foreach (var at in new[] { 0.1f, 0.3f, 0.5f, 0.75f, 0.95f, 1.15f, 1.33f, 1.41f, 1.45f, 1.5f, 1.6f, 1.72f, 1.95f, 2.6f, 3.5f })
            {
                if (reveal == null) break;
                reveal.DebugHoldAt = at;
                float wait = Time.unscaledTime + 5f;
                while (reveal.DebugClock >= 0f && reveal.DebugClock < at - 0.0001f && Time.unscaledTime < wait) yield return null;
                yield return Shot($"evo_{at:0.00}");
            }
            if (reveal != null)
            {
                reveal.DebugHoldAt = -1f;
                reveal.DebugClose();
                yield return new WaitForSecondsRealtime(0.12f);
                yield return Shot("evo_close");
            }
            holdCards = false;
            while (RunContext.Run.State != RunState.Playing) yield return null;
            yield return Walk(Vector2.zero, 0.1f, "evo_world_a", 0.06f);
            yield return Walk(Vector2.zero, 0.15f, "evo_world_b", 0.14f);
            yield return Walk(Vector2.zero, 0.25f, "evo_world_c", 0.24f);
            yield return Walk(Vector2.zero, 0.7f, "evo_hud", 0.05f);
            yield return Walk(Vector2.zero, 1.2f, "evo_after", 1.0f);
            Application.Quit();
        }

        // the witch's power-up: an evolution taken mid-horde (its reveal closed at once), then the surge frame by frame
        // on its own clock, then an ordinary level-up's mini surge
        IEnumerator Surge()
        {
            while (SceneManager.GetActiveScene().name != SceneNames.Menu) yield return null;
            GameServices.Instance.Meta.AutoSave = false;
            yield return new WaitForSecondsRealtime(0.5f);
            SceneManager.LoadScene(SceneNames.Run);
            while (RunContext.Run == null || RunContext.Run.State != RunState.Playing) yield return null;
            RunContext.Health.GrantInvulnerability(9999f);
            RunContext.Run.DebugSetClock(150f);
            yield return Walk(Vector2.right, 1.5f);
            yield return Walk(Vector2.zero, 4.5f);
            WeaponDef baseW = null;
            foreach (var w in RunContext.Db.weapons) if (w != null && w.evolvesInto != null && w.evolutionPassive != null) { baseW = w; break; }
            if (baseW == null) { Debug.LogError("ArtCapture: no evolving weapon"); Application.Quit(); yield break; }
            var inv = RunContext.Inventory;
            if (inv.Get(baseW) == null) inv.AddWeapon(baseW);
            var held = inv.Get(baseW);
            while (held != null && held.Level < baseW.EvolveLevel) inv.LevelWeapon(baseW);
            inv.AddPassive(baseW.evolutionPassive);
            holdCards = true;
            RunContext.XP.Add(RunContext.XP.ToNext);
            while (RunContext.Run.State != RunState.LevelUp) yield return null;
            yield return new WaitForSecondsRealtime(0.6f);
            var reveal = Object.FindAnyObjectByType<EvolutionReveal>();
            RunContext.Run.DebugPickFirstCard();
            yield return new WaitForSecondsRealtime(0.8f);
            if (reveal != null) reveal.DebugClose();
            // the shockwave's kills can level her up mid-surge: let those cards auto-pick (the surge itself ignores picks)
            holdCards = false;
            WitchSurge ws = null;
            float until = Time.unscaledTime + 5f;
            while (ws == null && Time.unscaledTime < until) { ws = Object.FindAnyObjectByType<WitchSurge>(); yield return null; }
            if (ws == null) { Debug.LogError("ArtCapture: no surge"); Application.Quit(); yield break; }
            ws.DebugHoldAt = 0f;
            yield return null;
            foreach (var at in new[] { 0.1f, 0.3f, 0.5f, 0.75f, 0.95f, 1.1f, 1.3f, 1.45f, 1.65f, 1.78f, 1.85f, 1.97f, 2.02f, 2.08f, 2.2f, 2.4f, 2.8f, 3.4f, 4.2f })
            {
                if (ws == null) break;
                ws.DebugHoldAt = at;
                float wait = Time.unscaledTime + 6f;
                while (ws != null && ws.DebugContext.T < at - 0.0001f && Time.unscaledTime < wait) yield return null;
                yield return Shot($"surge_{at:0.00}");
            }
            if (ws != null) ws.DebugHoldAt = -1f;
            while (ws != null) yield return null;
            holdCards = false;
            yield return Walk(Vector2.zero, 1.0f);
            // an ordinary card: the mini surge
            RunContext.XP.Add(RunContext.XP.ToNext);
            while (RunContext.Run.State != RunState.LevelUp) yield return null;
            while (RunContext.Run.State != RunState.Playing) yield return null;
            WitchSurge mini = null;
            until = Time.unscaledTime + 3f;
            while (mini == null && Time.unscaledTime < until) { mini = Object.FindAnyObjectByType<WitchSurge>(); yield return null; }
            if (mini != null)
            {
                foreach (var at in new[] { 0.04f, 0.12f, 0.25f, 0.5f, 0.9f })
                {
                    if (mini == null) break;
                    mini.DebugHoldAt = at;
                    float wait = Time.unscaledTime + 3f;
                    while (mini != null && mini.DebugContext.T < at - 0.0001f && Time.unscaledTime < wait) yield return null;
                    yield return Shot($"mini_{at:0.00}");
                }
                if (mini != null) mini.DebugHoldAt = -1f;
            }
            yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit();
        }

        // every weapon and passive icon through the game's own UI: level-up cards three at a time (Big icons),
        // then the HUD slots filled twice over (Mini icons), then the pause build
        IEnumerator Icons()
        {
            while (SceneManager.GetActiveScene().name != SceneNames.Menu) yield return null;
            GameServices.Instance.Meta.AutoSave = false;
            yield return new WaitForSecondsRealtime(0.5f);
            SceneManager.LoadScene(SceneNames.Run);
            while (RunContext.Run == null || RunContext.Run.State != RunState.Playing) yield return null;
            RunContext.Health.GrantInvulnerability(9999f);
            var db = RunContext.Db;
            yield return Walk(Vector2.zero, 0.5f);

            var cards = new System.Collections.Generic.List<Card>();
            foreach (var w in db.weapons)
                if (w != null) cards.Add(new Card { Type = w.isEvolution ? CardType.Evolution : CardType.NewWeapon, Weapon = w, Title = w.displayName, LevelText = "New",
                                                    ShortName = w.shortName, Color = w.color, Description = w.levels != null && w.levels.Length > 0 ? w.levels[0].cardText : "" });
            foreach (var pd in db.passives)
                if (pd != null) cards.Add(new Card { Type = CardType.NewPassive, Passive = pd, Title = pd.displayName, LevelText = "New", ShortName = pd.shortName, Color = pd.color, Description = pd.cardText });
            holdCards = true;
            var ui = FindFirstObjectByType<LevelUpUI>();
            for (int i = 0; i < cards.Count; i += 3)
            {
                var three = cards.GetRange(i, Mathf.Min(3, cards.Count - i));
                ui.Show(three, 0, _ => { }, 0, () => { });
                yield return new WaitForSecondsRealtime(1.0f);
                yield return Shot($"icons_cards_{i / 3}");
            }
            ui.Hide();
            holdCards = false;

            var inv = RunContext.Inventory;
            var baseW = new System.Collections.Generic.List<WeaponDef>();
            var evoW = new System.Collections.Generic.List<WeaponDef>();
            foreach (var w in db.weapons) if (w != null) (w.isEvolution ? evoW : baseW).Add(w);
            for (int round = 0; round < 2; round++)
            {
                foreach (var w in inv.Weapons) w.OnRemoved();
                inv.Weapons.Clear();
                inv.Passives.Clear();
                foreach (var w in round == 0 ? baseW : evoW) inv.AddWeapon(w);
                for (int k = 0; k < db.passives.Length; k++)
                    if (db.passives[k] != null && (round == 0 ? k < 6 : k >= db.passives.Length - 6)) inv.AddPassive(db.passives[k]);
                yield return Walk(Vector2.zero, 0.6f, $"icons_hud_{round}", 0.5f);
            }
            RunContext.Run.Pause();
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Shot("icons_pause");
            Application.Quit();
        }

        // the refuge in three states (in memory only: saving is off): day 0, part rebuilt, all rebuilt; she walks it
        IEnumerator Village()
        {
            while (SceneManager.GetActiveScene().name != SceneNames.Menu) yield return null;
            yield return new WaitForSecondsRealtime(0.8f);
            var meta = GameServices.Instance.Meta;
            var db = GameServices.Instance.Database;
            meta.AutoSave = false;
            var v = FindFirstObjectByType<VillageWorld>();
            var title = GameObject.Find("TitleCanvas");
            if (title != null) title.SetActive(false);
            v.Show(false);
            v.SetControls(true);
            var p = meta.Profile;
            void State(int runs, int pop, int inf, int[] lv, bool staffed)
            {
                p.runsPlayed = runs; p.population = pop; p.infectedWaiting = inf;
                foreach (var b in db.buildings)
                {
                    int i = (int)b.id;
                    p.buildingLevels[i] = lv[i];
                    p.buildingStaff[i] = staffed || i == 0 ? MetaProgress.RequiredStaff(b, lv[i]) : 0;
                }
                v.Refresh();
            }
            IEnumerator At(Vector2 pos, string name, Vector2 walk = default)
            {
                v.DebugGoTo(pos);
                PlayerController.DebugInput = walk;
                yield return new WaitForSeconds(walk == Vector2.zero ? 0.6f : 0.45f);
                yield return Shot(name);
                PlayerController.DebugInput = Vector2.zero;
            }
            State(0, 0, 0, new[] { 0, 0, 0, 0, 0 }, false);
            yield return At(new Vector2(0f, -1.6f), "day0_cauldron");
            yield return At(new Vector2(0f, -8.6f), "day0_gate");
            yield return At(new Vector2(-3.6f, 2f), "day0_west");
            yield return At(new Vector2(0f, 6f), "day0_north");
            State(3, 14, 5, new[] { 2, 1, 1, 0, 0 }, false);
            yield return At(new Vector2(0f, -1.6f), "mid_cauldron");
            yield return At(new Vector2(-3.4f, 1.6f), "mid_hearth", Vector2.right);
            yield return At(new Vector2(3.4f, 1.6f), "mid_herb", Vector2.down);
            yield return At(new Vector2(-3.8f, -5.2f), "mid_apoth");
            // the brew: 3 of the 5 waiting cured (the profile holds the result, as after CauldronUI.Brew)
            State(3, 17, 2, new[] { 2, 1, 1, 0, 0 }, false);
            v.PlayBrew(3, 5, null);
            float[] bAt = { 0.3f, 0.65f, 1.0f, 1.4f, 2.2f, 2.75f, 2.95f, 3.2f, 3.45f, 3.75f, 4.1f, 4.6f, 5.3f, 6.2f };
            float prev = 0f;
            for (int i = 0; i < bAt.Length; i++) { yield return new WaitForSeconds(bAt[i] - prev); prev = bAt[i]; yield return Shot($"brew_{i:00}"); }
            while (v.Brewing) yield return null;
            yield return At(new Vector2(0f, -1.6f), "brew_after");
            // rebuilds: the Moon Well's ruin rebuilt (0 -> 1), the Hearth up a level (2 -> 3)
            State(3, 30, 2, new[] { 2, 1, 1, 1, 0 }, false);
            v.DebugGoTo(new Vector2(3.4f, -2.2f));
            yield return new WaitForSeconds(0.3f);
            v.DebugRaise(3);
            prev = 0f;
            foreach (var t in new[] { 0.04f, 0.12f, 0.25f, 0.45f, 0.8f }) { yield return new WaitForSeconds(t - prev); prev = t; yield return Shot($"raise_moon_{t:0.00}"); }
            State(3, 30, 2, new[] { 3, 1, 1, 1, 0 }, false);
            v.DebugGoTo(new Vector2(-3.4f, 1.6f));
            yield return new WaitForSeconds(0.3f);
            v.DebugRaise(0);
            prev = 0f;
            foreach (var t in new[] { 0.06f, 0.2f, 0.5f }) { yield return new WaitForSeconds(t - prev); prev = t; yield return Shot($"raise_hearth_{t:0.00}"); }
            State(9, 200, 3, new[] { 3, 3, 3, 3, 3 }, true);
            yield return At(new Vector2(0f, -1.6f), "late_cauldron");
            yield return At(new Vector2(-3.6f, 1.6f), "late_west", Vector2.left);
            yield return At(new Vector2(3.6f, 1.6f), "late_east");
            yield return At(new Vector2(-3.9f, -5.4f), "late_southwest");
            yield return At(new Vector2(3.9f, -5.4f), "late_southeast", Vector2.up);
            yield return At(new Vector2(0f, 6.2f), "late_north");
            yield return At(new Vector2(0f, -8.6f), "late_gate", Vector2.down);
            Application.Quit();
        }

        IEnumerator Stag()
        {
            while (SceneManager.GetActiveScene().name != SceneNames.Menu) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            SceneManager.LoadScene(SceneNames.Run);
            while (RunContext.Run == null || RunContext.Run.State != RunState.Playing) yield return null;
            RunContext.Health.GrantInvulnerability(9999f);
            WeaponDef bolt = null;
            foreach (var w in RunContext.Db.weapons) if (w != null && w.id == "thorn_bolt") bolt = w;
            if (bolt != null) Give(bolt);
            yield return Walk(Vector2.zero, 5f);
            // the warning, then its arrival
            float bossAt = RunContext.Db.spawnTable.bossTime;
            RunContext.Run.DebugSetClock(bossAt - RunContext.Cfg.bossWarningSeconds + 0.5f);
            yield return Walk(Vector2.zero, 1.6f, "warning_a", 0.3f);
            yield return Walk(Vector2.zero, 0.6f, "warning_b", 0.55f);
            RunContext.Run.DebugSetClock(bossAt - 0.05f);
            while (RunContext.Enemies.Boss == null) yield return null;
            yield return Walk(Vector2.zero, 0.12f, "arrive_a", 0.08f);
            yield return Walk(Vector2.zero, 0.25f, "arrive_b", 0.2f);
            yield return Walk(Vector2.zero, 0.4f, "arrive_c", 0.35f);
            yield return Walk(Vector2.zero, 1.0f, "arrive_d", 0.9f);
            // phase 1: chase, the lane, the charge, spore fans; she circles
            for (int i = 0; i < 18; i++) yield return Walk(new Vector2(Mathf.Cos(i * 0.5f), Mathf.Sin(i * 0.5f)), 0.3f, $"p1_{i:00}", 0.28f);
            var boss = RunContext.Enemies.Boss;
            // phase 2: the break, buds and summons, bursts
            if (boss != null) boss.Hp = boss.MaxHp * 0.55f;
            yield return Walk(Vector2.zero, 0.12f, "p2_break_a", 0.06f);
            yield return Walk(Vector2.zero, 0.3f, "p2_break_b", 0.25f);
            for (int i = 0; i < 22; i++) yield return Walk(new Vector2(Mathf.Cos(i * 0.45f + 2f), Mathf.Sin(i * 0.45f + 2f)), 0.3f, $"p2_{i:00}", 0.28f);
            // phase 3: the big break, rings, mines
            boss = RunContext.Enemies.Boss;
            if (boss != null) boss.Hp = boss.MaxHp * 0.2f;
            yield return Walk(Vector2.zero, 0.15f, "p3_break", 0.1f);
            for (int i = 0; i < 16; i++) yield return Walk(new Vector2(Mathf.Cos(i * 0.5f + 4f), Mathf.Sin(i * 0.5f + 4f)), 0.3f, $"p3_{i:00}", 0.28f);
            // the rib arena's wall, up close
            yield return Walk(Vector2.left, 2.2f, "wall", 2.1f);
            // its death
            boss = RunContext.Enemies.Boss;
            if (boss != null) boss.TakeDamage(new DamageInfo { amount = 1e7f });
            PlayerController.DebugInput = Vector2.zero;
            yield return Walk(Vector2.zero, 0.1f, "death_a", 0.05f);
            yield return Walk(Vector2.zero, 0.25f, "death_b", 0.2f);
            yield return Walk(Vector2.zero, 0.35f, "death_c", 0.3f);
            yield return Walk(Vector2.zero, 0.5f, "death_d", 0.45f);
            PlayerController.DebugInput = null;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        IEnumerator Core()
        {
            while (SceneManager.GetActiveScene().name != SceneNames.Menu) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            SceneManager.LoadScene(SceneNames.Run);
            while (RunContext.Run == null || RunContext.Run.State != RunState.Playing) yield return null;
            yield return Walk(Vector2.zero, 7f);
            WeaponDef bolt = null;
            foreach (var w in RunContext.Db.weapons) if (w != null && w.id == "thorn_bolt") bolt = w;
            if (bolt != null) Give(bolt);
            // the pickups lineup, below her
            Vector2 at = RunContext.Player.Position;
            var kinds = new[] { PickupType.Herb, PickupType.Mushroom, PickupType.Crystal, PickupType.Honey };
            for (int i = 0; i < kinds.Length; i++) RunContext.Pickups.Spawn(kinds[i], at + new Vector2(-1.8f + i * 1.2f, -2.4f), 1);
            for (int i = 0; i < 3; i++) RunContext.Pickups.SpawnGem(at + new Vector2(-1.2f + i * 1.2f, -3.2f), new[] { 1, 3, 6 }[i]);
            yield return Walk(Vector2.zero, 0.5f, "pickups", 0.45f);
            // hits, sparks and kill burns, in quick succession
            for (int i = 0; i < 10; i++) yield return Walk(Vector2.zero, 0.27f, $"fight_{i}", 0.25f);
            // her light gutters when she is hit
            RunContext.Health.TakeDamage(5f);
            yield return Walk(Vector2.zero, 0.4f, "gutter", 0.12f);
            RunContext.Health.GrantInvulnerability(9999f);
            // a Spitter's spore flying in
            at = RunContext.Player.Position;
            RunContext.Combat.FireEnemyShot(at + new Vector2(3.5f, 1.2f), new Vector2(-3.5f, -1.2f), 3f, 0f, 3f);
            yield return Walk(Vector2.zero, 0.5f, "spore", 0.4f);
            yield return Walk(Vector2.zero, 0.8f, "spore_hit", 0.75f);
            // honey: the pool swells, gold sparks rise
            RunContext.Pickups.Spawn(PickupType.Honey, RunContext.Player.Position + new Vector2(0.4f, 0f), 1);
            yield return Walk(Vector2.zero, 0.7f, "heal", 0.3f);
            // level-up: pillar, floor ring, stars (cards are auto-picked)
            RunContext.XP.Add(RunContext.XP.ToNext - RunContext.XP.Xp);
            yield return Walk(Vector2.zero, 1.2f, "levelup_a", 0.15f);
            RunContext.XP.Add(RunContext.XP.ToNext - RunContext.XP.Xp);
            yield return Walk(Vector2.zero, 1.2f, "levelup_b", 0.45f);
            for (int i = 0; i < 6; i++) yield return Walk(new Vector2(0.6f, 0.3f), 0.4f, $"kite_{i}", 0.38f);
            PlayerController.DebugInput = null;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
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
