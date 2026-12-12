using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// The horde's and the Stag's baked animations. Visual only: EnemyManager and BossController still own
    /// every position, speed, hit and timer, and this reads them.
    /// - Walks are stride-locked to each enemy's real speed (EnemyDef.moveSpeed, slows included) and stop
    ///   while frozen. Standing still (a Spitter in range) they keep their own cadence, as in the style frames.
    /// - Facing: towards the witch, left or right (the Stag: 8 ways along its movement).
    /// - Shamblers pick hat (A) or bonnet (B) at random on each spawn.
    /// - The Spitter's sac glows hot for the last 0.6 s before each shot.
    /// - Hits: Unity's flash timing (BalanceConfig.hitFlashSeconds, at most every 0.25 s) in the art's
    ///   colours, Flame White then Parchment. Frozen: the same frost tint as before, on the art.
    /// </summary>
    public static class EnemyArt
    {
        const float HotSeconds = 0.6f, FaceDeadZone = 0.05f, StagTurnHold = 0.1f;
        static CharacterSheet horde, stag;

        static bool On => RunContext.Cfg != null && RunContext.Cfg.useCharacterArt;

        /// <summary>Called once when a pooled enemy is created. False keeps the placeholder shape.</summary>
        public static bool Setup(Enemy e)
        {
            if (!On || e.Def == null) return false;
            bool boss = e.Def.behavior == EnemyBehavior.Boss;
            var sheet = boss ? (stag ??= CharacterSheet.Load("stag")) : (horde ??= CharacterSheet.Load("horde"));
            if (sheet == null) return false;
            int clip = sheet.ClipIndex(BaseClip(e.Def.id));
            if (clip < 0) return false;
            e.Art = sheet;
            e.Clip = clip;
            e.HotClip = e.Def.behavior == EnemyBehavior.Ranged ? sheet.ClipIndex(e.Def.id + "Hot") : -1;
            e.Tr.localScale = Vector3.one;
            e.Sr.sharedMaterial = SpriteFx.Horde;
            e.Sr.color = SpriteFx.None;
            e.Sr.sprite = sheet.Get(clip, 0, 0);
            return true;
        }

        static string BaseClip(string id)
        {
            switch (id)
            {
                case "shambler": return "shamblerA";
                case "blightbloom_stag": return "trot";
                default: return id; // rotbrute, spitter, sporeling
            }
        }

        public static void OnSpawn(Enemy e)
        {
            if (e.Art == null) return;
            if (e.Def.id == "shambler") e.Clip = e.Art.ClipIndex(Random.value < 0.5f ? "shamblerA" : "shamblerB");
            e.AnimPhase = Random.value;
            e.Face = 1;
            e.Dir = 0;
            e.Sr.color = SpriteFx.None;
            if (e.Shell != null) e.Shell.gameObject.SetActive(false);
        }

        /// <summary>The renderer colour for flash and frost (see SpriteFlash.shader).</summary>
        public static Color StateColor(Enemy e)
        {
            if (e.Flash > 0f)
            {
                float half = RunContext.Cfg != null ? RunContext.Cfg.hitFlashSeconds * 0.5f : 0.05f;
                return e.Flash > half ? SpriteFx.FlashA : SpriteFx.FlashB;
            }
            return e.FreezeTimer > 0f ? SpriteFx.Frozen : SpriteFx.None;
        }

        /// <summary>Regular enemies, from EnemyManager. `move` is its chase velocity this frame (no knockback).</summary>
        public static void Tick(Enemy e, Vector2 move, Vector2 toPlayer, float dt)
        {
            if (toPlayer.x > FaceDeadZone) e.Face = 1;
            else if (toPlayer.x < -FaceDeadZone) e.Face = -1;
            bool hot = e.HotClip >= 0 && e.FreezeTimer <= 0f && e.ShotTimer < HotSeconds
                       && toPlayer.sqrMagnitude <= (e.Def.preferredRange + 1f) * (e.Def.preferredRange + 1f);
            int clip = hot ? e.HotClip : e.Clip;
            if (e.FreezeTimer <= 0f)
                e.AnimPhase = Mathf.Repeat(e.AnimPhase + dt * CharacterSheet.LoopsPerSecond(e.Art.Clips[clip], move.magnitude), 1f);
            var s = e.Art.AtPhase(clip, e.Face > 0 ? 0 : 1, e.AnimPhase);
            if (e.Sr.sprite != s) e.Sr.sprite = s;
            e.Sr.color = StateColor(e);
            Shell(e, dt);
        }

        /// <summary>Frozen: a crystal of ice grows over the enemy and shatters when the freeze ends (PowerArt).</summary>
        static void Shell(Enemy e, float dt)
        {
            bool frozen = e.FreezeTimer > 0f && PowerArt.On;
            bool shown = e.Shell != null && e.Shell.gameObject.activeSelf;
            if (!frozen)
            {
                if (!shown) return;
                e.Shell.gameObject.SetActive(false);
                PowerLooks.ShellBreak(e.Pos, ShellHeight(e.Def.id));
                return;
            }
            var clip = PowerLooks.ShellFor(e.Def.id);
            if (clip == null || !clip.Ok) return;
            if (e.Shell == null)
            {
                e.Shell = new GameObject("Shell").AddComponent<SpriteRenderer>();
                e.Shell.transform.SetParent(e.Tr, false);
                e.Shell.sharedMaterial = SpriteFx.Fx;
                e.Shell.sortingOrder = Sorting.Enemies;
                e.Shell.spriteSortPoint = SpriteSortPoint.Pivot;
            }
            if (!shown) { e.Shell.gameObject.SetActive(true); e.ShellAge = 0f; }
            e.ShellAge += dt;
            e.Shell.transform.localPosition = new Vector3(0f, -0.01f, 0f); // just in front of its own enemy
            PowerArt.Show(e.Shell, null, clip, 0, Mathf.Min(clip.Count - 1, Mathf.FloorToInt(e.ShellAge * clip.Fps)));
        }

        static float ShellHeight(string id) => (id == "rotbrute" ? 40f : id == "sporeling" ? 11f : id == "spitter" ? 26f : 24f) / 35f;

        /// <summary>The Stag, from BossController: trot while chasing, wind-up on the telegraph, run on the charge.</summary>
        public static void TickBoss(Enemy e, string pose, Vector2 heading, float speed, float dt)
        {
            if (e.Art == null) return;
            int clip = e.Art.ClipIndex(pose);
            if (clip < 0) return;
            if (heading.sqrMagnitude > 0.0001f)
            {
                int d = CharacterSheet.Dir8(heading);
                if (pose != "trot") { e.Dir = d; e.TurnT = 0f; }            // wind-up and charge snap to the lane
                else if (d != e.Dir) { e.TurnT += dt; if (e.TurnT > StagTurnHold) { e.Dir = d; e.TurnT = 0f; } }
                else e.TurnT = 0f;
            }
            if (clip != e.Clip) { e.Clip = clip; e.AnimPhase = 0f; }
            e.AnimPhase = Mathf.Repeat(e.AnimPhase + dt * CharacterSheet.LoopsPerSecond(e.Art.Clips[clip], speed), 1f);
            var s = e.Art.AtPhase(clip, e.Dir, e.AnimPhase);
            if (e.Sr.sprite != s) e.Sr.sprite = s;
            e.Sr.color = StateColor(e);
        }
    }
}
