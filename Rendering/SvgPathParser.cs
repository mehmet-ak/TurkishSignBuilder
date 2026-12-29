using System;
using System.Globalization;

namespace TurkishSignBuilder.Rendering
{
    /// <summary>SVG "d" öznitelikleri için tam komut desteği (M L H V C S Q T A Z).</summary>
    internal static class SvgPathParser
    {
        public static VectorPath Parse(string data)
        {
            var path = new VectorPath();
            var reader = new Reader(data);
            var command = '\0';
            var previous = '\0';
            var control = new Vec2(0, 0);

            while (reader.HasMore)
            {
                if (reader.TryReadCommand(out var next))
                    command = next;
                else if (command == 'M')
                    command = 'L';
                else if (command == 'm')
                    command = 'l';
                else if (command == '\0' || command == 'Z' || command == 'z')
                    throw new FormatException($"SVG path: unexpected data at {reader.Position}");

                var upper = char.ToUpperInvariant(command);
                var current = path.Current;
                var origin = char.IsLower(command) ? current : new Vec2(0, 0);

                switch (upper)
                {
                    case 'M':
                    {
                        var p = origin + reader.ReadPoint();
                        path.MoveTo(p.X, p.Y);
                        break;
                    }
                    case 'L':
                    {
                        var p = origin + reader.ReadPoint();
                        path.LineTo(p.X, p.Y);
                        break;
                    }
                    case 'H':
                        path.LineTo(origin.X + reader.ReadNumber(), current.Y);
                        break;
                    case 'V':
                        path.LineTo(current.X, origin.Y + reader.ReadNumber());
                        break;
                    case 'C':
                    {
                        var c1 = origin + reader.ReadPoint();
                        control = origin + reader.ReadPoint();
                        path.CubicTo(c1, control, origin + reader.ReadPoint());
                        break;
                    }
                    case 'S':
                    {
                        var c1 = previous == 'C' || previous == 'S' ? current * 2 - control : current;
                        control = origin + reader.ReadPoint();
                        path.CubicTo(c1, control, origin + reader.ReadPoint());
                        break;
                    }
                    case 'Q':
                        control = origin + reader.ReadPoint();
                        path.QuadTo(control, origin + reader.ReadPoint());
                        break;
                    case 'T':
                        control = previous == 'Q' || previous == 'T' ? current * 2 - control : current;
                        path.QuadTo(control, origin + reader.ReadPoint());
                        break;
                    case 'A':
                    {
                        var radius = reader.ReadPoint();
                        var rotation = reader.ReadNumber();
                        var largeArc = reader.ReadFlag();
                        var sweep = reader.ReadFlag();
                        AddArc(path, current, radius, rotation, largeArc, sweep, origin + reader.ReadPoint());
                        break;
                    }
                    case 'Z':
                        path.Close();
                        break;
                    default:
                        throw new FormatException($"SVG path: unknown command '{command}'");
                }

                previous = upper;
            }

            return path;
        }

