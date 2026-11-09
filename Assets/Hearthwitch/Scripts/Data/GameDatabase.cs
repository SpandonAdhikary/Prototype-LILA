using UnityEngine;

namespace Hearthwitch
{
    /// <summary>Root asset in Resources that references every data asset.</summary>
    [CreateAssetMenu(menuName = "Hearthwitch/GameDatabase")]
    public class GameDatabase : ScriptableObject
    {
        public const string ResourcePath = "HearthwitchDatabase";

        public BalanceConfig balance;
        public WeaponDef startingWeapon;
        public WeaponDef[] extraStartingWeapons;   // equipped at the start of every run, after the starting weapon
        public WeaponDef[] weapons;
        public PassiveDef[] passives;
        public EnemyDef[] enemies;
        public SpawnTable spawnTable;
        public BuildingDef[] buildings;
        public DiseaseDef disease;

        public BuildingDef Building(BuildingId id)
        {
            foreach (var b in buildings) if (b.id == id) return b;
            return null;
        }
    }
}
