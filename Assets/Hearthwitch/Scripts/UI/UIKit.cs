using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>Helpers that build uGUI from code on a 1080 x 1920 reference column.</summary>
    public static class UIKit
    {
        public static readonly Color PanelColor = new Color32(0x1E, 0x1A, 0x2E, 0xF0);
        public static readonly Color CardColor = new Color32(0x2C, 0x26, 0x44, 0xFF);
        public static readonly Color Primary = new Color32(0x8E, 0x5B, 0xD9, 0xFF);
        public static readonly Color Secondary = new Color32(0x4A, 0x44, 0x66, 0xFF);
        public static readonly Color Disabled = new Color32(0x3A, 0x38, 0x44, 0xFF);
        public static readonly Color Gold = new Color32(0xF2, 0xC1, 0x4E, 0xFF);
        public static readonly Color TextColor = new Color32(0xF4, 0xF0, 0xFF, 0xFF);
        public static readonly Color Muted = new Color32(0xB8, 0xB0, 0xD0, 0xFF);
        public static readonly Color HerbColor = new Color32(0x5F, 0xB3, 0x4A, 0xFF);
        public static readonly Color MushroomColor = new Color32(0xA0, 0x6F, 0xD8, 0xFF);
        public static readonly Color CrystalColor = new Color32(0x7F, 0xE0, 0xF0, 0xFF);

        static Font font;
        public static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        /// <summary>Overlay canvas whose "column" child is always the centred 9:16 area, 1080 x 1920 units.</summary>
        public static RectTransform CreateColumn(string name, int sortingOrder, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            go.AddComponent<GraphicRaycaster>();

            var column = NewRect("Column", go.transform);
            Stretch(column);
            var fit = column.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = AspectCamera.Aspect;
            return column;
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Places a fixed-size rect with its centre at (x, y) in parent units, origin top-left.</summary>
        public static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, -y);
            return rt;
        }

        public static Image Image(Transform parent, string name, Color color, Sprite sprite = null)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        public static Image Panel(Transform parent, string name, Color color)
        {
            var img = Image(parent, name, color);
            Stretch(img.rectTransform);
            img.raycastTarget = true; // blocks clicks behind it
            return img;
        }

        public static Text Text(Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var rt = NewRect("Text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static Button Button(Transform parent, string label, Color color, UnityAction onClick, int fontSize = 56)
        {
            var img = Image(parent, "Button_" + label, color);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.8f);
            b.colors = colors;
            if (onClick != null) b.onClick.AddListener(onClick);
            var t = Text(img.transform, label, fontSize, TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t.rectTransform, 16, 16, 0, 0);
            return b;
        }

        public static Text ButtonLabel(Button b) => b.GetComponentInChildren<Text>();

        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{s / 60}:{s % 60:00}";
        }

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        public static void SafeInvoke(Action a)
        {
            try { a?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        }
    }
}
