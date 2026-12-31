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
        public readonly Entity Edge;

        /// <summary>Position'ın eğri parametresi (0-1).</summary>
        public readonly float T;

        /// <summary>Profile'ın geldiği yol kesiti varlığı.</summary>
        public readonly Entity Composition;
        public readonly RoadProfile Profile;

        /// <summary>Trafik, eğrinin başından sonuna değil tersine akıyor.</summary>
        public readonly bool Reversed;

        /// <summary>Yol ekseninde imlece en yakın nokta.</summary>
        public readonly float3 Position;

        /// <summary>Trafiğin gidiş yönü; yatay ve birim uzunlukta.</summary>
        public readonly float3 Direction;

        /// <summary>Karşı yönde de trafik var.</summary>
        public bool CanFlip => Profile != null && Profile.IsTwoWay;

        /// <summary>Aynı noktanın karşı yönden okunmuş hali.</summary>
        public RoadTarget Flipped() => new RoadTarget(Edge, T, Composition, Profile.Reverse(), !Reversed, Position, -Direction);

        public RoadTarget(Entity edge, float t, Entity composition, RoadProfile profile, bool reversed, float3 position, float3 direction)
        {
            Edge = edge;
            T = t;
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
            var profile = ReadProfile(entities, edge, composition, position, offset, leftHandTraffic).FacingTrafficAt(offset, out var reversed);
            var direction = reversed ? -tangent : tangent;
            target = new RoadTarget(edge, t, composition, profile, reversed, position, new float3(direction.x, 0, direction.y));
            return true;
        }

        /// <summary>Üstü açık, istinat duvarları arasındaki yol; kapalı tünel değildir.</summary>
        public static bool IsSunken(EntityManager entities, Entity edge)
        {
            if (!entities.HasComponent<Composition>(edge))
                return false;
            var composition = entities.GetComponentData<Composition>(edge).m_Edge;
            return entities.HasComponent<NetCompositionData>(composition) && IsSunken(entities.GetComponentData<NetCompositionData>(composition).m_Flags);
        }

        private static bool IsSunken(CompositionFlags flags)
        {
            return ((flags.m_Left | flags.m_Right) & CompositionFlags.Side.Lowered) != 0 && (flags.m_General & CompositionFlags.General.Tunnel) == 0;
        }

        /// <summary>Eğri yönüne bakan kesit; X, eğrinin sağına doğru metredir.</summary>
        private static RoadProfile ReadProfile(EntityManager entities, Entity edge, Entity composition, float3 position, float cursorOffset, bool leftHandTraffic)
        {
            var data = entities.GetComponentData<NetCompositionData>(composition);
            var lanes = new List<RoadLane>();
            (float X, float Y) leftmost = (float.MaxValue, 0), rightmost = (float.MinValue, 0);
            var carriageway = 0f;
            foreach (var lane in entities.GetBuffer<NetCompositionLane>(composition, isReadOnly: true))
            {
                // Yüzey kotları: kenarlarda en dıştaki yürünen veya sürülen şerit, ortada en alçak taşıt şeridi.
                if ((lane.m_Flags & SurfaceLanes) != 0 && (lane.m_Flags & (LaneFlags.Utility | LaneFlags.Underground | LaneFlags.Virtual)) == 0)
                {
                    leftmost = lane.m_Position.x < leftmost.X ? (lane.m_Position.x, lane.m_Position.y) : leftmost;
                    rightmost = lane.m_Position.x > rightmost.X ? (lane.m_Position.x, lane.m_Position.y) : rightmost;
                    if ((lane.m_Flags & LaneFlags.Road) != 0)
                        carriageway = math.min(carriageway, lane.m_Position.y);
                }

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

            // Oyun köprü kesitini, köprülü rampalar dahil tüm segment için bu bayrakla işaretler. Batık yolda ayaklar duvarların
            // içinde durur; dışarıda, yol kenarında yukarıdaki arazi vardır. Parselli caddede ise dışarısı binanındır.
            var isZoned = entities.HasComponent<RoadComposition>(composition) && (entities.GetComponentData<RoadComposition>(composition).m_Flags & Game.Prefabs.RoadFlags.EnableZoning) != 0;
            var confined = isZoned || (data.m_Flags.m_General & CompositionFlags.General.Elevated) != 0 || IsSunken(data.m_Flags);
            float left = data.m_Width / 2 + data.m_MiddleOffset, right = data.m_Width / 2 - data.m_MiddleOffset;
            if (confined && entities.HasComponent<EdgeGeometry>(edge))
            {
                var geometry = entities.GetComponentData<EdgeGeometry>(edge);
                left = LimitToDeck(left, geometry.m_Start.m_Left, geometry.m_End.m_Left, position);
                right = LimitToDeck(right, geometry.m_Start.m_Right, geometry.m_End.m_Right, position);
            }

            return new RoadProfile(-left, right, lanes, new RoadSurface(confined, ClampLevel(leftmost.Y), ClampLevel(rightmost.Y), ClampLevel(carriageway)),
                new RoadSides(HasBarrier(data.m_Flags.m_Left), HasBarrier(data.m_Flags.m_Right), isZoned));
        }

        private static bool HasBarrier(CompositionFlags.Side side) => (side & CompositionFlags.Side.SoundBarrier) != 0;

        private const LaneFlags SurfaceLanes = LaneFlags.Road | LaneFlags.Pedestrian | LaneFlags.Track | LaneFlags.Parking;

        /// <summary>Kaldırım ve bordür farkının ötesindeki değerler yüzey değildir.</summary>
        private static float ClampLevel(float level) => math.clamp(level, -0.5f, 0.5f);

        /// <summary>
        /// Kesitin genişliği tüm segmentte aynıdır; çizilen tabliye kavşağa yaklaşırken daralabilir. Eksenden gerçek kenara
        /// olan uzaklık daha kısaysa o geçerlidir.
        /// </summary>
        private static float LimitToDeck(float nominal, Bezier4x3 start, Bezier4x3 end, float3 position)
        {
            const float tolerance = 0.15f;

            var measured = math.min(MathUtils.Distance(start.xz, position.xz, out _), MathUtils.Distance(end.xz, position.xz, out _));
            if (measured > nominal - tolerance || measured < nominal / 2)
                return nominal;
            return math.floor(measured * 10) / 10; // Desimetre adımları, imleç gezerken mesh'in her karede yenilenmesini önler.
        }
    }
}
