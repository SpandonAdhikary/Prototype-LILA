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

        public bool IsAlive => Alive;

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
            Flash = RunContext.Cfg.hitFlashSeconds;
            Sr.color = Color.white;
            if (info.knockback > 0f && Def.knockbackResist < 1f)
                Knock += info.knockbackDir.normalized * (info.knockback / 0.05f) * (1f - Def.knockbackResist);
            OnHit?.Invoke(Pos, info.amount);
            if (Hp <= 0f) RunContext.Enemies.Kill(this, true);
        }
    }
}