        /// <summary>SVG 1.1 F.6.5: uç nokta gösteriminden merkez gösterimine geçip kübiklere böler.</summary>
        private static void AddArc(VectorPath path, Vec2 from, Vec2 radius, double rotation, bool largeArc, bool sweep, Vec2 to)
        {
            double rx = Math.Abs(radius.X), ry = Math.Abs(radius.Y);
            if (rx == 0 || ry == 0)
            {
                path.LineTo(to.X, to.Y);
                return;
            }

            if (from.X == to.X && from.Y == to.Y)
                return;

            double phi = rotation * Math.PI / 180, cos = Math.Cos(phi), sin = Math.Sin(phi);
            double dx = (from.X - to.X) / 2, dy = (from.Y - to.Y) / 2;
            double x1 = cos * dx + sin * dy, y1 = -sin * dx + cos * dy;

            var lambda = x1 * x1 / (rx * rx) + y1 * y1 / (ry * ry);
            if (lambda > 1)
            {
                rx *= Math.Sqrt(lambda);
                ry *= Math.Sqrt(lambda);
            }

            var denominator = rx * rx * y1 * y1 + ry * ry * x1 * x1;
            var k = Math.Sqrt(Math.Max(0, (rx * rx * ry * ry - denominator) / denominator));
            if (largeArc == sweep)
                k = -k;

            double cx = k * rx * y1 / ry, cy = -k * ry * x1 / rx;
            var start = Math.Atan2((y1 - cy) / ry, (x1 - cx) / rx);
            var delta = Math.Atan2((-y1 - cy) / ry, (-x1 - cx) / rx) - start;
            if (sweep && delta < 0)
                delta += 2 * Math.PI;
            else if (!sweep && delta > 0)
                delta -= 2 * Math.PI;

            var center = new Vec2(cos * cx - sin * cy + (from.X + to.X) / 2, sin * cx + cos * cy + (from.Y + to.Y) / 2);
            var matrix = new Matrix2D(cos * rx, sin * rx, -sin * ry, cos * ry, center.X, center.Y);

            var segments = (int)Math.Ceiling(Math.Abs(delta) / (Math.PI / 2) - 1e-9);
            var step = delta / segments;
            var handle = 4.0 / 3 * Math.Tan(step / 4);
            for (var i = 0; i < segments; i++)
            {
                double a = start + i * step, b = a + step;
                var c1 = new Vec2(Math.Cos(a) - handle * Math.Sin(a), Math.Sin(a) + handle * Math.Cos(a));
                var c2 = new Vec2(Math.Cos(b) + handle * Math.Sin(b), Math.Sin(b) - handle * Math.Cos(b));
                var end = i == segments - 1 ? to : matrix.Apply(new Vec2(Math.Cos(b), Math.Sin(b)));
                path.CubicTo(matrix.Apply(c1), matrix.Apply(c2), end);
            }
        }

        private sealed class Reader
        {
            private readonly string m_Text;

            public Reader(string text)
            {
                m_Text = text;
                SkipSeparators();
            }

            public int Position { get; private set; }

            public bool HasMore => Position < m_Text.Length;

            public bool TryReadCommand(out char command)
            {
                command = m_Text[Position];
                if (!char.IsLetter(command))
                    return false;

                Position++;
                SkipSeparators();
                return true;
            }

            public Vec2 ReadPoint()
            {
                var x = ReadNumber();
                return new Vec2(x, ReadNumber());
            }

            /// <summary>Yay bayrakları tek karakterdir; "01" bitişik yazılabilir.</summary>
            public bool ReadFlag()
            {
                if (!HasMore || (m_Text[Position] != '0' && m_Text[Position] != '1'))
                    throw new FormatException($"SVG path: arc flag expected at {Position}");

                var value = m_Text[Position++] == '1';
                SkipSeparators();
                return value;
            }

            public double ReadNumber()
            {
                var start = Position;
                if (HasMore && (m_Text[Position] == '-' || m_Text[Position] == '+'))
                    Position++;
                SkipDigits();
                if (HasMore && m_Text[Position] == '.')
                {
                    Position++;
                    SkipDigits();
                }

                if (HasMore && (m_Text[Position] == 'e' || m_Text[Position] == 'E'))
                {
                    Position++;
                    if (HasMore && (m_Text[Position] == '-' || m_Text[Position] == '+'))
                        Position++;
                    SkipDigits();
                }

                var value = double.Parse(m_Text.Substring(start, Position - start), NumberStyles.Float, CultureInfo.InvariantCulture);
                SkipSeparators();
                return value;
            }

            private void SkipDigits()
            {
                while (HasMore && m_Text[Position] >= '0' && m_Text[Position] <= '9')
                    Position++;
            }

            private void SkipSeparators()
            {
                while (HasMore && (char.IsWhiteSpace(m_Text[Position]) || m_Text[Position] == ','))
                    Position++;
            }
        }
    }
}
