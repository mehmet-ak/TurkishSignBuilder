using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Senaryoların yol ağı. Kuzey +Z, doğu +X. Aynı şehir karışık sırayla veya aynalanmış olarak da kurulabilir.</summary>
    internal sealed class TestCity
    {
        private readonly List<RoadNode> m_Nodes = new List<RoadNode>();
        private readonly List<RoadEdge> m_Edges = new List<RoadEdge>();
        private readonly Dictionary<int, (int From, int To)[]> m_Movements = new Dictionary<int, (int From, int To)[]>();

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
            {
                graph.AddNode(new RoadNode(node.Id, Flip(node.Position))
                {
                    IsRoundabout = node.IsRoundabout, IsOutsideConnection = node.IsOutsideConnection, OutsideName = node.OutsideName, IsBoundary = node.IsBoundary,
                });
            }

            foreach (var edge in Order(m_Edges))
            {
                graph.AddEdge(new RoadEdge(edge.Id, edge.Start, edge.End, edge.Length, Flip(edge.StartTangent), Flip(edge.EndTangent))
                {
                    RoadName = edge.RoadName, StructureName = edge.StructureName, ForwardLanes = edge.ForwardLanes, BackwardLanes = edge.BackwardLanes,
                    Flags = edge.Flags, SpeedLimit = edge.SpeedLimit,
                    Districts = mirror ? new DistrictPair(edge.Districts.Right, edge.Districts.Left) : edge.Districts,
                });
            }

            foreach (var movements in m_Movements)
                graph.SetMovements(movements.Key, movements.Value);
            return graph;

            IEnumerable<T> Order<T>(IEnumerable<T> items) => shuffle == null ? items : items.OrderBy(_ => shuffle.Next()).ToList();
        }

        private Vec3 Position(int node) => m_Nodes.Single(n => n.Id == node).Position;

        private static Vec3 Compass(float degrees) => new Vec3((float)Math.Sin(degrees * Math.PI / 180), 0, (float)Math.Cos(degrees * Math.PI / 180));
    }
}
