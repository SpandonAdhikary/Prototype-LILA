using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Floating joystick on a full-column transparent image. Appears where the pointer goes down,
    /// tracks only the first pointer, 110 reference px radius, 10% dead zone. Mouse and touch.
    /// </summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public static VirtualJoystick Instance { get; private set; }
        public const float Radius = 110f;
        public const float DeadZone = 0.1f;

        public Vector2 Value { get; private set; }

        RectTransform area, baseRt, knobRt;
        int pointerId = int.MinValue;
        Vector2 origin;

        public static VirtualJoystick Create(RectTransform column)
        {
            var img = UIKit.Image(column, "Joystick", new Color(0, 0, 0, 0));
            img.raycastTarget = true;
            UIKit.Stretch(img.rectTransform);
            img.transform.SetAsFirstSibling(); // other UI sits above and takes touches first
            var js = img.gameObject.AddComponent<VirtualJoystick>();
            js.area = img.rectTransform;
            var circle = ShapeLibrary.Get(ShapeType.Circle);
            var b = UIKit.Image(img.transform, "Base", new Color(1, 1, 1, 0.15f), circle);
            js.baseRt = b.rectTransform;
            js.baseRt.anchorMin = js.baseRt.anchorMax = new Vector2(0.5f, 0.5f);
            js.baseRt.sizeDelta = new Vector2(Radius * 2, Radius * 2);
            var k = UIKit.Image(b.transform, "Knob", new Color(1, 1, 1, 0.45f), circle);
            js.knobRt = k.rectTransform;
            js.knobRt.sizeDelta = new Vector2(90, 90);
            b.gameObject.SetActive(false);
            return js;
        }

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }
        void OnDisable() => Release();
        void OnApplicationFocus(bool focus) { if (!focus) Release(); }

        public void Release()
        {
            pointerId = int.MinValue;
            Value = Vector2.zero;
            if (baseRt != null) baseRt.gameObject.SetActive(false);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (pointerId != int.MinValue) return;
            pointerId = e.pointerId;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out origin);
            baseRt.anchoredPosition = origin;
            knobRt.anchoredPosition = Vector2.zero;
            baseRt.gameObject.SetActive(true);
            Value = Vector2.zero;
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var p);
            Vector2 raw = Vector2.ClampMagnitude((p - origin) / Radius, 1f);
            knobRt.anchoredPosition = raw * Radius;
            float m = raw.magnitude;
            Value = m < DeadZone ? Vector2.zero : raw / m * ((m - DeadZone) / (1f - DeadZone));
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == pointerId) Release();
        }
    }
}
