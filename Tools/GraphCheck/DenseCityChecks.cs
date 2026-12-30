using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Tools
{
    /// <summary>30 Aralık oyun testinde yakalanan iki durum: yoğun ağda kesilen ana hat ve ana yola bağlanan ara yol.</summary>
    internal static class DenseCityChecks
    {
        public static void Run()
        {
            Console.WriteLine("21. Main line past an exit into a dense city:");
            MainlineThroughNetwork();
            Console.WriteLine("22. Link road joining a main road:");
            LinkRoad("two-way highway", 120, 2, RoadEdgeFlags.Highway, found: true);
            LinkRoad("divided 50 km/h state road", 50, 2, RoadEdgeFlags.Divided, found: true);
            LinkRoad("60 km/h road with one lane each way", 60, 1, RoadEdgeFlags.None, found: true);
            LinkRoad("40 km/h side street", 40, 2, RoadEdgeFlags.None, found: false);
            DividedCarriageways(120, RoadEdgeFlags.Highway);
            DividedCarriageways(50, RoadEdgeFlags.None);
        }

        /// <summary>Oyundaki sınırlar.</summary>
        private static GraphQuery Query(int edge, float t, int highways = 4096) => new GraphQuery(edge, t, true)
        {
            MaxDistance = 2500, MaxEdges = 1024, BackboneMaxDistance = 15000, HighwayMaxEdges = highways, ArterialMaxEdges = 1024,
        };

        /// <summary>Kimlikleri kendisi veren küçük şehir kurucusu.</summary>
        private sealed class Builder
        {
            public readonly TestCity City = new TestCity();
            private int m_Node, m_Edge;

            public int Node(float x, float z)
            {
                City.Node(++m_Node, x, z);
                return m_Node;
            }

            public int Outside(float x, float z, string name)
            {
                City.Outside(++m_Node, x, z, name);
                return m_Node;
            }

            public RoadEdge Road(int from, int to, string name, float speed, int forward, int backward, RoadEdgeFlags flags = RoadEdgeFlags.None)
            {
                var edge = City.Road(++m_Edge, from, to, name, forward, backward, flags);
                edge.SpeedLimit = speed;
                return edge;
            }

            /// <summary>İki düğüm arasında, düğümleri verilen aralıkla dizilmiş yol. Bütün düğümleri sırayla döndürür.</summary>
            public List<int> Line(int from, int to, float spacing, string name, float speed, int forward, int backward, RoadEdgeFlags flags = RoadEdgeFlags.None)
            {
                Geometry.Vec3 a = City.Nodes[from - 1].Position, b = City.Nodes[to - 1].Position;
                var count = Math.Max(1, (int)Math.Round((b - a).Length / spacing));
                var nodes = new List<int> { from };
                for (var i = 1; i <= count; i++)
                {
                    var at = a + (b - a) * ((float)i / count);
                    var next = i == count ? to : Node(at.X, at.Z);
                    Road(nodes[i - 1], next, name, speed, forward, backward, flags);
                    nodes.Add(next);
                }

                return nodes;
            }

            /// <summary>Sokak ızgarası; her beşinci sokak 50 km/sa'lik iki şeritli caddedir.</summary>
            public int[,] Grid(float x, float z, int size)
            {
                var nodes = new int[size, size];
                for (var i = 0; i < size * size; i++)
                    nodes[i % size, i / size] = Node(x + i % size * 80, z + i / size * 80);
                for (var i = 0; i < size; i++)
                {
                    var isAvenue = i % 5 == 2;
                    for (var j = 0; j + 1 < size; j++)
                    {
                        Road(nodes[j, i], nodes[j + 1, i], "Row " + i, isAvenue ? 50 : 40, isAvenue ? 2 : 1, isAvenue ? 2 : 1);
                        Road(nodes[i, j], nodes[i, j + 1], "Column " + i, isAvenue ? 50 : 40, isAvenue ? 2 : 1, isAvenue ? 2 : 1);
                    }
                }

                return nodes;
            }
        }

        /// <summary>
        /// E5 kuzeye, 6,1 km ötedeki Haddon'a gider. 80 m ötedeki Washington rampası sokak ızgarasına iner; yol boyunca her
        /// 750 m'de bir çevre otoyollarına bağlanan kavşak vardır.
        /// </summary>
        private static TestCity CreateNetwork(out int sign, out int later)
        {
            const RoadEdgeFlags highway = RoadEdgeFlags.Highway;
            var city = new Builder();
            var main = city.Line(city.Node(0, 0), city.Outside(0, 6200, "Haddon"), 112, "E5 (İST)", 120, 3, 0, highway);
            city.City.Edges[0].ForwardLanes = 4;
            sign = 1;
            later = 5;

            var grid = city.Grid(300, -900, 32);
            city.Line(main[1], grid[0, 16], 100, "Washington Highway", 120, 2, 0, highway);
            for (var i = 0; i < 7; i++)
            {
                // Doğu-batı otoyolu: iki yöne 6'şar km, uçlarında dış bağlantı yok; hepsi birbirine de bağlıdır.
                var z = 700 + i * 750;
                foreach (var side in new[] { -1, 1 })
                {
                    var cross = city.Line(city.Node(side * 150, z + 60), city.Node(side * 6000, z + 60), 112, $"Ring {i}{(side > 0 ? "E" : "W")}", 120, 2, 2, highway);
                    city.Road(main[6 + i * 7], cross[0], $"Ramp {i}", 80, 1, 0, highway);
                    var join = city.Line(cross[10], city.Node(side * 1270, z + 700), 112, $"Link {i}{side}", 80, 1, 1, highway);
                    city.Line(join[join.Count - 1], city.Node(side * 5000, z + 700), 112, $"Outer {i}{side}", 120, 2, 2, highway);
                }
            }

            return city.City;
        }

        private static void MainlineThroughNetwork()
        {
            var city = CreateNetwork(out var sign, out var later);
            var query = Query(sign, 32f / 112);
            var graph = RoadGraphBuilder.Build(city, query);
            var report = TopologyAnalyzer.Analyze(graph, query);
            float Haddon(RoadExit exit) => exit.Destinations.Where(d => d.Name == "Haddon").Select(d => d.Distance).DefaultIfEmpty(-1).First();
            string Reading() => $"{report.Decision} @{report.DecisionDistance:0}, straight {Haddon(report.Exits.Last())}, local {graph.Edges.Count - graph.Extension.Highways - graph.Extension.Arterials}, "
                + $"extension {graph.Extension.Highways}+{graph.Extension.Arterials} from {graph.Extension.OpenEnds} ends up to {graph.Extension.Distance:0} m";

            var straight = report.Exits.Last();
            Program.Report("80 m before the exit the main line leads out of the city: " + Reading(), report.Decision == DecisionKind.Diverge && Math.Abs(report.DecisionDistance - 80) < 2
                && report.Exits[0].RoadName == "Washington Highway" && straight.RoadName == "E5 (İST)" && Math.Abs(Haddon(straight) - 6168) < 5, report);
            Program.Report("although the streets fill the whole local budget", graph.Edges.Count - graph.Extension.Highways - graph.Extension.Arterials > 1000, Reading());

            var after = Program.Analyze(city, Query(later, 0));
            Program.Report("400 m later the same connection is 400 m closer", Math.Abs(Haddon(after.Exits.Single(e => e.RoadName == straight.RoadName)) - (Haddon(straight) - 4 * 112.7f + 32.2f)) < 5, after);

            // Eski hata: 512 kenarlık bütçe ağın her yanına yayılıp bitiyordu.
            var small = Query(sign, 32f / 112, highways: 512);
            var smallGraph = RoadGraphBuilder.Build(city, small);
            var cut = TopologyAnalyzer.Analyze(smallGraph, small);
            Program.Report($"even when the highway budget runs out (whole network only up to {smallGraph.Extension.Distance:0} m)", smallGraph.Extension.IsTruncated && smallGraph.Extension.Distance < 6000
                && Math.Abs(Haddon(cut.Exits.Last()) - 6168) < 5, cut);

            var watch = Stopwatch.StartNew();
            const int runs = 20;
            for (var i = 0; i < runs; i++)
                TopologyAnalyzer.Analyze(graph, query);
            var ms = watch.Elapsed.TotalMilliseconds / runs;
            Program.Report($"analysing {graph.Edges.Count} edges takes {ms:0.0} ms, walking the second stage {graph.Extension.Milliseconds:0.0} ms", ms < 20 && graph.Extension.Milliseconds < 60, ms);
        }

        /// <summary>
        /// Kuzeye giden ara yol, doğu-batı ana yoluna T ile bağlanır. Doğuda 7 km, batıda 5 km ötede dış bağlantı vardır; ara yol
        /// yoğun bir mahalleden geçer.
        /// </summary>
        private static void LinkRoad(string title, float speed, int lanes, RoadEdgeFlags flags, bool found)
        {
            var city = new Builder();
            var junction = city.Node(0, 0);
            var link = city.Line(city.Node(0, -240), junction, 80, "Bağlantı Yolu", 40, 1, 1);
            var grid = city.Grid(80, -2700, 31);
            city.Road(link[0], grid[0, 30], "Mahalle Yolu", 40, 1, 1);
            var east = city.Line(junction, city.Outside(7000, 0, "Doğu Kapısı"), 100, "D.100", speed, lanes, lanes, flags);
            var west = city.Line(junction, city.Outside(-5000, 0, "Batı Kapısı"), 100, "D.100", speed, lanes, lanes, flags);
            foreach (var nodes in new[] { east, west })
            {
                // Uzakta ana yoldan ayrılan ara sokaklar.
                for (var i = 30; i < nodes.Count - 1; i += 4)
                {
                    var position = city.City.Nodes[nodes[i] - 1].Position;
                    city.Line(nodes[i], city.Node(position.X, 400), 80, "Ara Sokak " + nodes[i], 40, 1, 1);
                }
            }

            var query = Query(3, 0);
            var graph = RoadGraphBuilder.Build(city.City, query);
            var report = TopologyAnalyzer.Analyze(graph, query);
            string Outside(RoadExit exit) => string.Join(",", exit.Destinations.Where(d => d.Kind == DestinationKind.OutsideConnection).Select(d => $"{d.Name} {d.Distance:0}"));
            Program.Report($"{title}: right and left {(found ? "both lead out of the city" : "are not followed far away")}", report.Exits.Count == 2
                && report.Exits[0].Direction == TurnDirection.Right && report.Exits[1].Direction == TurnDirection.Left
                && Outside(report.Exits[0]) == (found ? "Doğu Kapısı 7080" : "") && Outside(report.Exits[1]) == (found ? "Batı Kapısı 5080" : ""), report);
            Program.Report("no side street is read far away", graph.Edges.Where(e => (e.RoadName ?? "").StartsWith("Ara Sokak")).All(e => Math.Abs(city.City.Nodes[e.Start - 1].Position.X) <= 2600),
                graph.Edges.Count(e => (e.RoadName ?? "").StartsWith("Ara Sokak")));
        }

        /// <summary>Ana yol iki ayrı tek yönlü yoldur: yakın yol doğuya, karşısı batıya akar.</summary>
        private static void DividedCarriageways(float speed, RoadEdgeFlags flags)
        {
            var city = new Builder();
            int near = city.Node(0, 0), far = city.Node(0, 20);
            city.Line(city.Node(0, -240), near, 80, "Bağlantı Yolu", 40, 1, 1);
            city.Road(near, far, "Bağlantı Yolu", 40, 1, 1);
            city.Line(city.Outside(-5000, 0, "Batı Girişi"), near, 100, "D.100 Doğu", speed, 2, 0, flags);
            city.Line(near, city.Outside(7000, 0, "Doğu Kapısı"), 100, "D.100 Doğu", speed, 2, 0, flags);
            city.Line(city.Outside(7000, 20, "Doğu Girişi"), far, 100, "D.100 Batı", speed, 2, 0, flags);
            city.Line(far, city.Outside(-5000, 20, "Batı Kapısı"), 100, "D.100 Batı", speed, 2, 0, flags);
            var report = Program.Analyze(city.City, Query(3, 0));
            string Outside(RoadExit exit) => string.Join(",", exit.Destinations.Where(d => d.Kind == DestinationKind.OutsideConnection).Select(d => $"{d.Name} {d.Distance:0}"));
            Program.Report($"separate {speed} km/h carriageways: right on the near one, left across it, never against the traffic", report.Exits.Count == 2
                && Outside(report.Exits[0]) == "Doğu Kapısı 7080" && Outside(report.Exits[1]) == "Batı Kapısı 5100", report);
        }
    }
}
