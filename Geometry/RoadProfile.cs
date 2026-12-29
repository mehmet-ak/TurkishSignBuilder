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

        public RoadProfile(float leftEdge, float rightEdge, IEnumerable<RoadLane> lanes)
        {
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
            return new RoadProfile(-RightEdge, -LeftEdge, Lanes.Select(l => new RoadLane(-l.Center, l.Width, !l.Forward)));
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
