using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Rendering
{
    /// <summary>
    /// İsim levhaları: meskûn mahal (B-9), sonu (B-10) ile tünel, viyadük ve köprü. Oranlar KGM Karayolu Trafik İşaretleme
    /// Standartları 25.6 ile Erişme Kontrollü Karayolları kitabının 4.23-4.25 şekillerindendir; oradaki "5a" bir H'dir.
    /// </summary>
    internal static partial class SignLayout
    {
        private static readonly Regex s_Metres = new Regex(@"^(?<number>-?\d+(?:[.,]\d+)?)\s*m?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex s_Digits = new Regex(@"^\d[\d., ]*$", RegexOptions.CultureInvariant);

        private static SignFace BuildSettlement(SignConfig config)
        {
            const double sidePadding = 1.25, topPadding = 0.82, minWidth = 7.5;
            const double detailText = 0.6, detailTracking = 0.2, detailGap = 0.62, detailPitch = 1.02;

            // Meskûn mahal levhası yol sınıfından bağımsız olarak mavidir.
            var style = KgmStandard.GetTheme(RoadTheme.StateRoadBlue);
            var name = Line(ToTurkishUpper(config.PlaceName.Replace(ColumnSeparator, ' ')), style, KgmStandard.NameTracking);
            var details = new List<TextLine>();
            if (config.Population.Length > 0)
                details.Add(Line("Nüfus: " + FormatPopulation(config.Population), style, detailTracking, detailText));
            if (config.Elevation.Length > 0)
                details.Add(Line("Rakım: " + FormatMetres(config.Elevation), style, detailTracking, detailText));

            var scene = new SignScene
            {
                Width = Math.Max(minWidth, Math.Max(name.Width, MaxWidth(details)) + 2 * sidePadding),
                Height = 1 + 2 * topPadding + (details.Count == 0 ? 0 : detailGap + detailText + (details.Count - 1) * detailPitch),
            };
            var frame = KgmStandard.OverheadFrame;
            scene.Rect(0, 0, scene.Width, scene.Height, style.Ground);
            if (config.IsSettlementEnd)
                DrawEndStripe(scene, frame);
            scene.Frame(scene.Width, scene.Height, frame, style.Foreground);

            name.Draw(scene, (scene.Width - name.Width) / 2, topPadding + 1, style.Foreground);
            for (var i = 0; i < details.Count; i++)
                details[i].Draw(scene, (scene.Width - details[i].Width) / 2, topPadding + 1 + detailGap + detailText + i * detailPitch, style.Foreground);

            var face = new SignFace(false);
            face.AddPanel(scene, 0);
            return face;
        }

        /// <summary>
        /// Çerçevenin içini sol alttan sağ üste kesen şerit. B-10'daki gibi yazının altında kalır, ad okunur; köşeleri
        /// sonradan çizilen çerçeve yuvarlatır.
        /// </summary>
        private static void DrawEndStripe(SignScene scene, FrameSpec frame)
        {
            const double thickness = 0.52;

            // Uçlar çizginin altında biter; daha dışarıda, çerçevenin yuvarlak köşesinden taşar.
            var edge = frame.Margin + frame.Thickness * 0.75;
            double left = edge, right = scene.Width - edge, top = edge, bottom = scene.Height - edge;
            double width = right - left, height = bottom - top;
            // Dik kalınlık sabit kalsın diye düşey kalınlık eğimle artar.
            var vertical = thickness;
            for (var i = 0; i < 4; i++)
            {
                var slope = (height - vertical) / width;
                vertical = thickness * Math.Sqrt(1 + slope * slope);
            }

            scene.Add(new VectorPath().MoveTo(left, bottom - vertical).LineTo(right, top).LineTo(right, top + vertical).LineTo(left, bottom).Close(),
                Matrix2D.Identity, KgmStandard.EndStripe);
        }

        private static SignFace BuildStructureInfo(SignConfig config)
        {
            const double padding = 1.2, rowPitch = 1.8, figureGap = 0.8, minWidth = 8, minHeight = 3.4;
            const double tunnelSize = 3.6, bridgeWidth = 6.4;

            var style = KgmStandard.GetTheme(config.Theme);
            var rows = SplitName(config.StructureName).Select(row => Line(row, style, KgmStandard.NameTracking)).ToList();
            var textWidth = MaxWidth(rows);
            var textHeight = rows.Count == 0 ? 0 : 1 + (rows.Count - 1) * rowPitch;
            var length = config.StructureLength.Length > 0 ? new LengthPanel(FormatMetres(config.StructureLength)) : null;

            var bridge = config.StructureFigure == StructureFigure.Bridge ? SignResources.FindIcon("kopru") : null;
            var bridgeHeight = bridge == null ? 0 : bridgeWidth * bridge.Image.Bounds.Height / bridge.Image.Bounds.Width;
            var tunnel = config.StructureFigure == StructureFigure.Tunnel;

            // Tünel figürü adın solunda, köprününki üstünde durur; ad kalan alana ortalanır.
            var figureColumn = tunnel ? tunnelSize + (rows.Count > 0 ? figureGap : 0) : 0;
            var figureRow = bridgeHeight + (bridge != null && rows.Count > 0 ? figureGap : 0);
            var contentHeight = Math.Max(tunnel ? tunnelSize : 0, figureRow + textHeight);
            var scene = new SignScene
            {
                Width = Math.Max(Math.Max(minWidth, length?.MinWidth ?? 0), Math.Max(figureColumn + textWidth, bridge == null ? 0 : bridgeWidth) + 2 * padding),
                Height = Math.Max(minHeight, contentHeight + 2 * padding),
            };
            DrawGround(scene, style, KgmStandard.OverheadFrame);

            var x = (scene.Width - figureColumn - textWidth) / 2;
            if (tunnel)
                DrawTunnelFigure(scene, x, (scene.Height - tunnelSize) / 2, tunnelSize);
            var y = (scene.Height - figureRow - textHeight) / 2;
            if (bridge != null)
                bridge.Draw(scene, (scene.Width - bridgeWidth) / 2, y, bridgeWidth, style.Foreground);
            for (var i = 0; i < rows.Count; i++)
                rows[i].Draw(scene, x + figureColumn + (textWidth - rows[i].Width) / 2, y + figureRow + 1 + i * rowPitch, style.Foreground);

            var face = new SignFace(false);
            face.AddPanel(scene, 0);
            if (length != null)
                face.AddPanel(length.Draw(scene.Width), 0, scene.Height + KgmStandard.PlaqueGap);
            return face;
        }

        /// <summary>
        /// B-49'un KGM isim levhalarında kullanılan kare biçimi: SVG'nin üst karesi. Alttaki boş mesafe alanı ve dış
        /// çerçevesi atılır, çerçeve kareye göre yeniden çizilir.
        /// </summary>
        private static void DrawTunnelFigure(SignScene scene, double x, double y, double size)
        {
            const double border = 0.07, radius = 0.21;

            var image = SignResources.FindIcon("tunel").Image;
            var k = size / image.Bounds.Width;
            scene.Add(new VectorPath().AddRoundRect(x, y, size, size, radius, radius), Matrix2D.Identity, SignColor.White);
            scene.Add(new VectorPath().AddRoundRect(x + border, y + border, size - 2 * border, size - 2 * border, radius - border, radius - border),
                Matrix2D.Identity, KgmStandard.Blue);
            var matrix = new Matrix2D(k, 0, 0, k, x - image.Bounds.MinX * k, y - image.Bounds.MinY * k);
            foreach (var shape in image.Shapes.Where(s => s.Path.GetBounds().MaxY <= image.Bounds.MinY + image.Bounds.Width))
                scene.Add(shape.Path, matrix, shape.Color);
        }

        /// <summary>İsim levhasının altındaki ayrı beyaz panel: ↑ 1250 m ↑. Yol sınıfı ne olursa olsun beyazdır.</summary>
        private sealed class LengthPanel
        {
            private const double Height = 2.4, ArrowHeight = 1.25, ArrowEdge = 1.2, ArrowGap = 0.7;

            private static readonly VectorPath s_Arrow = new VectorPath().MoveTo(0, 0).LineTo(0.25, 0.52).LineTo(0.07, 0.43).LineTo(0.07, 1)
                .LineTo(-0.07, 1).LineTo(-0.07, 0.43).LineTo(-0.25, 0.52).Close();

            private readonly TextLine m_Text;

            public LengthPanel(string text) => m_Text = new TextLine(text, SignFont.Bold, 1, KgmStandard.DistanceTracking);

            public double MinWidth => m_Text.Width + 2 * (ArrowEdge + 0.25 * ArrowHeight + ArrowGap);

            public SignScene Draw(double width)
            {
                var scene = new SignScene { Width = width, Height = Height };
                scene.Rect(0, 0, width, Height, KgmStandard.UrbanGround);
                scene.Frame(width, Height, KgmStandard.LengthFrame, SignColor.Black);
                foreach (var x in new[] { ArrowEdge, width - ArrowEdge })
                    scene.Add(s_Arrow, new Matrix2D(ArrowHeight, 0, 0, ArrowHeight, x, (Height - ArrowHeight) / 2), SignColor.Black);
                m_Text.Draw(scene, (width - m_Text.Width) / 2, (Height + 1) / 2, SignColor.Black);
                return scene;
            }
        }

        /// <summary>KGM'deki gibi iki satır: "Hereke / Tüneli". Kısa adlar bölünmez; "|" satırları elle ayırır.</summary>
        private static List<string> SplitName(string name)
        {
            const double maxSingleRow = 7;

            if (name.IndexOf(ColumnSeparator) >= 0)
                return name.Split(ColumnSeparator).Select(row => row.Trim()).Where(row => row.Length > 0).Take(3).ToList();
            if (name.Length == 0)
                return new List<string>();

            double Measure(string text) => new TextLine(text, SignFont.Bold, 1, KgmStandard.NameTracking).Width;
            var words = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2 || Measure(name) <= maxSingleRow)
                return new List<string> { name };

            // Uzun satırı en kısa tutan bölünme; eşitlikte ilk satır kısa kalır.
            return Enumerable.Range(1, words.Length - 1)
                .Select(i => new List<string> { string.Join(" ", words.Take(i)), string.Join(" ", words.Skip(i)) })
                .OrderBy(rows => rows.Max(Measure)).First();
        }

        /// <summary>"1250" ve "1250m" → "1250 m"; sayı olmayan metin olduğu gibi kalır.</summary>
        private static string FormatMetres(string text)
        {
            var match = s_Metres.Match(text);
            return match.Success ? match.Groups["number"].Value + " m" : text;
        }

        /// <summary>"5864049" → "5.864.049". Oyunun kültür ayarından bağımsızdır.</summary>
        private static string FormatPopulation(string text)
        {
            if (!s_Digits.IsMatch(text))
                return text;

            var digits = new string(text.Where(char.IsDigit).ToArray()).TrimStart('0');
            if (digits.Length == 0)
                return "0";
            for (var i = digits.Length - 3; i > 0; i -= 3)
                digits = digits.Insert(i, ".");
            return digits;
        }

        /// <summary>Oyunun kültür ayarından bağımsız Türkçe büyük harf: i → İ, ı → I.</summary>
        private static string ToTurkishUpper(string text) => text.Replace('i', 'İ').Replace('ı', 'I').ToUpperInvariant();
    }
}
