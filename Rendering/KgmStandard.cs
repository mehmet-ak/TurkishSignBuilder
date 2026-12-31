using System;
using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Rendering
{
    /// <summary>
    /// Docs/KGM_Refs içindeki SVG'lerden ölçülen renk, oran ve ok geometrisi. Aksi belirtilmedikçe uzunlukların
    /// birimi, levhadaki hedef yazısının büyük harf yüksekliğidir (H).
    /// </summary>
    internal static class KgmStandard
    {
        public static readonly SignColor Green = SignColor.Parse("#006A50");
        public static readonly SignColor Blue = SignColor.Parse("#00408C");
        public static readonly SignColor Orange = SignColor.Parse("#DD7500");

        /// <summary>
        /// Turistik levha zemini. KGM kitabındaki B-5b örneğinin (#916427) tonudur; beyaz yazıyla kontrast 5,2'den 7,1'e
        /// çıksın diye koyulaştırılmıştır.
        /// </summary>
        public static readonly SignColor Brown = SignColor.Parse("#7A4F1F");

        /// <summary>Meskûn mahal sonu şeridi (B-10).</summary>
        public static readonly SignColor EndStripe = SignColor.Parse("#E32322");

        /// <summary>Beyaz levha zemini. Referans #FFFFFF'tir; 3D PBR aydınlatmada parlamaması için bilerek kırılmıştır.</summary>
        public static readonly SignColor UrbanGround = SignColor.Parse("#F5F5F5");

        // Harf başına ek aralık: referanslardaki kelime genişliklerinin Overpass'ın doğal genişliğinden farkı.
        // Portal levhalarında aralık temaya bağlıdır (ThemeStyle.OverheadTracking).
        public const double RoadsideTracking = 0.08;
        public const double DistanceTracking = 0.27;
        public const double DistanceDigitTracking = 0.45;
        /// <summary>Meskûn mahal, tünel, viyadük ve köprü isim levhaları.</summary>
        public const double NameTracking = 0.4;
        public const double BadgeTracking = 0.33;
        public const double MotorwayBadgeTracking = 0.17;

        public const double RowPitch = 1.56;

        // Rozet ölçüleri; birim, rozet yazısının yüksekliğidir.
        public const double BadgeHeight = 1.606;
        public const double BadgeBorder = 0.088;
        public const double BadgePadding = 0.5;
        public const double MotorwayBadgeHeight = 1.98;
        public const double MotorwayBadgeMargin = 0.108;
        public const double MotorwayBadgeBulge = 0.196;

        /// <summary>Hedef yazısına göre rozet yazısı yüksekliği (portal / yol kenarı levhası).</summary>
        public const double BadgeText = 0.66;
        public const double RoadsideBadgeText = 0.8;
        public const double BadgeGap = 0.45;

        public const double PanelBorder = 0.086;

        // Kavşak numarası levhası (ref_otoyol_portal, "K. 8").
        public const double PlaqueHeight = 2.68;
        public const double PlaqueText = 0.78;
        public const double PlaqueTracking = 0.16;
        public const double PlaquePadding = 1.2;
        public const double PlaqueGap = 0.08;
        public static readonly FrameSpec PlaqueFrame = new FrameSpec(0.17, 0.157, 0.317);

        public static readonly FrameSpec OverheadFrame = new FrameSpec(0.15, 0.196, 0.486);
        public static readonly FrameSpec RoadsideFrame = new FrameSpec(0.17, 0.22, 0.53);
        public static readonly FrameSpec DistanceFrame = new FrameSpec(0.165, 0.157, 0.47);

        /// <summary>İsim levhası altındaki uzunluk panelinin çerçevesi.</summary>
        public static readonly FrameSpec LengthFrame = new FrameSpec(0.17, 0.23, 0.5);

        /// <summary>Portalda yan yana iki levha arasındaki boşluk (ref_otoyol_portal, ref_devlet_yolu_yon).</summary>
        public const double PortalGap = 0.28;

        public const double LaneArrowWidth = 1.96;
        public const double LaneArrowHeight = 1.376;
        public const double OverheadExitArrow = 1.95;
        public const double RoadsideExitArrow = 2.14;

        /// <summary>Şerit oku, ref_otoyol_portal "rect31459-2-6-0".</summary>
        public static readonly VectorPath LaneArrow = SvgPathParser.Parse(
            "m 151.24295,228.70425 v 9.30675 l -11.23519,-3.06916 c -0.0547,-0.0109 -0.11053,-0.0219 -0.174,-0.0219 "
            + "-0.10943,-6.5e-4 -0.22105,0.011 -0.32501,0.0547 -0.20464,0.0657 -0.37645,0.19807 -0.47713,0.32283 "
            + "-0.14117,0.1729 -0.22653,0.39505 -0.22653,0.6369 0,0 0.0109,0.21121 0.0547,0.3086 0.0219,0.0766 "
            + "0.0766,0.17728 0.12694,0.25826 0.0547,0.0875 0.11928,0.14336 0.11928,0.14336 l 15.3211,13.99816 "
            + "15.32077,-13.99838 c 0,0 0.0547,-0.0547 0.10943,-0.12585 0.0438,-0.0657 0.0876,-0.15101 0.1149,-0.2112 "
            + "0.0438,-0.1171 0.0875,-0.29 0.0766,-0.43555 -0.008,-0.0547 -0.011,-0.1149 -0.0219,-0.17181 "
            + "-0.0438,-0.16524 -0.11272,-0.32392 -0.23966,-0.45743 -0.0875,-0.0875 -0.23747,-0.20136 -0.40928,-0.26045 "
            + "-0.19041,-0.0657 -0.406,-0.0766 -0.55154,-0.0328 l -11.20652,3.06391 v -9.30675 z");

        /// <summary>45° çıkış oku, ref_otoyol_cikis_mavi_kutu "rect51758-28-2-1-9".</summary>
        public static readonly VectorPath ExitArrow = SvgPathParser.Parse(
            "m 536.89291,35.831268 c -0.35045,-0.336425 -0.91324,-0.517494 -1.39106,-0.394982 l -22.36719,5.809208 "
            + "c -0.73972,0.257144 -1.09038,0.853818 -1.09948,1.44263 -0.007,0.509121 0.29437,1.043988 0.71173,1.285207 "
            + "l 6.88181,3.978704 0.0138,0.01379 -17.20476,15.756698 6.68047,6.660616 15.69747,-17.289734 "
            + "4.01658,6.910829 c 0.40168,0.616528 1.03358,0.789949 1.60743,0.671952 0.45062,-0.09272 "
            + "0.86574,-0.420492 1.10634,-1.041361 -0.0586,-0.150977 5.75248,-22.406829 5.75248,-22.406829 "
            + "0.10926,-0.483613 -0.0345,-1.040713 -0.40585,-1.396919 z");

        // Yön okları çıkış okunun kendisinin döndürülmüş veya aynalanmış halidir; ölçek, oran ve uç açısı korunur.
        private static readonly double s_ArrowScale = OverheadExitArrow / ExitArrow.GetBounds().Width;
        private static readonly double s_Diagonal = Math.Sqrt(0.5);
        private static readonly Matrix2D s_Mirror = Matrix2D.Scale(-1, 1);
        private static readonly Matrix2D s_ToRight = new Matrix2D(s_Diagonal, s_Diagonal, -s_Diagonal, s_Diagonal, 0, 0);
        private static readonly Matrix2D s_ToUp = new Matrix2D(s_Diagonal, -s_Diagonal, s_Diagonal, s_Diagonal, 0, 0);

        private static readonly SignArrow s_Down = new SignArrow(LaneArrow, Matrix2D.Identity, LaneArrowWidth / LaneArrow.GetBounds().Width);
        private static readonly SignArrow s_ExitRight = new SignArrow(ExitArrow, Matrix2D.Identity, s_ArrowScale);
        private static readonly SignArrow s_ExitLeft = new SignArrow(ExitArrow, s_Mirror, s_ArrowScale);
        private static readonly SignArrow s_Right = new SignArrow(ExitArrow, s_ToRight, s_ArrowScale);
        private static readonly SignArrow s_Left = new SignArrow(ExitArrow, s_Mirror * s_ToRight, s_ArrowScale);
        private static readonly SignArrow s_Up = new SignArrow(ExitArrow, s_ToUp, s_ArrowScale);

        /// <summary>Bölmenin soldan <paramref name="lane"/>. şeridinin üstüne gelen oklar.</summary>
        public static SignArrow[] GetArrows(ArrowType type, int lane, int laneCount)
        {
            switch (type)
            {
                case ArrowType.DownLane:
                    return new[] { s_Down };
                case ArrowType.Straight:
                    return new[] { s_Up };
                case ArrowType.DownAndExitRight:
                    return lane == laneCount - 1 ? new[] { s_Down, s_ExitRight } : new[] { s_Down };
                case ArrowType.ExitRight:
                    return new[] { s_ExitRight };
                case ArrowType.ExitLeft:
                    return new[] { s_ExitLeft };
                case ArrowType.RightTurn:
                    return new[] { s_Right };
                case ArrowType.LeftTurn:
                    return new[] { s_Left };
                default:
                    return new SignArrow[0];
            }
        }

        public static (SignColor Ground, SignColor Foreground) GetPlaqueColors(PlaqueColor color)
        {
            switch (color)
            {
                case PlaqueColor.Green:
                    return (Green, SignColor.White);
                case PlaqueColor.Blue:
                    return (Blue, SignColor.White);
                case PlaqueColor.White:
                    return (UrbanGround, SignColor.Black);
                default:
                    return (Orange, SignColor.Black);
            }
        }

        public static ThemeStyle GetTheme(RoadTheme theme)
        {
            // Referans harf gövdesi otoyolda 0,20H, diğerlerinde 0,155H; Overpass Bold 0,167H, SemiBold 0,149H'dir.
            // Siyah yazı beyaz zeminde optik olarak kalın göründüğü için yalnızca şehir içi SemiBold kullanır. Otoyol yazısı
            // geniş, devlet yolununki dar aralıklıdır.
            switch (theme)
            {
                case RoadTheme.HighwayGreen:
                    return new ThemeStyle(Green, SignColor.White, SignFont.Bold, 0.27, ownsLettering: true);
                case RoadTheme.StateRoadBlue:
                    return new ThemeStyle(Blue, SignColor.White, SignFont.Bold, 0.16, ownsLettering: true);
                case RoadTheme.TouristBrown:
                    return new ThemeStyle(Brown, SignColor.White, SignFont.Bold, 0.27);
                default:
                    return new ThemeStyle(UrbanGround, SignColor.Black, SignFont.SemiBold, 0.06);
            }
        }
    }

    /// <summary>Sol üst köşesi (0, 0) olan, H birimine ölçeklenmiş ok.</summary>
    internal sealed class SignArrow
    {
        private readonly VectorPath m_Path = new VectorPath();

        public double Width { get; }
        public double Height { get; }

        public SignArrow(VectorPath source, Matrix2D orientation, double scale)
        {
            var oriented = new VectorPath();
            oriented.Append(source, Matrix2D.Scale(scale, scale) * orientation);
            var bounds = oriented.GetBounds();
            m_Path.Append(oriented, Matrix2D.Translate(-bounds.MinX, -bounds.MinY));
            Width = bounds.Width;
            Height = bounds.Height;
        }

        public void Draw(SignScene scene, double centerX, double centerY, SignColor color)
        {
            scene.Add(m_Path, Matrix2D.Translate(centerX - Width / 2, centerY - Height / 2), color);
        }
    }

    internal enum SignFont
    {
        Bold,
        SemiBold,
    }

    internal sealed class ThemeStyle
    {
        public SignColor Ground { get; }
        public SignColor Foreground { get; }
        public SignFont Font { get; }
        public double OverheadTracking { get; }

        /// <summary>Otoyol ve devlet yolu yazısı, başka zemindeki kutusunda da kendi kalınlığını ve aralığını korur.</summary>
        public bool OwnsLettering { get; }

        public ThemeStyle(SignColor ground, SignColor foreground, SignFont font, double overheadTracking, bool ownsLettering = false)
        {
            OwnsLettering = ownsLettering;
            Ground = ground;
            Foreground = foreground;
            Font = font;
            OverheadTracking = overheadTracking;
        }
    }

    /// <summary>Levha kenarından çerçeveye boşluk, çizgi kalınlığı ve dış köşe yarıçapı.</summary>
    internal readonly struct FrameSpec
    {
        public readonly double Margin, Thickness, Radius;

        public FrameSpec(double margin, double thickness, double radius)
        {
            Margin = margin;
            Thickness = thickness;
            Radius = radius;
        }

        public double Inner => Margin + Thickness;
    }
}
