using System;

namespace TurkishSignBuilder.Geometry
{
    /// <summary>
    /// Yol üzerindeki noktayı ve gidiş yönünü gösteren halka ile ok. Araziye yansıtılmaz: her köşesi yol eğrisini izler, bu
    /// yüzden köprüde tabliyenin, rampada eğimin üstünde kalır.
    /// </summary>
    internal static class RoadMarkerMesh
    {
        /// <summary>Yol eğrisinin üstündeki yükseklik; şeritler eğrinin en çok 20 cm altındadır (metre).</summary>
        public const float Clearance = 0.15f;

        public const float RingRadius = 2.5f;
        public const float ArrowEnd = 16;

        private const float RingInner = 1.8f;
        private const float HeadStart = 11;
        private const float HeadHalfWidth = 2;
        private const float ShaftHalfWidth = 0.6f;
        private const float TipHalfWidth = 0.02f;
        private const float Step = 0.5f;
        private const int RingSides = 32;

        /// <summary>Köşeler eğrinin t noktasına göredir; o nokta (0, 0, 0)'dır.</summary>
        /// <param name="forward">Ok a'dan d'ye doğru bakar.</param>
        public static MeshData Create(Vec3 a, Vec3 b, Vec3 c, Vec3 d, float t, bool forward)
        {
            if (!forward)
            {
                (a, b, c, d) = (d, c, b, a);
                t = 1 - t;
            }

            var origin = Position(t);
            var mesh = new MeshData();
            mesh.BeginSubmesh();
            for (var i = 0; i < RingSides; i++)
            {
                double from = 2 * Math.PI * i / RingSides, to = 2 * Math.PI * (i + 1) / RingSides;
                mesh.AddQuad(OnRing(from, RingInner), OnRing(from, RingRadius), OnRing(to, RingRadius), OnRing(to, RingInner));
            }

            const float shaftStep = (HeadStart - RingRadius) / 6, headStep = (ArrowEnd - HeadStart) / 4;
            for (var i = 0; i < 6; i++)
                AddStrip(RingRadius + i * shaftStep, ShaftHalfWidth, RingRadius + (i + 1) * shaftStep, ShaftHalfWidth);
            for (var i = 0; i < 4; i++)
                AddStrip(HeadStart + i * headStep, HeadWidth(i), HeadStart + (i + 1) * headStep, HeadWidth(i + 1));
            return mesh;

            float HeadWidth(int step) => HeadHalfWidth + (TipHalfWidth - HeadHalfWidth) * step / 4;

            Vec3 OnRing(double angle, float radius) => OnRoad(radius * (float)Math.Sin(angle), radius * (float)Math.Cos(angle));

            void AddStrip(float start, float startWidth, float end, float endWidth) =>
                mesh.AddQuad(OnRoad(-startWidth, start), OnRoad(-endWidth, end), OnRoad(endWidth, end), OnRoad(startWidth, start));

            // Noktanın x metre sağı ve yol boyunca z metre ilerisi. Eğri bitince son yönünde düz sürer.
            Vec3 OnRoad(float x, float z)
            {
                var at = t;
                var position = origin;
                var ahead = Direction(at);
                var steps = (int)Math.Ceiling(Math.Abs(z) / Step);
                for (var i = 0; i < steps; i++)
                {
                    var length = z / steps;
                    var speed = Tangent(at).Length;
                    var next = speed < 1e-3f ? -1 : at + length / speed;
                    if (next < 0 || next > 1)
                    {
                        position += ahead * (length * (steps - i));
                        break;
                    }

                    at = next;
                    position = Position(at);
                    ahead = Direction(at);
                }

                var right = Vec3.Cross(new Vec3(0, 1, 0), ahead).Normalized;
                return position - origin + right * x + Vec3.Cross(ahead, right) * Clearance;
            }

            Vec3 Position(float at)
            {
                var rest = 1 - at;
                return a * (rest * rest * rest) + b * (3 * rest * rest * at) + c * (3 * rest * at * at) + d * (at * at * at);
            }

            Vec3 Tangent(float at)
            {
                var rest = 1 - at;
                return (b - a) * (3 * rest * rest) + (c - b) * (6 * rest * at) + (d - c) * (3 * at * at);
            }

            Vec3 Direction(float at)
            {
                var tangent = Tangent(at);
                if (tangent.X * tangent.X + tangent.Z * tangent.Z < 1e-6f)
                    tangent = d - a;
                return tangent.X * tangent.X + tangent.Z * tangent.Z < 1e-6f ? new Vec3(0, 0, 1) : tangent.Normalized;
            }
        }
    }
}
