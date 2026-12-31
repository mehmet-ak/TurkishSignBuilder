using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Rendering
{
    internal static partial class SignLayout
    {
        /// <summary>
        /// Portaldaki tek levha. Önce içeriğin gerektirdiği ölçüleri verir, sonra portalın belirlediği ortak
        /// yükseklik ve şerit genişliğiyle çizilir.
        /// </summary>
        private sealed class LanePanelLayout
        {
            private const double LanePitch = 11, SideToArrow = 3.1, MinHeight = 7.04, ArrowBottom = 0.81;
            private const double DistanceToArrow = 0.55, DistanceMargin = 1.3, ArrowPairGap = 0.6, ArrowClearance = 0.6;

            // Referans portalda tek satır yazının üstünde ve altında kalan boşluğun toplamı ve üste düşen payı.
            private const double TextSpace = 2.2, TopShare = 0.55;
            private const double BoxTop = 0.82, BoxToArrow = 0.7;

            /// <summary>Çok levhalı portalda şerit başına en küçük genişlik (yaklaşık 3,5 m şerit, 35 cm harf).</summary>
            private const double MinLaneWidth = 10;

            /// <summary>Yön oku içeriğin yanına ancak levha şerit başına bu genişliği aşmıyorsa konur; aşarsa alta iner.</summary>
            private const double MaxBesideLaneWidth = 12;

            /// <summary>Ok arasına sığmayan rozetler en çok bu orana küçülür; yetmezse şeritler genişler.</summary>
            private const double MinBadgeScale = 0.8;

            // Yanda oklu düzen, BuildOverheadExit ile aynı ölçülerdedir.
            private const double BesideGap = 0.9, BesideMargin = 1.13, BoxClearance = 0.5;

            private readonly ThemeStyle m_Style;
            private readonly TextLine m_Distance;

            /// <summary>Şerit başına oklar; levhanın tamamına ait tek yön okunda tek öğelidir, ok yoksa boştur.</summary>
            private readonly List<SignArrow[]> m_Arrows;
            private readonly bool m_SingleArrow;
            private readonly bool m_ArrowOnLeft;
            private readonly bool m_Beside;
            private readonly ContentStack m_Content;

            /// <summary>Düz blokların, ok aralarına dağıtılmış rozetleri; ok arası yoksa boştur.</summary>
            private readonly List<List<RoadBadge>> m_GapBadges = new List<List<RoadBadge>>();

            public int LaneSpan { get; }
            public double Height { get; }
            public TextLine Plaque { get; }
            public PlaqueColor PlaqueColor { get; }

            public LanePanelLayout(SignPanelConfig panel)
            {
                LaneSpan = panel.LaneSpan;
                Plaque = CreatePlaque(panel.JunctionNo);
                PlaqueColor = panel.JunctionColor;
                m_Style = KgmStandard.GetTheme(panel.Theme);
                m_Distance = string.IsNullOrEmpty(panel.ExitDistance) ? null : CreateDistance(panel.ExitDistance, m_Style);

                var type = panel.ArrowType;
                m_SingleArrow = type == ArrowType.ExitRight || type == ArrowType.ExitLeft || type == ArrowType.RightTurn || type == ArrowType.LeftTurn;
                m_ArrowOnLeft = type == ArrowType.ExitLeft || type == ArrowType.LeftTurn;
                m_Arrows = Enumerable.Range(0, m_SingleArrow ? 1 : LaneSpan)
                    .Select(lane => KgmStandard.GetArrows(type, lane, LaneSpan))
                    .Where(a => a.Length > 0)
                    .ToList();

                if (m_SingleArrow)
                {
                    m_Content = new ContentStack(panel.Blocks, m_Style, ContentMode.Overhead, narrowWhiteBoxes: true);
                    m_Beside = !m_Content.IsEmpty && BesideWidth <= LaneSpan * MaxBesideLaneWidth;
                }

                if (!m_Beside)
                {
                    var gaps = m_Arrows.Count - 1;
                    m_Content = new ContentStack(panel.Blocks, m_Style, ContentMode.Centered, narrowWhiteBoxes: true, plainBadges: gaps <= 0);
                    if (gaps > 0)
                    {
                        var badges = panel.Blocks.Where(b => b.BoxTheme == null).SelectMany(b => RoadBadge.Parse(b.RoadCode, KgmStandard.BadgeText));
                        m_GapBadges = SpreadBadges(badges.ToList(), gaps);
                    }
                }

                Height = Math.Max(MinHeight, m_Beside ? BesideHeight : StackedHeight);
            }

            /// <summary>
            /// Rozetleri ok aralarına dağıtır (ref_devlet_yolu_yon: ↓ D.100 ↓ D.100 ↓). Az rozet ortadan iki yana simetrik
            /// yerleşir; ortası olmayan levhada tek rozet iki kez yazılır. Fazla rozet sırası bozulmadan kümelenir.
            /// </summary>
            private static List<List<RoadBadge>> SpreadBadges(List<RoadBadge> badges, int gaps)
            {
                var result = Enumerable.Range(0, gaps).Select(_ => new List<RoadBadge>()).ToList();
                if (badges.Count == 1 && gaps % 2 == 0)
                    badges.Add(badges[0]);

                for (var i = 0; i < badges.Count; i++)
                    result[GetGap(i)].Add(badges[i]);
                return result;

                int GetGap(int i)
                {
                    var mirrored = badges.Count - 1 - i;
                    if (badges.Count >= gaps || i < mirrored)
                        return i * gaps / badges.Count;
                    return i == mirrored ? gaps / 2 : gaps - 1 - mirrored * gaps / badges.Count;
                }
            }

            private bool HasBox => m_Distance != null && m_SingleArrow;

            private double ArrowHeight => m_Arrows.Count == 0 ? 0 : m_Arrows.Max(group => group.Max(a => a.Height));

            private static double GroupWidth(SignArrow[] arrows) => arrows.Sum(a => a.Width) + (arrows.Length - 1) * ArrowPairGap;

            /// <summary>Okun ve varsa altındaki mesafe kutusunun sütunu; levha kenarına kadar uzanır.</summary>
            private double BesideColumn
            {
                get
                {
                    var arrow = m_Arrows[0][0].Width + BesideMargin;
                    return HasBox ? Math.Max(arrow, GetDistanceBoxWidth(m_Distance) + KgmStandard.OverheadFrame.Inner) : arrow;
                }
            }

            private double BesideWidth => m_Content.LeftPadding + m_Content.Width + BesideGap + BesideColumn;

            private double BesideHeight
            {
                get
                {
                    var arrow = ArrowHeight + 2 * (KgmStandard.OverheadFrame.Inner + BoxClearance) + (HasBox ? DistanceBoxHeight + BoxClearance : 0);
                    return Math.Max(arrow, m_Content.Height + m_Content.TopPadding + m_Content.BottomPadding);
                }
            }

            /// <summary>Köşe kutusuna konmayan mesafe, okların üst ortasında ayrı satırdır.</summary>
            private bool HasDistanceRow => m_Distance != null && !HasBox;

            private double ArrowRowHeight => HasBox ? Math.Max(ArrowHeight, DistanceBoxHeight + KgmStandard.OverheadFrame.Inner - ArrowBottom) : ArrowHeight;

            /// <summary>İçeriğin altında kalan bölüm.</summary>
            private double Footer
            {
                get
                {
                    var distance = HasDistanceRow ? DistanceText + (m_Arrows.Count > 0 ? DistanceToArrow : 0) : 0;
                    var arrows = m_Arrows.Count > 0 ? ArrowBottom + ArrowRowHeight : 0;
                    return arrows + distance + (m_Arrows.Count == 0 && HasDistanceRow ? ArrowBottom : 0);
                }
            }

            private double ContentTop => m_Content.StartsWithBox ? BoxTop : TextSpace * TopShare;
            private double ContentBottom => m_Content.EndsWithBox ? BoxToArrow : TextSpace * (1 - TopShare);

            private double StackedHeight => ContentTop + m_Content.Height + ContentBottom + Footer;

            private double StackedWidth
            {
                get
                {
                    var width = Math.Max(m_Content.PaddedWidth, HasDistanceRow ? m_Distance.Width + 2 * DistanceMargin : 0);
                    return HasBox
                        ? Math.Max(width, GetDistanceBoxWidth(m_Distance) + m_Arrows[0][0].Width + 2 * (BoxClearance + KgmStandard.OverheadFrame.Inner))
                        : width;
                }
            }

            /// <summary>Sütun sayısı ok aralığı sayısına eşitse sütunlar ok aralarına ortalanır (ref_otoyol_portal).</summary>
            private bool ColumnsBetweenArrows(int columns) => columns > 1 && columns == m_Arrows.Count - 1;

            private double MinPitch
            {
                get
                {
                    if (m_SingleArrow || m_Arrows.Count == 0)
                        return 0;

                    var pitch = m_Arrows.Max(GroupWidth) + 2 * ArrowClearance;
                    for (var gap = 0; gap < m_GapBadges.Count; gap++)
                        pitch = Math.Max(pitch, RoadBadge.RowWidth(m_GapBadges[gap]) * MinBadgeScale + ArrowsAround(gap) + 2 * ArrowClearance);
                    return m_Content.PlainBlocks.Where(b => ColumnsBetweenArrows(b.ColumnCount)).Select(b => b.ColumnWidth)
                        .Concat(new[] { pitch }).Max();
                }
            }

            /// <summary>Boşluğun iki yanındaki okların boşluğa taşan yarılarının toplamı.</summary>
            private double ArrowsAround(int gap) => (GroupWidth(m_Arrows[gap]) + GroupWidth(m_Arrows[gap + 1])) / 2;

            private double ContentWidth => m_Beside ? BesideWidth : StackedWidth;

            /// <summary>Portalda tek başına duran levhanın genişliği.</summary>
            public double StandaloneWidth => Math.Max(ContentWidth, (LaneSpan - 1) * Math.Max(LanePitch, MinPitch) + 2 * SideToArrow);

            public double GetStandalonePitch(double width) => LaneSpan == 1 ? 0 : (width - 2 * SideToArrow) / (LaneSpan - 1);

            /// <summary>Levhanın sığması için gereken şerit genişliği.</summary>
            public double GetLaneWidth(double gap) => Math.Max(MinLaneWidth, Math.Max(MinPitch, (ContentWidth + gap) / LaneSpan));

            public void Draw(SignScene scene, double width, double height, double lanePitch)
            {
                DrawGround(scene, width, height, m_Style, KgmStandard.OverheadFrame);
                if (m_Beside)
                    DrawBeside(scene, width, height);
                else
                    DrawStacked(scene, width, height, lanePitch);

                if (HasBox)
                    DrawDistanceBox(scene, m_Distance, width, height, m_Style, KgmStandard.OverheadFrame, m_ArrowOnLeft);
            }

            private void DrawBeside(SignScene scene, double width, double height)
            {
                // Fazla genişlik içeriğin iki yanına ve okun dışına eşit dağılır; kutu varsa ok kutunun üstüne ortalanır.
                var spare = (width - BesideWidth) / 3;
                double contentX = m_Content.LeftPadding + spare, arrowX;
                if (HasBox)
                    arrowX = width - KgmStandard.OverheadFrame.Inner - GetDistanceBoxWidth(m_Distance) / 2;
                else
                    arrowX = width - spare - BesideMargin - m_Arrows[0][0].Width / 2;

                if (m_ArrowOnLeft)
                {
                    contentX = width - contentX - m_Content.Width;
                    arrowX = width - arrowX;
                }

                double top = m_Content.TopPadding, free = height - m_Content.Height - top - m_Content.BottomPadding;
                var extraGap = free / (m_Content.Count + 1);
                m_Content.Draw(scene, contentX, top + extraGap, m_Content.Width, extraGap);
                var arrowArea = height - (HasBox ? DistanceBoxHeight : 0);
                m_Arrows[0][0].Draw(scene, arrowX, arrowArea / 2, m_Style.Foreground);
            }

            private void DrawStacked(SignScene scene, double width, double height, double lanePitch)
            {
                var firstLane = (width - (LaneSpan - 1) * lanePitch) / 2;

                // Komşular yüzünden artan yükseklik blokların üstüne, arasına ve altına eşit dağılır.
                var free = height - Footer - ContentTop - ContentBottom - m_Content.Height;
                var extraGap = m_Content.Count > 1 ? free / (m_Content.Count + 1) : 0;
                var top = ContentTop + (m_Content.Count > 1 ? extraGap : free * TopShare);
                m_Content.Draw(scene, 0, top, width, extraGap, columns => ColumnsBetweenArrows(columns)
                    ? Enumerable.Range(0, columns).Select(c => firstLane + (c + 0.5) * lanePitch).ToArray()
                    : null);

                if (HasDistanceRow)
                    m_Distance.Draw(scene, (width - m_Distance.Width) / 2, height - Footer + DistanceText, m_Style.Foreground);

                var arrowY = height - ArrowBottom - ArrowRowHeight / 2;
                if (m_SingleArrow)
                {
                    var center = (width - (HasBox ? GetDistanceBoxWidth(m_Distance) : 0)) / 2;
                    m_Arrows[0][0].Draw(scene, m_ArrowOnLeft ? width - center : center, arrowY, m_Style.Foreground);
                    return;
                }

                for (var lane = 0; lane < m_Arrows.Count; lane++)
                {
                    var x = firstLane + lane * lanePitch - GroupWidth(m_Arrows[lane]) / 2;
                    foreach (var arrow in m_Arrows[lane])
                    {
                        arrow.Draw(scene, x + arrow.Width / 2, arrowY, m_Style.Foreground);
                        x += arrow.Width + ArrowPairGap;
                    }
                }

                for (var gap = 0; gap < m_GapBadges.Count; gap++)
                    DrawGapBadges(scene, gap, firstLane + gap * lanePitch, lanePitch, arrowY);
            }

            private void DrawGapBadges(SignScene scene, int gap, double leftLane, double lanePitch, double centerY)
            {
                var badges = m_GapBadges[gap];
                if (badges.Count == 0)
                    return;

                var available = lanePitch - ArrowsAround(gap) - 2 * ArrowClearance;
                var scale = Math.Min(1, available / RoadBadge.RowWidth(badges));
                if (scale < 1)
                    badges = badges.Select(b => b.Resize(scale)).ToList();
                // Yan oklu şeritte grup genişlikleri farklıdır; rozet, şeritlerin değil okların arasına ortalanır.
                var center = leftLane + lanePitch / 2 + (GroupWidth(m_Arrows[gap]) - GroupWidth(m_Arrows[gap + 1])) / 4;
                RoadBadge.DrawRow(scene, badges, center - RoadBadge.RowWidth(badges) / 2, centerY, m_Style.Ground, m_Style.Foreground);
            }
        }
    }
}
