using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Colossal.Mathematics;
using Game.Areas;
using Game.Common;
using Game.Net;
using Game.Pathfind;
using Game.Prefabs;
using Game.Tools;
using Game.UI;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Topology;
using Unity.Entities;
using Unity.Mathematics;
using CarLane = Game.Net.CarLane;
using Edge = Game.Net.Edge;
using Node = Game.Net.Node;
using SubLane = Game.Net.SubLane;

namespace TurkishSignBuilder.Systems
{
    /// <summary>
    /// Oyunun yol varlıklarını <see cref="RoadGraph"/>'a çevirir. Graf kimlikleri Entity.Index'tir. Her okuma için yenisi
    /// oluşturulur ve yalnızca kullanıcı istediğinde çalışır; hiçbir varlığı değiştirmez.
    /// </summary>
    internal sealed class RoadGraphReader : IRoadNetwork
    {
        /// <summary>Oyunun köprülere verdiği adların kimliği. Böyle bir ad yolun değil yapının adıdır.</summary>
        private const string BridgeNameId = "BRIDGE_NAME";

        /// <summary>
        /// m_SpeedLimit'ten (m/sn) levhada yazan km/sa'e. Oyunda yolların hız değeri görünenin iki katıdır: 240 değerli yola
        /// oyunun "120" yazan levhası konur (SecondaryObjectSystem, TrafficSignObject.m_SpeedLimit).
        /// </summary>
        private const float SpeedLimitToSign = 3.6f / 2;

        private readonly EntityManager m_Entities;
        private readonly NameSystem m_Names;
        private readonly PrefabSystem m_Prefabs;
        private readonly Dictionary<int, Entity> m_ById = new Dictionary<int, Entity>();
        private readonly Dictionary<Entity, GameName> m_NameCache = new Dictionary<Entity, GameName>();

        /// <summary>Hiçbir şeridi izlenemediği için bütün dönüşleri serbest sayılan gelişler.</summary>
        public int UnresolvedArrivals { get; private set; }

        /// <summary>Oyundaki bir ad ve nereden geldiği.</summary>
        private readonly struct GameName
        {
            /// <summary>Yoksa null.</summary>
            public readonly string Text;
            public readonly bool IsCustom;

            /// <summary>Oyunun üretilmiş adının kimliği; yalnızca günlük ve köprü ayrımı için.</summary>
            public readonly string Source;

            public GameName(string text, bool isCustom, string source)
            {
                Text = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
                IsCustom = isCustom;
                Source = source;
            }

            public override string ToString() => $"\"{Text ?? "-"}\" [{(IsCustom ? "custom" : "game")}, {Source}]";
        }

        public RoadGraphReader(EntityManager entities, NameSystem names, PrefabSystem prefabs, Entity start)
        {
            m_Entities = entities;
            m_Names = names;
            m_Prefabs = prefabs;
            m_ById[start.Index] = start;
        }

        /// <summary>Eğri parametresini, kenarın uzunluğundaki orana çevirir; kıvrımlı yolda ikisi farklıdır.</summary>
        public static float ToLengthFraction(Curve curve, float t)
        {
            return curve.m_Length < 0.01f ? 0 : math.saturate(MathUtils.Length(MathUtils.Cut(curve.m_Bezier, new float2(0, t))) / curve.m_Length);
        }

        public static bool IsRoad(EntityManager entities, Entity edge)
        {
            return entities.Exists(edge) && entities.HasComponent<Road>(edge) && entities.HasComponent<Edge>(edge) && entities.HasComponent<Curve>(edge)
                && entities.HasComponent<Composition>(edge) && !entities.HasComponent<Deleted>(edge) && !entities.HasComponent<Temp>(edge);
        }

