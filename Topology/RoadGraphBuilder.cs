using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace TurkishSignBuilder.Topology
{
    /// <summary>Grafın okunduğu yol ağı; oyunda ECS, testte sentetik şehir.</summary>
    internal interface IRoadNetwork
    {
        RoadNode ReadNode(int id);

        /// <summary>Düğümde başlayan veya biten kenarlar.</summary>
        IEnumerable<int> GetConnectedEdges(int node);

        /// <returns>Araç yolu değilse null.</returns>
        RoadEdge ReadEdge(int id);

        /// <returns>Yasal geçişler; bilinmiyorsa null.</returns>
        IEnumerable<(int From, int To)> ReadMovements(int node);
    }

    /// <summary>
    /// Yol ağının, tabeladan yasal olarak ulaşılabilen sınırlı parçasını okur. Yakın yollar önce okunur; okunmadan bırakılan
    /// düğümler <see cref="RoadNode.IsBoundary"/> olur.
    /// </summary>
    internal static class RoadGraphBuilder
    {
        /// <exception cref="ArgumentException">Başlangıç kenarı araç yolu değil.</exception>
        public static RoadGraph Build(IRoadNetwork network, GraphQuery query)
        {
            var start = network.ReadEdge(query.Edge) ?? throw new ArgumentException($"Edge {query.Edge} is not a road");
            var graph = new RoadGraph();
            AddEdge(start);

            // Analizciyle aynı kuralla ilerlenir; böylece okunan parça, analizcinin gidebileceği her yeri kapsar.
            var expanded = new HashSet<int>();
            var first = new RoadStep(start, query.Forward);
            var reached = new HashSet<RoadStep> { first };
            var queue = new SortedSet<(float End, int Edge, bool Forward)>();
            var unused = new Dictionary<int, RoadEdge>(); // İkinci kademede bakılıp grafa alınmayan kenarlar.
            var frontier = new List<(float End, int Edge, bool Forward)>();
            if (first.IsLegal)
                queue.Add((query.GetRemaining(start), start.Id, first.Forward));

            while (queue.Count > 0)
            {
                var item = queue.Min;
                queue.Remove(item);
                graph.TryGetEdge(item.Edge, out var edge);
                var step = new RoadStep(edge, item.Forward);
                var node = graph.GetNode(step.EndNode);

                // Menzilde başlayan tünel, köprü ve dönel kavşak halkası sonuna kadar okunur; yoksa uzunluk ve kollar eksik çıkar.
                if (node.IsOutsideConnection)
                    continue;
                if (item.End > query.MaxDistance && step.Structure == RoadEdgeFlags.None && !step.Has(RoadEdgeFlags.Roundabout))
                {
                    frontier.Add(item);
                    continue;
                }

                if (!expanded.Contains(node.Id) && !TryExpand(node.Id))
                {
                    frontier.Add(item);
                    break;
                }

                foreach (var next in graph.GetNext(step, uTurns: true).Where(reached.Add))
                    queue.Add((item.End + next.Edge.Length, next.Edge.Id, next.Forward));
            }

            ExtendBackbone(frontier.Concat(queue));
            foreach (var node in graph.Nodes.Where(n => !n.IsOutsideConnection && !expanded.Contains(n.Id)))
                node.IsBoundary = true;
            return graph;

            // Bütçe yetmiyorsa düğüm hiç açılmaz; kollarının yalnızca bir kısmı bilinen kavşak yanlış okunur.
            bool TryExpand(int node)
            {
                var edges = network.GetConnectedEdges(node).Distinct().Where(id => !graph.TryGetEdge(id, out _))
                    .Select(network.ReadEdge).Where(e => e != null).ToList();
                if (graph.Edges.Count + edges.Count > query.MaxEdges)
                    return false;

                edges.ForEach(AddEdge);
                var movements = network.ReadMovements(node);
                if (movements != null)
                    graph.SetMovements(node, movements);
                return expanded.Add(node);
            }

            // Yerel okumanın durduğu yerlerden yalnızca otoyol ve arterlerle devam eder. Buradaki düğümlerin sokakları
            // bilinmediği için IsBoundary kalırlar; yerel analizin sonucu değişmez.
            void ExtendBackbone(IEnumerable<(float End, int Edge, bool Forward)> from)
            {
                if (query.BackboneMaxDistance <= 0)
                    return;

                var watch = Stopwatch.StartNew();
                var read = new HashSet<int>();
                var ends = new SortedSet<(float End, int Edge, bool Forward)>(from.Where(i => ToStep(i).IsBackbone));
                graph.Extension.OpenEnds = ends.Count;

                // Önce her açık uçtan ana hat sonuna kadar izlenir. Ağ dallandıkça bütçe bütün kollara yayılır; bu yapılmazsa
                // düz giden otoyol, şehrin ucuna varmadan kesilir.
                var walked = new HashSet<RoadStep>();
                foreach (var end in ends)
                {
                    var step = ToStep(end);
                    for (var distance = end.End; distance <= query.BackboneMaxDistance && walked.Add(step);)
                    {
                        if (graph.GetNode(step.EndNode).IsOutsideConnection)
                            break;
                        ReadBackbone(step.EndNode, read);
                        var next = GetMainline(graph, step);
                        if (next.Edge == null)
                            break;
                        step = next;
                        distance += step.Edge.Length;
                    }
                }

                // Sonra kalan ağ, yakından uzağa.
                while (ends.Count > 0)
                {
                    var item = ends.Min;
                    ends.Remove(item);
                    if (item.End > query.BackboneMaxDistance)
                        break;
                    var step = ToStep(item);
                    if (graph.GetNode(step.EndNode).IsOutsideConnection)
                        continue;
                    ReadBackbone(step.EndNode, read);
                    if (!graph.Extension.IsTruncated)
                        graph.Extension.Distance = item.End;
                    foreach (var next in graph.GetNext(step, uTurns: false).Where(s => s.IsBackbone && reached.Add(s)))
                        ends.Add((item.End + next.Edge.Length, next.Edge.Id, next.Forward));
                }

                graph.Extension.Milliseconds = watch.Elapsed.TotalMilliseconds;
            }

            RoadStep ToStep((float End, int Edge, bool Forward) item) => new RoadStep(graph.TryGetEdge(item.Edge, out var edge) ? edge : null, item.Forward);

            // Düğümden ayrılan otoyol ve arterleri okur. Yalnızca düğüme gelen katılım rampaları bütçeden yemez.
            void ReadBackbone(int node, HashSet<int> read)
            {
                if (expanded.Contains(node) || !read.Add(node))
                    return;

                var extension = graph.Extension;
                var connected = 0;
                foreach (var id in network.GetConnectedEdges(node).Distinct())
                {
                    if (!graph.TryGetEdge(id, out var edge) && !unused.TryGetValue(id, out edge))
                        unused[id] = edge = network.ReadEdge(id);
                    if (edge == null)
                        continue;
                    connected++;
                    if (graph.TryGetEdge(id, out _) || !((edge.Start == node && new RoadStep(edge, true).IsBackbone) || (edge.End == node && new RoadStep(edge, false).IsBackbone)))
                        continue;

                    var isHighway = (edge.Flags & RoadEdgeFlags.Highway) != 0;
                    if (isHighway ? extension.Highways >= query.HighwayMaxEdges : extension.Arterials >= query.ArterialMaxEdges)
                    {
                        extension.IsTruncated |= isHighway;
                        continue;
                    }

                    extension.Highways += isHighway ? 1 : 0;
                    extension.Arterials += isHighway ? 0 : 1;
                    AddEdge(edge);
                }

                // İki kenarlı düğümde seçilecek yön yoktur; şeritleri okumak en pahalı adımdır.
                var movements = connected > 2 ? network.ReadMovements(node) : null;
                if (movements != null)
                    graph.SetMovements(node, movements);
            }

            void AddEdge(RoadEdge edge)
            {
                foreach (var node in new[] { edge.Start, edge.End }.Where(n => !graph.Contains(n)))
                    graph.AddNode(network.ReadNode(node));
                graph.AddEdge(edge);
            }
        }

        /// <summary>Yolun kendi devamı: aynı ad, sonra aynı sınıf, sonra çok şerit, sonra en düz kol.</summary>
        private static RoadStep GetMainline(RoadGraph graph, RoadStep from)
        {
            return graph.GetNext(from, uTurns: false).Where(s => s.IsBackbone)
                .OrderByDescending(s => !string.IsNullOrEmpty(s.Edge.RoadName) && s.Edge.RoadName == from.Edge.RoadName)
                .ThenByDescending(s => s.Has(RoadEdgeFlags.Highway) == from.Has(RoadEdgeFlags.Highway)).ThenByDescending(s => s.Lanes)
                .ThenBy(s => Math.Abs(TurnAngles.Between(from.ExitHeading, s.EntryHeading))).ThenBy(s => s.Edge.Id).FirstOrDefault();
        }
    }
}
