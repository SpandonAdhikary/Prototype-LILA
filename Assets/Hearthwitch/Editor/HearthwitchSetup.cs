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
                ApplySporeMissile(flask);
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
                ApplyDawnNovaLevels(nova);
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
                ApplyCatLevels(cat);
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
                ApplyBlightbaneBarrage(bloom);
            }
            Dirty(bloom);

            var bramble = Asset<WeaponDef>("Weapon_bramble_ball", overwrite, out fill);
            if (fill) ApplyBrambleBall(bramble);
            Dirty(bramble);
            var boulder = Asset<WeaponDef>("Weapon_thornwake_boulder", overwrite, out fill);
            if (fill) ApplyThornwakeBoulder(boulder);
            Dirty(boulder);

            var ward = Asset<WeaponDef>("Weapon_sunrise_ward", overwrite, out fill);
            if (fill) ApplySunriseWard(ward);
            Dirty(ward);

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
            // Ingredient drop chances cut to a fifth (Nov 10 economy pass): a run gives about 1.3x what its rescues cost to cure.
            var shambler = Enemy("shambler", "Shambler", ShapeType.Circle, "6FA05A", 0.56f, 10, 1.1f, 8, 1, 0f, 0.012f, 0.006f, 0.001f, 0f, overwrite);
            var sporeling = Enemy("sporeling", "Sporeling", ShapeType.Circle, "C4D84A", 0.35f, 10, 2.0f, 5, 1, 0f, 0.006f, 0f, 0f, 0f, overwrite);
            // Rotbrute XP 15 (GDD 5) and Spitter XP 10 (GDD 3) so big enemies are worth hunting (Nov 10 request).
            var rotbrute = Enemy("rotbrute", "Rotbrute", ShapeType.Square, "7A4A3A", 0.98f, 20, 0.8f, 15, 15, 0.5f, 0.02f, 0.02f, 0.05f, 0.15f, overwrite);
            var spitter = Enemy("spitter", "Spitter", ShapeType.Diamond, "C46FA0", 0.56f, 30, 0.9f, 4, 10, 0f, 0.016f, 0.016f, 0.01f, 0.03f, overwrite);
            if (spitter.behavior != EnemyBehavior.Ranged || overwrite)
            {
                spitter.behavior = EnemyBehavior.Ranged;
                spitter.preferredRange = 4f; spitter.shotInterval = 2.5f;
                spitter.shotDamage = 4f; spitter.shotSpeed = 4f; spitter.shotLife = 3f; // shot damage: GDD 8, halved after playtest
                Dirty(spitter);
            }
            var boss = Enemy("blightbloom_stag", "Blightbloom Stag", ShapeType.Hexagon, "4A7A2E", 2.1f, 15000, 2.2f, 20, 0, 1f, 0, 0, 0, 0, overwrite);
            if (boss.behavior != EnemyBehavior.Boss || overwrite)
            {
                boss.behavior = EnemyBehavior.Boss;
                boss.fanInterval = 6f; boss.fanCount = 8; boss.fanAngle = 90f;
                boss.shotDamage = 10f; boss.shotSpeed = 4f; boss.shotLife = 4f;
                boss.dropHerbs = 10; boss.dropMushrooms = 6; boss.dropCrystals = 3;
                ApplyBossAggression(boss);
                Dirty(boss);
            }
            // Three phases (GDD) plus spore mines; summons are Sporelings.
            if (boss.summonEnemy == null) { boss.summonEnemy = sporeling; Dirty(boss); }

            // ---------------- Spawn table (Spitter and Bloater rows left out of this build)
            var table = Asset<SpawnTable>("SpawnTable_BriarMeadow", overwrite, out fill);
            if (fill)
            {
                ApplyRunTable(table, shambler, sporeling, rotbrute, spitter);
                table.boss = boss; table.maxAlive = 500;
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
                Building(BuildingId.CatShelter, "Cat Shelter", "F28C28", 40, overwrite, CatShelterLevels()),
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
            db.extraStartingWeapons = new WeaponDef[0]; // Ember the Cat joins via the Cat Shelter; Dawn Nova is offered early via card weight
            // Evolution links are structure, not tuning, so they are always applied.
            var mightPassive = passives[0];
            var reachPassive = passives[2];
            thorn.evolvesInto = tempest; thorn.evolutionPassive = mightPassive; Dirty(thorn);
            flask.evolvesInto = bloom; flask.evolutionPassive = reachPassive; Dirty(flask);
            wisps.evolvesInto = halo; wisps.evolutionPassive = passives[3]; Dirty(wisps); // Swiftness
            frost.evolvesInto = rime; frost.evolutionPassive = passives[7]; Dirty(frost); // Foraging
            cat.usesSlot = false; Dirty(cat); // Ember the Cat is a familiar: active, upgradable, no weapon slot
            bramble.evolvesInto = boulder; bramble.evolutionPassive = passives[4]; Dirty(bramble); // Vitality
            nova.evolvesInto = ward; nova.evolutionPassive = passives[5]; // Mending
            nova.earlyCardWeightMultiplier = 3f; nova.earlyUntilLevel = 5; Dirty(nova); // offered often early (playtest)

            // Frostdew and Spore Missile are offered more often on level-up cards (Nov 9 request).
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

            db.weapons = new[] { thorn, flask, wisps, nova, frost, cat, bramble, tempest, bloom, halo, rime, ward, boulder };
            db.passives = passives;
            db.enemies = new[] { shambler, sporeling, rotbrute, spitter, boss };
            db.spawnTable = table;
            // Staffing replaced ingredient costs (Nov 10 request). Applied once, so later tuning survives.
            foreach (var b in buildings)
            {
                int staff = 0;
                foreach (var l in b.levels) staff += l.villagers;
                if (staff == 0) { ApplyStaffing(b); Dirty(b); }
            }
            db.buildings = buildings;
            db.disease = disease;
            Dirty(db);
        }

        static WeaponLevel Bolt(float dmg, float cd, int count, int pierce, string text) => new WeaponLevel
        {
            damage = dmg, cooldown = cd, count = count, pierce = pierce, speed = 9f, duration = 1.5f, cardText = text
        };

        /// <summary>
        /// Spore Missile (Nov 10 request, replaces Spore Flask): homing missiles at the nearest enemies that
        /// detonate on contact and burst into piercing fragments in a full circle. Lock-on range grows 4 to 7 u.
        /// Missiles 1/1/2/2/3, blast 60/60/80/80/100, fragments 3/3/4/5/6 dealing 20/20/25/30/35.
        /// Public so the live asset can be converted without rebuilding all data.
        /// </summary>
        public static void ApplySporeMissile(WeaponDef m)
        {
            m.id = "spore_flask"; m.displayName = "Spore Missile"; m.shortName = "SM"; // id kept so saves and links stay valid
            m.color = Hex("6FCF4F"); m.kind = WeaponKind.Spell; m.behavior = WeaponBehavior.Missile;
            m.targeting = TargetRule.Nearest; m.targetRange = 7f; m.startsUnlocked = true;
            m.projectileShape = ShapeType.Triangle; m.projectileColor = Hex("8FE05F"); m.projectileSize = 0.4f;
            m.areaColor = Hex("6FCF4F", 0.35f);
            m.levels = new[]
            {
                Missile(60, 1.6f, 1, 4f, 3, 20, "Fires a homing spore missile that bursts into 3 piercing fragments"),
                Missile(60, 1.7f, 1, 4.75f, 3, 20, "Range 4 to 4.75 u, bigger blast"),
                Missile(80, 1.8f, 2, 5.5f, 4, 25, "2 missiles, blast 80, 4 fragments (25 dmg)"),
                Missile(80, 1.9f, 2, 6.25f, 5, 30, "Range 6.25 u, 5 fragments (30 dmg)"),
                Missile(100, 2.0f, 3, 7f, 6, 35, "3 missiles, blast 100, range 7 u, 6 fragments (35 dmg)"),
            };
        }

        static WeaponLevel Missile(float dmg, float radius, int count, float range, int fragments, float fragDmg, string text) => new WeaponLevel
        {
            damage = dmg, cooldown = 2.5f, count = count, radius = radius, speed = 7f, range = range,
            fragments = fragments, fragmentDamage = fragDmg, fragmentRange = 2.5f, cardText = text
        };

        /// <summary>
        /// Blightbane Barrage (Spore Missile 5 + Reach): cluster missiles. 3 missiles, blast 120, 8 fragments
        /// (40 dmg, 3 u) that each explode where they stop (0.9 u, 40 dmg) and leave a 0.9 u puddle
        /// dealing 5 every 0.5 s for 2 s.
        /// </summary>
        public static void ApplyBlightbaneBarrage(WeaponDef e)
        {
            e.id = "blightbane_bloom"; e.displayName = "Blightbane Barrage"; e.shortName = "BB"; // id kept for saves and links
            e.color = Hex("A6F06F"); e.kind = WeaponKind.Spell; e.behavior = WeaponBehavior.Missile;
            e.targeting = TargetRule.Nearest; e.targetRange = 7.5f; e.startsUnlocked = false; e.isEvolution = true;
            e.projectileShape = ShapeType.Triangle; e.projectileColor = Hex("C8FF8A"); e.projectileSize = 0.5f;
            e.areaColor = Hex("A6F06F", 0.38f);
            var l = Missile(120, 2.0f, 3, 7.5f, 8, 40, "Evolved: cluster missiles; every fragment explodes and leaves a toxic puddle");
            l.cooldown = 2f; l.fragmentRange = 3f; l.clusterRadius = 0.9f; l.clusterDamage = 40f;
            l.cloudRadius = 0.9f; l.duration = 2f; l.tickInterval = 0.5f; l.cloudDamage = 5f;
            e.levels = new[] { l };
        }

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

        /// <summary>
        /// Bramble Ball (Nov 10 request): one spiked ball, always out, bouncing off the screen edges.
        /// Grows each level: 1.4 to 2.2 u wide, 5 to 7 u/s, 25 to 60 damage per hit (each enemy every 0.5 s).
        /// </summary>
        public static void ApplyBrambleBall(WeaponDef b)
        {
            b.id = "bramble_ball"; b.displayName = "Bramble Ball"; b.shortName = "BR";
            b.color = Hex("8A6A3A"); b.kind = WeaponKind.Spell; b.behavior = WeaponBehavior.Bouncer;
            b.targeting = TargetRule.Self; b.startsUnlocked = true;
            b.projectileShape = ShapeType.Circle; b.projectileColor = Hex("6E8A3A");
            b.levels = new[]
            {
                Ball(25, 0.7f, 5f, "Summons a huge spiked ball that bounces around the screen"),
                Ball(32, 0.8f, 5.5f, "Bigger and faster, damage 32"),
                Ball(40, 0.9f, 6f, "Bigger and faster, damage 40"),
                Ball(50, 1.0f, 6.5f, "Bigger and faster, damage 50"),
                Ball(60, 1.1f, 7f, "2.2 u wide, damage 60"),
            };
        }

        /// <summary>Thornwake Boulder (Bramble Ball 5 + Vitality): bigger ball that leaves a 2 s trail dealing 8 per 0.5 s.</summary>
        public static void ApplyThornwakeBoulder(WeaponDef b)
        {
            b.id = "thornwake_boulder"; b.displayName = "Thornwake Boulder"; b.shortName = "TW";
            b.color = Hex("B08A4A"); b.kind = WeaponKind.Spell; b.behavior = WeaponBehavior.Bouncer;
            b.targeting = TargetRule.Self; b.startsUnlocked = false; b.isEvolution = true;
            b.projectileShape = ShapeType.Circle; b.projectileColor = Hex("8AA048");
            var l = Ball(70, 1.2f, 7f, "Evolved: leaves a thorny trail that hurts anything standing in it");
            l.cloudDamage = 8f; l.cloudRadius = 0.7f; l.duration = 2f;
            b.levels = new[] { l };
        }

        static WeaponLevel Ball(float dmg, float radius, float speed, string text) => new WeaponLevel
        {
            damage = dmg, radius = radius, speed = speed, tickInterval = 0.5f, cardText = text
        };

        /// <summary>
        /// Sunrise Ward (Dawn Nova 5 + Mending): no pulse, no knockback. A 4 u steady aura that burns
        /// everything inside for 20 damage every 0.25 s (80 per second) from the moment it enters.
        /// </summary>
        /// <summary>
        /// Dawn Nova levels. Persistent aura (Nov 9 request): `cooldown` is the tick interval.
        /// Radius tops out at the outer edge of the Moonlight Wisps (orbit 1.6 u + wisp 0.5 u = 2.1 u) after playtest
        /// (was 2.5 / 3 / 3 / 3 / 3.75).
        /// </summary>
        public static void ApplyDawnNovaLevels(WeaponDef nova)
        {
            nova.levels = new[]
            {
                Pulse(3, 0.5f, 1.6f, 0.3f, "A dawn aura that burns and pushes back nearby enemies"),
                Pulse(3, 0.5f, 1.8f, 0.3f, "Aura radius 1.6 to 1.8"),
                Pulse(4, 0.5f, 1.8f, 0.3f, "Damage per tick 3 to 4"),
                Pulse(4, 0.4f, 1.8f, 0.3f, "Ticks every 0.4 s"),
                Pulse(6, 0.4f, 2.1f, 0.5f, "Radius 2.1, damage 6, stronger knockback"),
            };
        }

        public static void ApplySunriseWard(WeaponDef ward)
        {
            ward.id = "sunrise_ward"; ward.displayName = "Sunrise Ward"; ward.shortName = "SU";
            ward.color = Hex("FFE9A0"); ward.kind = WeaponKind.Spell; ward.behavior = WeaponBehavior.Pulse;
            ward.targeting = TargetRule.Self; ward.startsUnlocked = false; ward.isEvolution = true;
            ward.steadyAura = true;
            ward.projectileShape = ShapeType.Ring; ward.projectileColor = Hex("FFE9A0", 0.4f);
            ward.areaColor = Hex("FFD966", 0.45f);
            ward.levels = new[] { Pulse(20, 0.25f, 2.1f, 0f, "Evolved: a steady ward that burns everything inside, 80 damage per second") }; // radius = wisps' outer edge (was 4)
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
            throwDistance = 3.5f, // lands further out than Spore Flask (2 u); GDD cooldown 6 s
            slowPercent = slow, freezeTime = freeze, cardText = text
        };

        static WeaponLevel Pounce(float dmg, float cd, int pounces, string text) => new WeaponLevel
        {
            damage = dmg, cooldown = cd, count = pounces, speed = 14f, cardText = text
        };

        /// <summary>
        /// Ember the Cat (Nov 10 request): 3 levels, set by the Cat Shelter's level, never by cards.
        /// `pierce` picks the pounce mode: 0 single target, 1 + a half-damage slash 2 u behind, 2 pass-through.
        /// </summary>
        public static void ApplyCatLevels(WeaponDef cat)
        {
            cat.usesSlot = false;
            var l1 = Pounce(15, 1.6f, 1, "Pounces on one enemy");
            l1.pierce = 0;
            var l2 = Pounce(18, 1.6f, 1, "Pounces on one enemy and slashes those behind it");
            l2.pierce = 1; l2.radius = 2f; l2.splashPercent = 0.5f;
            var l3 = Pounce(24, 1.4f, 2, "Pounces through every enemy in its path, twice");
            l3.pierce = 2;
            cat.levels = new[] { l1, l2, l3 };
        }

        /// <summary>Cat Shelter levels: each brings the Cat to that level and keeps its stat bonus.</summary>
        static BuildingLevel[] CatShelterLevels() => new[]
        {
            Lvl(0, 20, 15, "Ember the Cat joins you (single-target pounce). Magnet +20%", B(StatType.Magnet, 0.20f, true)),
            Lvl(0, 30, 30, "Cat level 2: also slashes enemies behind its target. Magnet +20%, Foraging +15%", B(StatType.Magnet, 0.20f, true), B(StatType.Foraging, 0.15f, true)),
            Lvl(0, 40, 50, "Cat level 3: pounces through every enemy in its path. Magnet +30%, Foraging +15%, Move speed +5%", B(StatType.Magnet, 0.30f, true), B(StatType.Foraging, 0.15f, true), B(StatType.MoveSpeed, 0.05f, true)),
        };

        /// <summary>
        /// Villagers needed to run each building at levels 1 to 3 (totals). Upgrading assigns the difference
        /// from free villagers; total population never drops. Ingredient costs are zeroed: ingredients now only brew.
        /// </summary>
        public static void ApplyStaffing(BuildingDef b)
        {
            int[] staff;
            switch (b.id)
            {
                case BuildingId.HearthCottage: staff = new[] { 0, 25, 60 }; break;
                case BuildingId.HerbalistHut: staff = new[] { 15, 50, 110 }; break;
                case BuildingId.Apothecary: staff = new[] { 30, 80, 150 }; break;
                case BuildingId.MoonLibrary: staff = new[] { 50, 120, 200 }; break;
                default: staff = new[] { 80, 160, 250 }; break; // Cat Shelter
            }
            for (int i = 0; i < b.levels.Length && i < staff.Length; i++)
            {
                b.levels[i].villagers = staff[i];
                b.levels[i].herbs = b.levels[i].mushrooms = b.levels[i].crystals = 0;
            }
        }

        /// <summary>Applies the Cat Shelter level descriptions to an existing building asset.</summary>
        public static void ApplyCatShelter(BuildingDef shelter) => shelter.levels = CatShelterLevels();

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

        /// <summary>
        /// 7-minute run (Nov 10 request): boss at 7:00, the warning 30 s earlier (BalanceConfig).
        /// Non-basic enemies spawn 50% more often than the original table (interval / 1.5) and arrive earlier
        /// for more early-mid variety: Sporelings from 0:20, Spitters from 0:40, Rotbrutes from 1:15.
        /// 4:00 to 7:00 escalates with bigger packs, more Rotbrutes and a ring every minute.
        /// Public so the live asset can be converted without rebuilding all data.
        /// </summary>
        public static void ApplyRunTable(SpawnTable table, EnemyDef shambler, EnemyDef sporeling, EnemyDef rotbrute, EnemyDef spitter)
        {
            const float End = 9999f, Boss = 420f, Faster = 1.5f;
            table.entries = new[]
            {
                // Basic Shamblers: unchanged rates, the last phase runs to the boss.
                Entry(0, 30, shambler, 1, 1.2f),
                Entry(30, 90, shambler, 2, 1.2f),
                Entry(90, Boss, shambler, 3, 1.0f),
                // Sporeling packs (from 0:20, was 0:45)
                Entry(20, 120, sporeling, 6, 15f / Faster, true),
                Entry(120, 240, sporeling, 10, 10f / Faster, true),
                Entry(240, 330, sporeling, 12, 10f / Faster, true),
                Entry(330, Boss, sporeling, 14, 8f / Faster, true),
                // Rotbrutes (from 1:15, was 2:00)
                Entry(75, 240, rotbrute, 1, 15f / Faster),
                Entry(240, 330, rotbrute, 2, 15f / Faster),
                Entry(330, Boss, rotbrute, 3, 15f / Faster),
                // Spitter packs (from 0:40, was 1:00)
                Entry(40, 120, spitter, 3, 10f / Faster, true),
                Entry(120, 240, spitter, 5, 8f / Faster, true),
                Entry(240, 330, spitter, 6, 8f / Faster, true),
                Entry(330, Boss, spitter, 7, 7f / Faster, true),
                // After 7:00 (if the boss is not up yet) a light trickle.
                Entry(Boss, End, shambler, 1, 1.5f),
                Entry(Boss, End, sporeling, 6, 20f / Faster, true),
                Entry(Boss, End, spitter, 3, 15f / Faster, true),
            };
            table.rings = new[]
            {
                new RingEvent { time = 90, enemy = shambler, count = 24, radius = 7f, gapAngleDegrees = 60f },
                new RingEvent { time = 150, enemy = shambler, count = 24, radius = 7f, gapAngleDegrees = 60f },
                new RingEvent { time = 210, enemy = shambler, count = 30, radius = 7f, gapAngleDegrees = 60f },
                new RingEvent { time = 270, enemy = shambler, count = 34, radius = 7f, gapAngleDegrees = 55f },
                new RingEvent { time = 330, enemy = shambler, count = 38, radius = 7f, gapAngleDegrees = 50f },
                new RingEvent { time = 390, enemy = shambler, count = 42, radius = 7f, gapAngleDegrees = 45f },
            };
            table.bossTime = Boss;
            table.victoryTime = Boss + 60f;
        }

        /// <summary>
        /// More aggressive boss (Nov 10 playtest): charges from phase 1, every attack timer about 40% shorter,
        /// a 0.7 s charge wind-up, and 30% faster movement. Phase 3 shortens the timers further.
        /// </summary>
        public static void ApplyBossAggression(EnemyDef b)
        {
            b.moveSpeed = 2.9f;               // was 2.2
            b.fanInterval = 3.5f;             // was 6
            b.chargeInterval = 3f;            // was 5
            b.chargeTelegraph = 0.7f;         // was 1
            b.chargeDuration = 1f;            // was 1.5: the 7 x 12 arena is small
            b.summonInterval = 6f;            // was 10
            b.burstInterval = 6f;             // was 10
            b.ringInterval = 2.5f;            // was 4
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