        /// <summary>Kenarın eğri yönündeki ve tersindeki araç şeritleri.</summary>
        public static (int Forward, int Backward) CountLanes(EntityManager entities, Entity edge)
        {
            int forward = 0, backward = 0;
            var composition = entities.GetComponentData<Composition>(edge).m_Edge;
            if (!entities.HasBuffer<NetCompositionLane>(composition))
                return (0, 0);

            foreach (var lane in entities.GetBuffer<NetCompositionLane>(composition, isReadOnly: true))
            {
                // Master, yan yana şeritlerin ortak kaydıdır; sayılırsa aynı şeritler iki kez sayılır.
                if ((lane.m_Flags & (LaneFlags.Road | LaneFlags.Master | LaneFlags.BicyclesOnly)) != LaneFlags.Road)
                    continue;
                var isTwoway = (lane.m_Flags & LaneFlags.Twoway) != 0;
                var isInverted = (lane.m_Flags & LaneFlags.Invert) != 0;
                forward += isTwoway || !isInverted ? 1 : 0;
                backward += isTwoway || isInverted ? 1 : 0;
            }

            return (forward, backward);
        }

        public RoadNode ReadNode(int id)
        {
            var entity = m_ById[id];
            var node = new RoadNode(id, ToVec3(m_Entities.GetComponentData<Node>(entity).m_Position))
            {
                IsRoundabout = m_Entities.HasComponent<Roundabout>(entity),
                IsOutsideConnection = m_Entities.HasComponent<Game.Net.OutsideConnection>(entity),
            };
            if (node.IsOutsideConnection)
            {
                var name = GetName(FindOutsideObject(entity));
                node.OutsideName = name.Text;
                node.IsCustomName = name.IsCustom;
            }

            return node;
        }

        public IEnumerable<int> GetConnectedEdges(int node)
        {
            var result = new List<int>();
            foreach (var edge in GetEdgesAt(m_ById[node]))
            {
                m_ById[edge.Index] = edge;
                result.Add(edge.Index);
            }

            return result;
        }

        public RoadEdge ReadEdge(int id)
        {
            var entity = m_ById[id];
            if (!IsRoad(m_Entities, entity))
                return null;
            var (forward, backward) = CountLanes(m_Entities, entity);
            if (forward + backward == 0)
                return null;

            var ends = m_Entities.GetComponentData<Edge>(entity);
            m_ById[ends.m_Start.Index] = ends.m_Start;
            m_ById[ends.m_End.Index] = ends.m_End;
            var curve = m_Entities.GetComponentData<Curve>(entity);
            var prefab = m_Entities.GetComponentData<PrefabRef>(entity).m_Prefab;
            var composition = m_Entities.GetComponentData<Composition>(entity).m_Edge;
            var edge = new RoadEdge(id, ends.m_Start.Index, ends.m_End.Index, curve.m_Length,
                ToVec3(MathUtils.StartTangent(curve.m_Bezier)), ToVec3(MathUtils.EndTangent(curve.m_Bezier)))
            {
                ForwardLanes = forward,
                BackwardLanes = backward,
                Districts = ReadDistricts(entity),
            };

            if (m_Entities.HasComponent<RoadData>(prefab))
            {
                var data = m_Entities.GetComponentData<RoadData>(prefab);
                edge.SpeedLimit = data.m_SpeedLimit * SpeedLimitToSign;
                edge.Flags |= (data.m_Flags & Game.Prefabs.RoadFlags.UseHighwayRules) != 0 ? RoadEdgeFlags.Highway : 0;
            }

            var section = m_Entities.GetComponentData<NetCompositionData>(composition);
            if ((section.m_Flags.m_General & CompositionFlags.General.Tunnel) != 0)
                edge.Flags |= RoadEdgeFlags.Tunnel;
            else if (m_Entities.HasComponent<BridgeData>(prefab))
                edge.Flags |= RoadEdgeFlags.Bridge | RoadEdgeFlags.BridgeAsset; // Yalnızca Game.Prefabs.Bridge taşıyan yollarda bulunur.
            else if ((section.m_Flags.m_General & CompositionFlags.General.Elevated) != 0)
                edge.Flags |= RoadEdgeFlags.Bridge;
            if (forward > 0 && backward > 0 && (section.m_State & CompositionState.SeparatedCarriageways) != 0)
                edge.Flags |= RoadEdgeFlags.Divided;

            var name = GetRoadName(entity);
            edge.IsCustomName = name.IsCustom;
            if ((edge.Flags & RoadEdgeFlags.Bridge) != 0 && name.Source.EndsWith(BridgeNameId, StringComparison.Ordinal))
                edge.StructureName = name.Text;
            else
                edge.RoadName = name.Text;
            if ((edge.Flags & RoadEdgeFlags.Tunnel) != 0)
                ReadTunnelName(entity, edge, name);
            return edge;
        }

