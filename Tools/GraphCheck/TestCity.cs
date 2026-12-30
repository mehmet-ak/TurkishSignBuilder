using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Senaryoların yol ağı. Kuzey +Z, doğu +X. Aynı şehir karışık sırayla veya aynalanmış olarak da kurulabilir.</summary>
    internal sealed class TestCity : IRoadNetwork
    {
        private readonly List<RoadNode> m_Nodes = new List<RoadNode>();
        private readonly List<RoadEdge> m_Edges = new List<RoadEdge>();
        private readonly Dictionary<int, (int From, int To)[]> m_Movements = new Dictionary<int, (int From, int To)[]>();

        // Okuyucu testleri binlerce kez sorar; oyundaki gibi doğrudan erişilsin.
        private Dictionary<int, RoadNode> m_NodeIndex;
        private Dictionary<int, RoadEdge> m_EdgeIndex;
        private ILookup<int, int> m_EdgesAt;

        public IReadOnlyList<RoadNode> Nodes => m_Nodes;
        public IReadOnlyList<RoadEdge> Edges => m_Edges;

        public RoadNode Node(int id, float x, float z)
        {
            var node = new RoadNode(id, new Vec3(x, 0, z));
            m_Nodes.Add(node);
            return node;
        }

        public RoadNode Outside(int id, float x, float z, string name)
        {
            var node = Node(id, x, z);
            node.IsOutsideConnection = true;
            node.OutsideName = name;
            return node;
        }

        /// <summary>İki düğümü birleştiren yol. Açılar pusula derecesidir (0 kuzey, 90 doğu); verilmezse yol düzdür.</summary>
        public RoadEdge Road(int id, int start, int end, string name = null, int forward = 1, int backward = 1, RoadEdgeFlags flags = RoadEdgeFlags.None,
            string district = null, float? length = null, float? startAngle = null, float? endAngle = null)
        {
            var chord = Position(end) - Position(start);
            var edge = new RoadEdge(id, start, end, length ?? chord.Length, startAngle.HasValue ? Compass(startAngle.Value) : chord, endAngle.HasValue ? Compass(endAngle.Value) : chord)
            {
                RoadName = name, ForwardLanes = forward, BackwardLanes = backward, Flags = flags, Districts = new DistrictPair(district, district),
            };
            m_Edges.Add(edge);
            return edge;
        }

        /// <summary>Tek yönlü otoyol veya rampa.</summary>
        public RoadEdge Highway(int id, int start, int end, string name = null, int lanes = 2, RoadEdgeFlags flags = RoadEdgeFlags.None, float? length = null,
            float? startAngle = null, float? endAngle = null)
        {
            return Road(id, start, end, name, lanes, 0, flags | RoadEdgeFlags.Highway, length: length, startAngle: startAngle, endAngle: endAngle);
        }

        public void Allow(int node, params (int From, int To)[] movements) => m_Movements[node] = movements;

        /// <param name="shuffle">Düğüm ve kenarların eklenme sırasını karıştırır.</param>
        /// <param name="mirror">Doğuyla batıyı değiştirir.</param>
        public RoadGraph Build(Random shuffle = null, bool mirror = false)
        {
            Vec3 Flip(Vec3 v) => mirror ? new Vec3(-v.X, v.Y, v.Z) : v;
            var graph = new RoadGraph();
            foreach (var node in Order(m_Nodes))
                graph.AddNode(Copy(node, Flip(node.Position)));
            foreach (var edge in Order(m_Edges))
                graph.AddEdge(Copy(edge, Flip(edge.StartTangent), Flip(edge.EndTangent), mirror ? edge.Districts.Mirrored() : edge.Districts));
            foreach (var movements in m_Movements)
                graph.SetMovements(movements.Key, movements.Value);
            return graph;

            IEnumerable<T> Order<T>(IEnumerable<T> items) => shuffle == null ? items : items.OrderBy(_ => shuffle.Next()).ToList();
        }

        RoadNode IRoadNetwork.ReadNode(int id)
        {
            Index();
            return Copy(m_NodeIndex[id], m_NodeIndex[id].Position);
        }

        IEnumerable<int> IRoadNetwork.GetConnectedEdges(int node)
        {
            Index();
            return m_EdgesAt[node];
        }

        private void Index()
        {
            if (m_NodeIndex?.Count == m_Nodes.Count && m_EdgeIndex?.Count == m_Edges.Count)
                return;
            m_NodeIndex = m_Nodes.ToDictionary(n => n.Id);
            m_EdgeIndex = m_Edges.ToDictionary(e => e.Id);
            m_EdgesAt = m_Edges.SelectMany(e => new[] { (Node: e.Start, e.Id), (Node: e.End, e.Id) }).Distinct().ToLookup(e => e.Node, e => e.Id);
        }

        RoadEdge IRoadNetwork.ReadEdge(int id)
        {
            Index();
            return !m_EdgeIndex.TryGetValue(id, out var edge) ? null : Copy(edge, edge.StartTangent, edge.EndTangent, edge.Districts);
        }

        IEnumerable<(int From, int To)> IRoadNetwork.ReadMovements(int node) => m_Movements.TryGetValue(node, out var movements) ? movements : null;

        private static RoadNode Copy(RoadNode node, Vec3 position)
        {
            return new RoadNode(node.Id, position)
            {
                IsRoundabout = node.IsRoundabout, IsOutsideConnection = node.IsOutsideConnection, OutsideName = node.OutsideName,
                IsCustomName = node.IsCustomName, IsBoundary = node.IsBoundary,
            };
        }

        private static RoadEdge Copy(RoadEdge edge, Vec3 startTangent, Vec3 endTangent, DistrictPair districts)
        {
            return new RoadEdge(edge.Id, edge.Start, edge.End, edge.Length, startTangent, endTangent)
            {
                RoadName = edge.RoadName, StructureName = edge.StructureName, IsCustomName = edge.IsCustomName, ForwardLanes = edge.ForwardLanes,
                BackwardLanes = edge.BackwardLanes, Flags = edge.Flags, SpeedLimit = edge.SpeedLimit, Districts = districts,
            };
        }

        private Vec3 Position(int node) => m_Nodes.Single(n => n.Id == node).Position;

        private static Vec3 Compass(float degrees) => new Vec3((float)Math.Sin(degrees * Math.PI / 180), 0, (float)Math.Cos(degrees * Math.PI / 180));
    }
}
