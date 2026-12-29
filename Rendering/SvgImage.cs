using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace TurkishSignBuilder.Rendering
{
    /// <summary>
    /// Resources/Icons içindeki piktogramlar için yeterli SVG okuyucu: temel şekiller, iç içe transform,
    /// sınıf/satır içi stil ile dolgu. Bu dosyalarda çizgi (stroke) kullanılmadığından desteklenmez.
    /// </summary>
    internal sealed class SvgImage
    {
        internal readonly struct Shape
        {
            public readonly string Id;
            public readonly VectorPath Path;
            public readonly SignColor Color;

            public Shape(string id, VectorPath path, SignColor color)
            {
                Id = id;
                Path = path;
                Color = color;
            }
        }

        private static readonly Regex s_CssRule = new Regex(@"([^{}]+)\{([^}]*)\}");
        private static readonly Regex s_Transform = new Regex(@"(\w+)\s*\(([^)]*)\)");
        private static readonly char[] s_NumberSeparators = { ' ', ',', '\t', '\r', '\n' };

        private readonly Dictionary<string, Dictionary<string, string>> m_Classes = new Dictionary<string, Dictionary<string, string>>();
        private readonly List<Shape> m_Shapes = new List<Shape>();

        public IReadOnlyList<Shape> Shapes => m_Shapes;

        /// <summary>Tüm şekillerin kapladığı alan; viewBox kenar boşluğu hizalamayı bozmasın diye kullanılır.</summary>
        public Bounds Bounds { get; }

        public SvgImage(Stream stream, string onlyShapeId = null, string transform = null)
        {
            var root = XDocument.Load(stream).Root;
            foreach (var style in root.Descendants().Where(e => e.Name.LocalName == "style"))
                ParseCss(style.Value);

            Visit(root, ParseTransform(transform), new Dictionary<string, string>());
            if (onlyShapeId != null)
                m_Shapes.RemoveAll(s => s.Id != onlyShapeId);
            if (m_Shapes.Count == 0)
                throw new InvalidDataException("SVG contains no drawable shapes");

            var all = m_Shapes.Select(s => s.Path.GetBounds()).ToList();
            Bounds = new Bounds(all.Min(b => b.MinX), all.Min(b => b.MinY), all.Max(b => b.MaxX), all.Max(b => b.MaxY));
        }

        private void ParseCss(string css)
        {
            foreach (Match rule in s_CssRule.Matches(css))
            {
                foreach (var selector in rule.Groups[1].Value.Split(','))
                {
                    var name = selector.Trim().TrimStart('.');
                    if (!m_Classes.TryGetValue(name, out var properties))
                        m_Classes[name] = properties = new Dictionary<string, string>();
                    ParseDeclarations(rule.Groups[2].Value, properties);
                }
            }
        }

        private static void ParseDeclarations(string text, Dictionary<string, string> target)
        {
            foreach (var declaration in text.Split(';'))
            {
                var colon = declaration.IndexOf(':');
                if (colon > 0)
                    target[declaration.Substring(0, colon).Trim()] = declaration.Substring(colon + 1).Trim();
            }
        }

        private void Visit(XElement element, Matrix2D parent, Dictionary<string, string> inherited)
        {
            var name = element.Name.LocalName;
            if (name == "defs" || name == "metadata" || name == "style" || name == "title" || name == "namedview")
                return;

            var style = new Dictionary<string, string>(inherited);
            foreach (var key in new[] { "fill", "fill-rule" })
            {
                if (element.Attribute(key) is XAttribute attribute)
                    style[key] = attribute.Value;
            }

            foreach (var cssClass in ((string)element.Attribute("class") ?? string.Empty).Split(' '))
            {
                if (m_Classes.TryGetValue(cssClass, out var properties))
                {
                    foreach (var pair in properties)
                        style[pair.Key] = pair.Value;
                }
            }

            ParseDeclarations((string)element.Attribute("style") ?? string.Empty, style);

            var matrix = parent * ParseTransform((string)element.Attribute("transform"));
            var path = CreatePath(element, name);
            if (path != null)
            {
                style.TryGetValue("fill", out var fill);
                if (fill != "none")
                {
                    var transformed = new VectorPath { EvenOdd = style.TryGetValue("fill-rule", out var rule) && rule == "evenodd" };
                    transformed.Append(path, matrix);
                    m_Shapes.Add(new Shape((string)element.Attribute("id"), transformed, fill == null ? SignColor.Black : SignColor.Parse(fill)));
                }
            }

            foreach (var child in element.Elements())
                Visit(child, matrix, style);
        }

        private static VectorPath CreatePath(XElement element, string name)
        {
            double Number(string attribute, double fallback = 0)
            {
                var value = (string)element.Attribute(attribute);
                return value == null ? fallback : double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            switch (name)
            {
                case "path":
                    return SvgPathParser.Parse((string)element.Attribute("d"));
                case "polygon":
                    return SvgPathParser.Parse("M" + (string)element.Attribute("points") + "Z");
                case "rect":
                    var rx = Number("rx", Number("ry"));
                    return new VectorPath().AddRoundRect(Number("x"), Number("y"), Number("width"), Number("height"), rx, Number("ry", rx));
                case "circle":
                    return new VectorPath().AddEllipse(Number("cx"), Number("cy"), Number("r"), Number("r"));
                case "ellipse":
                    return new VectorPath().AddEllipse(Number("cx"), Number("cy"), Number("rx"), Number("ry"));
                default:
                    return null;
            }
        }

        private static Matrix2D ParseTransform(string text)
        {
            var result = Matrix2D.Identity;
            if (string.IsNullOrEmpty(text))
                return result;

            foreach (Match match in s_Transform.Matches(text))
            {
                var v = match.Groups[2].Value.Split(s_NumberSeparators, StringSplitOptions.RemoveEmptyEntries)
                    .Select(n => double.Parse(n, NumberStyles.Float, CultureInfo.InvariantCulture)).ToArray();
                switch (match.Groups[1].Value)
                {
                    case "matrix":
                        result *= new Matrix2D(v[0], v[1], v[2], v[3], v[4], v[5]);
                        break;
                    case "translate":
                        result *= Matrix2D.Translate(v[0], v.Length > 1 ? v[1] : 0);
                        break;
                    case "scale":
                        result *= Matrix2D.Scale(v[0], v.Length > 1 ? v[1] : v[0]);
                        break;
                    case "rotate":
                        double angle = v[0] * Math.PI / 180, cos = Math.Cos(angle), sin = Math.Sin(angle);
                        double cx = v.Length > 2 ? v[1] : 0, cy = v.Length > 2 ? v[2] : 0;
                        result *= Matrix2D.Translate(cx, cy) * new Matrix2D(cos, sin, -sin, cos, 0, 0) * Matrix2D.Translate(-cx, -cy);
                        break;
                    default:
                        throw new NotSupportedException($"SVG transform '{match.Groups[1].Value}'");
                }
            }

            return result;
        }
    }
}
