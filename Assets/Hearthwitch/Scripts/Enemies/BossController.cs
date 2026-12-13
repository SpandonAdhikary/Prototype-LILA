using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Blightbloom Stag, three phases by HP (GDD section 5, plus spore mines; more aggressive after playtest):
    /// 1 (100-60%): chase, a telegraphed charge (red line, then a dash) every chargeInterval, and a
    ///    90-degree fan of spores every fanInterval.
    /// 2 (60-25%): adds summonCount minions every summonInterval and spore bursts between them.
    /// 3 (below 25%): moves and attacks phase3SpeedMultiplier faster (every timer shortens), the fan
    ///    becomes a full ring every ringInterval, and toxic spore mines drop along its path.
    /// Knockback immune (knockbackResist 1), never frozen, slows at half strength (see Enemy).
    /// </summary>
    public class BossController : MonoBehaviour
    {
        enum Move { Chase, Telegraph, Charge }

        Enemy enemy;
        EnemyDef def;
        Move move;
        int phase;
        float fanTimer, chargeTimer, summonTimer, burstTimer, mineTimer, stateTimer;
        Vector2 chargeDir;
        SpriteRenderer telegraph;
        // StagLooks: where the next summons' thorn buds are swelling (they climb out there)
        Vector2[] budAt;
        bool budding;
        const float BudTime = 0.8f;

        public static BossController Attach(Enemy e)
        {
            var bc = e.Go.GetComponent<BossController>();
            if (bc == null)
            {
                bc = e.Go.AddComponent<BossController>();
                if (e.Art == null) bc.BuildVisuals(e);
            }
            bc.enemy = e;
            bc.def = e.Def;
            e.Sr.sortingOrder = Sorting.Enemies + 5; // drawn above the swarm
            bc.phase = 1;
            bc.move = Move.Chase;
            bc.fanTimer = e.Def.fanInterval * 0.5f; // first fan comes a little sooner
            bc.chargeTimer = e.Def.chargeInterval;
            bc.summonTimer = e.Def.summonInterval;
            bc.burstTimer = e.Def.summonInterval * 0.5f + e.Def.burstOffset; // between summons
            bc.mineTimer = 0f;
            bc.budding = false;
            return bc;
        }

        void BuildVisuals(Enemy e)
        {
            // Children use local units of the parent, whose scale is the boss size.
            var outline = ShapeLibrary.MakeSprite("Outline", ShapeType.Hexagon, new Color32(0xE0, 0x40, 0x40, 0xFF), 1.1f, Sorting.Enemies + 4, e.Tr);
            outline.transform.localPosition = Vector3.zero;
            var antlerColor = new Color32(0x8A, 0x6A, 0x3A, 0xFF);
            var left = ShapeLibrary.MakeSprite("AntlerL", ShapeType.Triangle, antlerColor, 0.35f, Sorting.Enemies + 6, e.Tr);
            left.transform.localPosition = new Vector3(-0.28f, 0.55f, 0f);
            left.transform.localRotation = Quaternion.Euler(0, 0, 20f);
            var right = ShapeLibrary.MakeSprite("AntlerR", ShapeType.Triangle, antlerColor, 0.35f, Sorting.Enemies + 6, e.Tr);
            right.transform.localPosition = new Vector3(0.28f, 0.55f, 0f);
            right.transform.localRotation = Quaternion.Euler(0, 0, -20f);
        }

        void OnDisable() => ClearTelegraph();

        void ClearTelegraph()
        {
            if (telegraph != null) Destroy(telegraph.gameObject);
            telegraph = null;
        }

        int PhaseFor(float hpFraction) => hpFraction <= def.phase3At ? 3 : hpFraction <= def.phase2At ? 2 : 1;

        void Update()
        {
            if (enemy == null || !enemy.Alive || RunContext.Player == null) { ClearTelegraph(); return; }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            int p = PhaseFor(enemy.Hp / Mathf.Max(1f, enemy.MaxHp));
            if (p != phase)
            {
                phase = p;
                RunContext.CameraRig?.Shake(0.3f, 0.2f);
                if (StagLooks.On) StagLooks.PhaseBreak(enemy, phase);
                Debug.Log($"Hearthwitch: boss enters phase {phase}.");
            }
            float speedMul = phase >= 3 ? def.phase3SpeedMultiplier : 1f;

            Vector2 pos = enemy.Pos;
            Vector2 toPlayer = RunContext.Player.Position - pos;

            AnimateArt(toPlayer, speedMul, dt);

            switch (move)
            {
                case Move.Chase:
                    enemy.ContactDamage = def.contactDamage;
                    if (toPlayer.sqrMagnitude > 0.0001f)
                        enemy.Pos = RunContext.ClampToArena(pos + toPlayer.normalized * (def.moveSpeed * speedMul * enemy.MoveFactor * dt), def.Radius);
                    chargeTimer -= dt;
                    if (chargeTimer <= 0f) StartTelegraph(pos, toPlayer, speedMul);
                    break;

                case Move.Telegraph:
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        ClearTelegraph();
                        move = Move.Charge;
                        stateTimer = def.chargeDuration;
                        enemy.ContactDamage = def.chargeDamage;
                        RunContext.CameraRig?.Shake(0.2f, 0.15f);
                        if (StagLooks.On) StagLooks.Launch(enemy, chargeDir, def.chargeDuration);
                    }
                    break;

                case Move.Charge:
                    enemy.Pos = RunContext.ClampToArena(pos + chargeDir * (def.chargeSpeed * speedMul * enemy.MoveFactor * dt), def.Radius);
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        move = Move.Chase;
                        chargeTimer = def.chargeInterval / speedMul;
                        enemy.ContactDamage = def.contactDamage;
                    }
                    break;
            }

            if (StagLooks.On) StagLooks.Tick(enemy, (int)move, move == Move.Chase ? toPlayer.normalized : chargeDir, stateTimer, phase, dt);

            // Spores: a fan in phases 1-2, a full ring in phase 3. Not while winding up a charge.
            fanTimer -= dt;
            if (fanTimer <= 0f && move != Move.Telegraph)
            {
                if (phase >= 3) { fanTimer = def.ringInterval / speedMul; FireSpores(toPlayer, 360f, def.ringCount, true); }
                else { fanTimer = def.fanInterval; FireSpores(toPlayer, def.fanAngle, def.fanCount, false); }
            }

            // Summons from phase 2.
            if (phase >= 2 && def.summonEnemy != null)
            {
                summonTimer -= dt;
                // StagLooks: thorn buds swell where they will climb out, for the last 0.8 s before the summons
                if (StagLooks.On && !budding && summonTimer > 0f && summonTimer <= BudTime)
                {
                    budding = true;
                    if (budAt == null || budAt.Length != def.summonCount) budAt = new Vector2[def.summonCount];
                    for (int i = 0; i < def.summonCount; i++)
                    {
                        float a = (360f / def.summonCount * i) * Mathf.Deg2Rad;
                        budAt[i] = RunContext.ClampToArena(enemy.Pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (def.Radius + 0.6f), 0.3f);
                        StagLooks.Bud(budAt[i], summonTimer);
                    }
                }
                if (summonTimer <= 0f)
                {
                    summonTimer = def.summonInterval / speedMul;
                    float minutes = RunContext.Run != null ? RunContext.Run.Clock / 60f : 0f;
                    for (int i = 0; i < def.summonCount; i++)
                    {
                        float a = (360f / def.summonCount * i) * Mathf.Deg2Rad;
                        Vector2 at = budding && budAt != null && i < budAt.Length ? budAt[i] : enemy.Pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (def.Radius + 0.6f);
                        RunContext.Enemies.Spawn(def.summonEnemy, at, minutes);
                    }
                    budding = false;
                }
            }

            // Spore burst from phase 2: a ring of slow spores, offset from the summons.
            if (phase >= 2 && def.burstCount > 0)
            {
                burstTimer -= dt;
                if (burstTimer <= 0f)
                {
                    burstTimer = def.burstInterval / speedMul;
                    float start = Random.Range(0f, 360f);
                    for (int i = 0; i < def.burstCount; i++)
                    {
                        float a = (start + 360f * i / def.burstCount) * Mathf.Deg2Rad;
                        RunContext.Combat.FireEnemyShot(enemy.Pos, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), def.burstSpeed, def.shotDamage, def.burstLife);
                    }
                    if (StagLooks.On) StagLooks.Volley(enemy, toPlayer);
                    RunContext.CameraRig?.Shake(0.12f, 0.08f);
                }
            }

            // Spore mines along its path in phase 3.
            if (phase >= 3)
            {
                mineTimer -= dt;
                if (mineTimer <= 0f)
                {
                    mineTimer = def.mineInterval;
                    RunContext.Combat.SpawnHazard(enemy.Pos, def.mineRadius, def.mineLife, def.mineTickDamage);
                }
            }
        }

        /// <summary>The Stag's art: trot while chasing, wind-up on the telegraph, run on the charge (visual only).</summary>
        void AnimateArt(Vector2 toPlayer, float speedMul, float dt)
        {
            if (enemy.Art == null) return;
            switch (move)
            {
                case Move.Chase: EnemyArt.TickBoss(enemy, "trot", toPlayer, def.moveSpeed * speedMul * enemy.MoveFactor, dt); break;
                case Move.Telegraph: EnemyArt.TickBoss(enemy, "wind", chargeDir, 0f, dt); break;
                case Move.Charge: EnemyArt.TickBoss(enemy, "run", chargeDir, def.chargeSpeed * speedMul * enemy.MoveFactor, dt); break;
            }
        }

        void StartTelegraph(Vector2 pos, Vector2 toPlayer, float speedMul)
        {
            move = Move.Telegraph;
            stateTimer = def.chargeTelegraph / speedMul;
            chargeDir = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : Vector2.down;
            ClearTelegraph();
            float length = def.chargeSpeed * speedMul * def.chargeDuration + def.Radius;
            if (StagLooks.On) StagLooks.Telegraph(enemy, chargeDir, length, stateTimer); // the violet lane
            else telegraph = RunContext.Combat.TelegraphLine(pos, chargeDir, length, 0.35f);
        }

        void FireSpores(Vector2 toPlayer, float arc, int count, bool fullRing)
        {
            if (StagLooks.On) StagLooks.Volley(enemy, toPlayer);
            float baseAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
            int n = Mathf.Max(1, count);
            for (int i = 0; i < n; i++)
            {
                float a = fullRing
                    ? baseAngle + 360f * i / n
                    : baseAngle + (n > 1 ? Mathf.Lerp(-arc * 0.5f, arc * 0.5f, i / (float)(n - 1)) : 0f);
                float r = a * Mathf.Deg2Rad;
                RunContext.Combat.FireEnemyShot(enemy.Pos, new Vector2(Mathf.Cos(r), Mathf.Sin(r)), def.shotSpeed, def.shotDamage, def.shotLife);
            }
        }
    }
}
