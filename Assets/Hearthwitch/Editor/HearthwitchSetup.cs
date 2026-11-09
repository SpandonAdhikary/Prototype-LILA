using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hearthwitch.EditorTools
{
    /// <summary>
    /// One-click project setup for the Hearthwitch prototype. Safe to run again:
    /// data assets that already exist are left alone so tuning is never lost
    /// (use "Rebuild Data Assets" to reset them to the GDD values).
    /// </summary>
    public static class HearthwitchSetup
    {
        const string Root = "Assets/Hearthwitch";
        const string DataDir = Root + "/Data";
        const string SceneDir = Root + "/Scenes";
        const string ResourcesDir = Root + "/Resources";
        const string OldGameplayScene = "Assets/Scenes/Gameplay.unity";

        static string ScenePath(string name) => $"{SceneDir}/{name}.unity";

        [MenuItem("Hearthwitch/Setup Project")]
        public static void SetupProject() => Run(false);

        [MenuItem("Hearthwitch/Rebuild Data Assets (overwrites tuning)")]
        public static void RebuildData()
        {
            if (EditorUtility.DisplayDialog("Rebuild data assets",
                    "Reset every Hearthwitch data asset to the GDD values? Tuning changes are lost.", "Rebuild", "Cancel"))
                BuildData(true);
        }

        /// <summary>Entry point for automation (no dialogs).</summary>
        public static string Run(bool overwriteData)
        {
            EnsureFolder(Root); EnsureFolder(DataDir); EnsureFolder(SceneDir); EnsureFolder(ResourcesDir);
            ConfigureProject();
            BuildData(overwriteData);
            BuildScenes();
            AssetDatabase.SaveAssets();
            return "Hearthwitch setup complete";
        }

        // ------------------------------------------------------------------ project

        static void ConfigureProject()
        {
            Physics2D.gravity = Vector2.zero;
            PlayerSettings.companyName = "Hearthwitch";
            PlayerSettings.productName = "Hearthwitch";
            PlayerSettings.defaultWebScreenWidth = 540;
            PlayerSettings.defaultWebScreenHeight = 960;
            PlayerSettings.runInBackground = false;
            PlayerSettings.WebGL.template = "PROJECT:Hearthwitch";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        }

        // ------------------------------------------------------------------ scenes

        static void BuildScenes()
        {
            // Boot
            CreateScene(SceneNames.Boot, typeof(Bootstrap));
            // Menu
            CreateScene(SceneNames.Menu, typeof(MenuController));
            // Run: the existing Gameplay scene is moved and renamed, keeping its asset id.
            if (!File.Exists(ScenePath(SceneNames.Run)) && File.Exists(OldGameplayScene))
            {
                string err = AssetDatabase.MoveAsset(OldGameplayScene, ScenePath(SceneNames.Run));
                if (!string.IsNullOrEmpty(err)) Debug.LogError("Hearthwitch: could not move Gameplay scene: " + err);
            }
            CreateScene(SceneNames.Run, typeof(RunController));

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath(SceneNames.Boot), true),
                new EditorBuildSettingsScene(ScenePath(SceneNames.Menu), true),
                new EditorBuildSettingsScene(ScenePath(SceneNames.Run), true),
            };
            EditorSceneManager.OpenScene(ScenePath(SceneNames.Boot));
        }

        /// <summary>Each scene holds a single controller object; everything else is built at runtime.</summary>
        static void CreateScene(string name, System.Type controller)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject(controller.Name, controller);
            EditorSceneManager.SaveScene(scene, ScenePath(name));
        }

        // ------------------------------------------------------------------ data

        static T Asset<T>(string file, bool overwrite, out bool fill) where T : ScriptableObject
        {
            string path = $"{DataDir}/{file}.asset";
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            fill = a == null || overwrite;
            if (a == null)
            {
                a = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(a, path);
            }
            return a;
        }

        static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            c.a = alpha;
            return c;
        }

        static void BuildData(bool overwrite)
        {
            var balance = Asset<BalanceConfig>("BalanceConfig", overwrite, out bool fill);
            if (fill) { var fresh = ScriptableObject.CreateInstance<BalanceConfig>(); EditorUtility.CopySerialized(fresh, balance); Object.DestroyImmediate(fresh); }
            Dirty(balance);

            // ---------------- Weapons (GDD section 4)
            var thorn = Asset<WeaponDef>("Weapon_thorn_bolt", overwrite, out fill);
            if (fill)
            {
                thorn.id = "thorn_bolt"; thorn.displayName = "Thorn Bolt"; thorn.shortName = "TB";
                thorn.color = Hex("E8F5C8"); thorn.kind = WeaponKind.Spell; thorn.behavior = WeaponBehavior.Projectile;
                thorn.targeting = TargetRule.Nearest; thorn.targetRange = 8f; thorn.startsUnlocked = true;
                thorn.projectileShape = ShapeType.Diamond; thorn.projectileColor = Hex("E8F5C8"); thorn.projectileSize = 0.3f;
                thorn.levels = new[]
                {
                    // Faster than the GDD (1.2 s / 0.96 s) per the Nov 9 tuning request.
                    Bolt(10, 0.8f, 1, 0, "Fires a thorn at the nearest enemy"),
                    Bolt(10, 0.8f, 2, 0, "2 bolts per volley"),
                    Bolt(15, 0.8f, 2, 0, "Damage 10 to 15"),
                    Bolt(15, 0.64f, 2, 0, "Cooldown 0.8 s to 0.64 s"),
                    Bolt(15, 0.64f, 3, 1, "3 bolts, each pierces 1 enemy"),
                };
            }
            Dirty(thorn);

            var flask = Asset<WeaponDef>("Weapon_spore_flask", overwrite, out fill);
            if (fill)
            {
                flask.id = "spore_flask"; flask.displayName = "Spore Flask"; flask.shortName = "SF";
                flask.color = Hex("6FCF4F"); flask.kind = WeaponKind.Potion; flask.behavior = WeaponBehavior.Potion;
                flask.targeting = TargetRule.Random; flask.targetRange = 6f; flask.startsUnlocked = true;
                flask.projectileShape = ShapeType.Circle; flask.projectileColor = Hex("6FCF4F"); flask.projectileSize = 0.3f;
                flask.areaColor = Hex("6FCF4F", 0.35f);
                flask.levels = new[]
                {
                    Cloud(4, 4f, 1, 1.2f, 3f, "Lobs a flask that leaves a spore cloud"),
                    Cloud(4, 4f, 1, 1.5f, 3f, "Cloud radius 1.2 to 1.5"),
                    Cloud(6, 4f, 1, 1.5f, 3f, "Tick damage 4 to 6"),
                    Cloud(6, 4f, 1, 1.5f, 4f, "Cloud lasts 4 s"),
                    Cloud(6, 3.2f, 2, 1.5f, 4f, "2 flasks per throw, cooldown 3.2 s"),
                };
            }
            Dirty(flask);

            // ---------------- Passives
            var passives = new[]
            {
                Passive("might", "Might", "MI", StatType.Might, 0.10f, true, "+10% damage", "E86F5F", overwrite),
                Passive("alacrity", "Alacrity", "AL", StatType.Cooldown, -0.08f, true, "-8% weapon cooldown", "5FB3E8", overwrite),
                Passive("reach", "Reach", "RE", StatType.Area, 0.10f, true, "+10% area", "E8C35F", overwrite),
                Passive("swiftness", "Swiftness", "SW", StatType.MoveSpeed, 0.08f, true, "+8% move speed", "7FE0C0", overwrite),
                Passive("vitality", "Vitality", "VI", StatType.MaxHP, 20f, false, "+20 max HP", "E85F9E", overwrite),
                Passive("mending", "Mending", "ME", StatType.Regen, 0.4f, false, "+0.4 HP per second", "9EE85F", overwrite),
                Passive("magnetism", "Magnetism", "MA", StatType.Magnet, 0.25f, true, "+25% pickup radius", "5F7FE8", overwrite),
                Passive("foraging", "Foraging", "FO", StatType.Foraging, 0.10f, true, "+10% ingredient drops", "B35FE8", overwrite),
            };

            // ---------------- Enemies (GDD section 5)
            // HP tuned so a Thorn Bolt (10 dmg) kills Shamblers and Sporelings in 1 hit and Rotbrutes in 2.
            var shambler = Enemy("shambler", "Shambler", ShapeType.Circle, "6FA05A", 0.8f, 10, 1.1f, 8, 1, 0f, 0.06f, 0.03f, 0.005f, 0f, overwrite);
            var sporeling = Enemy("sporeling", "Sporeling", ShapeType.Circle, "C4D84A", 0.5f, 10, 2.0f, 5, 1, 0f, 0.03f, 0f, 0f, 0f, overwrite);
            var rotbrute = Enemy("rotbrute", "Rotbrute", ShapeType.Square, "7A4A3A", 1.4f, 20, 0.8f, 15, 5, 0.5f, 0.10f, 0.10f, 0.25f, 0.15f, overwrite);
            var boss = Enemy("blightbloom_stag", "Blightbloom Stag", ShapeType.Hexagon, "4A7A2E", 3.0f, 4000, 1.4f, 20, 0, 1f, 0, 0, 0, 0, overwrite);
            if (boss.behavior != EnemyBehavior.Boss || overwrite)
            {
                boss.behavior = EnemyBehavior.Boss;
                boss.fanInterval = 6f; boss.fanCount = 8; boss.fanAngle = 90f;
                boss.shotDamage = 10f; boss.shotSpeed = 4f; boss.shotLife = 4f;
                boss.dropHerbs = 10; boss.dropMushrooms = 6; boss.dropCrystals = 3;
                Dirty(boss);
            }

            // ---------------- Spawn table (Spitter and Bloater rows left out of this build)
            var table = Asset<SpawnTable>("SpawnTable_BriarMeadow", overwrite, out fill);
            if (fill)
            {
                const float End = 9999f;
                table.entries = new[]
                {
                    Entry(0, 30, shambler, 1, 1.2f),
                    Entry(30, 90, shambler, 2, 1.2f),
                    Entry(90, 240, shambler, 3, 1.0f),
                    Entry(45, 120, sporeling, 6, 15f, true),
                    Entry(120, 240, sporeling, 10, 10f, true),
                    Entry(120, 240, rotbrute, 1, 30f), // sparser than the GDD's 15 s
                    Entry(240, End, shambler, 1, 1.5f),
                    Entry(240, End, sporeling, 6, 20f, true),
                };
                table.rings = new[]
                {
                    new RingEvent { time = 90, enemy = shambler, count = 24, radius = 7f, gapAngleDegrees = 60f },
                    new RingEvent { time = 150, enemy = shambler, count = 24, radius = 7f, gapAngleDegrees = 60f },
                    new RingEvent { time = 210, enemy = shambler, count = 30, radius = 7f, gapAngleDegrees = 60f },
                };
                table.boss = boss; table.bossTime = 240f; table.victoryTime = 300f; table.maxAlive = 150;
            }
            Dirty(table);

            // ---------------- Buildings (weapon unlocks replaced by stat bonuses in this build)
            var buildings = new[]
            {
                Building(BuildingId.HearthCottage, "Hearth Cottage", "E8875F", 0, overwrite,
                    Lvl(20, 0, 0, "Might +5%", B(StatType.Might, 0.05f, true)),
                    Lvl(50, 10, 0, "Might +10%", B(StatType.Might, 0.10f, true)),
                    Lvl(100, 25, 0, "Might +15%", B(StatType.Might, 0.15f, true))),
                Building(BuildingId.HerbalistHut, "Herbalist's Hut", "5FB34A", 5, overwrite,
                    Lvl(30, 5, 0, "Max HP +15", B(StatType.MaxHP, 15, false)),
                    Lvl(60, 20, 0, "Max HP +30, Regen +0.3/s", B(StatType.MaxHP, 30, false), B(StatType.Regen, 0.3f, false)),
                    Revive(Lvl(100, 40, 5, "Max HP +45, Regen +0.6/s, one revive per run", B(StatType.MaxHP, 45, false), B(StatType.Regen, 0.6f, false)))),
                Building(BuildingId.Apothecary, "Apothecary", "6FB6FF", 12, overwrite,
                    Lvl(25, 15, 0, "Foraging +10%", B(StatType.Foraging, 0.10f, true)),
                    Lvl(50, 30, 0, "Foraging +20%", B(StatType.Foraging, 0.20f, true)),
                    Lvl(80, 50, 10, "Foraging +20%, Area +10%", B(StatType.Foraging, 0.20f, true), B(StatType.Area, 0.10f, true))),
                Building(BuildingId.MoonLibrary, "Moon Library", "7FE0F0", 25, overwrite,
                    Lvl(0, 20, 5, "Cooldown -3%", B(StatType.Cooldown, -0.03f, true)),
                    Lvl(0, 40, 12, "Cooldown -5%", B(StatType.Cooldown, -0.05f, true)),
                    Lvl(0, 70, 25, "Cooldown -8%", B(StatType.Cooldown, -0.08f, true))),
                Building(BuildingId.CatShelter, "Cat Shelter", "F28C28", 40, overwrite,
                    Lvl(0, 20, 15, "Magnet radius +20%", B(StatType.Magnet, 0.20f, true)),
                    Lvl(0, 30, 30, "Magnet +20%, Foraging +15%", B(StatType.Magnet, 0.20f, true), B(StatType.Foraging, 0.15f, true)),
                    Lvl(0, 40, 50, "Magnet +30%, Foraging +15%, Move speed +5%", B(StatType.Magnet, 0.30f, true), B(StatType.Foraging, 0.15f, true), B(StatType.MoveSpeed, 0.05f, true))),
            };

            // ---------------- Disease 1 (one-click brew)
            var disease = Asset<DiseaseDef>("Disease_disease_1", overwrite, out fill);
            if (fill) { var fresh = ScriptableObject.CreateInstance<DiseaseDef>(); EditorUtility.CopySerialized(fresh, disease); Object.DestroyImmediate(fresh); }
            Dirty(disease);

            // ---------------- Database in Resources
            string dbPath = $"{ResourcesDir}/{GameDatabase.ResourcePath}.asset";
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(dbPath);
            if (db == null) { db = ScriptableObject.CreateInstance<GameDatabase>(); AssetDatabase.CreateAsset(db, dbPath); }
            db.balance = balance;
            db.startingWeapon = thorn;
            db.weapons = new[] { thorn, flask };
            db.passives = passives;
            db.enemies = new[] { shambler, sporeling, rotbrute, boss };
            db.spawnTable = table;
            db.buildings = buildings;
            db.disease = disease;
            Dirty(db);
        }

        static WeaponLevel Bolt(float dmg, float cd, int count, int pierce, string text) => new WeaponLevel
        {
            damage = dmg, cooldown = cd, count = count, pierce = pierce, speed = 9f, duration = 1.5f, cardText = text
        };

        static WeaponLevel Cloud(float tick, float cd, int count, float radius, float life, string text) => new WeaponLevel
        {
            damage = tick, cooldown = cd, count = count, radius = radius, duration = life, tickInterval = 0.5f, travelTime = 0.5f, cardText = text
        };

        static PassiveDef Passive(string id, string name, string shortName, StatType stat, float perLevel, bool percent, string text, string color, bool overwrite)
        {
            var p = Asset<PassiveDef>("Passive_" + id, overwrite, out bool fill);
            if (fill)
            {
                p.id = id; p.displayName = name; p.shortName = shortName; p.stat = stat;
                p.perLevel = perLevel; p.percent = percent; p.maxLevel = 5; p.cardText = text; p.color = Hex(color);
            }
            Dirty(p);
            return p;
        }

        static EnemyDef Enemy(string id, string name, ShapeType shape, string color, float size, float hp, float speed, float dmg, int xp,
            float kbResist, float herb, float mush, float crystal, float honey, bool overwrite)
        {
            var e = Asset<EnemyDef>("Enemy_" + id, overwrite, out bool fill);
            if (fill)
            {
                e.id = id; e.displayName = name; e.behavior = EnemyBehavior.Chase; e.shape = shape; e.color = Hex(color); e.size = size;
                e.maxHP = hp; e.moveSpeed = speed; e.contactDamage = dmg; e.xpValue = xp; e.knockbackResist = kbResist;
                e.herbChance = herb; e.mushroomChance = mush; e.crystalChance = crystal; e.honeyChance = honey;
            }
            Dirty(e);
            return e;
        }

        static SpawnEntry Entry(float start, float end, EnemyDef e, int count, float interval, bool pack = false) =>
            new SpawnEntry { startTime = start, endTime = end, enemy = e, countPerSpawn = count, interval = interval, asPack = pack };

        static StatBonus B(StatType s, float v, bool pct) => new StatBonus(s, v, pct);

        static BuildingLevel Lvl(int h, int m, int c, string desc, params StatBonus[] bonuses) =>
            new BuildingLevel { herbs = h, mushrooms = m, crystals = c, description = desc, statBonuses = bonuses };

        static BuildingLevel Revive(BuildingLevel l) { l.grantsRevive = true; return l; }

        static BuildingDef Building(BuildingId id, string name, string color, int pop, bool overwrite, params BuildingLevel[] levels)
        {
            var b = Asset<BuildingDef>("Building_" + id, overwrite, out bool fill);
            if (fill)
            {
                b.id = id; b.displayName = name; b.color = Hex(color); b.populationRequired = pop; b.levels = levels;
            }
            Dirty(b);
            return b;
        }

        static void Dirty(Object o) => EditorUtility.SetDirty(o);

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ------------------------------------------------------------------ build

        [MenuItem("Hearthwitch/Build WebGL")]
        public static string BuildWebGL()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath(SceneNames.Boot), ScenePath(SceneNames.Menu), ScenePath(SceneNames.Run) },
                locationPathName = "Builds/WebGL",
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });
            var s = report.summary;
            string msg = $"WebGL build {s.result}: {s.totalSize / (1024f * 1024f):0.0} MB, {s.totalErrors} errors, {s.totalTime.TotalSeconds:0}s";
            Debug.Log(msg);
            return msg;
        }
    }
}