        private void ReadTunnelName(Entity entity, RoadEdge edge, GameName road)
        {
            var isSegmentNamed = m_Names.TryGetCustomName(entity, out var segmentName);
            edge.StructureName = TunnelName.Find(isSegmentNamed ? segmentName : null, road.IsCustom ? road.Text : null, road.IsCustom && IsTunnelOnly(entity));
            edge.IsCustomName |= edge.StructureName != null && isSegmentNamed;
        }

        /// <summary>Parçanın ait olduğu adlı yolun bütün parçaları tünel.</summary>
        private bool IsTunnelOnly(Entity edge)
        {
            var road = m_Entities.GetComponentData<Aggregated>(edge).m_Aggregate;
            if (!m_Entities.HasBuffer<AggregateElement>(road))
                return false;
            foreach (var element in m_Entities.GetBuffer<AggregateElement>(road, isReadOnly: true))
            {
                if (!m_Entities.HasComponent<Composition>(element.m_Edge))
                    return false;
                var section = m_Entities.GetComponentData<Composition>(element.m_Edge).m_Edge;
                if (!m_Entities.HasComponent<NetCompositionData>(section) || (m_Entities.GetComponentData<NetCompositionData>(section).m_Flags.m_General & CompositionFlags.General.Tunnel) == 0)
                    return false;
            }

            return true;
        }

        /// <summary>Yol ekseninde, eğrinin yönünde yaklaşık 5 metrede bir noktalar.</summary>
        public IReadOnlyList<Vec3> SampleAxis(int id)
        {
            const float step = 5;
            const int maxSteps = 200;

            var curve = m_Entities.GetComponentData<Curve>(m_ById[id]);
            var steps = math.clamp((int)math.ceil(curve.m_Length / step), 1, maxSteps);
            return Enumerable.Range(0, steps + 1).Select(i => ToVec3(MathUtils.Position(curve.m_Bezier, (float)i / steps))).ToList();
        }

        /// <summary>
        /// Yasal geçişleri oyunun yol bulucusu gibi şerit uçlarını izleyerek çıkarır. Dönel kavşak düğümünde halka şeritleri
        /// birbirine ortalarından bağlandığı için izlenmez; orada bütün kollar serbesttir.
        /// </summary>
        public IEnumerable<(int From, int To)> ReadMovements(int id)
        {
            var node = m_ById[id];
            if (m_Entities.HasComponent<Roundabout>(node))
                return null;

            var junction = new JunctionLanes<PathNode>();
            foreach (var edge in GetEdgesAt(node).Where(e => IsRoad(m_Entities, e)))
            {
                var ends = m_Entities.GetComponentData<Edge>(edge);
                foreach (var (entity, car, lane) in GetCarLanes(edge))
                {
                    if (!m_Entities.HasComponent<EdgeLane>(entity))
                        continue;

                    // Şeritler gidiş yönünde uzanır: x ucunda kenara girilir, y ucunda kenardan çıkılır.
                    var delta = m_Entities.GetComponentData<EdgeLane>(entity).m_EdgeDelta;
                    var isTwoway = (car.m_Flags & CarLaneFlags.Twoway) != 0;
                    bool Touches(float end) => (end == 0 && ends.m_Start == node) || (end == 1 && ends.m_End == node);
                    if (Touches(delta.x))
                        Connect(lane.m_StartNode, departs: true, isTwoway, edge.Index);
                    if (Touches(delta.y))
                        Connect(lane.m_EndNode, departs: false, isTwoway, edge.Index);
                }
            }

            foreach (var (_, car, lane) in GetCarLanes(node))
            {
                bool isForbidden = (car.m_Flags & CarLaneFlags.Forbidden) != 0, isUnsafe = (car.m_Flags & CarLaneFlags.Unsafe) != 0;
                PathNode from = lane.m_StartNode.StripCurvePos(), to = lane.m_EndNode.StripCurvePos();
                junction.AddLane(from, to, isForbidden, isUnsafe);
                if ((car.m_Flags & CarLaneFlags.Twoway) != 0)
                    junction.AddLane(to, from, isForbidden, isUnsafe);
            }

            var movements = junction.Resolve();
            UnresolvedArrivals += junction.UnresolvedCount;
            return movements;

            void Connect(PathNode point, bool departs, bool isTwoway, int edge)
            {
                point = point.StripCurvePos();
                if (departs || isTwoway)
                    junction.AddDeparture(point, edge);
                if (!departs || isTwoway)
                    junction.AddArrival(point, edge);
            }
        }

