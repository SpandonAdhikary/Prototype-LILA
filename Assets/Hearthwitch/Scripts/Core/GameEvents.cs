using System;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>Static events so run systems don't reference each other directly.</summary>
    public static class GameEvents
    {
        public static event Action<EnemyDef, Vector2> OnEnemyKilled;
        public static event Action<float> OnPlayerDamaged;
        public static event Action<int> OnXPGained;
        public static event Action<int> OnLevelUp;
        public static event Action<PickupType, int> OnPickupCollected;
        public static event Action OnBossSpawned;
        public static event Action OnBossDefeated;
        public static event Action<RunResult> OnRunEnded;

        public static void EnemyKilled(EnemyDef d, Vector2 p) => OnEnemyKilled?.Invoke(d, p);
        public static void PlayerDamaged(float a) => OnPlayerDamaged?.Invoke(a);
        public static void XPGained(int a) => OnXPGained?.Invoke(a);
        public static void LevelUp(int l) => OnLevelUp?.Invoke(l);
        public static void PickupCollected(PickupType t, int v) => OnPickupCollected?.Invoke(t, v);
        public static void BossSpawned() => OnBossSpawned?.Invoke();
        public static void BossDefeated() => OnBossDefeated?.Invoke();
        public static void RunEnded(RunResult r) => OnRunEnded?.Invoke(r);

        /// <summary>Drop every subscriber. Called at startup and when a run scene unloads.</summary>
        public static void Clear()
        {
            OnEnemyKilled = null; OnPlayerDamaged = null; OnXPGained = null; OnLevelUp = null;
            OnPickupCollected = null; OnBossSpawned = null; OnBossDefeated = null; OnRunEnded = null;
        }
    }
}
