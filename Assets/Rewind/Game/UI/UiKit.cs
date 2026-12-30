using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rewind.Game
{
    /// <summary>Small helpers for building screens in code. Positions are in the 1080 x 1920 layout.</summary>
    public static class UiKit
    {
        public static readonly Color Ink = new Color(0.93f, 1f, 0.98f);
        public static readonly Color Mint = new Color(0.55f, 1f, 0.92f);
        public static readonly Color Amber = new Color(1f, 0.78f, 0.35f);
        public static readonly Color Shard = new Color(0.78f, 0.68f, 1f);

        public static RectTransform Rect(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return Stretch(rect);
        }

        public static RectTransform Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>anchorY 1 is the top of the safe area, 0 the bottom; x and y are offsets of the centre.</summary>
        public static T Place<T>(T item, float anchorY, float x, float y, float width, float height) where T : Component
        {
            var rect = (RectTransform)item.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, anchorY);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            return item;
        }

        public static StrokeText Text(Transform parent, string text, float size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, float weight = 0.12f)
        {
            var label = new GameObject("Text", typeof(StrokeText)).GetComponent<StrokeText>();
            label.transform.SetParent(parent, false);
            label.raycastTarget = false;
            label.color = color;
            label.Style(size, anchor, weight);
            label.Text = text;
            return label;
        }

        public static UiButton Button(Transform parent, string text, float size, Color color, Action onClick)
        {
            var button = new GameObject(text, typeof(StrokeFrame), typeof(UiButton)).GetComponent<UiButton>();
            button.transform.SetParent(parent, false);
            button.Frame = button.GetComponent<StrokeFrame>();
            button.Frame.color = color;
            button.Frame.Style(22f, 0.75f, 0.05f);
            button.Frame.Fill = 1f;
            button.Label = Text(button.transform, text, size, Color.Lerp(color, Color.white, 0.55f));
            RectTransform rect = Stretch(button.Label.rectTransform);
            rect.offsetMin = new Vector2(18f, 0f);
            rect.offsetMax = new Vector2(-18f, 0f);
            button.OnClick = onClick;
            return button;
        }

        public static Image Shade(Transform parent, float alpha, bool blocksTouch)
        {
            var image = new GameObject("Shade", typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = new Color(0.005f, 0.012f, 0.02f, alpha);
            image.raycastTarget = blocksTouch;
            // Past the safe area, so notches and home bars are covered too.
            RectTransform rect = Stretch(image.rectTransform);
            rect.offsetMin = new Vector2(-400f, -400f);
            rect.offsetMax = new Vector2(400f, 400f);
            return image;
        }
    }
}
