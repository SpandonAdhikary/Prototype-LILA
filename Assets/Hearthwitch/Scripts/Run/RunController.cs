using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Hearthwitch
{
    public enum RunState { Starting, Playing, LevelUp, Paused, Victory, Defeat }

    /// <summary>
    /// Run state machine. Owns the clock, kill and ingredient counters, builds the run scene,
    /// handles level-ups, pause and the boss, and ends the run with a banked RunResult.
    /// </summary>
    public class RunController : MonoBehaviour
    {
        public RunState State { get; private set; } = RunState.Starting;
        public float Clock { get; private set; }
        public int Kills { get; private set; }
        public int Herbs { get; private set; }
        public int Mushrooms { get; private set; }
        public int Crystals { get; private set; }
        public RectTransform HudColumn { get; private set; }
        public HUDController Hud { get; private set; }

        EnemySpawner spawner;
        LevelUpManager levelUps;
        LevelUpUI levelUpUI;
        List<Card> currentCards;
        int rerollsLeft;
        PauseUI pauseUI;
        bool bossDefeated, resultBanked;
        Vector2 bossDeathPos;
        float magnetBoostTimer;
        public bool BossDefeated => bossDefeated;

        void Awake()
        {
            Time.timeScale = 1f;
            var services = GameServices.Instance;
            if (services == null) { enabled = false; return; }
            RunContext.Clear();
            RunContext.Db = services.Database;
            RunContext.Cfg = services.Database.balance;
            RunContext.Run = this;
            RunContext.Stats = new PlayerStats(RunContext.Cfg);
            RunContext.Stats.Recompute(services.Meta.GetVillageStatBonuses(), null);
        }

        void Start()
        {
            if (!enabled) return;
            var cfg = RunContext.Cfg;
            var db = RunContext.Db;

            BuildWitch(cfg);
            RunContext.CameraRig = CameraRig.Create(RunContext.Player.transform);

            RunContext.Enemies = new GameObject("EnemyManager").AddComponent<EnemyManager>();
            foreach (var e in db.enemies)
            {
                if (e == null || e.behavior == EnemyBehavior.Boss) continue;
                RunContext.Enemies.Prewarm(e, e.id == "shambler" ? 250 : e.id == "sporeling" ? 60 : 20);
            }
            RunContext.Health.OnRevived += p => RunContext.Enemies.PushAway(p, cfg.revivePushDistance);
            spawner = new EnemySpawner(db.spawnTable) { BossEnabled = true };

            RunContext.Combat = new GameObject("CombatManager").AddComponent<CombatManager>();
            RunContext.Combat.Prewarm(60, 40);
            RunContext.Pickups = new GameObject("PickupManager").AddComponent<PickupManager>();
            RunContext.Pickups.Prewarm(cfg.maxGems);
            RunContext.XP = new XPSystem(cfg);

            var inv = new WeaponInventory(cfg);
            RunContext.Inventory = inv;
            inv.Changed += OnInventoryChanged;
            levelUps = new LevelUpManager(inv, db.weapons, db.passives, cfg, Random.Range(int.MinValue, int.MaxValue));
            rerollsLeft = Mathf.RoundToInt(RunContext.Stats.Get(StatType.Rerolls));

            GameEvents.OnEnemyKilled += OnEnemyKilled;
            GameEvents.OnBossDefeated += OnBossDefeated;
            BuildHud();
            inv.AddWeapon(RunConfig.startingWeapon != null ? RunConfig.startingWeapon : db.startingWeapon);
            if (db.extraStartingWeapons != null)
                foreach (var w in db.extraStartingWeapons) inv.AddWeapon(w);
            State = RunState.Playing;
        }

        void OnInventoryChanged()
        {
            RunContext.Stats.Recompute(GameServices.Instance.Meta.GetVillageStatBonuses(), RunContext.Inventory.Passives);
            RunContext.Health.RefreshMax();
            Hud?.RefreshSlots(RunContext.Inventory);
        }

        public void AddIngredient(PickupType type, int amount)
        {
            if (type == PickupType.Herb) Herbs += amount;
            else if (type == PickupType.Mushroom) Mushrooms += amount;
            else if (type == PickupType.Crystal) Crystals += amount;
        }

        void OnDestroy()
        {
            GameEvents.OnEnemyKilled -= OnEnemyKilled;
            GameEvents.OnBossDefeated -= OnBossDefeated;
            if (RunContext.Run == this)
            {
                RunContext.Clear();
                GameEvents.Clear();
                Enemy.ClearEvents();
            }
            Time.timeScale = 1f;
        }

        void OnEnemyKilled(EnemyDef def, Vector2 pos)
        {
            Kills++;
            if (def.behavior == EnemyBehavior.Boss) bossDeathPos = pos;
        }

        /// <summary>
        /// Boss death: every remaining infected is cured at once (no drops) with a green flash,
        /// spawning stops, the boss reward drops, and the magnet radius triples for 5 s.
        /// </summary>
        void OnBossDefeated()
        {
            if (bossDefeated) return;
            bossDefeated = true;
            spawner.Stopped = true;
            RunContext.Enemies.CureAll();
            var boss = RunContext.Db.spawnTable.boss;
            DropLoot(PickupType.Herb, boss.dropHerbs);
            DropLoot(PickupType.Mushroom, boss.dropMushrooms);
            DropLoot(PickupType.Crystal, boss.dropCrystals);
            var cfg = RunContext.Cfg;
            RunContext.Stats.MagnetBoost = cfg.bossMagnetMultiplier;
            magnetBoostTimer = cfg.bossMagnetSeconds;
            RunContext.Pickups.AttractAll();
            RunContext.CameraRig.Shake(0.35f, 0.25f);
            StartCoroutine(GreenFlash());
        }

        void DropLoot(PickupType type, int count)
        {
            for (int i = 0; i < count; i++)
                RunContext.Pickups.Spawn(type, bossDeathPos + Random.insideUnitCircle * 1.5f, 1);
        }

        System.Collections.IEnumerator GreenFlash()
        {
            var flash = UIKit.Panel(HudColumn, "CureFlash", new Color(0.55f, 1f, 0.55f, 0.6f));
            flash.raycastTarget = false;
            flash.transform.SetAsFirstSibling(); // under the HUD, over the world
            for (float t = 0f; t < 0.8f; t += Time.unscaledDeltaTime)
            {
                flash.color = new Color(0.55f, 1f, 0.55f, 0.6f * (1f - t / 0.8f));
                yield return null;
            }
            Destroy(flash.gameObject);
        }

        void Update()
        {
            if (State != RunState.Playing) return;
            if (RunContext.XP.PendingLevelUps > 0) { OpenLevelUp(); return; }
            float dt = Time.deltaTime;
            Clock += dt;
            spawner.Tick(Clock);
            RunContext.Inventory.Tick(dt);

            if (magnetBoostTimer > 0f)
            {
                magnetBoostTimer -= dt;
                if (magnetBoostTimer <= 0f) RunContext.Stats.MagnetBoost = 1f;
            }
            // Victory needs the boss defeated and the clock at 5:00 ("wait for dawn").
            if (bossDefeated && Clock >= RunContext.Db.spawnTable.victoryTime) EndRun(true);
        }

        // ------------------------------------------------------------------ level-ups

        void OpenLevelUp()
        {
            State = RunState.LevelUp;
            Time.timeScale = 0f;
            VirtualJoystick.Instance?.Release();
            ShowNextCards();
        }

        void ShowNextCards(List<Card> avoid = null)
        {
            var xp = RunContext.XP;
            int reaching = xp.Level - xp.PendingLevelUps + 1;
            currentCards = levelUps.Draw(3, avoid);
            levelUpUI.Show(currentCards, reaching, OnCardPicked, rerollsLeft, OnReroll);
        }

        void OnReroll()
        {
            if (State != RunState.LevelUp || rerollsLeft <= 0) return;
            rerollsLeft--;
            ShowNextCards(currentCards);
        }

        void OnCardPicked(Card card)
        {
            if (State != RunState.LevelUp) return;
            levelUps.Apply(card);
            var xp = RunContext.XP;
            xp.PendingLevelUps = Mathf.Max(0, xp.PendingLevelUps - 1);
            if (xp.PendingLevelUps > 0) { ShowNextCards(); return; }
            levelUpUI.Hide();
            Time.timeScale = 1f;
            State = RunState.Playing;
            RunContext.Health.GrantInvulnerability(RunContext.Cfg.postCardInvuln);
        }

        /// <summary>A random point on the spawn ring around the witch, just outside the screen.</summary>
        public Vector2 RandomRingPoint()
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            return RunContext.Player.Position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * RunContext.Cfg.spawnRingRadius;
        }

        /// <summary>Called by PlayerHealth at 0 HP with no revive left.</summary>
        public void OnPlayerDied() => EndRun(false);

        /// <summary>Builds the RunResult once, banks it in memory, then shows the results screen.</summary>
        void EndRun(bool victory)
        {
            if (State == RunState.Defeat || State == RunState.Victory) return;
            State = victory ? RunState.Victory : RunState.Defeat;
            Time.timeScale = 0f;
            VirtualJoystick.Instance?.Release();
            levelUpUI.Hide();
            pauseUI.Hide();

            var result = new RunResult
            {
                victory = victory,
                seconds = Clock,
                kills = Kills,
                level = RunContext.XP.Level,
                herbs = Herbs, mushrooms = Mushrooms, crystals = Crystals,
                infectedRescued = MetaProgress.RescuedFor(victory, Kills, RunContext.Cfg),
            };
            if (!resultBanked)
            {
                resultBanked = true;
                GameServices.Instance.Meta.ApplyRunResult(result);
                GameEvents.RunEnded(result);
            }
            ResultsUI.Show(HudColumn, result,
                () => { RunConfig.openVillageOnMenu = true; SceneManager.LoadScene(SceneNames.Menu); },
                () => SceneManager.LoadScene(SceneNames.Run));
        }

        // ------------------------------------------------------------------ building

        void BuildWitch(BalanceConfig cfg)
        {
            var root = new GameObject("Witch");
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var body = ShapeLibrary.MakeSprite("Body", ShapeType.Circle, cfg.witchColor, cfg.witchSize, Sorting.Player, visual);
            var hat = ShapeLibrary.MakeSprite("Hat", ShapeType.Triangle, new Color32(0x3C, 0x2A, 0x5E, 0xFF), 1f, Sorting.Player + 1, visual);
            hat.transform.localPosition = new Vector3(0.08f, cfg.witchSize * 0.62f, 0f);
            hat.transform.localScale = new Vector3(cfg.witchSize * 0.65f, cfg.witchSize * 0.6f, 1f);

            // World HP bar: 0.9 u wide, under the witch, not part of the flipped visual.
            var barBg = ShapeLibrary.MakeSprite("HPBack", ShapeType.Square, new Color(0.1f, 0.08f, 0.12f, 0.85f), 1f, Sorting.Overhead, root.transform);
            barBg.transform.localPosition = new Vector3(0f, -cfg.witchSize * 0.5f - 0.18f, 0f);
            barBg.transform.localScale = new Vector3(0.96f, 0.14f, 1f);
            var barFill = ShapeLibrary.MakeSprite("HPFill", ShapeType.Square, new Color32(0xE0, 0x4A, 0x5A, 0xFF), 1f, Sorting.Overhead + 1, root.transform);
            barFill.transform.localPosition = new Vector3(0f, barBg.transform.localPosition.y, 0f);
            barFill.transform.localScale = new Vector3(0.9f, 0.09f, 1f);

            var controller = root.AddComponent<PlayerController>();
            controller.Init(visual);
            var health = root.AddComponent<PlayerHealth>();
            RunContext.Player = controller;
            RunContext.Health = health;
            health.Init(cfg, body, barFill);
            health.HasRevive = GameServices.Instance.Meta.HasRevive();
        }

        void BuildHud()
        {
            HudColumn = UIKit.CreateColumn("HUD", 10);
            VirtualJoystick.Create(HudColumn);

            Hud = HUDController.Create(HudColumn);
            // Pause button, top-left, 96 px. It sits above the joystick so it takes touches first.
            var pause = UIKit.Button(HudColumn, "II", UIKit.Secondary, Pause, 48);
            UIKit.Place((RectTransform)pause.transform, 70, 110, 96, 96);
            levelUpUI = LevelUpUI.Create(HudColumn);
            pauseUI = PauseUI.Create(HudColumn, Resume, () => SceneManager.LoadScene(SceneNames.Menu));
        }

        // ------------------------------------------------------------------ pause

        public void Pause()
        {
            if (State != RunState.Playing) return;
            State = RunState.Paused;
            Time.timeScale = 0f;
            VirtualJoystick.Instance?.Release();
            pauseUI.Show();
        }

        public void Resume()
        {
            if (State != RunState.Paused) return;
            pauseUI.Hide();
            Time.timeScale = 1f;
            State = RunState.Playing;
        }

        // The run pauses when the browser tab or window loses focus or is hidden.
        void OnApplicationFocus(bool focus) { if (!focus) Pause(); }
        void OnApplicationPause(bool paused) { if (paused) Pause(); }

    }
}
