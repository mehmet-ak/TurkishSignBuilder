using System;
using System.Collections.Generic;
using System.Linq;

namespace TurkishSignBuilder.Geometry
{
    /// <summary>Yol kesitindeki tek araç şeridi; Center, yol ekseninden sağa doğru metredir.</summary>
    internal readonly struct RoadLane
    {
        public readonly float Center, Width;

        /// <summary>Kesite bakılan yönde trafik taşır.</summary>
        public readonly bool Forward;

        public RoadLane(float center, float width, bool forward)
        {
            Center = center;
            Width = width;
            Forward = forward;
        }

        public float Left => Center - Width / 2;
        public float Right => Center + Width / 2;
    }

    /// <summary>Yol yüzeyinin, yol ekseni eğrisine göre kotları (metre) ve iki yanının kapalı olup olmadığı.</summary>
    internal readonly struct RoadSurface
    {
        /// <summary>Ölçülmemiş yol; şeritler eğrinin 20 cm altında varsayılır, kaide yüzeyin üstünde asılı kalmaz.</summary>
        public static readonly RoadSurface Unknown = new RoadSurface(false, -0.2f, -0.2f, -0.2f);

        /// <summary>
        /// Ayaklar yolun dışına konamaz: köprü tabliyesi, istinat duvarları arasındaki batık yol veya parselleri tam yol
        /// kenarında başlayan cadde. Kayda yazılır; eski tabelaların kaydındaki değer, düzenlenseler de değişmez.
        /// </summary>
        public readonly bool IsConfined;

        /// <summary>En dıştaki şeritlerin (varsa kaldırımın) ve ortadaki taşıt yolunun kotu.</summary>
        public readonly float Left, Right, Lanes;

        public RoadSurface(bool isConfined, float left, float right, float lanes)
        {
            IsConfined = isConfined;
            Left = left;
            Right = right;
            Lanes = lanes;
        }

        public RoadSurface Mirrored() => new RoadSurface(IsConfined, Right, Left, Lanes);
    }

    /// <summary>Yolun kenarlarında bulunanlar. Yalnızca öneriyi etkiler, kayda yazılmaz.</summary>
    internal readonly struct RoadSides
    {
        /// <summary>Kenarda ses bariyeri var; arkasına konan levha yoldan görünmez.</summary>
        public readonly bool LeftBarrier, RightBarrier;

        /// <summary>Parseller, dolayısıyla binalar tam yol kenarında başlar.</summary>
        public readonly bool IsZoned;

        public RoadSides(bool leftBarrier, bool rightBarrier, bool isZoned)
        {
            LeftBarrier = leftBarrier;
            RightBarrier = rightBarrier;
            IsZoned = isZoned;
        }

        public RoadSides Mirrored() => new RoadSides(RightBarrier, LeftBarrier, IsZoned);
    }

    /// <summary>
    /// Yolun, gidiş yönüne bakan sürücünün gördüğü enine kesiti. X sağa doğrudur ve yol ekseninde 0'dır.
    /// Tabela her zaman Forward şeritlere göre yerleştirilir.
    /// </summary>
    internal sealed class RoadProfile
    {
        private const float DefaultLaneWidth = 3.5f;
        private const float DefaultShoulder = 1.5f;

        /// <summary>Kaldırım ve banket dahil yolun kenarları.</summary>
        public float LeftEdge { get; }
        public float RightEdge { get; }
        public IReadOnlyList<RoadLane> Lanes { get; }
        public RoadSurface Surface { get; }
        public RoadSides Sides { get; }

        public RoadProfile(float leftEdge, float rightEdge, IEnumerable<RoadLane> lanes, RoadSurface? surface = null, RoadSides sides = default)
        {
            Sides = sides;
            Surface = surface ?? RoadSurface.Unknown;
            LeftEdge = leftEdge;
            RightEdge = rightEdge;
            Lanes = lanes.OrderBy(l => l.Center).ToList();
        }

        /// <summary>Boş arazide, yalnızca seçilen şerit sayısından türetilen tek yönlü kesit.</summary>
        public static RoadProfile CreateDefault(int laneCount)
        {
            var half = laneCount * DefaultLaneWidth / 2;
            return new RoadProfile(-half - DefaultShoulder, half + DefaultShoulder,
                Enumerable.Range(0, laneCount).Select(i => new RoadLane(-half + (i + 0.5f) * DefaultLaneWidth, DefaultLaneWidth, true)));
        }

        public IEnumerable<RoadLane> ForwardLanes => Lanes.Where(l => l.Forward);
        public int ForwardLaneCount => ForwardLanes.Count();
        public bool IsTwoWay => Lanes.Any(l => !l.Forward);

        /// <summary>Aynı yolun karşı yönden görünüşü.</summary>
        public RoadProfile Reverse()
        {
            return new RoadProfile(-RightEdge, -LeftEdge, Lanes.Select(l => new RoadLane(-l.Center, l.Width, !l.Forward)), Surface.Mirrored(), Sides.Mirrored());
        }

        /// <summary>Şerit yönleri korunarak sağı soluna çevrilmiş kesit.</summary>
        public RoadProfile Mirrored()
        {
            return new RoadProfile(-RightEdge, -LeftEdge, Lanes.Select(l => new RoadLane(-l.Center, l.Width, l.Forward)), Surface.Mirrored(), Sides.Mirrored());
        }

        public RoadProfile WithSurface(RoadSurface surface) => new RoadProfile(LeftEdge, RightEdge, Lanes, surface, Sides);

        /// <summary>Kesitin verilen noktasındaki yüzeyin eğriye göre kotu.</summary>
        public float GetSurfaceAt(float x)
        {
            if (Lanes.Count == 0 || x < Lanes[0].Left)
                return Surface.Left;
            return x > Lanes[Lanes.Count - 1].Right ? Surface.Right : Surface.Lanes;
        }

        /// <summary>
        /// Verilen noktadaki trafiğin gidiş yönünden bakan kesit; yönü noktaya en yakın şerit belirler.
        /// </summary>
        public RoadProfile FacingTrafficAt(float x, out bool reversed)
        {
            reversed = Lanes.Count > 0 && !Lanes.OrderBy(l => Math.Abs(l.Center - x)).First().Forward;
            return reversed ? Reverse() : this;
        }
    }
}
