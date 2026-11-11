using System;
using UnityEngine;

namespace Hearthwitch
{
    [CreateAssetMenu(menuName = "Hearthwitch/SpawnTable")]
    public class SpawnTable : ScriptableObject
    {
        public SpawnEntry[] entries;
        public RingEvent[] rings;
        public EnemyDef boss;
        public float bossTime = 270f;    // 4:30
        public float victoryTime = 330f; // unused: the run ends when the boss or the witch dies
        public int maxAlive = 500;

        [Header("Minimum population: a gentle start, then an overwhelming ramp")]
        public EnemyDef fillerEnemy;             // topped up whenever alive falls below the minimum
        public int minAliveStart = 12;           // at 0:00
        public int minAliveAtRampStart = 30;     // at rampStartSeconds (end of the gentle phase)
        public float rampStartSeconds = 120f;    // 2:00
        public int minAliveEnd = 500;            // reached at rampEndSeconds
        public float rampEndSeconds = 270f;      // 4:30, when the boss arrives
        public int minAliveDuringBoss = 200;     // from bossTime until the boss dies
        public float maxFillPerSecond = 60f;     // top-up rate limit so enemies stream in

        public int MinAliveAt(float t, bool bossActive)
        {
            if (bossActive) return minAliveDuringBoss;
            if (t < rampStartSeconds)
            {
                float k = rampStartSeconds > 0 ? t / rampStartSeconds : 1f;
                return Mathf.RoundToInt(Mathf.Lerp(minAliveStart, minAliveAtRampStart, k));
            }
            float span = Mathf.Max(1f, rampEndSeconds - rampStartSeconds);
            return Mathf.RoundToInt(Mathf.Lerp(minAliveAtRampStart, minAliveEnd, Mathf.Clamp01((t - rampStartSeconds) / span)));
        }
    }

    [Serializable]
    public struct SpawnEntry
    {
        public float startTime, endTime;
        public EnemyDef enemy;
        public int countPerSpawn;
        public float interval;
        public bool asPack;
    }

    [Serializable]
    public struct RingEvent
    {
        public float time;
        public EnemyDef enemy;
        public int count;
        public float radius, gapAngleDegrees;
    }
}
