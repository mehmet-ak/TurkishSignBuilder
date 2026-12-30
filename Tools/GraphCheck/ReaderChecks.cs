using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Oyundaki okuyucunun ECS'ten bağımsız iki parçası: sınırlı graf toplama ve şeritlerden geçiş izni çıkarma.</summary>
    internal static class ReaderChecks
    {
        public static void Run()
        {
            Boundaries();
            Budget();
            JunctionLanes();
            NamesAndSides();
        }

        private static void Boundaries()
        {
            Console.WriteLine("16. Reading a part of the city:");
            var city = new TestCity();
            for (var i = 0; i <= 10; i++)
                city.Node(i, 0, i * 500);
            for (var i = 0; i < 10; i++)
                city.Highway(i + 1, i, i + 1, "O-4", flags: i >= 3 && i < 8 ? RoadEdgeFlags.Tunnel : RoadEdgeFlags.None);
            city.Node(20, 300, 500);
            city.Road(20, 1, 20, "Yan Sokak", 0, 1); // Otoyola akar; sürücü giremez.

            var query = new GraphQuery(1, 0, true);
            var graph = RoadGraphBuilder.Build(city, query);
            string Boundary() => string.Join(",", graph.Nodes.Where(n => n.IsBoundary).Select(n => n.Id).OrderBy(n => n));
            Program.Report("the tunnel is read to its end beyond the search distance, the rest is not", graph.Edges.Count == 10 && Boundary() == "0,9,20", $"{graph.Edges.Count} edges, boundary {Boundary()}");
            var tunnel = TopologyAnalyzer.Analyze(graph, query).Ahead.Single();
            Program.Report("so its length is exact", tunnel.Distance == 1500 && tunnel.Length == 2500, tunnel);

            query.MaxEdges = 4;
            graph = RoadGraphBuilder.Build(city, query);
            var report = TopologyAnalyzer.Analyze(graph, query);
            Program.Report("the edge budget leaves a boundary, not a dead end", graph.Edges.Count == 4 && report.Has(RoadAheadFlags.DecisionOutOfRange) && !report.Has(RoadAheadFlags.DeadEnd), report);
            var wrongWay = RoadGraphBuilder.Build(city, new GraphQuery(1, 0, false));
            Program.Report("nothing is read against the traffic", wrongWay.Edges.Count == 1, wrongWay.Edges.Count);
        }

        private static void Budget()
        {
            var city = new TestCity();
            const int size = 26;
            for (var i = 0; i < size * size; i++)
                city.Node(i, i % size * 80, i / size * 80);
            var id = 0;
            for (var i = 0; i < size * size; i++)
            {
                if (i % size + 1 < size)
                    city.Road(id++, i, i + 1, "row" + i / size);
                if (i / size + 1 < size)
                    city.Road(id++, i, i + size, "column" + i % size);
            }

            var query = new GraphQuery(id / 2, 0.5f, true) { MaxDistance = 2500, MaxEdges = 1024 };
            var graph = RoadGraphBuilder.Build(city, query);
            var report = TopologyAnalyzer.Analyze(graph, query);
            Program.Report($"a dense grid of {id} roads stops at {graph.Edges.Count} edges", graph.Edges.Count <= 1024 && graph.Edges.Count > 1000 && graph.Nodes.Any(n => n.IsBoundary), graph.Edges.Count);
            Program.Report("the junction in front of the sign is complete", report.Decision == DecisionKind.Junction && report.Exits.Count == 3, report);
        }

        private static void JunctionLanes()
        {
            Console.WriteLine("17. Turn permissions from lanes:");
            // Dört kollu kavşak: 1 güneyden gelir. Nokta adları: a1 = 1'den varış, d2 = 2'ye ayrılış.
            JunctionLanes<string> Junction(params int[] edges)
            {
                var junction = new JunctionLanes<string>();
                foreach (var edge in edges)
                {
                    junction.AddArrival("a" + edge, edge);
                    junction.AddDeparture("d" + edge, edge);
                }

                return junction;
            }

            void Is(string title, JunctionLanes<string> junction, string expected)
            {
                var actual = string.Join(" ", junction.Resolve().Where(m => m.From == 1).OrderBy(m => m.To).Select(m => $"{m.From}>{m.To}"));
                Program.Report(title, actual == expected, actual);
            }

            var cross = Junction(1, 2, 3, 4);
            cross.AddLane("a1", "d2", false, false);
            cross.AddLane("a1", "d3", true, true);
            cross.AddLane("a1", "d4", false, true);
            cross.AddLane("a1", "d1", false, true);
            Is("a forbidden lane is no permission, an unsafe turn is, an unsafe U-turn is not", cross, "1>2 1>4");
            cross.AddLane("a1", "d1", false, false);
            Is("a regular U-turn lane is a way back", cross, "1>1 1>2 1>4");

            var banned = Junction(1, 2);
            banned.AddLane("a1", "d2", true, true);
            Is("a road whose only lane is forbidden stays closed", banned, "");

            // Uçları çakışan geçiş: gelen ve giden şerit aynı noktayı, düğüme ait olanı taşır.
            var skipped = new JunctionLanes<string>();
            skipped.AddArrival("n1", 1);
            skipped.AddDeparture("n1", 2);
            skipped.AddDeparture("d3", 3);
            skipped.AddLane("n1", "d3", false, false);
            Is("a movement without a lane of its own is found by the shared point", skipped, "1>2 1>3");

            var chain = Junction(1, 2, 3);
            chain.AddLane("a1", "m", false, false);
            chain.AddLane("m", "d2", false, false);
            chain.AddLane("m", "m", false, false);
            Is("lanes in a row are followed", chain, "1>2");
            Is("a road without any readable lane stays open", Junction(1, 2, 3), "1>2 1>3");
            Program.Report("a node nobody arrives at has no permissions", new JunctionLanes<string>().Resolve() == null, "not null");
        }

        private static void NamesAndSides()
        {
            Console.WriteLine("18. Custom names and district sides:");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 200);
            city.Outside(3, 0, 600, "Ankara").IsCustomName = true;
            city.Node(4, 200, 200);
            city.Road(1, 1, 2, "Ana Cadde").Districts = new DistrictPair("Batı", "Doğu");
            city.Road(2, 2, 3, "Ana Cadde");
            city.Road(3, 2, 4, "D.100").IsCustomName = true;
            city.Road(4, 1, 4, "Barlow Street");
            var report = Program.Analyze(city, new GraphQuery(1, 0, true));
            Program.Report("names given by the player are marked", report.Exits[0].Destinations.Any(d => d.Name == "D.100" && d.IsCustomName)
                && report.Exits[1].Destinations.Any(d => d.Name == "Ankara" && d.IsCustomName) && report.Exits.SelectMany(e => e.Destinations).All(d => d.Name != "Barlow Street" || !d.IsCustomName), report);
            var opposite = Program.Analyze(city, new GraphQuery(1, 0, false));
            Program.Report("the district on the driver's right changes with the direction", report.Road.Districts.Right == "Doğu" && opposite.Road.Districts.Right == "Batı", opposite.Road.Districts.Right);
        }
    }
}
