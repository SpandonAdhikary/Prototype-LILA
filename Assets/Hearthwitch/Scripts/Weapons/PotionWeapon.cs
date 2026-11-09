using UnityEngine;

namespace Hearthwitch
{
    /// <summary>Spore Flask: lobs `count` flasks at random enemies within range; each leaves a damaging cloud.</summary>
    public class PotionWeapon : Weapon
    {
        public PotionWeapon(WeaponDef def) : base(def) { }

        protected override bool TryFire()
        {
            Vector2 from = RunContext.Player.Position;
            var first = RunContext.Enemies.GetRandom(from, Def.targetRange);
            if (first == null) return false;
            var lvl = Current;
            int count = Mathf.Max(1, lvl.count);
            for (int i = 0; i < count; i++)
            {
                var target = i == 0 ? first : RunContext.Enemies.GetRandom(from, Def.targetRange) ?? first;
                Vector2 to = target.Pos + (i > 0 && target == first ? Random.insideUnitCircle * 1.2f : Vector2.zero);
                RunContext.Combat.ThrowFlask(Def, from, to, lvl.travelTime,
                    lvl.radius * AreaScale, lvl.duration, lvl.tickInterval, Damage(lvl.damage), lvl.slowPercent, lvl.freezeTime);
            }
            return true;
        }
    }
}
