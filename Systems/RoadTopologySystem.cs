using System;
using System.Diagnostics;
using Colossal.Mathematics;
using Colossal.Serialization.Entities;
using Game;
using Game.City;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Tools;
using Game.UI;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Geometry.Unity;
using TurkishSignBuilder.Topology;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace TurkishSignBuilder.Systems
{
    /// <summary>
    /// "Yoldan Oku": istenen noktanın önündeki yolu bir kez okur, sonucu ve sahnedeki işaretini tutar. Her karede yalnızca
    /// işaret çizilir; yol ağına yalnızca istek geldiğinde bakılır.
    /// </summary>
    public partial class RoadTopologySystem : GameSystemBase
    {
        private const float MaxDistance = 2500;
        private const int MaxEdges = 1024;

        /// <summary>
        /// Uzak dış bağlantılar için yalnızca otoyol ve arterlerden süren ikinci kademe. Büyük bir şehirde 512 otoyol kenarı
        /// bütün kollara yayılınca 4-5 km'de bitiyordu.
        /// </summary>
        private const float BackboneMaxDistance = 15000;
        private const int HighwayMaxEdges = 4096;
        private const int ArterialMaxEdges = 1024;

        /// <summary>Seçili tabelanın yolu bu kadar yakında aranır (metre).</summary>
        private const float SearchRadius = 60;

        private NameSystem m_NameSystem;
        private PrefabSystem m_PrefabSystem;
        private CityConfigurationSystem m_CityConfigurationSystem;
        private SignRenderSystem m_RenderSystem;
        private EntityQuery m_RoadQuery;

        private RoadPoint? m_Read;
        private readonly RoadMarker m_ReadMarker = new RoadMarker();
        private readonly RoadMarker m_HoverMarker = new RoadMarker();
        private readonly RoadMarker m_PinnedMarker = new RoadMarker();

        /// <summary>Yol üzerinde bir nokta ve gidiş yönü.</summary>
        internal readonly struct RoadPoint
        {
            public readonly Entity Edge;

            /// <summary>Eğri parametresi (0-1).</summary>
            public readonly float T;
            public readonly bool Forward;

            public RoadPoint(Entity edge, float t, bool forward)
            {
                Edge = edge;
                T = t;
                Forward = forward;
            }

            public RoadPoint Reversed() => new RoadPoint(Edge, T, !Forward);
        }

        /// <summary>Bir noktanın önündeki yolun okunmuş ve çözülmüş hali.</summary>
        internal sealed class RoadAnalysis
        {
            public RoadGraphReader Reader;
            public GraphQuery Query;
            public RoadGraph Graph;
            public RoadAheadReport Report;
            public double ReadMs, AnalysisMs;
        }

        /// <summary>Son okuma; yoksa null.</summary>
        internal RoadReading Reading { get; private set; }

        /// <summary>Okuma modunda imlecin altındaki nokta.</summary>
        internal RoadPoint? Hovered { get; set; }

        /// <summary>Akıllı Öneri'nin son tıklanan noktası.</summary>
        internal RoadPoint? Pinned { get; set; }

        /// <summary>Sonucun gösterildiği panel açık; kapalıyken sahnede işaret kalmaz.</summary>
        internal bool IsShown { get; set; }

        protected override void OnCreate()
        {
            base.OnCreate();
            m_NameSystem = World.GetOrCreateSystemManaged<NameSystem>();
            m_PrefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            m_CityConfigurationSystem = World.GetOrCreateSystemManaged<CityConfigurationSystem>();
            m_RenderSystem = World.GetOrCreateSystemManaged<SignRenderSystem>();
            m_RoadQuery = GetEntityQuery(ComponentType.ReadOnly<Road>(), ComponentType.ReadOnly<Edge>(), ComponentType.ReadOnly<Curve>(),
                ComponentType.ReadOnly<Composition>(), ComponentType.Exclude<Temp>(), ComponentType.Exclude<Deleted>());
        }

        /// <summary>Noktanın önündeki yolu okur; başarısızsa önceki sonuç silinir.</summary>
        internal void Read(RoadPoint point)
        {
            Clear();
            try
            {
                var analysis = Analyze(point);
                if (analysis == null)
                    return;

                Reading = new RoadReading(analysis.Report, m_CityConfigurationSystem.leftHandTraffic);
                m_Read = point;
                Mod.log.Info(analysis.Reader.Describe(analysis.Graph, analysis.Report, analysis.ReadMs, analysis.AnalysisMs));
            }
            catch (Exception exception)
            {
                Mod.log.Error(exception, $"{Mod.LogPrefix} Road topology could not be read at edge {point.Edge.Index}");
            }
        }

        /// <summary>Ağı bir kez okuyup çözer; paneldeki sonucu değiştirmez.</summary>
        /// <returns>Yol artık yoksa null.</returns>
        internal RoadAnalysis Analyze(RoadPoint point)
        {
            if (!RoadGraphReader.IsRoad(EntityManager, point.Edge))
            {
                Mod.log.Warn($"{Mod.LogPrefix} Road topology: the road no longer exists");
                return null;
            }

            var watch = Stopwatch.StartNew();
            var reader = new RoadGraphReader(EntityManager, m_NameSystem, m_PrefabSystem, point.Edge);
            var fraction = RoadGraphReader.ToLengthFraction(EntityManager.GetComponentData<Curve>(point.Edge), point.T);
            var query = new GraphQuery(point.Edge.Index, fraction, point.Forward)
            {
                MaxDistance = MaxDistance, MaxEdges = MaxEdges, BackboneMaxDistance = BackboneMaxDistance,
                HighwayMaxEdges = HighwayMaxEdges, ArterialMaxEdges = ArterialMaxEdges,
            };
            var graph = RoadGraphBuilder.Build(reader, query);
            var readMs = watch.Elapsed.TotalMilliseconds;
            watch.Restart();
            var report = TopologyAnalyzer.Analyze(graph, query);
            return new RoadAnalysis { Reader = reader, Query = query, Graph = graph, Report = report, ReadMs = readMs, AnalysisMs = watch.Elapsed.TotalMilliseconds };
        }

        /// <summary>Verilen noktaya en yakın yolu, sürücünün gidiş yönünde okur.</summary>
        /// <param name="heading">Y ekseni etrafında derece.</param>
        internal void ReadNearest(float3 position, float heading)
        {
            if (TryFindRoad(position, heading, out var point))
                Read(point);
            else
                Mod.log.Warn(FormattableString.Invariant($"{Mod.LogPrefix} Road topology: no road within {SearchRadius} m of the sign"));
        }

        internal void Flip()
        {
            if (m_Read.HasValue)
                Read(m_Read.Value.Reversed());
        }

        internal void Clear()
        {
            Reading = null;
            m_Read = null;
        }

        /// <summary>
        /// En yakın yol kazanır; bölünmüş yolda karşı yönün, kavşakta kesen yolun seçilmemesi için trafiği tabelaya uymayan
        /// yollar daha uzak sayılır.
        /// </summary>
        private bool TryFindRoad(float3 position, float heading, out RoadPoint point)
        {
            const float wrongWayPenalty = 25;
            const float crossingPenalty = 15;

            var direction = new float2(math.sin(math.radians(heading)), math.cos(math.radians(heading)));
            var best = float.MaxValue;
            point = default;
            var edges = m_RoadQuery.ToEntityArray(Allocator.Temp);
            var curves = m_RoadQuery.ToComponentDataArray<Curve>(Allocator.Temp);
            for (var i = 0; i < edges.Length; i++)
            {
                var curve = curves[i].m_Bezier;
                var bounds = MathUtils.Bounds(curve);
                if (math.any(position.xz < bounds.min.xz - SearchRadius) || math.any(position.xz > bounds.max.xz + SearchRadius))
                    continue;

                // Üst üste geçen yollarda yükseklik farkı da uzaklıktır.
                var distance = MathUtils.Distance(curve.xz, position.xz, out var t);
                distance += math.abs(MathUtils.Position(curve, t).y - position.y);
                if (distance > SearchRadius || distance >= best)
                    continue;

                var alignment = math.dot(math.normalizesafe(MathUtils.Tangent(curve, t).xz), direction);
                var (forward, backward) = RoadGraphReader.CountLanes(EntityManager, edges[i]);
                if (forward + backward == 0)
                    continue;
                var score = distance + ((alignment >= 0 ? forward : backward) == 0 ? wrongWayPenalty : 0) + (math.abs(alignment) < 0.7f ? crossingPenalty : 0);
                if (score >= best)
                    continue;
                best = score;
                point = new RoadPoint(edges[i], t, alignment >= 0);
            }

            edges.Dispose();
            curves.Dispose();
            return best < float.MaxValue;
        }

        protected override void OnUpdate()
        {
            if (!IsShown || (!m_Read.HasValue && !Hovered.HasValue && !Pinned.HasValue))
                return;

            // İkisi aynı noktadaysa üst üste binmesin; imleçteki önceliklidir.
            var materials = m_RenderSystem.GetMaterials();
            if (Hovered.HasValue)
                DrawMarker(m_HoverMarker, Hovered.Value, materials.RoadHover);
            if (Pinned.HasValue && !Pinned.Equals(Hovered))
                DrawMarker(m_PinnedMarker, Pinned.Value, materials.RoadRead);
            if (m_Read.HasValue && !m_Read.Equals(Hovered) && !m_Read.Equals(Pinned))
                DrawMarker(m_ReadMarker, m_Read.Value, materials.RoadRead);
        }

        /// <summary>Okunan noktada halka, gidiş yönünde ok; yolun kendi yüksekliğinde.</summary>
        private void DrawMarker(RoadMarker marker, RoadPoint point, Material material)
        {
            if (!RoadGraphReader.IsRoad(EntityManager, point.Edge))
                return;
            var curve = EntityManager.GetComponentData<Curve>(point.Edge).m_Bezier;
            marker.Draw((ToVec3(curve.a), ToVec3(curve.b), ToVec3(curve.c), ToVec3(curve.d), point.T, point.Forward), MathUtils.Position(curve, point.T), material, m_RenderSystem.GetMaterials().NoTint);
        }

        private static Vec3 ToVec3(float3 v) => new Vec3(v.x, v.y, v.z);

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            Clear();
            Hovered = null;
            Pinned = null;
        }

        protected override void OnDestroy()
        {
            m_ReadMarker.Destroy();
            m_HoverMarker.Destroy();
            m_PinnedMarker.Destroy();
            base.OnDestroy();
        }
    }
}
