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
        EvolutionReveal evolutionReveal;
        readonly List<WeaponDef> pendingEvolutions = new List<WeaponDef>(); // base weapons whose evolution lands in the world on resume
        List<Card> currentCards;
        int rerollsLeft;
        PauseUI pauseUI;
        bool bossDefeated, resultBanked, bossWarned;
        int levelAtBoss, xpAtBoss;
        GameObject warningUI, arenaWall;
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
            WitchSurge.PlayedThisRun = 0;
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
            GameEvents.OnBossSpawned += OnBossSpawned;
            BuildHud();
            inv.AddWeapon(RunConfig.startingWeapon != null ? RunConfig.startingWeapon : db.startingWeapon);
            if (db.extraStartingWeapons != null)
                foreach (var w in db.extraStartingWeapons) inv.AddWeapon(w);
            AddFamiliarFromShelter(db, inv);
            State = RunState.Playing;
        }

        /// <summary>Ember the Cat joins only while the Cat Shelter is working; its level is the Shelter's active level.</summary>
        static void AddFamiliarFromShelter(GameDatabase db, WeaponInventory inv)
        {
            int shelter = GameServices.Instance.Meta.GetActiveLevel(BuildingId.CatShelter); // staffed level only
            if (shelter <= 0) return;
            foreach (var w in db.weapons)
            {
                if (w == null || w.usesSlot || w.behavior != WeaponBehavior.Familiar) continue;
                inv.AddWeapon(w);
                inv.Get(w)?.SetLevel(shelter);
                break;
            }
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
            GameEvents.OnBossSpawned -= OnBossSpawned;
            if (RunContext.Run == this)
            {
                RunContext.Clear();
                GameEvents.Clear();
                Enemy.ClearEvents();
            }
            Time.timeScale = 1f;
        }

        void OnEnemyKilled(EnemyDef def, Vector2 pos) => Kills++;

        /// <summary>Records level and XP when the boss arrives, to tune the XP curve (target: level 30 to 35).</summary>
        void OnBossSpawned()
        {
            levelAtBoss = RunContext.XP.Level;
            xpAtBoss = RunContext.XP.TotalXp;
            Debug.Log($"Hearthwitch: boss arrived at {UIKit.Clock(Clock)} with the witch at level {levelAtBoss} ({xpAtBoss} XP, {Kills} kills).");
            FormArena();
        }

        /// <summary>
        /// Locks the witch and boss in a rectangular arena (bigger than the screen; walls block): regular enemies are cured (their XP flies to the
        /// witch), normal spawning stops, and the boss is moved inside. Its own summons are the only adds.
        /// </summary>
        void FormArena()
        {
            if (warningUI != null) Destroy(warningUI);
            var cfg = RunContext.Cfg;
            spawner.Stopped = true;
            RunContext.ArenaActive = true;
            RunContext.ArenaCenter = RunContext.Player.Position;
            RunContext.ArenaHalfSize = cfg.arenaSize * 0.5f;

            RunContext.Enemies.CureAllExceptBoss();
            RunContext.Pickups.AttractAll();
            if (!StagLooks.On) StartCoroutine(GreenFlash());
            RunContext.CameraRig.Shake(0.4f, 0.25f);

            var boss = RunContext.Enemies.Boss;
            if (boss != null)
                boss.Pos = RunContext.ArenaCenter + Vector2.up * Mathf.Clamp(cfg.arenaSize.y * 0.5f - boss.Radius - 1f, 1f, 5f); // on screen
            if (StagLooks.On)
            {
                // it erupts, the rib arena bursts up round her, her gold light answers (instead of the walls and the green flash)
                StagLooks.Arrive(RunContext.ArenaCenter, cfg.arenaSize * 0.5f, boss != null ? boss.Pos : RunContext.ArenaCenter, RunContext.Player.Position);
                return;
            }

            // Glowing rectangular wall: four bars on the edges.
            var root = new GameObject("ArenaWall").transform;
            root.position = RunContext.ArenaCenter;
            const float Thick = 0.18f;
            Vector2 half = cfg.arenaSize * 0.5f;
            var wallColor = new Color32(0xE0, 0x50, 0x50, 0xD0);
            void Bar(Vector2 offset, Vector2 size)
            {
                var bar = ShapeLibrary.MakeSprite("Wall", ShapeType.Square, wallColor, 1f, Sorting.Overhead, root);
                bar.transform.localPosition = offset;
                bar.transform.localScale = new Vector3(size.x, size.y, 1f);
            }
            Bar(new Vector2(0f, half.y), new Vector2(cfg.arenaSize.x + Thick, Thick));
            Bar(new Vector2(0f, -half.y), new Vector2(cfg.arenaSize.x + Thick, Thick));
            Bar(new Vector2(-half.x, 0f), new Vector2(Thick, cfg.arenaSize.y + Thick));
            Bar(new Vector2(half.x, 0f), new Vector2(Thick, cfg.arenaSize.y + Thick));
            arenaWall = root.gameObject;
        }

        /// <summary>"Something is approaching" banner with a slow red pulse, until the boss arrives.</summary>
        System.Collections.IEnumerator BossWarning()
        {
            warningUI = new GameObject("BossWarning", typeof(RectTransform));
            warningUI.transform.SetParent(HudColumn, false);
            UIKit.Stretch((RectTransform)warningUI.transform);
            warningUI.transform.SetAsFirstSibling(); // under the HUD and joystick
            var tint = UIKit.Panel(warningUI.transform, "Tint", new Color(0.8f, 0.1f, 0.1f, 0f));
            tint.raycastTarget = false;
            var text = UIKit.Text(warningUI.transform, "Something is approaching...", 76, new Color32(0xFF, 0x7A, 0x7A, 0xFF), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(text.rectTransform, 540, 640, 1040, 140);
            var shadow = text.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0, 0, 0, 0.85f);
            shadow.effectDistance = new Vector2(4, -4);
            float t = 0f;
            while (warningUI != null)
            {
                t += Time.deltaTime; // scaled: holds while paused or picking cards
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f);
                // StagLooks: the Blight's violet on a heartbeat (no red); otherwise the original red pulse
                if (StagLooks.On) { float beat = Mathf.Pow(1f - Mathf.Repeat(t, 1f), 2f); tint.color = new Color(0.51f, 0f, 0.61f, 0.06f + 0.12f * beat); text.color = new Color(0.94f, 0.72f, 1f, 0.6f + 0.4f * beat); yield return null; continue; }
                tint.color = new Color(0.8f, 0.1f, 0.1f, 0.08f + 0.1f * pulse);
                var c = text.color; c.a = 0.55f + 0.45f * pulse; text.color = c;
                yield return null;
            }
        }

        /// <summary>
        /// Boss death ends the run in victory (Nov 10 request: no waiting for 5:00). Every remaining
        /// infected is cured at once with a green flash, spawning stops, the boss reward goes straight
        /// into the run's haul, and the results screen follows after a short pause.
        /// </summary>
        void OnBossDefeated()
        {
            if (bossDefeated) return;
            bossDefeated = true;
            spawner.Stopped = true;
            RunContext.ArenaActive = false;
            if (arenaWall != null) Destroy(arenaWall);
            RunContext.Enemies.CureAll();
            var boss = RunContext.Db.spawnTable.boss;
            Herbs += boss.dropHerbs;
            Mushrooms += boss.dropMushrooms;
            Crystals += boss.dropCrystals;
            RunContext.Pickups.AttractAll(); // anything already on the ground flies in during the pause
            RunContext.CameraRig.Shake(0.35f, 0.25f);
            if (!StagLooks.On) StartCoroutine(GreenFlash());
            StartCoroutine(VictoryAfter(1.5f));
        }

        System.Collections.IEnumerator VictoryAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds); // scaled: a pause or level-up holds it
            EndRun(true);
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
            if (!bossWarned && Clock >= RunContext.Db.spawnTable.bossTime - RunContext.Cfg.bossWarningSeconds)
            {
                bossWarned = true;
                StartCoroutine(BossWarning());
            }
            spawner.Tick(Clock);
            RunContext.Inventory.Tick(dt);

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
            levelUps.PlayerLevel = reaching;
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
            if (State != RunState.LevelUp || evolutionReveal.IsPlaying || WitchSurge.IsHolding) return;
            levelUps.Apply(card);
            var xp = RunContext.XP;
            xp.PendingLevelUps = Mathf.Max(0, xp.PendingLevelUps - 1);
            if (card.Type == CardType.Evolution && card.Weapon != null && card.Weapon.evolvesInto != null)
            {
                // the evolution gets its own moment over the frozen run, then a gold burst round her as play resumes
                levelUpUI.Hide();
                pendingEvolutions.Add(card.Weapon);
                evolutionReveal.Play(card.Weapon, () => AfterPick(true));
                return;
            }
            AfterPick();
        }

        void AfterPick(bool afterReveal = false)
        {
            levelUpUI.ReadyDelay = afterReveal ? 0.5f : 0.25f;
            if (RunContext.XP.PendingLevelUps > 0) { ShowNextCards(); return; }
            levelUpUI.Hide();
            if (pendingEvolutions.Count > 0 && RunContext.Player != null)
            {
                // she powers up in the world over the still-frozen run; play resumes at the burst
                var last = pendingEvolutions[pendingEvolutions.Count - 1];
                EvoContext.AccentFor(last.id, out var light, out var mid, out var dark);
                var landed = new List<WeaponDef>(pendingEvolutions);
                pendingEvolutions.Clear();
                var kind = WitchSurge.PlayedThisRun == 0 ? SurgeKind.Full : SurgeKind.Repeat;
                WitchSurge.Play(kind, light, mid, dark, () => Resume(landed));
                return;
            }
            Resume(null);
            // an ordinary card: a short flare round her as play restarts (nothing frozen)
            WitchSurge.Play(SurgeKind.Mini, SurgeContext.TealLight, SurgeContext.Teal, SurgeContext.TealDark, null);
        }

        /// <summary>Time runs again; evolved weapons flare in their HUD slots; her grace period starts.</summary>
        void Resume(List<WeaponDef> evolved)
        {
            if (State == RunState.Defeat || State == RunState.Victory) return;
            Time.timeScale = 1f;
            State = RunState.Playing;
            float grace = RunContext.Cfg.postCardInvuln;
            if (evolved != null)
                foreach (var from in evolved)
                {
                    if (from == null || from.evolvesInto == null) continue;
                    EvoContext.AccentFor(from.id, out var light, out var mid, out _);
                    EvoHudFlare.Play(Hud != null ? Hud.WeaponSlot(from.evolvesInto.id) : null, light, mid);
                    grace = RunContext.Cfg.postCardInvuln + 1f;
                }
            RunContext.Health.GrantInvulnerability(grace);
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>Art capture: takes the first level-up card so a scripted run never stalls (development builds only).</summary>
        /// <summary>Art capture: jumps the run clock (to reach the boss quickly).</summary>
        public void DebugSetClock(float seconds) => Clock = seconds;

        public void DebugPickFirstCard()
        {
            if (State == RunState.LevelUp && currentCards != null && currentCards.Count > 0) OnCardPicked(currentCards[0]);
        }
#endif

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
                levelAtBoss = levelAtBoss, xpAtBoss = xpAtBoss,
                herbs = Herbs, mushrooms = Mushrooms, crystals = Crystals,
                infectedRescued = MetaProgress.RescuedFor(victory, Kills, RunContext.Cfg),
            };
            if (!resultBanked)
            {
                resultBanked = true;
                GameServices.Instance.Meta.ApplyRunResult(result);
                GameEvents.RunEnded(result);
            }
            if (victory) RunContext.Fx?.Sparkle(RunContext.Player.Position, UIKit.Gold);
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
            var sheet = cfg.useCharacterArt ? CharacterSheet.Load(cfg.witchLook == WitchLook.NoHat ? "witch_nohat" : "witch_hat") : null;
            SpriteRenderer body;
            if (sheet != null)
            {
                // the baked witch: feet on her position, every facing drawn (no mirroring)
                body = new GameObject("Body").AddComponent<SpriteRenderer>();
                body.transform.SetParent(visual, false);
                body.sortingOrder = Sorting.Player;
                body.sharedMaterial = SpriteFx.Witch;
                body.color = SpriteFx.None;
            }
            else
            {
                body = ShapeLibrary.MakeSprite("Body", ShapeType.Circle, cfg.witchColor, cfg.witchSize, Sorting.Player, visual);
                var hat = ShapeLibrary.MakeSprite("Hat", ShapeType.Triangle, new Color32(0x3C, 0x2A, 0x5E, 0xFF), 1f, Sorting.Player + 1, visual);
                hat.transform.localPosition = new Vector3(0.08f, cfg.witchSize * 0.62f, 0f);
                hat.transform.localScale = new Vector3(cfg.witchSize * 0.65f, cfg.witchSize * 0.6f, 1f);
            }

            // World HP bar: 0.9 u wide, under the witch, not part of the flipped visual. Witch Teal in four
            // segments on Iron Char with a light border (the art bible's combat HUD), a bone "damage chip" behind
            // the fill that lags each hit, and a Teal / Flame White blink below 30% (HpBarChip; never red).
            float barY = -cfg.witchSize * 0.5f - 0.18f;
            var barRim = ShapeLibrary.MakeSprite("HPRim", ShapeType.Square, new Color32(0xC8, 0xBC, 0xA0, 0xE6), 1f, Sorting.Overhead - 1, root.transform);
            barRim.transform.localPosition = new Vector3(0f, barY, 0f);
            barRim.transform.localScale = new Vector3(1.0f, 0.18f, 1f);
            var barBg = ShapeLibrary.MakeSprite("HPBack", ShapeType.Square, UIKit.IronChar, 1f, Sorting.Overhead, root.transform);
            barBg.transform.localPosition = new Vector3(0f, barY, 0f);
            barBg.transform.localScale = new Vector3(0.96f, 0.14f, 1f);
            var barChip = ShapeLibrary.MakeSprite("HPChip", ShapeType.Square, UIKit.ParchmentColor, 1f, Sorting.Overhead + 1, root.transform);
            barChip.transform.localPosition = new Vector3(0f, barY, 0f);
            barChip.transform.localScale = new Vector3(0.9f, 0.09f, 1f);
            var barFill = ShapeLibrary.MakeSprite("HPFill", ShapeType.Square, UIKit.WitchTeal, 1f, Sorting.Overhead + 2, root.transform);
            barFill.transform.localPosition = new Vector3(0f, barY, 0f);
            barFill.transform.localScale = new Vector3(0.9f, 0.09f, 1f);
            for (int i = 1; i < 4; i++)
            {
                var tick = ShapeLibrary.MakeSprite("HPTick", ShapeType.Square, UIKit.IronChar, 1f, Sorting.Overhead + 3, root.transform);
                tick.transform.localPosition = new Vector3(-0.45f + 0.225f * i, barY, 0f);
                tick.transform.localScale = new Vector3(0.03f, 0.09f, 1f);
            }
            barChip.gameObject.AddComponent<HpBarChip>().Init(barFill, barChip);

            var controller = root.AddComponent<PlayerController>();
            controller.Init(visual);
            var health = root.AddComponent<PlayerHealth>();
            if (sheet != null)
            {
                controller.FlipVisual = false;
                health.FlashColor = SpriteFx.FlashB;
                WitchAnimator.Attach(root, sheet, body, controller);
            }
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
            // Pause button: a small iron button, 120 units (the touch-target floor), top-left on the HUD band.
            // It sits above the joystick so it takes touches first.
            var pause = UIKit.Button(HudColumn, "II", UIKit.Secondary, Pause, 50);
            UIKit.Place((RectTransform)pause.transform, 76, 108, 120, 120);
            levelUpUI = LevelUpUI.Create(HudColumn);
            evolutionReveal = EvolutionReveal.Create(HudColumn);
            RunContext.Fx = FxManager.Create(HudColumn, RunContext.CameraRig.Cam);
            BurnRunner.Ensure(); // the core-loop feel: burns, her light pool, healing and level-up
            pauseUI = PauseUI.Create(HudColumn, Resume, () => { RunConfig.openVillageOnMenu = true; SceneManager.LoadScene(SceneNames.Menu); }); // quit to the village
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

    /// <summary>
    /// The witch's overhead HP bar feel: a bone "damage chip" behind the Witch Teal fill keeps the lost HP for
    /// 0.35 s after the last hit, then catches up; below 30% HP the fill blinks Witch Teal / Flame White at 2 Hz
    /// (never red). Reads the fill's scale, which PlayerHealth sets (0.9 u at full).
    /// </summary>
    public class HpBarChip : MonoBehaviour
    {
        const float FullWidth = 0.9f, Hold = 0.35f, CatchUp = 1.5f, LowHp = 0.3f;
        SpriteRenderer fill, chip;
        float shown = 1f, last = 1f, holdUntil, drawn = -1f;
        bool white;

        public void Init(SpriteRenderer hpFill, SpriteRenderer hpChip)
        {
            fill = hpFill;
            chip = hpChip;
            Draw();
        }

        void LateUpdate()
        {
            if (fill == null || chip == null) return;
            float now = Time.unscaledTime;
            float f = Mathf.Clamp01(fill.transform.localScale.x / FullWidth);
            if (f < last - 0.0001f) holdUntil = now + Hold; // each hit resets the hold
            last = f;
            if (f >= shown) shown = f;
            else if (now >= holdUntil) shown = Mathf.MoveTowards(shown, f, CatchUp * Time.unscaledDeltaTime);
            Draw();
            bool blink = f > 0f && f < LowHp && Mathf.Repeat(now, 0.5f) >= 0.25f;
            if (blink != white)
            {
                white = blink;
                fill.color = blink ? UIKit.FlameWhite : UIKit.WitchTeal;
            }
        }

        void Draw()
        {
            if (Mathf.Approximately(shown, drawn)) return;
            drawn = shown;
            var t = chip.transform;
            t.localScale = new Vector3(FullWidth * shown, t.localScale.y, 1f);
            t.localPosition = new Vector3(-FullWidth * 0.5f + FullWidth * 0.5f * shown, t.localPosition.y, 0f);
        }
    }
}
