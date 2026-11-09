using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Hearthwitch
{
    /// <summary>
    /// Starts and ends the run. M1: builds the witch, camera, endless meadow and the joystick.
    /// Enemies, weapons, the clock and results arrive in M2 to M5.
    /// </summary>
    public class RunController : MonoBehaviour
    {
        public RectTransform HudColumn { get; private set; }

        void Awake()
        {
            var services = GameServices.Instance;
            if (services == null) { enabled = false; return; }
            RunContext.Clear();
            RunContext.Db = services.Database;
            RunContext.Cfg = services.Database.balance;
            RunContext.Run = this;
            RunContext.Stats = new PlayerStats(RunContext.Cfg);
            RunContext.Stats.Recompute(services.Meta.GetVillageStatBonuses(), null);
        }

        void Start()
        {
            if (!enabled) return;
            var cfg = RunContext.Cfg;
            BuildWitch(cfg);
            RunContext.CameraRig = CameraRig.Create(RunContext.Player.transform);
            BuildHud();
        }

        void OnDestroy()
        {
            if (RunContext.Run == this) RunContext.Clear();
        }

        void BuildWitch(BalanceConfig cfg)
        {
            var root = new GameObject("Witch");
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var body = ShapeLibrary.MakeSprite("Body", ShapeType.Circle, cfg.witchColor, cfg.witchSize, Sorting.Player, visual);
            var hat = ShapeLibrary.MakeSprite("Hat", ShapeType.Triangle, new Color32(0x3C, 0x2A, 0x5E, 0xFF), 1f, Sorting.Player + 1, visual);
            hat.transform.localPosition = new Vector3(0.08f, cfg.witchSize * 0.62f, 0f);
            hat.transform.localScale = new Vector3(cfg.witchSize * 0.65f, cfg.witchSize * 0.6f, 1f);

            // World HP bar: 0.9 u wide, under the witch, not part of the flipped visual.
            var barBg = ShapeLibrary.MakeSprite("HPBack", ShapeType.Square, new Color(0.1f, 0.08f, 0.12f, 0.85f), 1f, Sorting.Overhead, root.transform);
            barBg.transform.localPosition = new Vector3(0f, -cfg.witchSize * 0.5f - 0.18f, 0f);
            barBg.transform.localScale = new Vector3(0.96f, 0.14f, 1f);
            var barFill = ShapeLibrary.MakeSprite("HPFill", ShapeType.Square, new Color32(0xE0, 0x4A, 0x5A, 0xFF), 1f, Sorting.Overhead + 1, root.transform);
            barFill.transform.localPosition = new Vector3(0f, barBg.transform.localPosition.y, 0f);
            barFill.transform.localScale = new Vector3(0.9f, 0.09f, 1f);

            var controller = root.AddComponent<PlayerController>();
            controller.Init(visual);
            var health = root.AddComponent<PlayerHealth>();
            RunContext.Player = controller;
            RunContext.Health = health;
            health.Init(cfg, body, barFill);
            health.HasRevive = GameServices.Instance.Meta.HasRevive();
        }

        void BuildHud()
        {
            HudColumn = UIKit.CreateColumn("HUD", 10);
            VirtualJoystick.Create(HudColumn);
            var back = UIKit.Button(HudColumn, "Menu", UIKit.Secondary, () => SceneManager.LoadScene(SceneNames.Menu), 40);
            UIKit.Place((RectTransform)back.transform, 110, 150, 170, 96);
            var hint = UIKit.Text(HudColumn, "M1: drag anywhere or use WASD to move", 40, UIKit.TextColor);
            UIKit.Place(hint.rectTransform, 540, 260, 1000, 60);
        }

        void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Test hook until enemies exist: H damages the witch so the HP bar and flash can be checked.
            var kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame) RunContext.Health.TakeDamage(10f);
#endif
        }

        /// <summary>Called by PlayerHealth at 0 HP with no revive left. The defeat flow arrives in M2.</summary>
        public void OnPlayerDied()
        {
            Debug.Log("Hearthwitch: the witch fell (defeat screen arrives in M5).");
        }
    }
}
