using UnityEngine;

namespace Hearthwitch
{
    /// <summary>Keeps the camera viewport at a centred 9:16 column, letterboxed in any window.</summary>
    [RequireComponent(typeof(Camera))]
    public class AspectCamera : MonoBehaviour
    {
        public const float Aspect = 9f / 16f;
        Camera cam;
        int lastW, lastH;

        void Awake() { cam = GetComponent<Camera>(); Apply(); }

        void Update()
        {
            if (Screen.width != lastW || Screen.height != lastH) Apply();
        }

        void Apply()
        {
            lastW = Screen.width; lastH = Screen.height;
            float screenAspect = (float)lastW / Mathf.Max(1, lastH);
            if (screenAspect > Aspect)
            {
                float w = Aspect / screenAspect;
                cam.rect = new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            else
            {
                float h = screenAspect / Aspect;
                cam.rect = new Rect(0f, (1f - h) * 0.5f, 1f, h);
            }
        }
    }
}
