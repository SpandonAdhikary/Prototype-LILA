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

        public static void Clear()
        {
            Db = null; Cfg = null; Run = null; Player = null; Health = null; Stats = null; CameraRig = null;
            Enemies = null; Combat = null; Pickups = null; Inventory = null; XP = null;
        }
    }
}
