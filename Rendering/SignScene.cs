using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace TurkishSignBuilder.Rendering
{
    /// <summary>H birimli, çözünürlükten bağımsız çizim listesi.</summary>
    internal sealed class SignScene
    {
        private readonly struct Item
        {
            public readonly VectorPath Path;
            public readonly Matrix2D Matrix;
            public readonly SignColor Color;

            public Item(VectorPath path, Matrix2D matrix, SignColor color)
            {
                Path = path;
                Matrix = matrix;
                Color = color;
            }
        }

        private readonly List<Item> m_Items = new List<Item>();

        public double Width { get; set; }
        public double Height { get; set; }

        public void Add(VectorPath path, Matrix2D matrix, SignColor color)
        {
            m_Items.Add(new Item(path, matrix, color));
        }

        /// <summary>Başka bir sahnenin çizimlerini, sol üst köşesi (x, y) olacak şekilde ekler.</summary>
        public void Append(SignScene other, double x, double y)
        {
            foreach (var item in other.m_Items)
                m_Items.Add(new Item(item.Path, Matrix2D.Translate(x, y) * item.Matrix, item.Color));
        }

        public void Rect(double x, double y, double w, double h, SignColor color)
        {
            Add(new VectorPath().AddRect(x, y, w, h), Matrix2D.Identity, color);
        }

        /// <summary>Kenar çizgisi verilen dikdörtgenin içinde kalan kutu.</summary>
        public void BorderedRect(double x, double y, double w, double h, double border, SignColor borderColor, SignColor fill)
        {
            Rect(x, y, w, h, borderColor);
            if (!borderColor.Equals(fill))
                Rect(x + border, y + border, w - 2 * border, h - 2 * border, fill);
        }

        public void Frame(double w, double h, FrameSpec frame, SignColor color)
        {
            double m = frame.Margin, i = frame.Inner, r = frame.Radius;
            var path = new VectorPath { EvenOdd = true };
            path.AddRoundRect(m, m, w - 2 * m, h - 2 * m, r, r);
            path.AddRoundRect(i, i, w - 2 * i, h - 2 * i, r - frame.Thickness, r - frame.Thickness);
            Add(path, Matrix2D.Identity, color);
        }

        /// <summary>Şekli en-boy oranını koruyarak verilen genişliğe ölçekler; (x, y) sol üst köşedir.</summary>
        public void Shape(VectorPath path, double x, double y, double width, SignColor color)
        {
            var bounds = path.GetBounds();
            var k = width / bounds.Width;
            Add(path, new Matrix2D(k, 0, 0, k, x - bounds.MinX * k, y - bounds.MinY * k), color);
        }

        public SignBitmap Rasterize(double pixelsPerUnit)
        {
            var bitmap = new SignBitmap(
                Math.Max(1, (int)Math.Round(Width * pixelsPerUnit)),
                Math.Max(1, (int)Math.Round(Height * pixelsPerUnit)));
            // Yuvarlamadan doğan yarım saydam kenar pikselleri kalmasın diye ölçek tam piksele oturtulur.
            var fit = Matrix2D.Scale(bitmap.Width / Width, bitmap.Height / Height);
            foreach (var item in m_Items)
                bitmap.Fill(item.Path, fit * item.Matrix, item.Color);
            return bitmap;
        }
    }

    /// <summary>[ad] piktogramları içerebilen tek satır yazı. Genişlik, ilk ve son harfin mürekkep sınırına göredir.</summary>
    internal sealed class TextLine
    {
        private const double IconGap = 0.4;
        private const double PlateHeight = 1.3;
        private const double PlateMaxWidth = 2.4;

        private static readonly Regex s_IconToken = new Regex(@"\[([^\[\]]+)\]");

        private struct Part
        {
            public VectorPath Path;
            public Pictogram Icon;
            public double X;
            public double Scale;
        }

        private readonly List<Part> m_Parts = new List<Part>();
        private readonly double m_Size;

        public double Width { get; private set; }

        public TextLine(string text, SignFont font, double size, double tracking)
        {
            m_Size = size;
            var position = 0;
            foreach (Match match in s_IconToken.Matches(text))
            {
                var icon = SignResources.FindIcon(match.Groups[1].Value);
                if (icon == null)
                    continue;

                AddText(text.Substring(position, match.Index - position), font, tracking);
                AddIcon(icon);
                position = match.Index + match.Length;
            }

            AddText(text.Substring(position), font, tracking);
            Width *= size;
        }

        private void AddText(string text, SignFont font, double tracking)
        {
            text = text.Trim();
            if (text.Length == 0)
                return;

            var source = SignResources.GetFont(font);
            var start = m_Parts.Count > 0 ? Width + IconGap : 0;
            var pen = start - source.GetGlyph(text[0]).Bounds.MinX;
            foreach (var character in text)
            {
                var glyph = source.GetGlyph(character);
                m_Parts.Add(new Part { Path = glyph.Path, X = pen, Scale = 1 });
                if (glyph.Bounds.Width > 0)
                    Width = pen + glyph.Bounds.MaxX;
                pen += glyph.Advance + tracking;
            }
        }

        private void AddIcon(Pictogram icon)
        {
            var bounds = icon.Image.Bounds;
            var start = m_Parts.Count > 0 ? Width + IconGap : 0;
            var scale = icon.IsFigure ? 1 / bounds.Height : Math.Min(PlateHeight / bounds.Height, PlateMaxWidth / bounds.Width);
            m_Parts.Add(new Part { Icon = icon, X = start, Scale = scale });
            Width = start + bounds.Width * scale;
        }

        /// <param name="x">Mürekkebin sol kenarı.</param>
        /// <param name="baseline">Taban çizgisi.</param>
        /// <param name="monochromeGround">Verilirse piktogram plakaları kendi renkleri yerine bu zemin ve yazı rengiyle çizilir.</param>
        public void Draw(SignScene scene, double x, double baseline, SignColor color, SignColor? monochromeGround = null)
        {
            foreach (var part in m_Parts)
            {
                var k = part.Scale * m_Size;
                if (part.Icon == null)
                {
                    scene.Add(part.Path, new Matrix2D(k, 0, 0, k, x + part.X * m_Size, baseline), color);
                    continue;
                }

                // Piktogram, büyük harf yüksekliğinin ortasına hizalanır.
                var bounds = part.Icon.Image.Bounds;
                var top = baseline - m_Size / 2 - bounds.Height * k / 2;
                var matrix = new Matrix2D(k, 0, 0, k, x + part.X * m_Size - bounds.MinX * k, top - bounds.MinY * k);
                foreach (var shape in part.Icon.Image.Shapes)
                    scene.Add(shape.Path, matrix, part.Icon.GetColor(shape.Color, color, monochromeGround));
            }
        }
    }
}