        /// <summary>Listede, düğüme ortasından bağlanan kenarlar da vardır; yalnızca burada başlayan veya bitenler alınır.</summary>
        private List<Entity> GetEdgesAt(Entity node)
        {
            var result = new List<Entity>();
            if (!m_Entities.HasBuffer<ConnectedEdge>(node))
                return result;
            foreach (var connected in m_Entities.GetBuffer<ConnectedEdge>(node, isReadOnly: true))
            {
                if (!m_Entities.HasComponent<Edge>(connected.m_Edge))
                    continue;
                var ends = m_Entities.GetComponentData<Edge>(connected.m_Edge);
                if (ends.m_Start == node || ends.m_End == node)
                    result.Add(connected.m_Edge);
            }

            return result;
        }

        /// <summary>Motorlu taşıtların şeritleri; bisiklet şeritleri kendi dönüşlerine sahiptir.</summary>
        private List<(Entity Entity, CarLane Car, Lane Lane)> GetCarLanes(Entity owner)
        {
            var result = new List<(Entity Entity, CarLane Car, Lane Lane)>();
            if (!m_Entities.HasBuffer<SubLane>(owner))
                return result;
            foreach (var lane in m_Entities.GetBuffer<SubLane>(owner, isReadOnly: true))
            {
                if ((lane.m_PathMethods & PathMethod.Road) != 0 && m_Entities.HasComponent<CarLane>(lane.m_SubLane) && m_Entities.HasComponent<Lane>(lane.m_SubLane))
                    result.Add((lane.m_SubLane, m_Entities.GetComponentData<CarLane>(lane.m_SubLane), m_Entities.GetComponentData<Lane>(lane.m_SubLane)));
            }

            return result;
        }

        private DistrictPair ReadDistricts(Entity edge)
        {
            if (!m_Entities.HasComponent<BorderDistrict>(edge))
                return default;
            var districts = m_Entities.GetComponentData<BorderDistrict>(edge);
            return new DistrictPair(GetName(districts.m_Left).Text, GetName(districts.m_Right).Text);
        }

        private Entity FindOutsideObject(Entity node)
        {
            if (!m_Entities.HasBuffer<Game.Objects.SubObject>(node))
                return Entity.Null;
            foreach (var child in m_Entities.GetBuffer<Game.Objects.SubObject>(node, isReadOnly: true))
            {
                if (m_Entities.HasComponent<Game.Objects.OutsideConnection>(child.m_SubObject))
                    return child.m_SubObject;
            }

            return Entity.Null;
        }

        private GameName GetRoadName(Entity edge)
        {
            return GetName(m_Entities.HasComponent<Aggregated>(edge) ? m_Entities.GetComponentData<Aggregated>(edge).m_Aggregate : Entity.Null);
        }

        private GameName GetName(Entity entity)
        {
            if (entity == Entity.Null || !m_Entities.Exists(entity))
                return new GameName(null, false, "none");
            if (m_NameCache.TryGetValue(entity, out var name))
                return name;

            var isCustom = m_Names.TryGetCustomName(entity, out _);
            return m_NameCache[entity] = new GameName(m_Names.GetRenderedLabelName(entity), isCustom, GetNameSource(entity));
        }

        private string GetNameSource(Entity entity)
        {
            if (!m_Entities.HasComponent<PrefabRef>(entity) || !m_Prefabs.TryGetPrefab<PrefabBase>(m_Entities.GetComponentData<PrefabRef>(entity).m_Prefab, out var prefab))
                return "no prefab";
            return prefab.TryGet<Game.Prefabs.Localization>(out var localization) ? localization.m_LocalizationID ?? prefab.name : prefab.name;
        }

