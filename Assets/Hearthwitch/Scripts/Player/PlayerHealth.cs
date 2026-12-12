using UnityEngine;

namespace Hearthwitch
{
    /// <summary>HP, regeneration, invulnerability frames, white flash, the one revive, and a heal on every level-up.</summary>
    public class PlayerHealth : MonoBehaviour
    {
        public float Current { get; private set; }
        public float Max { get; private set; }
        public bool IsAlive => Current > 0f;
        public bool HasRevive { get; set; }

        /// <summary>Raised with the witch's position when the revive fires (enemies get pushed back).</summary>
        public event System.Action<Vector2> OnRevived;

        SpriteRenderer body, hpFill;
        /// <summary>The flicker's "on" colour. White for the placeholder; SpriteFx.FlashB for the character art.</summary>
        public Color FlashColor = Color.white;
        Color bodyColor;
        float invuln, flash;
        BalanceConfig cfg;

        public void Init(BalanceConfig cfg, SpriteRenderer body, SpriteRenderer hpFill)
        {
            this.cfg = cfg; this.body = body; this.hpFill = hpFill;
            bodyColor = body.color;
            Max = RunContext.Stats.Get(StatType.MaxHP);
            Current = Max;
            UpdateBar();
            GameEvents.OnLevelUp -= OnLevelUp;
            GameEvents.OnLevelUp += OnLevelUp;
        }

        void OnDestroy() => GameEvents.OnLevelUp -= OnLevelUp;

        /// <summary>Every level gained restores levelUpHealPercent of max HP (20%).</summary>
        void OnLevelUp(int level)
        {
            if (cfg != null && cfg.levelUpHealPercent > 0f) Heal(Max * cfg.levelUpHealPercent);
        }

        /// <summary>When max HP rises, current HP rises by the same amount.</summary>
        public void RefreshMax()
        {
            float newMax = RunContext.Stats.Get(StatType.MaxHP);
            if (newMax > Max) Current += newMax - Max;
            Max = newMax;
            Current = Mathf.Min(Current, Max);
            UpdateBar();
        }

        public void Heal(float amount)
        {
            if (!IsAlive) return;
            Current = Mathf.Min(Max, Current + amount);
            UpdateBar();
        }

        public void GrantInvulnerability(float seconds) => invuln = Mathf.Max(invuln, seconds);

        public void TakeDamage(float amount)
        {
            if (!IsAlive || invuln > 0f || amount <= 0f) return;
            Current -= amount;
            invuln = cfg.invulnSeconds;
            flash = cfg.invulnSeconds;
            GameEvents.PlayerDamaged(amount);
            RunContext.CameraRig?.Shake(cfg.shakeSeconds, cfg.shakeStrength);
            if (Current <= 0f)
            {
                if (HasRevive)
                {
                    HasRevive = false;
                    Current = Max * cfg.reviveHealthPercent;
                    invuln = cfg.reviveInvuln;
                    OnRevived?.Invoke(transform.position);
                }
                else
                {
                    Current = 0f;
                    RunContext.Run?.OnPlayerDied();
                }
            }
            UpdateBar();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (invuln > 0f) invuln -= dt;
            if (flash > 0f)
            {
                flash -= dt;
                body.color = Mathf.Repeat(flash, 0.12f) > 0.06f ? FlashColor : bodyColor;
                if (flash <= 0f) body.color = bodyColor;
            }
            float regen = RunContext.Stats != null ? RunContext.Stats.Get(StatType.Regen) : 0f;
            if (regen > 0f && IsAlive && Current < Max)
            {
                Current = Mathf.Min(Max, Current + regen * dt);
                UpdateBar();
            }
        }

        void UpdateBar()
        {
            if (hpFill == null) return;
            float f = Max > 0 ? Mathf.Clamp01(Current / Max) : 0f;
            var t = hpFill.transform;
            t.localScale = new Vector3(0.9f * f, t.localScale.y, 1f);
            t.localPosition = new Vector3(-0.45f + 0.45f * f, t.localPosition.y, 0f);
        }
    }
}
