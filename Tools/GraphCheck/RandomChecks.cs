using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Rastgele yol ağlarında, analizciden bağımsız yazılmış basit bir en kısa yol hesabıyla karşılaştırma.</summary>
    internal static class RandomChecks
    {
        public static void Run()
        {
            Console.WriteLine("Random networks:");
            var random = new Random(20261230);
            int cities = 0, exits = 0, targets = 0, far = 0;
            string error = null;
            for (; cities < 1500 && error == null; cities++)
            {
                var city = CreateCity(random);
                var edge = city.Edges[random.Next(city.Edges.Count)];
                var query = new GraphQuery(edge.Id, (float)random.NextDouble(), random.Next(2) == 0) { MaxDistance = 1500, MaxEdges = 100000, MaxTargetsPerKind = 1000 };
                var report = TopologyAnalyzer.Analyze(city.Build(), query);
                error = TopologyAnalyzer.Analyze(city.Build(random), query).ToString() == report.ToString() ? Verify(city, query, report) : "order dependent";
                if (error == null)
                {
                    query.MaxDistance = random.Next(100, 1500);
                    var full = TopologyAnalyzer.Analyze(city.Build(), query);
                    var partial = TopologyAnalyzer.Analyze(RoadGraphBuilder.Build(city, query), query);
                    error = Program.Describe(full) == Program.Describe(partial) ? null : $"reading only {query.MaxDistance} m gives {partial} instead of {full}";

                    // İkinci kademe: tam ve parça okuma aynı sonucu verir, uzak dış bağlantılar dışında hiçbir şey değişmez.
                    query.BackboneMaxDistance = query.MaxDistance + random.Next(2000);
                    query.HighwayMaxEdges = query.ArterialMaxEdges = 100000;
                    var extended = TopologyAnalyzer.Analyze(city.Build(), query);
                    var extendedPartial = TopologyAnalyzer.Analyze(RoadGraphBuilder.Build(city, query), query);
                    if (error == null && Program.Describe(extended) != Program.Describe(extendedPartial))
                        error = $"second stage gives {extendedPartial} instead of {extended}";
                    far += extended.Exits.SelectMany(e => e.Destinations).Concat(extended.Ahead).Count(d => d.Kind == DestinationKind.OutsideConnection && d.Distance > query.MaxDistance);
                    if (error == null && LongRangeChecks.Strip(extended, query.MaxDistance) != full.ToString())
                        error = $"second stage changes the local result to {extended} from {full}";
                }

                if (error != null)
                    error = $"city {cities}: {error}; {report}";
                exits += report.Exits.Count;
                targets += report.Exits.Sum(e => e.Destinations.Count);
            }

            Program.Report($"{cities} random cities, {exits} exits, {targets} targets match a brute-force search", error == null && targets > 1000, error ?? "too few targets");

            Program.Report($"the second stage finds {far} more outside connections and changes nothing else", error == null && far > 50, far);

            var grid = CreateGrid(60);
            var watch = Stopwatch.StartNew();
            const int runs = 200;
            RoadAheadReport last = null;
            for (var i = 0; i < runs; i++)
                last = TopologyAnalyzer.Analyze(grid, new GraphQuery(1 + i * 7, 0.5f, true));
            Program.Report($"dense 60x60 grid stops at the edge budget ({last.VisitedEdges} edges, {watch.Elapsed.TotalMilliseconds / runs:0.00} ms each)",
                last.VisitedEdges <= GraphQuery.DefaultMaxEdges && last.Exits.Count == 3 && last.Exits.All(e => e.IsTruncated), last);
        }

        private static TestCity CreateCity(Random random)
        {
            var city = new TestCity();
            var count = random.Next(3, 14);
            var highwayShare = random.Next(3) == 0 ? 1 : 4; // Kentlerin üçte biri yalnızca otoyoldur.
            for (var i = 0; i < count; i++)
            {
                if (random.Next(6) == 0)
                    city.Outside(i, random.Next(1000), random.Next(1000), "out" + i);
                else
                    city.Node(i, random.Next(1000), random.Next(1000)).IsRoundabout = random.Next(8) == 0;
            }

            for (int i = 0, edges = count + random.Next(count); i < edges; i++)
            {
                int a = random.Next(count), b = random.Next(count), oneWay = random.Next(4);
                var flags = (random.Next(highwayShare) == 0 ? RoadEdgeFlags.Highway : 0) | (random.Next(6) == 0 ? RoadEdgeFlags.Tunnel : 0) | (random.Next(10) == 0 ? RoadEdgeFlags.Roundabout : 0);
                city.Road(i, a, b, random.Next(3) == 0 ? null : "road" + random.Next(6), oneWay == 0 ? 0 : 1, oneWay == 1 ? 0 : 1, flags,
                    random.Next(3) == 0 ? null : "district" + random.Next(4), random.Next(1, 400)).SpeedLimit = random.Next(3, 7) * 10;
            }

            return city;
        }

        private static string Verify(TestCity city, GraphQuery query, RoadAheadReport report)
        {
            if (report.Has(RoadAheadFlags.WrongWay))
                return report.Road.Lanes == 0 ? null : "legal direction reported as wrong way";
            if (report.Exits.Any(e => !e.Step.IsLegal))
                return "illegal exit";

            var isRing = report.Decision == DecisionKind.Roundabout;
            foreach (var exit in report.Exits)
            {
                // Halkada geri dönülmeyen düğümler dışarıdan bilinemez; orada yalnızca yukarıdaki kurallar denetlenir.
                if (isRing && (report.Has(RoadAheadFlags.InsideRoundabout) || !city.Nodes.Single(n => n.Id == report.DecisionNode).IsRoundabout))
                    continue;

                var expected = Reach(city, exit, report.DecisionNode.Value, query.MaxDistance);
                var actual = exit.Destinations.Where(d => d.Kind == DestinationKind.OutsideConnection).ToDictionary(d => d.Name, d => d.Distance);
                if (expected.Count != actual.Count || expected.Any(e => !actual.TryGetValue(e.Key, out var distance) || Math.Abs(distance - e.Value) > 0.05f))
                    return $"exit {exit.Step} expected {string.Join(", ", expected)}";
            }

            return null;
        }

        /// <summary>Bellman-Ford: hiçbir mesafe kısalmayana kadar bütün kenarlar yeniden denenir.</summary>
        private static Dictionary<string, float> Reach(TestCity city, RoadExit exit, int blocked, float maxDistance)
        {
            var steps = city.Edges.SelectMany(e => new[] { (Edge: e, Forward: true), (Edge: e, Forward: false) }).Where(s => (s.Forward ? s.Edge.ForwardLanes : s.Edge.BackwardLanes) > 0).ToList();
            var ends = new Dictionary<(int, bool), float> { [(exit.Step.Edge.Id, exit.Step.Forward)] = exit.Distance + exit.Step.Edge.Length };
            for (var changed = true; changed;)
            {
                changed = false;
                foreach (var from in steps.Where(s => ends.ContainsKey((s.Edge.Id, s.Forward))))
                {
                    var node = from.Forward ? from.Edge.End : from.Edge.Start;
                    var distance = ends[(from.Edge.Id, from.Forward)];
                    if (node == blocked || distance > maxDistance || city.Nodes.Single(n => n.Id == node).IsOutsideConnection)
                        continue;
                    foreach (var to in steps.Where(s => (s.Forward ? s.Edge.Start : s.Edge.End) == node && !(s.Edge == from.Edge && s.Forward != from.Forward)))
                    {
                        var key = (to.Edge.Id, to.Forward);
                        if (ends.TryGetValue(key, out var known) && known <= distance + to.Edge.Length)
                            continue;
                        ends[key] = distance + to.Edge.Length;
                        changed = true;
                    }
                }
            }

            return steps.Where(s => ends.TryGetValue((s.Edge.Id, s.Forward), out var d) && d <= maxDistance).Select(s => (Node: city.Nodes.Single(n => n.Id == (s.Forward ? s.Edge.End : s.Edge.Start)), Distance: ends[(s.Edge.Id, s.Forward)]))
                .Where(e => e.Node.IsOutsideConnection && e.Node.Id != blocked).GroupBy(e => e.Node.OutsideName).ToDictionary(g => g.Key, g => g.Min(e => e.Distance));
        }

        private static RoadGraph CreateGrid(int size)
        {
            var graph = new RoadGraph();
            for (var i = 0; i < size * size; i++)
                graph.AddNode(new RoadNode(i, new Geometry.Vec3(i % size * 80, 0, i / size * 80)));
            var id = 0;
            for (var i = 0; i < size * size; i++)
            {
                foreach (var (dx, dz) in new[] { (1, 0), (0, 1) })
                {
                    if (i % size + dx >= size || i / size + dz >= size)
                        continue;
                    var direction = new Geometry.Vec3(dx, 0, dz);
                    graph.AddEdge(new RoadEdge(id++, i, i + dx + dz * size, 80, direction, direction) { RoadName = dx == 1 ? "row" + i / size : "column" + i % size });
                }
            }

            return graph;
        }
    }
}
