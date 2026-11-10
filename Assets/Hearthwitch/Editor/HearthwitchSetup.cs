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
                    // Faster than the GDD (1.2 s / 0.96 s) and 15 damage so early enemies die in one hit
                    // through the first two minutes of HP growth (Nov 9 tuning requests).
                    Bolt(15, 0.8f, 1, 0, "Fires a thorn at the nearest enemy"),
                    Bolt(15, 0.8f, 2, 0, "2 bolts per volley"),
                    Bolt(22, 0.8f, 2, 0, "Damage 15 to 22"),
                    Bolt(22, 0.64f, 2, 0, "Cooldown 0.8 s to 0.64 s"),
                    Bolt(22, 0.64f, 3, 1, "3 bolts, each pierces 1 enemy"),
                    // Extra fire-rate levels (Nov 9 request), about +15% each.
                    Bolt(22, 0.56f, 3, 1, "Fire rate +15%"),
                    Bolt(22, 0.48f, 3, 1, "Fire rate +15%"),
                    Bolt(22, 0.42f, 3, 1, "Fire rate +15%"),
                };
                thorn.evolveAtLevel = 5; // Briar Tempest still unlocks at level 5
            }
            Dirty(thorn);

            var flask = Asset<WeaponDef>("Weapon_spore_flask", overwrite, out fill);
            if (fill)
            {
                flask.id = "spore_flask"; flask.displayName = "Spore Flask"; flask.shortName = "SF";
                ApplySporeFlaskExplosive(flask);
            }
            Dirty(flask);

            var wisps = Asset<WeaponDef>("Weapon_moonlight_wisps", overwrite, out fill);
            if (fill)
            {
                wisps.id = "moonlight_wisps"; wisps.displayName = "Moonlight Wisps"; wisps.shortName = "MW";
                wisps.color = Hex("7FE0F0"); wisps.kind = WeaponKind.Spell; wisps.behavior = WeaponBehavior.Orbit;
                wisps.targeting = TargetRule.Self; wisps.startsUnlocked = true;
                // Bigger (GDD 0.4 u) and stronger (GDD 6/9/12) per the Nov 9 request, so each wisp sweeps several enemies.
                wisps.projectileShape = ShapeType.Circle; wisps.projectileColor = Hex("7FE0F0"); wisps.projectileSize = 1.0f;
                // One more wisp per level, longer active time and shorter rest (Nov 10 request).
                wisps.levels = new[]
                {
                    Orbit(12, 1, 5f, 2f, "A large wisp circles you: active 5 s, rests 2 s"),
                    Orbit(12, 2, 5.5f, 1.5f, "2 wisps, active 5.5 s, rest 1.5 s"),
                    Orbit(18, 3, 6f, 1f, "3 wisps, damage 18, rest 1 s"),
                    Orbit(18, 4, 6.5f, 0.75f, "4 wisps, active 6.5 s, rest 0.75 s"),
                    Orbit(24, 5, 7f, 0.5f, "5 wisps, damage 24, rest 0.5 s"),
                };
            }
            Dirty(wisps);

            var nova = Asset<WeaponDef>("Weapon_dawn_nova", overwrite, out fill);
            if (fill)
            {
                nova.id = "dawn_nova"; nova.displayName = "Dawn Nova"; nova.shortName = "DN";
                nova.color = Hex("FFD966"); nova.kind = WeaponKind.Spell; nova.behavior = WeaponBehavior.Pulse;
                nova.targeting = TargetRule.Self; nova.startsUnlocked = true;
                nova.projectileShape = ShapeType.Ring; nova.projectileColor = Hex("FFD966", 0.4f);
                nova.areaColor = Hex("FFD966", 0.4f);
                // Persistent aura (Nov 9 request): `cooldown` is the tick interval.
                nova.levels = new[]
                {
                    Pulse(3, 0.5f, 2.5f, 0.3f, "A dawn aura that burns and pushes back nearby enemies"),
                    Pulse(3, 0.5f, 3.0f, 0.3f, "Aura radius 2.5 to 3.0"),
                    Pulse(4, 0.5f, 3.0f, 0.3f, "Damage per tick 3 to 4"),
                    Pulse(4, 0.4f, 3.0f, 0.3f, "Ticks every 0.4 s"),
                    Pulse(6, 0.4f, 3.75f, 0.5f, "Radius 3.75, damage 6, stronger knockback"),
                };
            }
            Dirty(nova);

            var frost = Asset<WeaponDef>("Weapon_frostdew_vial", overwrite, out fill);
            if (fill)
            {
                ApplyFrostdewPatterns(frost);
            }
            Dirty(frost);

            var cat = Asset<WeaponDef>("Weapon_ember_cat", overwrite, out fill);
            if (fill)
            {
                cat.id = "ember_cat"; cat.displayName = "Ember the Cat"; cat.shortName = "EC";
                cat.color = Hex("F28C28"); cat.kind = WeaponKind.Familiar; cat.behavior = WeaponBehavior.Familiar;
                cat.targeting = TargetRule.Nearest; cat.targetRange = 4f; cat.startsUnlocked = true;
                cat.projectileShape = ShapeType.Triangle; cat.projectileColor = Hex("F28C28"); cat.projectileSize = 0.5f;
                cat.levels = new[]
                {
                    Pounce(12, 2f, 1, "A cat that pounces through enemies"),
                    Pounce(18, 2f, 1, "Damage 12 to 18"),
                    Pounce(18, 1.6f, 1, "Cooldown 2 s to 1.6 s"),
                    Pounce(24, 1.6f, 2, "Damage 24, 2 pounces per attack"),
                    Pounce(30, 1.2f, 3, "Damage 30, 3 pounces, cooldown 1.2 s"),
                };
            }
            Dirty(cat);

            // ---------------- Evolutions (one level each; they replace the original in its slot)
            var tempest = Asset<WeaponDef>("Weapon_briar_tempest", overwrite, out fill);
            if (fill)
            {
                tempest.id = "briar_tempest"; tempest.displayName = "Briar Tempest"; tempest.shortName = "BT";
                tempest.color = Hex("F2C14E"); tempest.kind = WeaponKind.Spell; tempest.behavior = WeaponBehavior.Projectile;
                tempest.targeting = TargetRule.Nearest; tempest.targetRange = 8f; tempest.startsUnlocked = false; tempest.isEvolution = true;
                tempest.projectileShape = ShapeType.Diamond; tempest.projectileColor = Hex("F2E08A"); tempest.projectileSize = 0.35f;
                // GDD cooldown 0.9 s, scaled by the same 2/3 as the faster Thorn Bolt.
                var l = Bolt(30, 0.6f, 5, 3, "Evolved: a fan of 5 piercing thorns"); // GDD 20, scaled with Thorn Bolt
                l.spreadAngle = 40f;
                tempest.levels = new[] { l };
            }
            Dirty(tempest);

            var bloom = Asset<WeaponDef>("Weapon_blightbane_bloom", overwrite, out fill);
            if (fill)
            {
                bloom.id = "blightbane_bloom"; bloom.displayName = "Blightbane Bloom"; bloom.shortName = "BB";
                ApplyBlightbaneBloomExplosive(bloom);
            }
            Dirty(bloom);

            var rime = Asset<WeaponDef>("Weapon_rimefrost_vial", overwrite, out fill);
            if (fill) ApplyRimefrostVial(rime);
            Dirty(rime);

            var halo = Asset<WeaponDef>("Weapon_full_moon_halo", overwrite, out fill);
            if (fill)
            {
                halo.id = "full_moon_halo"; halo.displayName = "Full Moon Halo"; halo.shortName = "FM";
                halo.color = Hex("C8F4FF"); halo.kind = WeaponKind.Spell; halo.behavior = WeaponBehavior.Orbit;
                halo.targeting = TargetRule.Self; halo.startsUnlocked = false; halo.isEvolution = true;
                halo.projectileShape = ShapeType.Circle; halo.projectileColor = Hex("C8F4FF"); halo.projectileSize = 1.2f;
                // restTime 0 = the wisps never rest.
                halo.levels = new[] { Orbit(30, 6, 1f, 0f, "Evolved: 6 larger wisps that never rest") };
            }
            Dirty(halo);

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
                table.boss = boss; table.bossTime = 240f; table.victoryTime = 300f; table.maxAlive = 500;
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
            db.extraStartingWeapons = new[] { cat }; // Ember the Cat from the start (Nov 9 request)
            // Evolution links are structure, not tuning, so they are always applied.
            var mightPassive = passives[0];
            var reachPassive = passives[2];
            thorn.evolvesInto = tempest; thorn.evolutionPassive = mightPassive; Dirty(thorn);
            flask.evolvesInto = bloom; flask.evolutionPassive = reachPassive; Dirty(flask);
            wisps.evolvesInto = halo; wisps.evolutionPassive = passives[3]; Dirty(wisps); // Swiftness
            frost.evolvesInto = rime; frost.evolutionPassive = passives[7]; Dirty(frost); // Foraging
            cat.usesSlot = false; Dirty(cat); // Ember the Cat is a familiar: active, upgradable, no weapon slot

            // Frostdew and Spore Flask are offered more often on level-up cards (Nov 9 request).
            flask.cardWeightMultiplier = 2.5f; Dirty(flask);
            frost.cardWeightMultiplier = 2.5f; Dirty(frost);

            // Minimum population settings (added after first setup; filled once).
            if (table.fillerEnemy == null) { table.fillerEnemy = shambler; Dirty(table); }

            // Rerolls are back in scope: Apothecary level 2 gets the GDD's +1 reroll on top of its Foraging bonus.
            var apothecary = System.Array.Find(buildings, b => b.id == BuildingId.Apothecary);
            if (apothecary != null && apothecary.levels.Length > 1 &&
                System.Array.FindIndex(apothecary.levels[1].statBonuses ?? new StatBonus[0], s => s.stat == StatType.Rerolls) < 0)
            {
                apothecary.levels[1] = Lvl(50, 30, 0, "Foraging +20%, +1 reroll per run", B(StatType.Foraging, 0.20f, true), B(StatType.Rerolls, 1, false));
                apothecary.levels[2] = Lvl(80, 50, 10, "Foraging +20%, +1 reroll, Area +10%", B(StatType.Foraging, 0.20f, true), B(StatType.Rerolls, 1, false), B(StatType.Area, 0.10f, true));
                Dirty(apothecary);
            }

            db.weapons = new[] { thorn, flask, wisps, nova, frost, cat, tempest, bloom, halo, rime };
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

        /// <summary>
        /// Spore Flask as an explosive (Nov 10 request): flasks per level 1 to 5 (nearest enemy, then
        /// up/down, + left, + right, then a pentagon), landing 2 u away, blast 60/60/80/80/100 dmg.
        /// Public so the live asset can be converted without rebuilding all data.
        /// </summary>
        public static void ApplySporeFlaskExplosive(WeaponDef flask)
        {
            flask.id = "spore_flask"; flask.displayName = "Spore Flask"; flask.shortName = "SF";
            flask.color = Hex("6FCF4F"); flask.kind = WeaponKind.Potion; flask.behavior = WeaponBehavior.Explosive;
            flask.targeting = TargetRule.Nearest; flask.targetRange = 8f; flask.startsUnlocked = true;
            flask.projectileShape = ShapeType.Circle; flask.projectileColor = Hex("8FE05F"); flask.projectileSize = 0.35f;
            flask.areaColor = Hex("6FCF4F", 0.35f);
            flask.levels = new[]
            {
                Blast(60, 1.6f, 1, "Throws an explosive flask at the nearest enemy"),
                Blast(60, 1.7f, 2, "2 flasks: up and down"),
                Blast(80, 1.8f, 3, "3 flasks (adds left), damage 80"),
                Blast(80, 1.9f, 4, "4 flasks: up, down, left and right"),
                Blast(100, 2.0f, 5, "5 flasks in a pentagon, damage 100"),
            };
        }

        /// <summary>Blightbane Bloom: pentagon of 5 blasts (120 dmg) that each leave a 5 s cloud (10 per 0.5 s).</summary>
        public static void ApplyBlightbaneBloomExplosive(WeaponDef bloom)
        {
            bloom.id = "blightbane_bloom"; bloom.displayName = "Blightbane Bloom"; bloom.shortName = "BB";
            bloom.color = Hex("A6F06F"); bloom.kind = WeaponKind.Potion; bloom.behavior = WeaponBehavior.Explosive;
            bloom.targeting = TargetRule.Nearest; bloom.targetRange = 8f; bloom.startsUnlocked = false; bloom.isEvolution = true;
            bloom.projectileShape = ShapeType.Circle; bloom.projectileColor = Hex("C8FF8A"); bloom.projectileSize = 0.4f;
            bloom.areaColor = Hex("A6F06F", 0.38f);
            var l = Blast(120, 2.0f, 5, "Evolved: 5 blasts that leave spore clouds for 5 s");
            l.cooldown = 2f;
            l.cloudDamage = 10f; l.cloudRadius = 2.2f; l.duration = 5f; l.tickInterval = 0.5f;
            bloom.levels = new[] { l };
        }

        static WeaponLevel Blast(float dmg, float radius, int count, string text) => new WeaponLevel
        {
            damage = dmg, cooldown = 2.5f, count = count, radius = radius, travelTime = 0.5f, throwDistance = 2f, cardText = text
        };

        static WeaponLevel Cloud(float tick, float cd, int count, float radius, float life, string text) => new WeaponLevel
        {
            damage = tick, cooldown = cd, count = count, radius = radius, duration = life, tickInterval = 0.5f, travelTime = 0.5f, cardText = text
        };

        static WeaponLevel Orbit(float dmg, int wisps, float active, float rest, string text) => new WeaponLevel
        {
            damage = dmg, count = wisps, radius = 1.6f, speed = 180f, duration = active, restTime = rest, tickInterval = 0.5f, cardText = text
        };

        static WeaponLevel Pulse(float dmg, float cd, float radius, float knockback, string text) => new WeaponLevel
        {
            damage = dmg, cooldown = cd, radius = radius, knockback = knockback, duration = 0.25f, cardText = text
        };

        /// <summary>
        /// Frostdew Vial (Nov 10 requests): puddles per level 1 to 5 (nearest enemy, then the same
        /// patterns and spots as Spore Flask), radius 1.6 to 2.6 u, slow 40% to 80%, 3 to 8 damage per tick.
        /// </summary>
        public static void ApplyFrostdewPatterns(WeaponDef frost)
        {
            frost.id = "frostdew_vial"; frost.displayName = "Frostdew Vial"; frost.shortName = "FV";
            frost.color = Hex("6FB6FF"); frost.kind = WeaponKind.Potion; frost.behavior = WeaponBehavior.Potion;
            frost.targeting = TargetRule.Nearest; frost.targetRange = 8f; frost.startsUnlocked = true;
            frost.projectileShape = ShapeType.Circle; frost.projectileColor = Hex("6FB6FF"); frost.projectileSize = 0.3f;
            frost.areaColor = Hex("6FB6FF", 0.35f);
            frost.patternRotation = 0f; // same spots as Spore Flask (Nov 10 request)
            frost.levels = new[]
            {
                Puddle(1, 1.6f, 0.4f, 3, 0f, "Throws a dew puddle at the nearest enemy: slows 40%"),
                Puddle(2, 1.85f, 0.5f, 4, 0f, "2 puddles, radius 1.85, slow 50%"),
                Puddle(3, 2.1f, 0.6f, 5, 0f, "3 puddles, radius 2.1, slow 60%"),
                Puddle(4, 2.35f, 0.7f, 6, 0f, "4 puddles, radius 2.35, slow 70%"),
                Puddle(5, 2.6f, 0.8f, 8, 0f, "5 puddles in a pentagon, radius 2.6, slow 80%"),
            };
        }

        /// <summary>Rimefrost Vial: Frostdew level 5, but everything inside a puddle on impact freezes for 3 s (not bosses).</summary>
        public static void ApplyRimefrostVial(WeaponDef rime)
        {
            rime.id = "rimefrost_vial"; rime.displayName = "Rimefrost Vial"; rime.shortName = "RV";
            rime.color = Hex("D8F2FF"); rime.kind = WeaponKind.Potion; rime.behavior = WeaponBehavior.Potion;
            rime.targeting = TargetRule.Nearest; rime.targetRange = 8f; rime.startsUnlocked = false; rime.isEvolution = true;
            rime.projectileShape = ShapeType.Circle; rime.projectileColor = Hex("D8F2FF"); rime.projectileSize = 0.35f;
            rime.areaColor = Hex("A8DCFF", 0.4f);
            rime.patternRotation = 0f;
            rime.levels = new[] { Puddle(5, 2.6f, 0.8f, 10, 3f, "Evolved: puddles freeze enemies solid for 3 s, then slow 80%") };
        }

        static WeaponLevel Puddle(int count, float radius, float slow, float tickDamage, float freeze, string text) => new WeaponLevel
        {
            damage = tickDamage, cooldown = 3.5f, count = count, radius = radius, duration = 4f, tickInterval = 0.5f, travelTime = 0.5f,
            throwDistance = 2f, // GDD cooldown 6 s
            slowPercent = slow, freezeTime = freeze, cardText = text
        };

        static WeaponLevel Pounce(float dmg, float cd, int pounces, string text) => new WeaponLevel
        {
            damage = dmg, cooldown = cd, count = pounces, speed = 14f, cardText = text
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
