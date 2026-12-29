using System;
using System.Collections.Generic;
using System.Globalization;

namespace TurkishSignBuilder.Rendering
{
    public readonly struct SignColor : IEquatable<SignColor>
    {
        public static readonly SignColor Black = new SignColor(0, 0, 0);
        public static readonly SignColor White = new SignColor(255, 255, 255);

        public readonly byte R, G, B;

        public SignColor(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }

        /// <summary>"#RGB" veya "#RRGGBB".</summary>
        public static SignColor Parse(string text)
        {
            var hex = text.TrimStart('#');
            if (hex.Length == 3)
                hex = new string(new[] { hex[0], hex[0], hex[1], hex[1], hex[2], hex[2] });
            if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
                throw new FormatException($"Unsupported color \"{text}\"");
            return new SignColor((byte)(value >> 16), (byte)(value >> 8), (byte)value);
        }

        public bool Equals(SignColor other) => R == other.R && G == other.G && B == other.B;
        public override bool Equals(object obj) => obj is SignColor other && Equals(other);
        public override int GetHashCode() => R << 16 | G << 8 | B;
    }

    /// <summary>Kenar yumuşatmalı yol dolgusu yapan RGBA tuval. İlk satır üsttedir, alfa çarpılmamıştır.</summary>
    public sealed class SignBitmap
    {
        /// <summary>Piksel satırı başına alt tarama çizgisi; yatay kapsama ayrıca kesirli hesaplanır.</summary>
        private const int SubScanlines = 16;

        private struct Edge
        {
            public double Top, Bottom, X, Slope;
            public int Winding;
        }

        private struct Crossing
        {
            public double X;
            public int Winding;
        }

        public int Width { get; }
        public int Height { get; }
        public byte[] Rgba { get; }

        public SignBitmap(int width, int height)
        {
            Width = width;
            Height = height;
            Rgba = new byte[width * height * 4];
        }

        /// <summary>Unity dokularının beklediği satır sırası: ilk satır alttadır.</summary>
        public byte[] ToBottomUpRgba()
        {
            var result = new byte[Rgba.Length];
            var stride = Width * 4;
            for (var row = 0; row < Height; row++)
                Buffer.BlockCopy(Rgba, row * stride, result, (Height - 1 - row) * stride, stride);
            return result;
        }

        internal void Fill(VectorPath path, Matrix2D matrix, SignColor color)
        {
            var edges = BuildEdges(path.Flatten(matrix), out var minX, out var maxX, out var maxY);
            if (edges.Count == 0)
                return;

            edges.Sort((a, b) => a.Top.CompareTo(b.Top));
            var firstRow = Math.Max((int)Math.Floor(edges[0].Top), 0);
            var lastRow = Math.Min((int)Math.Ceiling(maxY), Height) - 1;
            var left = Math.Max((int)Math.Floor(minX), 0);
            var right = Math.Min((int)Math.Ceiling(maxX), Width);
            if (left >= right)
                return;

            var coverage = new float[Width];
            var active = new List<Edge>();
            var crossings = new List<Crossing>();
            var next = 0;

            for (var row = firstRow; row <= lastRow; row++)
            {
                while (next < edges.Count && edges[next].Top < row + 1)
                    active.Add(edges[next++]);
                active.RemoveAll(e => e.Bottom <= row);
                if (active.Count == 0)
                    continue;

                Array.Clear(coverage, left, right - left);
                for (var sub = 0; sub < SubScanlines; sub++)
                {
                    var y = row + (sub + 0.5) / SubScanlines;
                    crossings.Clear();
                    foreach (var edge in active)
                    {
                        if (edge.Top <= y && y < edge.Bottom)
                            InsertSorted(crossings, new Crossing { X = edge.X + (y - edge.Top) * edge.Slope, Winding = edge.Winding });
                    }

                    AccumulateSpans(crossings, path.EvenOdd, coverage, left, right);
                }

                BlendRow(row, coverage, left, right, color);
            }
        }

        private static List<Edge> BuildEdges(List<List<Vec2>> contours, out double minX, out double maxX, out double maxY)
        {
            var edges = new List<Edge>();
            minX = double.MaxValue;
            maxX = maxY = double.MinValue;
            foreach (var contour in contours)
            {
                for (var i = 0; i < contour.Count; i++)
                {
                    Vec2 a = contour[i], b = contour[(i + 1) % contour.Count];
                    minX = Math.Min(minX, a.X);
                    maxX = Math.Max(maxX, a.X);
                    maxY = Math.Max(maxY, a.Y);
                    if (a.Y == b.Y)
                        continue;

                    var down = a.Y < b.Y;
                    var top = down ? a : b;
                    var bottom = down ? b : a;
                    edges.Add(new Edge
                    {
                        Top = top.Y,
                        Bottom = bottom.Y,
                        X = top.X,
                        Slope = (bottom.X - top.X) / (bottom.Y - top.Y),
                        Winding = down ? 1 : -1,
                    });
                }
            }

            return edges;
        }

        private static void InsertSorted(List<Crossing> crossings, Crossing crossing)
        {
            var index = crossings.Count;
            while (index > 0 && crossings[index - 1].X > crossing.X)
                index--;
            crossings.Insert(index, crossing);
        }

        private static void AccumulateSpans(List<Crossing> crossings, bool evenOdd, float[] coverage, int left, int right)
        {
            var winding = 0;
            for (var i = 0; i + 1 < crossings.Count; i++)
            {
                winding += crossings[i].Winding;
                if (evenOdd ? (winding & 1) == 0 : winding == 0)
                    continue;

                var from = Math.Max(crossings[i].X, left);
                var to = Math.Min(crossings[i + 1].X, right);
                if (to <= from)
                    continue;

                int first = (int)from, last = Math.Min((int)to, right - 1);
                if (first == last)
                {
                    coverage[first] += (float)(to - from);
                    continue;
                }

                coverage[first] += (float)(first + 1 - from);
                for (var x = first + 1; x < last; x++)
                    coverage[x] += 1;
                coverage[last] += (float)(to - last);
            }
        }

        private void BlendRow(int row, float[] coverage, int left, int right, SignColor color)
        {
            for (var x = left; x < right; x++)
            {
                var alpha = coverage[x] / SubScanlines;
                if (alpha <= 0.002f)
                    continue;

                var i = (row * Width + x) * 4;
                if (alpha >= 0.998f)
                {
                    Rgba[i] = color.R;
                    Rgba[i + 1] = color.G;
                    Rgba[i + 2] = color.B;
                    Rgba[i + 3] = 255;
                    continue;
                }

                var under = Rgba[i + 3] / 255f * (1 - alpha);
                var total = alpha + under;
                Rgba[i] = (byte)((color.R * alpha + Rgba[i] * under) / total + 0.5f);
                Rgba[i + 1] = (byte)((color.G * alpha + Rgba[i + 1] * under) / total + 0.5f);
                Rgba[i + 2] = (byte)((color.B * alpha + Rgba[i + 2] * under) / total + 0.5f);
                Rgba[i + 3] = (byte)(total * 255 + 0.5f);
            }
        }
    }
}
