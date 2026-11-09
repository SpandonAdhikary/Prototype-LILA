using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Blightbloom Stag, simple version (phase 1 only): chases the witch and fires a fan of spores
    /// every `fanInterval` seconds. Knockback immune (via knockbackResist 1); slows work at half
    /// strength (Enemy.ApplySlow). Contact damage is handled by EnemyManager like any enemy.
    /// </summary>
    public class BossController : MonoBehaviour
    {
        Enemy enemy;
        EnemyDef def;
        float fanTimer;

        public static BossController Attach(Enemy e)
        {
            var bc = e.Go.GetComponent<BossController>();
            if (bc == null)
            {
                bc = e.Go.AddComponent<BossController>();
                bc.BuildVisuals(e);
            }
            bc.enemy = e;
            bc.def = e.Def;
            e.Sr.sortingOrder = Sorting.Enemies + 5; // drawn above the swarm
            bc.fanTimer = e.Def.fanInterval * 0.5f; // first fan comes a little sooner
            return bc;
        }

        void BuildVisuals(Enemy e)
        {
            // Children use local units of the parent, whose scale is the boss size (3 u).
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

        void Update()
        {
            if (enemy == null || !enemy.Alive || RunContext.Player == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector2 pos = enemy.Pos;
            Vector2 to = RunContext.Player.Position - pos;
            if (to.sqrMagnitude > 0.0001f)
                enemy.Pos = pos + to.normalized * (def.moveSpeed * enemy.MoveFactor * dt);

            fanTimer -= dt;
            if (fanTimer <= 0f)
            {
                fanTimer = def.fanInterval;
                FireFan(to);
            }
        }

        void FireFan(Vector2 toPlayer)
        {
            float baseAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
            int n = Mathf.Max(1, def.fanCount);
            for (int i = 0; i < n; i++)
            {
                float a = baseAngle + (n > 1 ? Mathf.Lerp(-def.fanAngle * 0.5f, def.fanAngle * 0.5f, i / (float)(n - 1)) : 0f);
                float r = a * Mathf.Deg2Rad;
                RunContext.Combat.FireEnemyShot(enemy.Pos, new Vector2(Mathf.Cos(r), Mathf.Sin(r)), def.shotSpeed, def.shotDamage, def.shotLife);
            }
        }
    }
}
