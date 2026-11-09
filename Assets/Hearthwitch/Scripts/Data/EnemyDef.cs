using UnityEngine;

namespace Hearthwitch
{
    [CreateAssetMenu(menuName = "Hearthwitch/Enemy")]
    public class EnemyDef : ScriptableObject
    {
        public string id;
        public string displayName;
        public EnemyBehavior behavior;
        public ShapeType shape = ShapeType.Circle;
        public Color color = Color.green;
        public float size = 0.8f;            // diameter in u
        public float maxHP = 20f;
        public float moveSpeed = 1.1f;
        public float contactDamage = 8f;
        public int xpValue = 1;
        [Range(0, 1)] public float knockbackResist;
        [Range(0, 1)] public float herbChance, mushroomChance, crystalChance, honeyChance;

        [Header("Boss only")]
        public float fanInterval = 6f;
        public int fanCount = 8;
        public float fanAngle = 90f;
        public float shotDamage = 10f;
        public float shotSpeed = 4f;
        public float shotLife = 4f;
        public int dropHerbs = 10, dropMushrooms = 6, dropCrystals = 3;

        public float Radius => size * 0.5f;
    }
}
