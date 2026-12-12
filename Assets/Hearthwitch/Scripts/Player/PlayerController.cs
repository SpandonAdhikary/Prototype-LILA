using UnityEngine;
using UnityEngine.InputSystem;

namespace Hearthwitch
{
    /// <summary>Moves the witch from the joystick and WASD/arrows. The larger deflection wins.</summary>
    public class PlayerController : MonoBehaviour
    {
        public Vector2 Position => transform.position;
        public Vector2 Velocity { get; private set; }
        public Vector2 LastMoveDir { get; private set; } = Vector2.right;

        Transform visual;
        /// <summary>Mirror the visual to face left. Off for the 8-way character art, which draws every facing.</summary>
        public bool FlipVisual = true;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>Scripted input for the art capture (development builds only).</summary>
        public static Vector2? DebugInput;
#endif
        float wallTimer;

        public void Init(Transform visual) { this.visual = visual; }

        void Update()
        {
            if (Time.timeScale <= 0f) return;
            Vector2 stick = VirtualJoystick.Instance != null ? VirtualJoystick.Instance.Value : Vector2.zero;
            Vector2 keys = ReadKeyboard();
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (DebugInput.HasValue) keys = DebugInput.Value;
#endif
            Vector2 input = keys.sqrMagnitude > stick.sqrMagnitude ? keys : stick;

            float speed = RunContext.Stats.Get(StatType.MoveSpeed);
            Velocity = input * speed;
            transform.position += (Vector3)(Velocity * Time.deltaTime);
            if (RunContext.ArenaActive) KeepInArena();

            if (input.sqrMagnitude > 0.0001f) LastMoveDir = input.normalized;
            if (FlipVisual && visual != null && Mathf.Abs(input.x) > 0.01f)
            {
                var s = visual.localScale;
                s.x = Mathf.Abs(s.x) * (input.x < 0 ? -1f : 1f);
                visual.localScale = s;
            }
        }

        /// <summary>Keeps the witch inside the boss arena. Walls only block unless arenaWallDamage is above 0.</summary>
        void KeepInArena()
        {
            var cfg = RunContext.Cfg;
            float r = cfg.witchSize * 0.5f;
            Vector2 p = RunContext.ClampToArena(transform.position, r);
            wallTimer -= Time.deltaTime;
            if (cfg.arenaWallDamage > 0f && wallTimer <= 0f && RunContext.TouchesArenaWall(p, r, out var inward))
            {
                wallTimer = cfg.arenaWallCooldown;
                RunContext.Health?.TakeDamage(cfg.arenaWallDamage);
                p = RunContext.ClampToArena(p + inward * cfg.arenaWallPush, r);
            }
            transform.position = p;
        }

        public static Vector2 ReadKeyboard()
        {
            var kb = Keyboard.current;
            if (kb == null) return Vector2.zero;
            Vector2 v = Vector2.zero;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1;
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }
    }
}
