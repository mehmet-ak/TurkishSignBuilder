using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Geometry;

namespace TurkishSignBuilder.Topology
{
    /// <summary>
    /// Verilen noktanın önündeki ve arkasındaki yolun ekseni, gidiş yönünde. Sürücünün seçim yaptığı düğümlerde biter: oradan
    /// ötedeki tabela başka bir karar noktasına aittir. Kıvrılan yolda uzaklık kuş uçuşu değil, yol boyuncadır.
    /// </summary>
    internal sealed class RoadTrack
    {
        private readonly List<(Vec3 Position, float Distance)> m_Points = new List<(Vec3 Position, float Distance)>();

        /// <summary>Bir noktanın yol eksenine göre yeri.</summary>
        internal readonly struct Location
        {
            /// <summary>Yol boyunca metre; ilerisi artı.</summary>
            public readonly float Distance;

            /// <summary>Eksene yatay uzaklık ve yükseklik farkı.</summary>
            public readonly float Lateral, Height;

            /// <summary>O noktadaki gidiş yönü; yatay ve birim uzunlukta.</summary>
            public readonly Vec3 Direction;

            public Location(float distance, float lateral, float height, Vec3 direction)
            {
                Distance = distance;
                Lateral = lateral;
                Height = height;
                Direction = direction;
            }
        }

        /// <param name="sampleAxis">Kenarın eksenindeki en az iki nokta, Start'tan End'e.</param>
        /// <param name="range">İki yönde de izlenecek yol (metre).</param>
        public static RoadTrack Trace(IRoadNetwork network, GraphQuery query, Func<int, IReadOnlyList<Vec3>> sampleAxis, float range)
        {
            var edge = network.ReadEdge(query.Edge) ?? throw new ArgumentException($"Edge {query.Edge} is not a road");
            var start = new RoadStep(edge, query.Forward);
            var axis = Sample(start);
            var track = new RoadTrack();
            var at = (query.Forward ? query.T : 1 - query.T) * Enumerable.Range(1, axis.Count - 1).Sum(i => (axis[i] - axis[i - 1]).Length);
            track.m_Points.Add((axis[0], -at));
            track.Append(axis);

            var visited = new HashSet<int> { edge.Id };
            for (var step = start; track.m_Points[track.m_Points.Count - 1].Distance < range;)
            {
                var next = GetNext(network, step);
                if (next.Count != 1 || !visited.Add(next[0].Edge.Id))
                    break;
                step = next[0];
                track.Append(Sample(step));
            }

            for (var step = start; track.m_Points[0].Distance > -range;)
            {
                var previous = GetPrevious(network, step);
                if (previous.Edge == null || !visited.Add(previous.Edge.Id))
                    break;
                step = previous;
                track.Prepend(Sample(step));
            }

            return track;

            IReadOnlyList<Vec3> Sample(RoadStep step) => step.Forward ? sampleAxis(step.Edge.Id) : sampleAxis(step.Edge.Id).Reverse().ToList();
        }

        private void Append(IReadOnlyList<Vec3> axis)
        {
            var distance = m_Points[m_Points.Count - 1].Distance;
            for (var i = 1; i < axis.Count; i++)
                m_Points.Add((axis[i], distance += (axis[i] - axis[i - 1]).Length));
        }

        private void Prepend(IReadOnlyList<Vec3> axis)
        {
            var distance = m_Points[0].Distance;
            for (var i = axis.Count - 2; i >= 0; i--)
                m_Points.Insert(0, (axis[i], distance -= (axis[i + 1] - axis[i]).Length));
        }

        /// <summary>Noktaya en yakın yer. Yolun uçlarının ötesindeki nokta yana uzak görünür; izlenen yolda değildir.</summary>
        public Location Locate(Vec3 point)
        {
            var best = default(Location);
            var bestScore = float.MaxValue;
            for (var i = 1; i < m_Points.Count; i++)
            {
                Vec3 from = m_Points[i - 1].Position, line = m_Points[i].Position - from, toPoint = point - from;
                var squared = line.X * line.X + line.Z * line.Z;
                if (squared < 1e-6f)
                    continue;

                var t = Math.Max(0, Math.Min(1, (line.X * toPoint.X + line.Z * toPoint.Z) / squared));
                var offset = toPoint - line * t;
                var lateral = (float)Math.Sqrt(offset.X * offset.X + offset.Z * offset.Z);
                var score = lateral + Math.Abs(offset.Y);
                if (score >= bestScore)
                    continue;
                bestScore = score;
                best = new Location(m_Points[i - 1].Distance + (m_Points[i].Distance - m_Points[i - 1].Distance) * t, lateral, offset.Y, TurnAngles.Flatten(line));
            }

            return best;
        }

        /// <summary>Kenarın sonundan yasal olarak girilen kenarlar. Dönel kavşak tek kollu olsa da yolun devamı değildir.</summary>
        private static List<RoadStep> GetNext(IRoadNetwork network, RoadStep from)
        {
            var result = new List<RoadStep>();
            var node = network.ReadNode(from.EndNode);
            if (node.IsRoundabout || node.IsOutsideConnection || from.Has(RoadEdgeFlags.Roundabout))
                return result;

            var edges = network.GetConnectedEdges(node.Id).Distinct().Where(id => id != from.Edge.Id).ToList();
            // İki kenarlı düğümde seçilecek yön yoktur; şeritleri okumak en pahalı adımdır.
            var movements = edges.Count > 1 ? network.ReadMovements(node.Id)?.ToList() : null;
            foreach (var id in edges.Where(id => movements == null || movements.Contains((from.Edge.Id, id))))
            {
                var edge = network.ReadEdge(id);
                if (edge != null)
                    result.AddRange(new[] { new RoadStep(edge, true), new RoadStep(edge, false) }.Where(s => s.StartNode == node.Id && s.IsLegal));
            }

            return result;
        }

        /// <summary>Buraya başka seçeneği olmadan gelen kenar; birden çoksa (katılım) en düz geleni. Yoksa boş.</summary>
        private static RoadStep GetPrevious(IRoadNetwork network, RoadStep to)
        {
            return network.GetConnectedEdges(to.StartNode).Distinct().Where(id => id != to.Edge.Id).Select(network.ReadEdge).Where(e => e != null)
                .SelectMany(e => new[] { new RoadStep(e, true), new RoadStep(e, false) }).Where(s => s.EndNode == to.StartNode && s.IsLegal)
                .Where(s =>
                {
                    var next = GetNext(network, s);
                    return next.Count == 1 && next[0].Edge.Id == to.Edge.Id;
                })
                .OrderBy(s => Math.Abs(TurnAngles.Between(s.ExitHeading, to.EntryHeading))).ThenBy(s => s.Edge.Id).FirstOrDefault();
        }
    }
}
