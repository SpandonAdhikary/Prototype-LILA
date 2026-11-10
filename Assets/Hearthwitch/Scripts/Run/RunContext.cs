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

        // Boss arena: while active, the witch and every enemy are kept inside this rectangle.
        public static bool ArenaActive;
        public static UnityEngine.Vector2 ArenaCenter;
        public static UnityEngine.Vector2 ArenaHalfSize;

        /// <summary>Keeps a point inside the arena (minus the body radius). Returns the point unchanged when no arena.</summary>
        public static UnityEngine.Vector2 ClampToArena(UnityEngine.Vector2 p, float bodyRadius)
        {
            if (!ArenaActive) return p;
            float hx = UnityEngine.Mathf.Max(0f, ArenaHalfSize.x - bodyRadius);
            float hy = UnityEngine.Mathf.Max(0f, ArenaHalfSize.y - bodyRadius);
            return new UnityEngine.Vector2(
                UnityEngine.Mathf.Clamp(p.x, ArenaCenter.x - hx, ArenaCenter.x + hx),
                UnityEngine.Mathf.Clamp(p.y, ArenaCenter.y - hy, ArenaCenter.y + hy));
        }

        /// <summary>
        /// True when a body touches an arena wall. `inward` points back into the arena (summed for corners).
        /// </summary>
        public static bool TouchesArenaWall(UnityEngine.Vector2 p, float bodyRadius, out UnityEngine.Vector2 inward)
        {
            inward = UnityEngine.Vector2.zero;
            if (!ArenaActive) return false;
            const float Skin = 0.02f;
            var d = p - ArenaCenter;
            float hx = ArenaHalfSize.x - bodyRadius - Skin, hy = ArenaHalfSize.y - bodyRadius - Skin;
            if (d.x >= hx) inward.x = -1f; else if (d.x <= -hx) inward.x = 1f;
            if (d.y >= hy) inward.y = -1f; else if (d.y <= -hy) inward.y = 1f;
            if (inward == UnityEngine.Vector2.zero) return false;
            inward.Normalize();
            return true;
        }

        public static void Clear()
        {
            Db = null; Cfg = null; Run = null; Player = null; Health = null; Stats = null; CameraRig = null;
            Enemies = null; Combat = null; Pickups = null; Inventory = null; XP = null; Fx = null;
            ArenaActive = false;
        }
    }
}
