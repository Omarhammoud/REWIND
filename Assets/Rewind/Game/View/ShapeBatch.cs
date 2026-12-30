using System;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rewind.Game
{
    public enum ShapeMode { Additive = 0, Solid = 1, Outline = 2, Lit = 4 } // 3 is the backdrop

    /// <summary>
    /// Collects all shapes of a frame into one reusable mesh. Later shapes draw on top.
    /// Shapes over capacity are dropped, so memory use is fixed.
    /// </summary>
    public sealed class ShapeBatch : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 Position;
            public Color32 Color;
            public Vector4 Shape, Style;
        }

        const MeshUpdateFlags Fast = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices
                                   | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        readonly int _capacity;
        NativeArray<Vertex> _vertices;
        int _count;

        public ShapeBatch(int capacity)
        {
            _capacity = capacity;
            _vertices = new NativeArray<Vertex>(capacity * 4, Allocator.Persistent);
            Mesh = new Mesh { name = "Shapes", hideFlags = HideFlags.DontSave };
            Mesh.MarkDynamic();
            Mesh.SetVertexBufferParams(capacity * 4,
                new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4));
            var indices = new ushort[capacity * 6];
            for (int i = 0, v = 0, n = 0; i < capacity; i++, v += 4)
            {
                indices[n++] = (ushort)v; indices[n++] = (ushort)(v + 1); indices[n++] = (ushort)(v + 2);
                indices[n++] = (ushort)v; indices[n++] = (ushort)(v + 2); indices[n++] = (ushort)(v + 3);
            }
            Mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            Mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
            Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
        }

        public Mesh Mesh { get; }
        public int Count => _count;

        /// <summary>World area covered on a phone screen by this frame's shapes, ignoring perspective.</summary>
        public float Area { get; private set; }

        public void Begin() { _count = 0; Area = 0f; }

        public void End()
        {
            Mesh.SetVertexBufferData(_vertices, 0, 0, _count * 4, 0, Fast);
            Mesh.subMeshCount = 1;
            Mesh.SetSubMesh(0, new SubMeshDescriptor(0, _count * 6), Fast);
        }

        public void Box(Vector3 centre, Vector2 half, float degrees, Color color, float corner,
                        float halo, float haloStrength, ShapeMode mode)
        {
            if (_count >= _capacity) return;
            float rad = degrees * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            float ex = half.x + halo + 0.05f, ey = half.y + halo + 0.05f;
            // Only what falls inside the shaft counts; everything beyond it is off a phone's screen.
            Area += Mathf.Max(0f, Mathf.Min(centre.x + ex, 4.6f) - Mathf.Max(centre.x - ex, -4.6f)) * Mathf.Min(2f * ey, 17f);
            var style = new Vector4(corner, halo, haloStrength, (float)mode);
            Color32 c = color;
            Put(0, -ex, -ey); Put(1, -ex, ey); Put(2, ex, ey); Put(3, ex, -ey);
            _count++;

            void Put(int corner4, float x, float y) => _vertices[_count * 4 + corner4] = new Vertex
            {
                Position = new Vector3(centre.x + x * cos - y * sin, centre.y + x * sin + y * cos, centre.z),
                Color = c, Shape = new Vector4(x, y, half.x, half.y), Style = style
            };
        }

        public void Dot(Vector3 centre, float radius, Color color, float halo, float haloStrength,
                        ShapeMode mode = ShapeMode.Additive) =>
            Box(centre, new Vector2(radius, radius), 0f, color, radius, halo, haloStrength, mode);

        public void Line(Vector3 a, Vector3 b, float half, Color color, float halo, float haloStrength, ShapeMode mode)
        {
            Vector2 d = b - a;
            Box((a + b) * 0.5f, new Vector2(d.magnitude * 0.5f + half, half), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, color, half, halo, haloStrength, mode);
        }

        /// <summary>One piece of a ribbon. Matching normals at shared ends make it seamless.</summary>
        public void Segment(Vector3 a, Vector3 b, Vector2 normalA, Vector2 normalB,
                            float halfA, float halfB, Color colorA, Color colorB, float halo, float haloStrength)
        {
            if (_count >= _capacity) return;
            var style = new Vector4(0f, halo, haloStrength, 0f);
            Put(0, a, normalA, -1f, halfA, colorA); Put(1, b, normalB, -1f, halfB, colorB);
            Put(2, b, normalB, 1f, halfB, colorB); Put(3, a, normalA, 1f, halfA, colorA);
            _count++;

            void Put(int corner4, Vector3 p, Vector2 n, float side, float half, Color color)
            {
                float x = side * (half + halo);
                _vertices[_count * 4 + corner4] = new Vertex
                {
                    Position = new Vector3(p.x + n.x * x, p.y + n.y * x, p.z),
                    Color = color, Shape = new Vector4(x, 0f, half, 1000f), Style = style
                };
            }
        }

        /// <summary>The furthest layer: vertical gradient with a vignette.</summary>
        public void Backdrop(Vector3 centre, Vector2 half, Color bottom, Color top)
        {
            if (_count >= _capacity) return;
            var style = new Vector4(0f, 0f, 0f, 3f);
            Area += 9.2f * 17f;
            Put(0, -1f, -1f, bottom); Put(1, -1f, 1f, top); Put(2, 1f, 1f, top); Put(3, 1f, -1f, bottom);
            _count++;

            void Put(int corner4, float x, float y, Color color) => _vertices[_count * 4 + corner4] = new Vertex
            {
                Position = centre + new Vector3(x * half.x, y * half.y), Color = color, Shape = new Vector4(x * 1.4f, y * 1.4f, 0f, 0f), Style = style
            };
        }

        public void Dispose()
        {
            if (_vertices.IsCreated) _vertices.Dispose();
            UnityEngine.Object.Destroy(Mesh);
        }
    }
}
