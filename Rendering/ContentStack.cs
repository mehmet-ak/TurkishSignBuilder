using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Rendering
{
    internal static partial class SignLayout
    {
        /// <summary>İçeriğin levha içindeki dizilişi.</summary>
        private enum ContentMode
        {
            /// <summary>Okun yanındaki sola yaslı sütun; rozetler yazının altında.</summary>
            Overhead,

            /// <summary>Yol kenarı ön bilgi levhası: sola yaslı, rozetler yazının üstünde.</summary>
            Roadside,

            /// <summary>Okların üstünde ortalı; "|" ile ayrılan sütunlar yan yana durur.</summary>
            Centered,
        }

        /// <summary>
        /// Alt alta içerik blokları. Çıkış levhası ve şerit bölmeleri aynı çiziciyi kullanır; düz bloklar levha
        /// zeminine, diğerleri kendi temasının çerçeveli kutusuna çizilir.
        /// </summary>
        private sealed class ContentStack
        {
            private const double BoxPadding = 0.55;
            private const double BoxInset = BoxPadding + KgmStandard.PanelBorder;
            private const double BoxGap = 0.55, PlainGap = 0.8;
            private const double BoxMargin = 0.82, TextMargin = 1.3;

            /// <summary>Ortalı dizilişte kutunun en küçük genişliği; tek şeritlik levhada iç genişliği doldurur.</summary>
            private const double MinCenteredBoxWidth = 8.1;

            private readonly ThemeStyle m_Style;
            private readonly ContentMode m_Mode;
            private readonly List<ContentBlock> m_Blocks;
            private readonly double m_BoxWidth;

            public double Width { get; }
            public double Height { get; }
            public int Count => m_Blocks.Count;
            public bool IsEmpty => m_Blocks.Count == 0;
            public bool StartsWithBox => !IsEmpty && m_Blocks[0].IsBox;
            public bool EndsWithBox => !IsEmpty && m_Blocks[m_Blocks.Count - 1].IsBox;
            public IEnumerable<ContentBlock> PlainBlocks => m_Blocks.Where(b => !b.IsBox);

            // Kutu çerçeveye yazıdan daha yakın durur.
            public double LeftPadding => m_Blocks.Any(b => b.IsBox) ? BoxMargin : TextMargin;
            public double TopPadding => StartsWithBox ? BoxMargin : 1.2;
            public double BottomPadding => EndsWithBox ? BoxMargin : !IsEmpty && m_Blocks[m_Blocks.Count - 1].EndsWithBadges ? 0.85 : 1.25;

            /// <summary>Ortalı dizilişte yan boşluklar dahil genişlik; yazı ve kutunun payları farklıdır.</summary>
            public double PaddedWidth => m_Blocks
                .Select(b => b.IsBox ? m_BoxWidth + 2 * BoxMargin : b.Width + 2 * TextMargin)
                .DefaultIfEmpty(0).Max();

            /// <param name="narrowWhiteBoxes">Beyaz kutular şehir içi levhasının dar harf aralığını kullanır; uzun adlar levhayı genişletmez.</param>
            /// <param name="plainBadges">false ise düz blokların rozetleri çizilmez; okların arasına yerleştirilirler.</param>
            public ContentStack(IEnumerable<SignContentBlock> blocks, ThemeStyle style, ContentMode mode, bool narrowWhiteBoxes = false, bool plainBadges = true)
            {
                m_Style = style;
                m_Mode = mode;
                m_Blocks = blocks.Select(b => new ContentBlock(b, style, mode, narrowWhiteBoxes, b.BoxTheme.HasValue || plainBadges)).Where(b => !b.IsEmpty).ToList();

                m_BoxWidth = m_Blocks.Where(b => b.IsBox).Select(b => b.Width + 2 * BoxInset).DefaultIfEmpty(0).Max();
                if (mode == ContentMode.Centered && m_BoxWidth > 0)
                    m_BoxWidth = Math.Max(m_BoxWidth, MinCenteredBoxWidth);
                Width = Math.Max(m_Blocks.Where(b => !b.IsBox).Select(b => b.Width).DefaultIfEmpty(0).Max(), m_BoxWidth);
                Height = m_Blocks.Select((b, i) => OuterHeight(b) + (i > 0 ? GapAbove(i) : 0)).Sum();
            }

            private static double OuterHeight(ContentBlock block) => block.Height + (block.IsBox ? 2 * BoxInset : 0);

            private double GapAbove(int index) => m_Blocks[index].IsBox || m_Blocks[index - 1].IsBox ? BoxGap : PlainGap;

            /// <param name="width">Ortalı dizilişte levhanın tüm genişliği; diğerlerinde sütunun genişliği.</param>
            /// <param name="extraGap">Bloklar arasına eklenecek pay.</param>
            /// <param name="columnCenters">Düz yazının sütun merkezleri; verilmezse genişlik eşit bölünür.</param>
            public void Draw(SignScene scene, double x, double y, double width, double extraGap = 0, Func<int, double[]> columnCenters = null)
            {
                for (var i = 0; i < m_Blocks.Count; i++)
                {
                    var block = m_Blocks[i];
                    if (i > 0)
                        y += GapAbove(i) + extraGap;

                    if (block.IsBox)
                        DrawBox(scene, block, m_Mode == ContentMode.Centered ? x + (width - m_BoxWidth) / 2 : x, y, m_Mode == ContentMode.Centered ? m_BoxWidth : Width);
                    else
                        block.Draw(scene, x, y, width, m_Style.Ground, m_Style.Foreground, null, columnCenters);
                    y += OuterHeight(block);
                }
            }

            private void DrawBox(SignScene scene, ContentBlock block, double x, double y, double width)
            {
                SignColor ground = block.BoxStyle.Ground, foreground = block.BoxStyle.Foreground;
                // Beyaz levhada beyaz kenar görünmez; ref_sehirici_beyaz'daki gibi kutu kenarsız dolu çizilir.
                var border = m_Style.Ground.Equals(KgmStandard.UrbanGround) ? ground : foreground;
                scene.BorderedRect(x, y, width, OuterHeight(block), KgmStandard.PanelBorder, border, ground);
                block.Draw(scene, x + BoxInset, y + BoxInset, width - 2 * BoxInset, ground, foreground,
                    ground.Equals(KgmStandard.UrbanGround) ? ground : (SignColor?)null, null);
            }
        }

        /// <summary>Tek içerik bloğunun yazı sütunları ve rozet satırı; kutunun kendisi <see cref="ContentStack"/>'tedir.</summary>
        private sealed class ContentBlock
        {
            private readonly bool m_Centered;
            private readonly bool m_BadgesFirst;
            private readonly double m_BadgeSpacing;
            private readonly List<List<TextLine>> m_Columns;
            private readonly List<RoadBadge> m_Badges;
            private readonly int m_RowCount;

            /// <summary>Kutunun teması; düz blokta null.</summary>
            public ThemeStyle BoxStyle { get; }
            public bool IsBox => BoxStyle != null;

            /// <summary>Kutu iç boşluğu hariç ölçüler.</summary>
            public double Width { get; }
            public double Height { get; }
            public bool IsEmpty => Height == 0;
            public bool EndsWithBadges => m_Badges.Count > 0 && !m_BadgesFirst;

            /// <summary>Kutuda daha geniştir; dar kutudaki iki ad tek ad gibi okunmasın.</summary>
            private double ColumnGap => IsBox ? 2.4 : 1.4;

            public int ColumnCount => m_Columns.Count;
            public double ColumnWidth => m_Columns.Select(MaxWidth).DefaultIfEmpty(0).Max() + ColumnGap;

            public ContentBlock(SignContentBlock source, ThemeStyle style, ContentMode mode, bool narrowWhiteBox, bool withBadges)
            {
                m_Centered = mode == ContentMode.Centered;
                m_BadgesFirst = mode == ContentMode.Roadside;
                BoxStyle = source.BoxTheme.HasValue ? KgmStandard.GetTheme(source.BoxTheme.Value) : null;
                m_BadgeSpacing = m_Centered ? 0.75 : IsBox || m_BadgesFirst ? 0.72 : 1.1;

                // Otoyol ve devlet yolu kutusu her zeminde kendi harfleriyle yazılır; öteki kutular levhanın harflerini kullanır.
                // Devlet yolu kutusu dar aralıklı beyaz levhada onun aralığına iner; yoksa levhayı genişletip harfleri küçültürdü.
                var lettering = BoxStyle != null && BoxStyle.OwnsLettering ? BoxStyle : style;
                var spacing = narrowWhiteBox && source.BoxTheme == RoadTheme.UrbanWhite ? BoxStyle.OverheadTracking
                    : source.BoxTheme == RoadTheme.StateRoadBlue ? Math.Min(lettering.OverheadTracking, style.OverheadTracking) : lettering.OverheadTracking;
                var tracking = m_BadgesFirst ? KgmStandard.RoadsideTracking : spacing;
                var columns = m_Centered
                    ? SplitColumns(source.Destinations)
                    : new List<List<string>> { source.Destinations.Select(d => d.Replace(ColumnSeparator, ' ')).ToList() };
                m_Columns = columns.Select(c => c.Select(text => Line(text, lettering, tracking)).ToList()).ToList();
                m_Badges = withBadges
                    ? RoadBadge.Parse(source.RoadCode, m_BadgesFirst ? KgmStandard.RoadsideBadgeText : KgmStandard.BadgeText)
                    : new List<RoadBadge>();

                m_RowCount = m_Columns.Select(c => c.Count).DefaultIfEmpty(0).Max();
                var text = m_Columns.Count == 1 ? MaxWidth(m_Columns[0]) : Math.Max(0, m_Columns.Count * ColumnWidth - ColumnGap);
                Width = Math.Max(text, RoadBadge.RowWidth(m_Badges));
                Height = TextBlockHeight(m_RowCount) + BadgeHeight + (m_RowCount > 0 && m_Badges.Count > 0 ? m_BadgeSpacing : 0);
            }

            /// <summary>Ortalı dizilişte her zaman en yüksek rozete göredir; yoksa O- ve D. rozetli komşu levhaların yazıları kayar.</summary>
            private double BadgeHeight => m_Badges.Count == 0 ? 0
                : m_Centered ? KgmStandard.MotorwayBadgeHeight * KgmStandard.BadgeText
                : RoadBadge.RowHeight(m_Badges);

            public void Draw(SignScene scene, double x, double y, double width, SignColor ground, SignColor foreground,
                SignColor? monochromeGround, Func<int, double[]> columnCenters)
            {
                var badgeTop = m_BadgesFirst ? y : y + Height - BadgeHeight;
                var textTop = m_BadgesFirst && m_Badges.Count > 0 ? y + BadgeHeight + m_BadgeSpacing : y;
                var badgeX = m_Centered ? x + (width - RoadBadge.RowWidth(m_Badges)) / 2 : x;
                RoadBadge.DrawRow(scene, m_Badges, badgeX, badgeTop + BadgeHeight / 2, ground, foreground);

                var centers = m_Centered ? columnCenters?.Invoke(m_Columns.Count) : null;
                for (var c = 0; c < m_Columns.Count; c++)
                {
                    var center = centers != null ? centers[c] : x + (c + 0.5) * width / m_Columns.Count;
                    for (var r = 0; r < m_Columns[c].Count; r++)
                    {
                        var line = m_Columns[c][r];
                        line.Draw(scene, m_Centered ? center - line.Width / 2 : x, textTop + 1 + r * KgmStandard.RowPitch, foreground, monochromeGround);
                    }
                }
            }

            /// <summary>
            /// "|" ile ayrılan hedefler kendi sütununa, ayrılmayanlar en kısa sütuna girer; sütunlar üstten boşluksuz
            /// dolar. Böylece tek kalan hedef sütunların altına ortalanmaz: "A | B", "C | D", "E" 3 + 2 satırdır.
            /// </summary>
            private static List<List<string>> SplitColumns(IEnumerable<string> destinations)
            {
                var rows = destinations.Select(d => d.Split(ColumnSeparator).Select(cell => cell.Trim()).ToArray()).ToList();
                var columns = Enumerable.Range(0, rows.Select(r => r.Length).DefaultIfEmpty(0).Max()).Select(_ => new List<string>()).ToList();
                foreach (var row in rows)
                {
                    if (row.Length == 1)
                    {
                        columns.OrderBy(c => c.Count).First().Add(row[0]);
                        continue;
                    }

                    for (var c = 0; c < row.Length; c++)
                    {
                        if (row[c].Length > 0)
                            columns[c].Add(row[c]);
                    }
                }

                return columns;
            }
        }
    }
}
