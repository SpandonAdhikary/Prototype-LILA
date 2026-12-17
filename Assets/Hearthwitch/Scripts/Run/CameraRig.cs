using UnityEngine;

namespace Hearthwitch
{
    /// <summary>Follows the witch with 0.1 s smoothing, adds screen shake, and keeps the meadow under her.</summary>
    public class CameraRig : MonoBehaviour
    {
        public Camera Cam { get; private set; }
        Transform target;
        Transform background;
        float bgTile = 4f;  // the background snaps to whole tiles so its pattern never swims
        Vector3 vel;
        float shakeTime, shakeStrength;
        Vector3 basePos;
        float baseSize;
        /// <summary>Multiplies the orthographic size (the witch's power-up zooms with it). 1 = normal.</summary>
        public float ZoomMul = 1f;
        /// <summary>Added to the camera position after the follow and shake (the power-up's own shake and lift).</summary>
        public Vector3 ExtraOffset;

        public static CameraRig Create(Transform target)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = RunContext.Cfg != null ? RunContext.Cfg.cameraSize : 6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x3E, 0x6B, 0x3A, 255);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            // Sprites in the same sorting order draw back to front by height on screen (top-down depth).
            cam.transparencySortMode = TransparencySortMode.CustomAxis;
            cam.transparencySortAxis = Vector3.up;
            go.AddComponent<AspectCamera>();
            var rig = go.AddComponent<CameraRig>();
            rig.Cam = cam;
            rig.baseSize = cam.orthographicSize;
            rig.target = target;
            rig.basePos = new Vector3(target.position.x, target.position.y, -10f);
            go.transform.position = rig.basePos;

            var bg = ShapeLibrary.MakeSprite("Meadow", ShapeType.Square, Color.white, 1f, Sorting.Background);
            bg.sprite = ShapeLibrary.Meadow();
            bg.drawMode = SpriteDrawMode.Tiled;
            bg.size = new Vector2(40f, 40f);
            bg.transform.localScale = Vector3.one;
            rig.background = bg.transform;
            var tile = EnvLooks.On(RunContext.Cfg) ? EnvLooks.MeadowTile : null;
            if (tile != null)
            {
                // Briar Meadow in the approved art: dark ashen ground, cracks, Blight veins (one 256 px seamless tile)
                bg.sprite = tile;
                rig.bgTile = tile.rect.width / tile.pixelsPerUnit;
                bg.size = new Vector2(rig.bgTile * 6f, rig.bgTile * 6f);
                cam.backgroundColor = EnvLooks.MeadowBack;
                MeadowDecor.Ensure(rig);
            }
            return rig;
        }

        /// <summary>True when a world point is inside the visible 9:16 view (minus an inset in u).</summary>
        public bool IsOnScreen(Vector2 p, float inset = 0.1f)
        {
            float halfH = Cam.orthographicSize - inset;
            float halfW = Cam.orthographicSize * AspectCamera.Aspect - inset;
            Vector2 c = basePos;
            return Mathf.Abs(p.x - c.x) <= halfW && Mathf.Abs(p.y - c.y) <= halfH;
        }

        /// <summary>The visible world area (centre and half-extents), ignoring shake.</summary>
        public void ViewBounds(out Vector2 center, out Vector2 halfExtents)
        {
            center = basePos;
            halfExtents = new Vector2(Cam.orthographicSize * AspectCamera.Aspect, Cam.orthographicSize);
        }

        public void Shake(float seconds, float strength)
        {
            shakeTime = Mathf.Max(shakeTime, seconds);
            shakeStrength = Mathf.Max(strength, shakeTime > 0 ? shakeStrength : 0);
        }

        void LateUpdate()
        {
            if (target == null) return;
            // Follows the witch; during the boss fight it stays inside the arena so the view never goes past the walls.
            Vector2 focus = target.position;
            if (RunContext.ArenaActive && Cam != null)
            {
                float viewH = Cam.orthographicSize, viewW = viewH * AspectCamera.Aspect;
                Vector2 c = RunContext.ArenaCenter, h = RunContext.ArenaHalfSize;
                focus.x = h.x > viewW ? Mathf.Clamp(focus.x, c.x - (h.x - viewW), c.x + (h.x - viewW)) : c.x;
                focus.y = h.y > viewH ? Mathf.Clamp(focus.y, c.y - (h.y - viewH), c.y + (h.y - viewH)) : c.y;
            }
            var goal = new Vector3(focus.x, focus.y, -10f);
            basePos = Vector3.SmoothDamp(basePos, goal, ref vel, 0.1f);
            Vector3 offset = Vector3.zero;
            if (shakeTime > 0f)
            {
                shakeTime -= Time.unscaledDeltaTime;
                offset = (Vector3)(Random.insideUnitCircle * shakeStrength);
            }
            if (Cam != null && baseSize > 0f) Cam.orthographicSize = baseSize * ZoomMul;
            Vector3 pos = basePos + offset + ExtraOffset;
            if (RunContext.ArenaActive && Cam != null && ExtraOffset != Vector3.zero)
            {
                // the power-up's lift, shake and zoom never show past the arena walls
                float viewH = Cam.orthographicSize, viewW = viewH * AspectCamera.Aspect;
                Vector2 c = RunContext.ArenaCenter, h = RunContext.ArenaHalfSize;
                pos.x = h.x > viewW ? Mathf.Clamp(pos.x, c.x - (h.x - viewW), c.x + (h.x - viewW)) : c.x;
                pos.y = h.y > viewH ? Mathf.Clamp(pos.y, c.y - (h.y - viewH), c.y + (h.y - viewH)) : c.y;
            }
            transform.position = pos;

            // Meadow snaps to whole tiles so the tiling never visibly moves.
            float tile = bgTile;
            background.position = new Vector3(Mathf.Round(basePos.x / tile) * tile, Mathf.Round(basePos.y / tile) * tile, 0f);
        }
    }
}
