using UnityEngine;

namespace Hearthwitch
{
    public struct DamageInfo
    {
        public float amount;
        public Vector2 knockbackDir;
        public float knockback;
    }

    public interface IDamageable
    {
        bool IsAlive { get; }
        void TakeDamage(DamageInfo info);
    }

    /// <summary>One pooled infected. Moved and ticked by EnemyManager, not by its own Update.</summary>
    public class Enemy : IDamageable
    {
        public EnemyDef Def;
        public GameObject Go;
        public Transform Tr;
        public SpriteRenderer Sr;
        public float Hp, MaxHp, ContactDamage, Speed, Radius;
        public Vector2 Knock;       // knockback velocity, decays over about 0.15 s
        public float Flash;
        public bool Alive;
        public bool CustomMovement; // the boss moves itself
        public int Index;           // slot in EnemyManager.Active
        public float SlowFactor = 1f, SlowTimer, FreezeTimer;
        public float ShotTimer;     // ranged enemies: time to next shot
        // character art (EnemyArt): null keeps the placeholder shape
        public CharacterSheet Art;
        /// <summary>The direction of the last hit (her attack's travel), for where sparks fly and the burn starts.</summary>
        public Vector2 LastHitDir;
        public SpriteRenderer Shell; // PowerArt: the frost crystal over a frozen enemy
        public float ShellAge;
        public int Clip = -1, HotClip = -1, Face = 1, Dir;
        public float AnimPhase, TurnT;
        float lastFlashAt = -1f;

        public bool IsAlive => Alive;

        /// <summary>Movement multiplier from slows and freezes.</summary>
        public float MoveFactor => FreezeTimer > 0f ? 0f : (SlowTimer > 0f ? SlowFactor : 1f);

        /// <summary>Refreshes a slow; the strongest active slow wins. The boss takes half strength.</summary>
        public void ApplySlow(float percent, float seconds)
        {
            if (percent <= 0f) return;
            if (Def.behavior == EnemyBehavior.Boss) percent *= 0.5f;
            float f = 1f - Mathf.Clamp01(percent);
            if (SlowTimer <= 0f || f <= SlowFactor) SlowFactor = f;
            SlowTimer = Mathf.Max(SlowTimer, seconds);
        }

        /// <summary>Stops the enemy in place. Bosses are immune.</summary>
        public void Freeze(float seconds)
        {
            if (Def.behavior == EnemyBehavior.Boss) return;
            FreezeTimer = Mathf.Max(FreezeTimer, seconds);
        }

        public Vector2 Pos
        {
            get => Tr.position;
            set => Tr.position = new Vector3(value.x, value.y, 0f);
        }

        /// <summary>Raised for every hit that lands (damage numbers hook in here).</summary>
        public static event System.Action<Vector2, float> OnHit;

        public static void ClearEvents() => OnHit = null;

        public void TakeDamage(DamageInfo info)
        {
            if (!Alive || info.amount <= 0f) return;
            Hp -= info.amount;
            LastHitDir = info.knockbackDir.sqrMagnitude > 0.0001f ? info.knockbackDir.normalized
                : RunContext.Player != null ? (Pos - RunContext.Player.Position).normalized : Vector2.right;
            // Flash white at most every 0.25 s, so constant hits (aura, clouds) don't keep it white.
            // (the Stag's art never flashes: in the art engine its bones and Blight fire read every hit as sparks instead)
            if (Time.time - lastFlashAt >= 0.25f && !(Art != null && Def.behavior == EnemyBehavior.Boss && CoreLooks.On))
            {
                lastFlashAt = Time.time;
                Flash = RunContext.Cfg.hitFlashSeconds;
                Sr.color = Art != null ? SpriteFx.FlashA : Color.white;
                if (CoreLooks.On) CoreLooks.Hit(this, LastHitDir);
            }
            if (info.knockback > 0f && Def.knockbackResist < 1f)
                Knock += info.knockbackDir.normalized * (info.knockback / 0.05f) * (1f - Def.knockbackResist);
            OnHit?.Invoke(Pos, info.amount);
            if (Hp <= 0f) RunContext.Enemies.Kill(this, true);
        }
    }
}