        /// <summary>Bir okumanın günlüğe tek kayıt olarak yazılan özeti.</summary>
        public string Describe(RoadGraph graph, RoadAheadReport report, double readMs, double analysisMs)
        {
            const int maxNames = 30;

            var edges = graph.Edges.ToList();
            var text = new StringBuilder();
            void Line(FormattableString line) => text.AppendLine().Append("  ").Append(line.ToString(CultureInfo.InvariantCulture));

            text.Append(FormattableString.Invariant($"{Mod.LogPrefix} Road topology: {graph.Nodes.Count} nodes ({graph.Nodes.Count(n => n.IsBoundary)} unread), {edges.Count} edges, read in {readMs:0.0} ms, analysed in {analysisMs:0.0} ms"));
            Line($"unresolved arrivals={UnresolvedArrivals}, visited edges={report.VisitedEdges}, junction nodes={graph.Nodes.Count(n => n.IsRoundabout)} roundabouts");
            var extension = graph.Extension;
            Line($"highway extension: {extension.OpenEnds} open ends, {extension.Highways} highway and {extension.Arterials} arterial edges read in {extension.Milliseconds:0.0} ms, whole network up to {extension.Distance:0} m{(extension.IsTruncated ? " (budget full)" : "")}, {report.VisitedBackbone} visited, {graph.OutsideNodes.Count} outside connections");
            Line($"road {report.Road}: {DescribeEdge(report.Road.Edge)}, lanes={report.Road.Lanes}+{report.Road.OpposingLanes}");
            Line($"districts: left=\"{report.Road.Districts.Left ?? "-"}\", right=\"{report.Road.Districts.Right ?? "-"}\"");
            Line($"decision: {report.Decision} in {report.DecisionDistance:0} m, node={report.DecisionNode?.ToString() ?? "-"}, flags={report.Flags}");
            foreach (var destination in report.Ahead)
                Line($"ahead: {DescribeDestination(destination)}");
            foreach (var exit in report.Exits)
            {
                Line($"exit {exit.Direction} ({exit.Angle:0} deg, {exit.Role}{(exit.IsTruncated ? ", truncated" : "")}) in {exit.Distance:0} m, road {exit.Step}: {DescribeEdge(exit.Step.Edge)}, lanes={exit.Lanes}+{exit.Step.OpposingLanes}");
                foreach (var destination in exit.Destinations)
                    Line($"  -> {DescribeDestination(destination)}");
            }

            foreach (var node in graph.Nodes.Where(n => n.IsOutsideConnection).OrderBy(n => n.Id))
                Line($"outside connection {node.Id}: {GetName(FindOutsideObject(m_ById[node.Id]))}");
            var names = edges.GroupBy(e => GetRoadName(m_ById[e.Id]).ToString()).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();
            foreach (var group in names.Take(maxNames))
            {
                var kinds = group.Select(e => $"{(((e.Flags & RoadEdgeFlags.Highway) != 0) ? "highway" : "street")}{(e.ForwardLanes == 0 || e.BackwardLanes == 0 ? " one-way" : "")}").Distinct();
                Line($"name {group.Key}: {group.Count()} edges, {string.Join("/", kinds)}");
            }

            if (names.Count > maxNames)
                Line($"... and {names.Count - maxNames} more names");
            return text.ToString();
        }

        private string DescribeEdge(RoadEdge edge)
        {
            var entity = m_ById[edge.Id];
            var owner = m_Entities.HasComponent<Owner>(entity) ? ", owned by a building or asset" : "";
            return FormattableString.Invariant($"name={GetRoadName(entity)}, prefab=\"{m_Prefabs.GetPrefabName(m_Entities.GetComponentData<PrefabRef>(entity).m_Prefab)}\", {edge.SpeedLimit:0} km/h, {edge.Length:0} m, {edge.Flags}{owner}");
        }

        private static string DescribeDestination(RoadDestination destination) => $"{destination} [{(destination.IsCustomName ? "custom" : "game")}]";

        private static Vec3 ToVec3(float3 v) => new Vec3(v.x, v.y, v.z);
    }
}
