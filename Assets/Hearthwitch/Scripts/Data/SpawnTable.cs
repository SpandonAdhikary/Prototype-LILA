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
        public float bossTime = 240f;    // 4:00
        public float victoryTime = 300f; // 5:00
        public int maxAlive = 150;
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
