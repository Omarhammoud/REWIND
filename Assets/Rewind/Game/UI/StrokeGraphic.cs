using UnityEngine;
using UnityEngine.UI;

namespace Rewind.Game
{
    /// <summary>Draws soft-edged lines as UI. The mesh is rebuilt only when something changes.</summary>
    public abstract class StrokeGraphic : MaskableGraphic
    {
        const float Feather = 1.6f; // stands in for anti-aliasing

        protected static void Line(VertexHelper vh, Vector2 a, Vector2 b, float half, Color32 color)
        {
            Vector2 along = b - a;
            along = along.sqrMagnitude > 1e-6f ? along.normalized : Vector2.right;
            var side = new Vector2(-along.y, along.x);
            a -= along * half;
            b += along * half;
            var clear = color;
            clear.a = 0;
            int v = vh.currentVertCount;
            for (int i = 0; i < 4; i++)
            {
                float offset = i == 0 ? -half - Feather : i == 1 ? -half + 0.3f : i == 2 ? half - 0.3f : half + Feather;
                Color32 c = i == 0 || i == 3 ? clear : color;
                vh.AddVert(a + side * offset, c, Vector4.zero);
                vh.AddVert(b + side * offset, c, Vector4.zero);
            }
            for (int i = 0; i < 6; i += 2)
            {
                vh.AddTriangle(v + i, v + i + 1, v + i + 3);
                vh.AddTriangle(v + i, v + i + 3, v + i + 2);
            }
        }
    }
}
