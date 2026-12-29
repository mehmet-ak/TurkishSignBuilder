using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Rendering
{
    /// <summary>SignConfig'i KGM oranlarına göre H birimli sahneye yerleştirir.</summary>
    internal static partial class SignLayout
    {
        /// <summary>Satır içi sütun ayırıcısı: "Çağlayan | Şişli", "Ankara | 450".</summary>
        private const char ColumnSeparator = '|';

        private const double DistanceText = 0.9;
        private const double DistanceBoxHeight = 1.99;
        private const double DistancePadding = 0.55;

        private static readonly Regex s_TrailingKm = new Regex(@"^(?<name>.*\S)\s+(?<km>\d+(?:[.,]\d+)?)(?:\s*km)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex s_UnitSpace = new Regex(@"(?<=\d)(?=\p{L})");

        /// <summary>Tüm plakaların tek görselde birleşmiş hali.</summary>
        public static SignScene Build(SignConfig config) => BuildFace(config).Compose();

        public static SignFace BuildFace(SignConfig config)
        {
            switch (config.Template)
            {
                case SignTemplate.LaneOverhead:
                    return BuildLaneOverhead(config);
                case SignTemplate.ExitDiverge:
                    return BuildExitDiverge(config);
                case SignTemplate.Settlement:
                    return BuildSettlement(config);
                case SignTemplate.StructureInfo:
                    return BuildStructureInfo(config);
                default:
                    return BuildDistanceKm(config);
            }
        }

        private static TextLine Line(string text, ThemeStyle style, double tracking, double size = 1)
        {
            return new TextLine(text, style.Font, size, tracking);
        }

        private static double TextBlockHeight(int rows) => rows == 0 ? 0 : 1 + (rows - 1) * KgmStandard.RowPitch;

        private static double MaxWidth(IEnumerable<TextLine> lines) => lines.Select(l => l.Width).DefaultIfEmpty(0).Max();

        private static void DrawGround(SignScene scene, ThemeStyle style, FrameSpec frame)
        {
            DrawGround(scene, scene.Width, scene.Height, style, frame);
        }

        private static void DrawGround(SignScene scene, double width, double height, ThemeStyle style, FrameSpec frame)
        {
            scene.Rect(0, 0, width, height, style.Ground);
            scene.Frame(width, height, frame, style.Foreground);
        }

        private static TextLine CreateDistance(string distance, ThemeStyle style)
        {
            return Line(s_UnitSpace.Replace(distance.ToLowerInvariant(), " "), style, KgmStandard.PlaqueTracking, DistanceText);
        }

        private static double GetDistanceBoxWidth(TextLine distance) => distance.Width + 2 * DistancePadding + KgmStandard.PanelBorder;

        /// <summary>Çerçevenin alt köşesine yaslanan mesafe kutusu; kutunun iki kenarını çerçevenin kendisi oluşturur.</summary>
        private static void DrawDistanceBox(SignScene scene, TextLine distance, double width, double height, ThemeStyle style, FrameSpec frame, bool leftCorner = false)
        {
            double boxWidth = GetDistanceBoxWidth(distance), overlap = frame.Thickness / 2;
            double bottom = height - frame.Inner, top = bottom - DistanceBoxHeight;
            var left = leftCorner ? frame.Inner : width - frame.Inner - boxWidth;
            scene.Rect(leftCorner ? left - overlap : left, top, boxWidth + overlap, KgmStandard.PanelBorder, style.Foreground);
            scene.Rect(leftCorner ? left + boxWidth - KgmStandard.PanelBorder : left, top, KgmStandard.PanelBorder, DistanceBoxHeight + overlap, style.Foreground);
            distance.Draw(scene, left + DistancePadding + (leftCorner ? 0 : KgmStandard.PanelBorder), (top + bottom + DistanceText) / 2 + 0.03, style.Foreground);
        }

        // Referans: ref_otoyol_portal, ref_devlet_yolu_yon, ref_sehirici_beyaz.
        private static SignFace BuildLaneOverhead(SignConfig config)
        {
            var panels = config.GetLanePanels().Select(p => new LanePanelLayout(p)).ToList();
            var height = panels.Max(p => p.Height);

            // Şerit birimi tüm portalda ortaktır: her levha LaneSpan oranında yer kaplar ve kendi şeritlerini ortalar.
            // Boşluk her levhanın payından eşit düşülür. Tek levhada referansın kendi genişliği kullanılır.
            var single = panels.Count == 1;
            var laneWidth = single ? panels[0].GetStandalonePitch(panels[0].StandaloneWidth) : panels.Max(p => p.GetLaneWidth(KgmStandard.PortalGap));
            var face = new SignFace(panels.Any(p => p.Plaque != null), laneWidth);
            var x = 0.0;
            foreach (var panel in panels)
            {
                var width = single ? panel.StandaloneWidth : panel.LaneSpan * laneWidth - KgmStandard.PortalGap;
                var scene = new SignScene { Width = width, Height = height };
                panel.Draw(scene, width, height, laneWidth);
                face.AddPanel(scene, x);
                if (panel.Plaque != null)
                    face.AddJunctionPlaque(BuildPlaque(panel.Plaque, panel.PlaqueColor), x);
                x += width + KgmStandard.PortalGap;
            }

            return face;
        }

        private static TextLine CreatePlaque(string exitNumber)
        {
            return string.IsNullOrEmpty(exitNumber)
                ? null
                : new TextLine(exitNumber, SignFont.Bold, KgmStandard.PlaqueText, KgmStandard.PlaqueTracking);
        }

        private static SignFace BuildExitDiverge(SignConfig config)
        {
            var style = KgmStandard.GetTheme(config.Theme);
            var scene = new SignScene();

            // Mesafe kutusu yol kenarı ön bilgi levhasına özgüdür; mesafe yoksa portal üstü ayrım levhası çizilir.
            if (string.IsNullOrEmpty(config.ExitDistance))
                BuildOverheadExit(scene, config, style);
            else
                BuildRoadsideExit(scene, config, style);

            var plaque = CreatePlaque(config.ExitNumber);
            var face = new SignFace(plaque != null);
            face.AddPanel(scene, 0);
            if (plaque != null)
                face.AddJunctionPlaque(BuildPlaque(plaque, PlaqueColor.Orange), 0);
            return face;
        }

        private static SignScene BuildPlaque(TextLine text, PlaqueColor color)
        {
            var (ground, foreground) = KgmStandard.GetPlaqueColors(color);
            var scene = new SignScene { Width = text.Width + 2 * KgmStandard.PlaquePadding, Height = KgmStandard.PlaqueHeight };
            scene.Rect(0, 0, scene.Width, scene.Height, ground);
            scene.Frame(scene.Width, scene.Height, KgmStandard.PlaqueFrame, foreground);
            text.Draw(scene, KgmStandard.PlaquePadding, (KgmStandard.PlaqueHeight + KgmStandard.PlaqueText) / 2, foreground);
            return scene;
        }

        /// <summary>Çıkış şablonunun ana içeriği ve alt kutusu, şerit bölmeleriyle aynı bloklardır.</summary>
        private static ContentStack CreateExitContent(SignConfig config, ThemeStyle style, ContentMode mode)
        {
            return new ContentStack(new[]
            {
                new SignContentBlock { RoadCode = config.RoadCode, Destinations = config.Destinations },
                new SignContentBlock { BoxTheme = config.SubBoxTheme, RoadCode = config.SubPanelRoadCode, Destinations = config.SubPanelDestinations },
            }, style, mode);
        }

        // Referans: ref_otoyol_portal, ref_devlet_yolu_yon, ref_sehirici_beyaz (sağ levhalar).
        private static void BuildOverheadExit(SignScene scene, SignConfig config, ThemeStyle style)
        {
            const double minHeight = 4.6, arrowGap = 0.9, arrowRight = 1.13;

            var content = CreateExitContent(config, style, ContentMode.Overhead);
            scene.Width = content.Width + content.LeftPadding + arrowGap + KgmStandard.OverheadExitArrow + arrowRight;
            scene.Height = Math.Max(minHeight, content.Height + content.TopPadding + content.BottomPadding);
            DrawGround(scene, style, KgmStandard.OverheadFrame);

            var free = scene.Height - content.Height - content.TopPadding - content.BottomPadding;
            content.Draw(scene, content.LeftPadding, content.TopPadding + free / 2, content.Width);
            scene.Shape(KgmStandard.ExitArrow, scene.Width - arrowRight - KgmStandard.OverheadExitArrow,
                (scene.Height - KgmStandard.OverheadExitArrow) / 2, KgmStandard.OverheadExitArrow, style.Foreground);
        }

        // Referans: ref_otoyol_cikis_mavi_kutu.
        private static void BuildRoadsideExit(SignScene scene, SignConfig config, ThemeStyle style)
        {
            const double arrowToBox = 0.77, boxShare = 0.62;

            var frame = KgmStandard.RoadsideFrame;
            var content = CreateExitContent(config, style, ContentMode.Roadside);
            var distance = CreateDistance(config.ExitDistance, style);

            scene.Width = Math.Max(content.Width + 2 * content.LeftPadding, GetDistanceBoxWidth(distance) / boxShare + frame.Inner);
            var arrowTop = content.TopPadding + content.Height + (content.EndsWithBox ? 0.44 : 0.8);
            var boxTop = arrowTop + KgmStandard.RoadsideExitArrow + arrowToBox;
            scene.Height = boxTop + DistanceBoxHeight + frame.Inner;
            DrawGround(scene, style, frame);

            content.Draw(scene, content.LeftPadding, content.TopPadding, content.Width);
            scene.Shape(KgmStandard.ExitArrow, (scene.Width - KgmStandard.RoadsideExitArrow) / 2, arrowTop, KgmStandard.RoadsideExitArrow, style.Foreground);

            DrawDistanceBox(scene, distance, scene.Width, scene.Height, style, frame);
        }

        // Referans: ref_mesafe_km_otoyol, ref_mesafe_km_devlet.
        private static SignFace BuildDistanceKm(SignConfig config)
        {
            const double sidePadding = 1.12, verticalPadding = 0.97, rowPitch = 1.645, columnGap = 2, minWidth = 14.2;

            var style = KgmStandard.GetTheme(config.Theme);
            var rows = config.Destinations.Select(SplitDistance)
                .Select(d => (Name: Line(d.Name, style, KgmStandard.DistanceTracking), Km: Line(d.Km, style, KgmStandard.DistanceDigitTracking)))
                .ToList();
            var badges = RoadBadge.Parse(config.RoadCode, KgmStandard.BadgeText);
            var badgeHeight = RoadBadge.RowHeight(badges);
            var textTop = verticalPadding + (badges.Count == 0 ? 0 : badgeHeight + 0.65);
            if (badges.Count > 0 && rows.Count == 0)
                textTop = verticalPadding + badgeHeight;

            var nameWidth = MaxWidth(rows.Select(r => r.Name));
            var kmWidth = MaxWidth(rows.Select(r => r.Km));
            var contentWidth = Math.Max(nameWidth + (kmWidth > 0 ? columnGap + kmWidth : 0), RoadBadge.RowWidth(badges));

            var scene = new SignScene
            {
                Width = Math.Max(minWidth, contentWidth + 2 * sidePadding),
                Height = textTop + (rows.Count == 0 ? 0 : 1 + (rows.Count - 1) * rowPitch) + verticalPadding,
            };
            DrawGround(scene, style, KgmStandard.DistanceFrame);

            RoadBadge.DrawRow(scene, badges, sidePadding, verticalPadding + badgeHeight / 2, style.Ground, style.Foreground);
            for (var i = 0; i < rows.Count; i++)
            {
                var baseline = textTop + 1 + i * rowPitch;
                rows[i].Name.Draw(scene, sidePadding, baseline, style.Foreground);
                rows[i].Km.Draw(scene, scene.Width - sidePadding - rows[i].Km.Width, baseline, style.Foreground);
            }

            var face = new SignFace(false);
            face.AddPanel(scene, 0);
            return face;
        }

        /// <summary>"Ankara 450", "Ankara 450 km" ve "Ankara | 450" biçimlerini ad ve kilometreye ayırır.</summary>
        internal static (string Name, string Km) SplitDistance(string text)
        {
            var separator = text.LastIndexOf(ColumnSeparator);
            if (separator >= 0)
                return (text.Substring(0, separator).Replace(ColumnSeparator, ' ').Trim(), text.Substring(separator + 1).Trim());

            var match = s_TrailingKm.Match(text);
            return match.Success ? (match.Groups["name"].Value, match.Groups["km"].Value) : (text, string.Empty);
        }
    }
}
