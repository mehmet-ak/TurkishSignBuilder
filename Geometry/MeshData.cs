using System;
using System.Collections.Generic;

namespace TurkishSignBuilder.Geometry
{
    /// <summary>
    /// Unity'den bağımsız mesh. Üçgenler Unity'deki gibi önden bakınca saat yönündedir; bu durumda
    /// cross(b - a, c - a) ön yüzün normaliyle aynı yöndedir.
    /// </summary>
    internal sealed class MeshData
    {
        public List<Vec3> Positions { get; } = new List<Vec3>();
        public List<Vec3> Normals { get; } = new List<Vec3>();

        /// <summary>U sağa, V yukarı; (0, 0) dokunun sol alt köşesidir.</summary>
        public List<(float U, float V)> Uvs { get; } = new List<(float, float)>();

        /// <summary>Malzeme başına üçgen dizinleri.</summary>
        public List<List<int>> Submeshes { get; } = new List<List<int>>();

        private List<int> m_Triangles;

        /// <summary>Sonraki yüzlerin ekleneceği yeni malzeme bölümünü açar ve sırasını döndürür.</summary>
        public int BeginSubmesh()
        {
            m_Triangles = new List<int>();
            Submeshes.Add(m_Triangles);
            return Submeshes.Count - 1;
        }

        public void UseSubmesh(int index) => m_Triangles = Submeshes[index];

        /// <summary>Önden bakınca sol alt, sol üst, sağ üst, sağ alt köşeleri verilen dörtgen.</summary>
        public void AddQuad(Vec3 bottomLeft, Vec3 topLeft, Vec3 topRight, Vec3 bottomRight)
        {
            var normal = Vec3.Cross(topLeft - bottomLeft, topRight - bottomLeft).Normalized;
            var first = Positions.Count;
            AddVertex(bottomLeft, normal, 0, 0);
            AddVertex(topLeft, normal, 0, 1);
            AddVertex(topRight, normal, 1, 1);
            AddVertex(bottomRight, normal, 1, 0);
            AddTriangle(first, first + 1, first + 2);
            AddTriangle(first, first + 2, first + 3);
        }

        /// <param name="withFront">false ise -Z yüzü boş bırakılır; oraya levha dokusu gelir.</param>
        public void AddBox(Vec3 min, Vec3 max, bool withFront = true)
        {
            Vec3 P(bool x, bool y, bool z) => new Vec3(x ? max.X : min.X, y ? max.Y : min.Y, z ? max.Z : min.Z);

            if (withFront)
                AddQuad(P(false, false, false), P(false, true, false), P(true, true, false), P(true, false, false));
            AddQuad(P(true, false, true), P(true, true, true), P(false, true, true), P(false, false, true));
            AddQuad(P(false, false, true), P(false, true, true), P(false, true, false), P(false, false, false));
            AddQuad(P(true, false, false), P(true, true, false), P(true, true, true), P(true, false, true));
            AddQuad(P(false, true, false), P(false, true, true), P(true, true, true), P(true, true, false));
            AddQuad(P(false, false, true), P(false, false, false), P(true, false, false), P(true, false, true));
        }

        /// <summary>İki nokta arasında, uçları kapalı ve yan yüzü yumuşak gölgelenen boru.</summary>
        public void AddTube(Vec3 from, Vec3 to, float radius, int sides)
        {
            var axis = (to - from).Normalized;
            var reference = Math.Abs(axis.Y) > 0.9f ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0);
            var right = Vec3.Cross(reference, axis).Normalized;
            var up = Vec3.Cross(axis, right);

            Vec3 Radial(int i)
            {
                var angle = 2 * Math.PI * i / sides;
                return right * (float)Math.Cos(angle) + up * (float)Math.Sin(angle);
            }

            var first = Positions.Count;
            for (var i = 0; i <= sides; i++)
            {
                var normal = Radial(i % sides);
                AddVertex(from + normal * radius, normal, (float)i / sides, 0);
                AddVertex(to + normal * radius, normal, (float)i / sides, 1);
            }

            for (var i = 0; i < sides; i++)
            {
                var a = first + 2 * i;
                AddTriangle(a, a + 2, a + 1);
                AddTriangle(a + 2, a + 3, a + 1);
            }

            AddCap(from, axis * -1, radius, sides, Radial, true);
            AddCap(to, axis, radius, sides, Radial, false);
        }

        private void AddCap(Vec3 center, Vec3 normal, float radius, int sides, Func<int, Vec3> radial, bool reversed)
        {
            var first = Positions.Count;
            AddVertex(center, normal, 0.5f, 0.5f);
            for (var i = 0; i < sides; i++)
            {
                var angle = 2 * Math.PI * i / sides;
                AddVertex(center + radial(i) * radius, normal, 0.5f + 0.5f * (float)Math.Cos(angle), 0.5f + 0.5f * (float)Math.Sin(angle));
            }

            for (var i = 0; i < sides; i++)
            {
                int a = first + 1 + i, b = first + 1 + (i + 1) % sides;
                AddTriangle(first, reversed ? b : a, reversed ? a : b);
            }
        }

        private void AddVertex(Vec3 position, Vec3 normal, float u, float v)
        {
            Positions.Add(position);
            Normals.Add(normal);
            Uvs.Add((u, v));
        }

        private void AddTriangle(int a, int b, int c)
        {
            m_Triangles.Add(a);
            m_Triangles.Add(b);
            m_Triangles.Add(c);
        }
    }
}
