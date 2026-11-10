using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Throw directions for flask weapons by flask count: 2 = up/down, 3 = + left, 4 = + right,
    /// 5 = a pentagon with one point up. Patterns are turned so their first ("up") point faces the
    /// witch's aim; `patternRotation` adds an extra fixed turn on top.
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

        /// <summary>
        /// Where thrown weapons aim: the witch's movement direction while she moves; when she stands
        /// still, towards the nearest enemy (or her last movement direction if there is none).
        /// </summary>
        public static Vector2 AimDirection(Vector2 from, Enemy nearest)
        {
            var player = RunContext.Player;
            if (player != null && player.Velocity.sqrMagnitude > 0.01f) return player.Velocity.normalized;
            if (nearest != null)
            {
                Vector2 d = nearest.Pos - from;
                if (d.sqrMagnitude > 0.0001f) return d.normalized;
            }
            return player != null ? player.LastMoveDir : Vector2.up;
        }

        /// <summary>Pattern rotation (degrees) that points the first flask along `aim`.</summary>
        public static float RotationFor(Vector2 aim, float extraDegrees) =>
            Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg - 90f + extraDegrees;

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
