using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Game feel (GDD section 9): damage numbers that pop in at 1.3x, settle to 1x in 0.08 s, then float up
    /// and fade by 0.6 s (pooled and capped so a huge swarm stays readable and cheap; toggled by
    /// BalanceConfig.damageNumbers) and sparkle bursts on the witch for
    /// level-ups and victory. Uses unscaled time so effects still play while the game is paused.
    /// </summary>
    public class FxManager : MonoBehaviour
    {
        const int MaxNumbers = 60;
        const float NumberLife = 0.6f, NumberRise = 70f, NumberPop = 0.08f, NumberPopScale = 1.3f;
        const int CachedNumbers = 1000;
        static readonly string[] numberText = new string[CachedNumbers]; // each value's string is made once
        const int SparkCount = 12;
        const float SparkLife = 0.55f, SparkDistance = 1.6f;

        class Number { public Text Text; public RectTransform Rt; public float Age; public Vector2 Start; }
        class Spark { public SpriteRenderer Sr; public Vector2 From, Dir; public float Age; public Color Color; }

        RectTransform layer, column;
        Camera cam;
        readonly List<Number> numbers = new List<Number>(MaxNumbers);
        readonly Stack<Number> freeNumbers = new Stack<Number>();
        readonly List<Spark> sparks = new List<Spark>(64);
        readonly Stack<Spark> freeSparks = new Stack<Spark>();
        Transform sparkRoot;

        public static FxManager Create(RectTransform hudColumn, Camera cam)
        {
            var fx = new GameObject("FxManager").AddComponent<FxManager>();
            fx.column = hudColumn;
            fx.cam = cam;
            fx.layer = UIKit.NewRect("DamageNumbers", hudColumn);
            UIKit.Stretch(fx.layer);
            fx.layer.SetSiblingIndex(1); // above the joystick, under the HUD and overlays
            fx.sparkRoot = new GameObject("Sparks").transform;
            Enemy.OnHit += fx.OnEnemyHit;
            GameEvents.OnLevelUp += fx.OnLevelUp;
            return fx;
        }

        void OnDestroy()
        {
            Enemy.OnHit -= OnEnemyHit;
            GameEvents.OnLevelUp -= OnLevelUp;
        }

        void OnEnemyHit(Vector2 worldPos, float amount)
        {
            var cfg = RunContext.Cfg;
            if (cfg == null || !cfg.damageNumbers || numbers.Count >= MaxNumbers || cam == null) return;
            Vector3 screen = cam.WorldToScreenPoint(worldPos);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, null, out var local)) return;
            var n = freeNumbers.Count > 0 ? freeNumbers.Pop() : MakeNumber();
            n.Text.gameObject.SetActive(true);
            n.Text.text = NumberText(Mathf.Max(1, Mathf.RoundToInt(amount)));
            n.Age = 0f;
            var start = local + new Vector2(Random.Range(-14f, 14f), 20f);
            start.x = Mathf.Round(start.x / UIKit.Px) * UIKit.Px;
            start.y = Mathf.Round(start.y / UIKit.Px) * UIKit.Px;
            n.Start = start;
            n.Rt.anchoredPosition = start;
            n.Rt.localScale = new Vector3(NumberPopScale, NumberPopScale, 1f);
            var col = n.Text.color; col.a = 1f; n.Text.color = col;
            numbers.Add(n);
        }

        static string NumberText(int v)
        {
            if (v >= CachedNumbers) return v.ToString();
            var s = numberText[v];
            if (s == null) { s = v.ToString(); numberText[v] = s; }
            return s;
        }

        Number MakeNumber()
        {
            // Flame White in the display face with a one-pixel ink outline (never red)
            var t = UIKit.Text(layer, "", 30, UIKit.FlameWhite, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.rectTransform.sizeDelta = new Vector2(160, 50);
            UIKit.InkOutline(t, 1f);
            return new Number { Text = t, Rt = t.rectTransform };
        }

        void OnLevelUp(int level)
        {
            if (RunContext.Player != null && !CoreLooks.On) Sparkle(RunContext.Player.Position, UIKit.Gold);
        }

        /// <summary>A burst of small sparks flying out from a point.</summary>
        public void Sparkle(Vector2 at, Color color)
        {
            float start = Random.Range(0f, 360f);
            for (int i = 0; i < SparkCount; i++)
            {
                var s = freeSparks.Count > 0 ? freeSparks.Pop()
                    : new Spark { Sr = ShapeLibrary.MakeSprite("Spark", ShapeType.Diamond, Color.white, 0.18f, Sorting.Overhead + 2, sparkRoot) };
                float a = (start + 360f * i / SparkCount) * Mathf.Deg2Rad;
                s.From = at; s.Dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(0.7f, 1f);
                s.Age = 0f; s.Color = color;
                s.Sr.gameObject.SetActive(true);
                s.Sr.color = color;
                s.Sr.transform.position = at;
                sparks.Add(s);
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = numbers.Count - 1; i >= 0; i--)
            {
                var n = numbers[i];
                n.Age += dt;
                float k = n.Age / NumberLife;
                if (n.Age < NumberPop)
                {
                    // the pop: 1.3x settling to 1x, held in place
                    float sc = Mathf.Lerp(NumberPopScale, 1f, n.Age / NumberPop);
                    n.Rt.localScale = new Vector3(sc, sc, 1f);
                }
                else
                {
                    if (n.Rt.localScale.x != 1f) n.Rt.localScale = Vector3.one;
                    // then it rises (easing out, on whole UI pixels) and fades
                    float r = Mathf.Clamp01((n.Age - NumberPop) / (NumberLife - NumberPop));
                    float rise = Mathf.Round(NumberRise * (1f - (1f - r) * (1f - r)) / UIKit.Px) * UIKit.Px;
                    n.Rt.anchoredPosition = new Vector2(n.Start.x, n.Start.y + rise);
                    var c = n.Text.color; c.a = 1f - r * r; n.Text.color = c;
                }
                if (k >= 1f)
                {
                    n.Text.gameObject.SetActive(false);
                    numbers[i] = numbers[numbers.Count - 1];
                    numbers.RemoveAt(numbers.Count - 1);
                    freeNumbers.Push(n);
                }
            }
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.Age += dt;
                float k = s.Age / SparkLife;
                float ease = 1f - (1f - k) * (1f - k);
                s.Sr.transform.position = s.From + s.Dir * (SparkDistance * ease);
                float size = 0.18f * (1f - k * 0.6f);
                s.Sr.transform.localScale = new Vector3(size, size, 1f);
                var c = s.Color; c.a = 1f - k; s.Sr.color = c;
                if (k >= 1f)
                {
                    s.Sr.gameObject.SetActive(false);
                    sparks[i] = sparks[sparks.Count - 1];
                    sparks.RemoveAt(sparks.Count - 1);
                    freeSparks.Push(s);
                }
            }
        }
    }
}
