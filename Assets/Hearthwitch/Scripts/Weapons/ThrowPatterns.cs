using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Fixed throw directions for flask weapons by flask count: 2 = up/down, 3 = + left, 4 = + right,
    /// 5 = a pentagon with one point up. A rotation (degrees) turns the whole pattern, so Frostdew
    /// (45 degrees) lands between Spore Flask's blasts.
    /// </summary>
    public static class ThrowPatterns
    {
        static readonly Vector2[][] Base =
        {
            null,
            null,
            new[] { Vector2.up, Vector2.down },
            new[] { Vector2.up, Vector2.down, Vector2.left },
            new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right },
            Pentagon(),
        };

        static Vector2[] Pentagon()
        {
            var p = new Vector2[5];
            for (int i = 0; i < 5; i++)
            {
                float a = (90f + 72f * i) * Mathf.Deg2Rad;
                p[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            return p;
        }

        /// <summary>Fills `results` with landing points around `center` for 2 to 5 flasks.</summary>
        public static void Points(int count, Vector2 center, float distance, float rotationDegrees, List<Vector2> results)
        {
            results.Clear();
            var dirs = Base[Mathf.Clamp(count, 2, 5)];
            float r = rotationDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(r), sin = Mathf.Sin(r);
            foreach (var d in dirs)
                results.Add(center + new Vector2(d.x * cos - d.y * sin, d.x * sin + d.y * cos) * distance);
        }
    }
}
