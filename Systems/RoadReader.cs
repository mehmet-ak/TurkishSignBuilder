using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using TurkishSignBuilder.Geometry;
using Unity.Entities;
using Unity.Mathematics;

namespace TurkishSignBuilder.Systems
{
    /// <summary>İmlecin altındaki yolun, o noktadaki trafiğin gidiş yönünden okunmuş hali.</summary>
    internal readonly struct RoadTarget
    {
        /// <summary>Profile'ın geldiği yol kesiti varlığı.</summary>
        public readonly Entity Composition;
        public readonly RoadProfile Profile;

        /// <summary>Trafik, eğrinin başından sonuna değil tersine akıyor.</summary>
        public readonly bool Reversed;

        /// <summary>Yol ekseninde imlece en yakın nokta.</summary>
        public readonly float3 Position;

        /// <summary>Trafiğin gidiş yönü; yatay ve birim uzunlukta.</summary>
        public readonly float3 Direction;

        public RoadTarget(Entity composition, RoadProfile profile, bool reversed, float3 position, float3 direction)
        {
            Composition = composition;
            Profile = profile;
            Reversed = reversed;
            Position = position;
            Direction = direction;
        }
    }

    internal static class RoadReader
    {
        public static bool TryRead(EntityManager entities, Entity edge, float3 cursor, bool leftHandTraffic, out RoadTarget target)
        {
            target = default;
            if (!entities.HasComponent<Curve>(edge) || !entities.HasComponent<Composition>(edge))
                return false;

            var composition = entities.GetComponentData<Composition>(edge).m_Edge;
            if (!entities.HasComponent<NetCompositionData>(composition) || !entities.HasBuffer<NetCompositionLane>(composition))
                return false;

            var curve = entities.GetComponentData<Curve>(edge).m_Bezier;
            MathUtils.Distance(curve.xz, cursor.xz, out var t);
            var position = MathUtils.Position(curve, t);
            var tangent = MathUtils.Tangent(curve, t).xz;
            if (math.lengthsq(tangent) < 1e-6f)
                tangent = curve.d.xz - curve.a.xz;
            tangent = math.normalizesafe(tangent, new float2(0, 1));

            var offset = math.dot(cursor.xz - position.xz, new float2(tangent.y, -tangent.x));
            var profile = ReadProfile(entities, composition, offset, leftHandTraffic).FacingTrafficAt(offset, out var reversed);
            var direction = reversed ? -tangent : tangent;
            target = new RoadTarget(composition, profile, reversed, position, new float3(direction.x, 0, direction.y));
            return true;
        }

        /// <summary>Eğri yönüne bakan kesit; X, eğrinin sağına doğru metredir.</summary>
        private static RoadProfile ReadProfile(EntityManager entities, Entity composition, float cursorOffset, bool leftHandTraffic)
        {
            var data = entities.GetComponentData<NetCompositionData>(composition);
            var lanes = new List<RoadLane>();
            foreach (var lane in entities.GetBuffer<NetCompositionLane>(composition, isReadOnly: true))
            {
                // Master, yan yana şeritlerin ortak kaydıdır; sayılırsa aynı şeritler iki kez sayılır.
                if ((lane.m_Flags & (LaneFlags.Road | LaneFlags.Master | LaneFlags.BicyclesOnly)) != LaneFlags.Road)
                    continue;

                var center = lane.m_Position.x - data.m_MiddleOffset;
                var width = entities.HasComponent<NetLaneData>(lane.m_Lane) ? entities.GetComponentData<NetLaneData>(lane.m_Lane).m_Width : 3;

                // Tek şeritten iki yöne gidilen yolda yönü imlecin durduğu yarı belirler.
                var forward = (lane.m_Flags & LaneFlags.Twoway) != 0
                    ? cursorOffset >= center != leftHandTraffic
                    : (lane.m_Flags & LaneFlags.Invert) == 0;
                lanes.Add(new RoadLane(center, width, forward));
            }

            return new RoadProfile(-data.m_Width / 2 - data.m_MiddleOffset, data.m_Width / 2 - data.m_MiddleOffset, lanes);
        }
    }
}
