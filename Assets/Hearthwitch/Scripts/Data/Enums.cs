namespace Hearthwitch
{
    public enum StatType { MaxHP, Regen, MoveSpeed, Might, Cooldown, Area, Magnet, Foraging, Rerolls }
    public enum WeaponKind { Spell, Potion, Familiar }
    public enum WeaponBehavior { Projectile, Potion, Orbit, Pulse, Familiar, Explosive, Bouncer, Missile }
    public enum TargetRule { Nearest, Random, Self }
    public enum EnemyBehavior { Chase, Boss, Ranged }
    public enum WitchLook { Hat, NoHat }
    public enum IngredientType { Herb, Mushroom, Crystal }
    public enum BuildingId { HearthCottage, HerbalistHut, Apothecary, MoonLibrary, CatShelter }
    public enum ShapeType { Circle, Square, Diamond, Triangle, Hexagon, Ring }
    public enum PickupType { Gem, Herb, Mushroom, Crystal, Honey }
    public enum PotionQuality { Spoiled, Weak, Good, Perfect }

    /// <summary>Sorting orders, back to front (GDD section 10).</summary>
    public static class Sorting
    {
        public const int Background = -100;
        public const int Ground = 0;
        public const int Pickups = 10;
        public const int Enemies = 20;
        public const int Player = 30;
        public const int Projectiles = 40;
        public const int Overhead = 50;
    }
}
