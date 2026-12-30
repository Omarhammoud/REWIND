using UnityEngine;
using UnityEngine.UI;

namespace Rewind.Game
{
    /// <summary>A frame with two cut corners. Optionally filled, for progress and selected buttons.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StrokeFrame : StrokeGraphic
    {
        float _fill, _cut = 22f, _lineAlpha = 1f, _fillAlpha = 0.16f;

        public float Fill
        {
            get => _fill;
            set { if (_fill != value) { _fill = value; SetVerticesDirty(); } }
        }

        public void Style(float cut, float lineAlpha, float fillAlpha)
        {
            _cut = cut; _lineAlpha = lineAlpha; _fillAlpha = fillAlpha;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            float cut = Mathf.Min(_cut, r.height * 0.5f);
            if (_fill > 0f)
            {
                Color32 inside = new Color(color.r, color.g, color.b, color.a * _fillAlpha);
                float right = Mathf.Lerp(r.xMin, r.xMax, _fill), slant = _fill >= 1f ? cut : 0f;
                int v = vh.currentVertCount;
                vh.AddVert(new Vector2(r.xMin, r.yMin), inside, Vector4.zero);
                vh.AddVert(new Vector2(r.xMin, r.yMax - Mathf.Min(cut, right - r.xMin)), inside, Vector4.zero);
                vh.AddVert(new Vector2(Mathf.Min(r.xMin + cut, right), r.yMax), inside, Vector4.zero);
                vh.AddVert(new Vector2(right, r.yMax), inside, Vector4.zero);
                vh.AddVert(new Vector2(right, r.yMin + slant), inside, Vector4.zero);
                vh.AddVert(new Vector2(right - slant, r.yMin), inside, Vector4.zero);
                for (int i = 1; i < 5; i++) vh.AddTriangle(v, v + i, v + i + 1);
            }
            Color32 line = new Color(color.r, color.g, color.b, color.a * _lineAlpha);
            const float half = 1.6f;
            Vector2 a = new Vector2(r.xMin, r.yMin), b = new Vector2(r.xMin, r.yMax - cut), c = new Vector2(r.xMin + cut, r.yMax),
                    d = new Vector2(r.xMax, r.yMax), e = new Vector2(r.xMax, r.yMin + cut), f = new Vector2(r.xMax - cut, r.yMin);
            Line(vh, a, b, half, line); Line(vh, b, c, half, line); Line(vh, c, d, half, line);
            Line(vh, d, e, half, line); Line(vh, e, f, half, line); Line(vh, f, a, half, line);
        }
    }
}
