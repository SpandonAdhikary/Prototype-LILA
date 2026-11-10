namespace Hearthwitch
{
    /// <summary>How run systems find each other. Filled by RunController, cleared when the run unloads.</summary>
    public static class RunContext
    {
        public static GameDatabase Db;
        public static BalanceConfig Cfg;
        public static RunController Run;
        public static PlayerController Player;
        public static PlayerHealth Health;
        public static PlayerStats Stats;
        public static CameraRig CameraRig;
        public static EnemyManager Enemies;
        public static CombatManager Combat;
        public static PickupManager Pickups;
        public static WeaponInventory Inventory;
        public static XPSystem XP;
        public static FxManager Fx;

        // Boss arena: while active, the witch and every enemy are kept inside this circle.
        public static bool ArenaActive;
        public static UnityEngine.Vector2 ArenaCenter;
        public static float ArenaRadius;

        /// <summary>Keeps a point inside the arena (minus the body radius). Returns the point unchanged when no arena.</summary>
        public static UnityEngine.Vector2 ClampToArena(UnityEngine.Vector2 p, float bodyRadius)
        {
            if (!ArenaActive) return p;
            var d = p - ArenaCenter;
            float max = UnityEngine.Mathf.Max(0f, ArenaRadius - bodyRadius);
            return d.sqrMagnitude > max * max ? ArenaCenter + d.normalized * max : p;
        }

        public static void Clear()
        {
            Db = null; Cfg = null; Run = null; Player = null; Health = null; Stats = null; CameraRig = null;
            Enemies = null; Combat = null; Pickups = null; Inventory = null; XP = null; Fx = null;
            ArenaActive = false;
        }
    }
}
