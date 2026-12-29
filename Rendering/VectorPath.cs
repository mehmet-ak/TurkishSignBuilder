using System;
using System.Collections.Generic;

namespace TurkishSignBuilder.Rendering
{
    internal readonly struct Vec2
    {
        public readonly double X;
        public readonly double Y;

        public Vec2(double x, double y)
        {
            X = x;
            Y = y;
        }

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);
        public static Vec2 operator *(Vec2 a, double k) => new Vec2(a.X * k, a.Y * k);
    }

    /// <summary>SVG sırasıyla 2x3 afin dönüşüm: x' = A·x + C·y + E, y' = B·x + D·y + F.</summary>
    internal readonly struct Matrix2D
    {
        public readonly double A, B, C, D, E, F;

        public Matrix2D(double a, double b, double c, double d, double e, double f)
        {
            A = a;
            B = b;
            C = c;
            D = d;
            E = e;
            F = f;
        }

        public static readonly Matrix2D Identity = new Matrix2D(1, 0, 0, 1, 0, 0);

        public static Matrix2D Translate(double x, double y) => new Matrix2D(1, 0, 0, 1, x, y);
        public static Matrix2D Scale(double x, double y) => new Matrix2D(x, 0, 0, y, 0, 0);

        public Vec2 Apply(Vec2 p) => new Vec2(A * p.X + C * p.Y + E, B * p.X + D * p.Y + F);

        /// <summary>Önce sağdaki, sonra soldaki dönüşüm uygulanır (SVG iç içe transform sırası).</summary>
        public static Matrix2D operator *(Matrix2D l, Matrix2D r)
        {
            return new Matrix2D(
                l.A * r.A + l.C * r.B,
                l.B * r.A + l.D * r.B,
                l.A * r.C + l.C * r.D,
                l.B * r.C + l.D * r.D,
                l.A * r.E + l.C * r.F + l.E,
                l.B * r.E + l.D * r.F + l.F);
        }
    }

    internal readonly struct Bounds
    {
        public readonly double MinX, MinY, MaxX, MaxY;

        public Bounds(double minX, double minY, double maxX, double maxY)
        {
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
        }

        public double Width => MaxX - MinX;
        public double Height => MaxY - MinY;
    }

    /// <summary>Doğru parçaları ve kübik Bézier'lerden oluşan, dolgu için kullanılan şekil.</summary>
    internal sealed class VectorPath
    {
        private const double Kappa = 0.5522847498307936;

        private enum Verb : byte
        {
            Move,
            Line,
            Cubic,
            Close,
        }

        private readonly List<Verb> m_Verbs = new List<Verb>();
        private readonly List<Vec2> m_Points = new List<Vec2>();
        private Vec2 m_Start;

        public bool EvenOdd { get; set; }

        /// <summary>Son komutun bitiş noktası.</summary>
        public Vec2 Current { get; private set; }

        public VectorPath MoveTo(double x, double y)
        {
            m_Verbs.Add(Verb.Move);
            m_Points.Add(Current = m_Start = new Vec2(x, y));
            return this;
        }

        public VectorPath LineTo(double x, double y)
        {
            m_Verbs.Add(Verb.Line);
            m_Points.Add(Current = new Vec2(x, y));
            return this;
        }

        public VectorPath CubicTo(Vec2 c1, Vec2 c2, Vec2 end)
        {
            m_Verbs.Add(Verb.Cubic);
            m_Points.Add(c1);
            m_Points.Add(c2);
            m_Points.Add(Current = end);
            return this;
        }

        public VectorPath QuadTo(Vec2 c, Vec2 end)
        {
            var start = Current;
            return CubicTo(start + (c - start) * (2.0 / 3), end + (c - end) * (2.0 / 3), end);
        }

        public VectorPath Close()
        {
            m_Verbs.Add(Verb.Close);
            Current = m_Start;
            return this;
        }

        public VectorPath AddRect(double x, double y, double w, double h, bool reverse = false)
        {
            MoveTo(x, y);
            if (reverse)
                LineTo(x, y + h).LineTo(x + w, y + h).LineTo(x + w, y);
            else
                LineTo(x + w, y).LineTo(x + w, y + h).LineTo(x, y + h);
            return Close();
        }

        public VectorPath AddRoundRect(double x, double y, double w, double h, double rx, double ry)
        {
            rx = Math.Min(rx, w / 2);
            ry = Math.Min(ry, h / 2);
            if (rx <= 0 || ry <= 0)
                return AddRect(x, y, w, h);

            double r = x + w, b = y + h, kx = rx * (1 - Kappa), ky = ry * (1 - Kappa);
            MoveTo(x + rx, y);
            LineTo(r - rx, y);
            CubicTo(new Vec2(r - kx, y), new Vec2(r, y + ky), new Vec2(r, y + ry));
            LineTo(r, b - ry);
            CubicTo(new Vec2(r, b - ky), new Vec2(r - kx, b), new Vec2(r - rx, b));
            LineTo(x + rx, b);
            CubicTo(new Vec2(x + kx, b), new Vec2(x, b - ky), new Vec2(x, b - ry));
            LineTo(x, y + ry);
            CubicTo(new Vec2(x, y + ky), new Vec2(x + kx, y), new Vec2(x + rx, y));
            return Close();
        }

        public VectorPath AddEllipse(double cx, double cy, double rx, double ry)
        {
            return AddRoundRect(cx - rx, cy - ry, 2 * rx, 2 * ry, rx, ry);
        }

        public void Append(VectorPath other, Matrix2D matrix)
        {
            m_Verbs.AddRange(other.m_Verbs);
            foreach (var p in other.m_Points)
                m_Points.Add(matrix.Apply(p));
        }

        public Bounds GetBounds()
        {
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var contour in Flatten(Matrix2D.Identity, 16))
            {
                foreach (var p in contour)
                {
                    minX = Math.Min(minX, p.X);
                    minY = Math.Min(minY, p.Y);
                    maxX = Math.Max(maxX, p.X);
                    maxY = Math.Max(maxY, p.Y);
                }
            }

            return minX > maxX ? new Bounds(0, 0, 0, 0) : new Bounds(minX, minY, maxX, maxY);
        }

        /// <summary>Eğrileri çizgilere böler. <paramref name="fixedSteps"/> 0 ise adım sayısı piksel boyutundan seçilir.</summary>
        public List<List<Vec2>> Flatten(Matrix2D matrix, int fixedSteps = 0)
        {
            var contours = new List<List<Vec2>>();
            List<Vec2> contour = null;
            var index = 0;

            foreach (var verb in m_Verbs)
            {
                switch (verb)
                {
                    case Verb.Move:
                        contours.Add(contour = new List<Vec2> { matrix.Apply(m_Points[index++]) });
                        break;

                    case Verb.Line:
                        contour = EnsureOpen(contours, contour);
                        contour.Add(matrix.Apply(m_Points[index++]));
                        break;

                    case Verb.Cubic:
                        contour = EnsureOpen(contours, contour);
                        var p0 = contour[contour.Count - 1];
                        var p1 = matrix.Apply(m_Points[index++]);
                        var p2 = matrix.Apply(m_Points[index++]);
                        var p3 = matrix.Apply(m_Points[index++]);
                        FlattenCubic(contour, p0, p1, p2, p3, fixedSteps);
                        break;

                    case Verb.Close:
                        // Kapanıştan sonra Move gelmezse SVG'ye göre çizim aynı başlangıç noktasından sürer.
                        if (contour != null)
                            contours.Add(contour = new List<Vec2> { contour[0] });
                        break;
                }
            }

            contours.RemoveAll(c => c.Count < 2);
            return contours;
        }

        private static List<Vec2> EnsureOpen(List<List<Vec2>> contours, List<Vec2> contour)
        {
            if (contour == null)
                contours.Add(contour = new List<Vec2> { new Vec2(0, 0) });
            return contour;
        }

        private static void FlattenCubic(List<Vec2> output, Vec2 p0, Vec2 p1, Vec2 p2, Vec2 p3, int fixedSteps)
        {
            var steps = fixedSteps;
            if (steps == 0)
            {
                // İkinci farkın büyüklüğü sapmayı sınırlar; 0,05 pikselin altında kalacak adım sayısı.
                var d1 = p0 - p1 * 2 + p2;
                var d2 = p1 - p2 * 2 + p3;
                var deviation = Math.Sqrt(Math.Max(d1.X * d1.X + d1.Y * d1.Y, d2.X * d2.X + d2.Y * d2.Y));
                steps = Math.Min(Math.Max((int)Math.Ceiling(Math.Sqrt(deviation * 0.75 / 0.05)), 1), 64);
            }

            for (var i = 1; i <= steps; i++)
            {
                double t = (double)i / steps, u = 1 - t;
                output.Add(p0 * (u * u * u) + p1 * (3 * u * u * t) + p2 * (3 * u * t * t) + p3 * (t * t * t));
            }
        }
    }
}
