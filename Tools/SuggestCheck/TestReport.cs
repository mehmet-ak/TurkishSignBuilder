using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Elle yazılmış yol raporu; ağ kurmadan tek bir durumu, örneğin günlükteki gerçek bir okumayı anlatır.</summary>
    internal sealed class TestReport
    {
        private readonly List<RoadDestination> m_Ahead = new List<RoadDestination>();
        private readonly List<RoadExit> m_Exits = new List<RoadExit>();
        private readonly RoadStep m_Road;
        private int m_NextId = 1000;

        public DecisionKind Decision { get; set; }
        public RoadAheadFlags Flags { get; set; }
        public float Distance { get; set; }

        public TestReport(DecisionKind decision, float distance, string road = null, bool highway = false, int lanes = 1, int opposing = 0, float speed = 0, RoadEdgeFlags flags = RoadEdgeFlags.None)
        {
            Decision = decision;
            Distance = distance;
            m_Road = Step(road, highway, lanes, opposing, speed > 0 ? speed : highway ? 120 : 50, flags);
        }

        private RoadStep Step(string name, bool highway, int lanes, int opposing, float speed, RoadEdgeFlags flags = RoadEdgeFlags.None)
        {
            var id = m_NextId++;
            return new RoadStep(new RoadEdge(id, id, id + 1, 100, new Vec3(0, 0, 1), new Vec3(0, 0, 1))
            {
                RoadName = name, ForwardLanes = lanes, BackwardLanes = opposing, SpeedLimit = speed, Flags = flags | (highway ? RoadEdgeFlags.Highway : 0),
            }, true);
        }

        public TestReport Ahead(params RoadDestination[] destinations)
        {
            m_Ahead.AddRange(destinations);
            return this;
        }

        /// <summary>Kollar, raporda olduğu gibi sağdan sola eklenir.</summary>
        public TestReport Exit(TurnDirection direction, ExitRole role, string road, bool highway, int lanes, params RoadDestination[] destinations)
        {
            var angle = direction switch
            {
                TurnDirection.Right => 90, TurnDirection.SlightRight => 30, TurnDirection.SlightLeft => -30, TurnDirection.Left => -90, TurnDirection.UTurn => 180, _ => 0,
            };
            m_Exits.Add(new RoadExit(Step(road, highway, lanes, highway ? 0 : lanes, highway ? 120 : 50), angle, Distance) { Direction = direction, Role = role, Destinations = destinations });
            return this;
        }

        public RoadAheadReport Build()
        {
            return new RoadAheadReport(m_Road) { Decision = Decision, DecisionDistance = Distance, Flags = Flags, Ahead = m_Ahead, Exits = m_Exits };
        }

        /// <param name="highway">Şehirden otoyolla çıkılıyor.</param>
        public static RoadDestination Outside(string name, float distance, bool detour = false, bool highway = false, SplitSide then = SplitSide.None)
        {
            return new RoadDestination(DestinationKind.OutsideConnection, name, distance, 1, isHighway: highway, nextSplit: then) { IsShortest = !detour };
        }

        public static RoadDestination District(string name, float distance, bool landing = false, bool detour = false, SplitSide then = SplitSide.None) => new RoadDestination(DestinationKind.District, name, distance, 1, isLanding: landing, nextSplit: then) { IsShortest = !detour };

        public static RoadDestination Road(string name, float distance, bool custom = false, bool landing = false, bool detour = false, bool highway = false)
        {
            return new RoadDestination(DestinationKind.NamedRoad, name, distance, 1, isHighway: highway, isCustomName: custom, isLanding: landing) { IsShortest = !detour };
        }

        public static RoadDestination Tunnel(string name, float distance, float length) => new RoadDestination(DestinationKind.Tunnel, name, distance, 1, length);

        public static RoadDestination Bridge(string name, float distance, float length, bool asset = false, bool custom = false)
        {
            return new RoadDestination(DestinationKind.Bridge, name, distance, 1, length, isCustomName: custom, isBridgeAsset: asset);
        }

        /// <summary>Oyundaki kesitler: gidiş yönü şeritleri sağda.</summary>
        public static RoadProfile OneWay(int lanes, bool elevated = false, bool rightBarrier = false, bool leftBarrier = false)
        {
            var road = RoadProfile.CreateDefault(lanes);
            return new RoadProfile(road.LeftEdge, road.RightEdge, road.Lanes, elevated ? new RoadSurface(true, -0.2f, -0.2f, -0.2f) : road.Surface, new RoadSides(leftBarrier, rightBarrier, false));
        }

        /// <summary>Oyundaki parselli cadde: kesit genişliği, iki yönde eşit şerit ve kenarlarda park yeriyle kaldırım.</summary>
        public static RoadProfile Street(int lanes, float width = 16, bool barrier = false)
        {
            return new RoadProfile(-width / 2, width / 2, Enumerable.Range(0, lanes).SelectMany(i => new[] { new RoadLane(1.5f + i * 3, 3, true), new RoadLane(-1.5f - i * 3, 3, false) }),
                new RoadSurface(true, 0, 0, -0.2f), new RoadSides(false, barrier, true));
        }

        public static RoadProfile TwoWay(int lanes, float median = 0, bool elevated = false)
        {
            float inner = median / 2, outer = inner + lanes * 3 + 3;
            return new RoadProfile(-outer, outer, Enumerable.Range(0, lanes).SelectMany(i => new[]
            {
                new RoadLane(inner + (i + 0.5f) * 3, 3, true), new RoadLane(-inner - (i + 0.5f) * 3, 3, false),
            }), new RoadSurface(elevated, 0, 0, -0.2f));
        }
    }
}
