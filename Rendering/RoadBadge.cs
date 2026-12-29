using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace TurkishSignBuilder.Rendering
{
    /// <summary>Yol kodu rozeti: O turuncu altıgen, E yeşil, D mavi; diğer kodlar levha zemininde çerçeveli.</summary>
    internal sealed class RoadBadge
    {
        private static readonly Regex s_PrefixSpace = new Regex(@"\b(\p{L}+)\s+(?=\d)");
        private static readonly char[] s_Separators = { ' ', ',', ';', '/', '+', '|' };

        private readonly string m_Code;
        private readonly TextLine m_Text;
        private readonly double m_Size;
        private readonly char m_Class;

        public double Width { get; }
        public double Height { get; }

        private RoadBadge(string code, double textSize)
        {
            m_Code = code;
            m_Size = textSize;
            // Otoyol kodları sıfırla da yazılır ("0.4"); ikisi de kabul edilir.
            m_Class = code[0] == '0' ? 'O' : code[0];
            m_Text = new TextLine(code, SignFont.Bold, textSize,
                m_Class == 'O' ? KgmStandard.MotorwayBadgeTracking : KgmStandard.BadgeTracking);
            Width = m_Text.Width + 2 * KgmStandard.BadgePadding * textSize;
            Height = (m_Class == 'O' ? KgmStandard.MotorwayBadgeHeight : KgmStandard.BadgeHeight) * textSize;
        }

        public RoadBadge Resize(double scale) => new RoadBadge(m_Code, m_Size * scale);

        /// <summary>"O-4 E80", "D.100/E.90" gibi birden çok kod içeren metni ayırır.</summary>
        public static List<RoadBadge> Parse(string codes, double textSize)
        {
            return s_PrefixSpace.Replace(codes ?? string.Empty, "$1.")
                .Split(s_Separators)
                .Where(c => c.Length > 0)
                .Select(c => new RoadBadge(c, textSize))
                .ToList();
        }

        public void Draw(SignScene scene, double x, double centerY, SignColor ground, SignColor foreground)
        {
            var y = centerY - Height / 2;
            var textColor = SignColor.White;
            if (m_Class == 'O')
            {
                textColor = SignColor.Black;
                double m = KgmStandard.MotorwayBadgeMargin * m_Size, bulge = KgmStandard.MotorwayBadgeBulge * m_Size;
                double left = x + m, right = x + Width - m, middle = x + Width / 2, top = y + m, bottom = y + Height - m;
                scene.Rect(x, y, Width, Height, SignColor.Black);
                var plate = new VectorPath().MoveTo(left, top + bulge).LineTo(middle, top).LineTo(right, top + bulge)
                    .LineTo(right, bottom - bulge).LineTo(middle, bottom).LineTo(left, bottom - bulge).Close();
                scene.Add(plate, Matrix2D.Identity, KgmStandard.Orange);
            }
            else
            {
                var fill = m_Class == 'E' ? KgmStandard.Green : m_Class == 'D' ? KgmStandard.Blue : ground;
                if (fill.Equals(ground))
                    textColor = foreground;
                // Beyaz levhada beyaz kenar görünmeyeceği için renkli rozet kenarsız dolu çizilir.
                var border = fill.Equals(ground) ? foreground : ground.Equals(KgmStandard.UrbanGround) ? fill : SignColor.White;
                scene.BorderedRect(x, y, Width, Height, KgmStandard.BadgeBorder * m_Size, border, fill);
            }

            m_Text.Draw(scene, x + KgmStandard.BadgePadding * m_Size, centerY + m_Size / 2, textColor);
        }

        public static double RowWidth(IReadOnlyCollection<RoadBadge> badges)
        {
            return badges.Count == 0 ? 0 : badges.Sum(b => b.Width) + (badges.Count - 1) * KgmStandard.BadgeGap;
        }

        public static double RowHeight(IReadOnlyCollection<RoadBadge> badges)
        {
            return badges.Count == 0 ? 0 : badges.Max(b => b.Height);
        }

        public static void DrawRow(SignScene scene, IEnumerable<RoadBadge> badges, double x, double centerY, SignColor ground, SignColor foreground)
        {
            foreach (var badge in badges)
            {
                badge.Draw(scene, x, centerY, ground, foreground);
                x += badge.Width + KgmStandard.BadgeGap;
            }
        }
    }
}
