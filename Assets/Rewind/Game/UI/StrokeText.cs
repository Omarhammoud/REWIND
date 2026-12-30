using UnityEngine;
using UnityEngine.UI;

namespace Rewind.Game
{
    /// <summary>One line of text in the game's lettering. Shrinks to fit its width.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StrokeText : StrokeGraphic
    {
        string _text = "";
        float _size = 40f, _weight = 0.1f;
        TextAnchor _anchor = TextAnchor.MiddleCenter;

        public string Text
        {
            get => _text;
            set
            {
                value = (value ?? "").ToUpperInvariant();
                if (value == _text) return;
                _text = value;
                SetVerticesDirty();
            }
        }

        /// <summary>Height of a capital letter in UI units.</summary>
        public void Style(float size, TextAnchor anchor, float weight = 0.1f)
        {
            _size = size; _anchor = anchor; _weight = weight;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_text.Length == 0) return;
            Rect rect = rectTransform.rect;
            float unit = _size / StrokeFont.Height, width = StrokeFont.Measure(_text) * unit;
            if (width > rect.width && rect.width > 0f) { unit *= rect.width / width; width = rect.width; }
            float x = _anchor == TextAnchor.MiddleLeft ? rect.xMin : _anchor == TextAnchor.MiddleRight ? rect.xMax - width : rect.center.x - width * 0.5f;
            float y = rect.center.y - unit * StrokeFont.Height * 0.5f, half = Mathf.Max(unit * _weight * 0.5f, 1.1f);
            foreach (char c in _text)
            {
                float[] g = StrokeFont.Get(c);
                float left = x + StrokeFont.Offset(c) * unit;
                for (int i = 0; g != null && i < g.Length; i += 4)
                    Line(vh, new Vector2(left + g[i] * unit, y + g[i + 1] * unit), new Vector2(left + g[i + 2] * unit, y + g[i + 3] * unit), half, color);
                x += (StrokeFont.Width(c) + StrokeFont.Gap) * unit;
            }
        }
    }
}
