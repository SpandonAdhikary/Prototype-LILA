using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Reads the SpawnTable against the run clock. Each entry keeps its own next-spawn time.
    /// At the enemy cap an entry waits without advancing. Rings fire once at their time.
    /// </summary>
    public class EnemySpawner
    {
        readonly SpawnTable table;
        readonly float[] nextTime;
        readonly bool[] ringDone;
        public bool Stopped { get; set; }
        public bool BossEnabled { get; set; }
        public bool BossSpawned { get; private set; }
        float fillBudget;

        public EnemySpawner(SpawnTable table)
        {
            this.table = table;
            nextTime = new float[table.entries.Length];
            for (int i = 0; i < nextTime.Length; i++) nextTime[i] = table.entries[i].startTime;
            ringDone = new bool[table.rings.Length];
        }

        public void Tick(float t)
        {
            if (Stopped) return;
            var enemies = RunContext.Enemies;
            float minutes = t / 60f;

            for (int i = 0; i < table.entries.Length; i++)
            {
                var en = table.entries[i];
                if (en.enemy == null || t < nextTime[i] || t >= en.endTime) continue;
                int room = table.maxAlive - enemies.AliveCount;
                if (room < 1) continue; // at the cap: wait and try again next frame
                int count = Mathf.Min(en.countPerSpawn, room);
                if (en.asPack)
                {
                    Vector2 c = RunContext.Run.RandomRingPoint();
                    for (int k = 0; k < count; k++)
                        enemies.Spawn(en.enemy, c + Random.insideUnitCircle * RunContext.Cfg.packScatter, minutes);
                }
                else
                {
                    for (int k = 0; k < count; k++) enemies.Spawn(en.enemy, RunContext.Run.RandomRingPoint(), minutes);
                }
                nextTime[i] += en.interval;
            }

            for (int i = 0; i < table.rings.Length; i++)
            {
                if (ringDone[i] || t < table.rings[i].time) continue;
                ringDone[i] = true;
                SpawnRing(table.rings[i], minutes);
            }

            // Minimum population: top up with the filler enemy so the screen is always crowded.
            if (table.fillerEnemy != null)
            {
                bool bossActive = t >= table.bossTime;
                int target = Mathf.Min(table.maxAlive, table.MinAliveAt(t, bossActive));
                int deficit = target - enemies.AliveCount;
                if (deficit > 0)
                {
                    fillBudget = Mathf.Min(fillBudget + table.maxFillPerSecond * Time.deltaTime, deficit);
                    while (fillBudget >= 1f)
                    {
                        enemies.Spawn(table.fillerEnemy, RunContext.Run.RandomRingPoint(), minutes);
                        fillBudget -= 1f;
                    }
                }
                else fillBudget = 0f;
            }

            if (BossEnabled && !BossSpawned && table.boss != null && t >= table.bossTime)
            {
                BossSpawned = true;
                var boss = enemies.Spawn(table.boss, RunContext.Run.RandomRingPoint(), minutes);
                BossController.Attach(boss);
                GameEvents.BossSpawned();
            }
        }

        /// <summary>Evenly spaced over 360 degrees minus the gap, from a random start, so there is always a way out.</summary>
        void SpawnRing(RingEvent ring, float minutes)
        {
            if (ring.enemy == null || ring.count <= 0) return;
            Vector2 center = RunContext.Player.Position;
            float arc = 360f - ring.gapAngleDegrees;
            float start = Random.Range(0f, 360f);
            float step = ring.count > 1 ? arc / (ring.count - 1) : 0f;
            for (int k = 0; k < ring.count; k++)
            {
                float a = (start + step * k) * Mathf.Deg2Rad;
                RunContext.Enemies.Spawn(ring.enemy, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ring.radius, minutes);
            }
        }
    }
}
