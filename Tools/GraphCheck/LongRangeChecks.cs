using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Yerel aramanın ötesindeki dış bağlantılar (ikinci kademe) ve kilometrelerce süren viyadük.</summary>
    internal static class LongRangeChecks
    {
        private const float Segment = 76; // Oyunun otoyol parçaları bu uzunluktadır.

        public static void Run()
        {
            Console.WriteLine("19. Outside connections beyond the local search:");
            Fork(1000, "the fork is near: each branch has its own outside connection");
            Fork(3200, "the fork is out of range: both are ahead of the sign");
            Limits();
            LongViaduct();
        }

        /// <summary>Oyundaki sınırlar.</summary>
        private static GraphQuery Query(bool extended = true) => new GraphQuery(1, 0, true)
        {
            MaxDistance = 2500, MaxEdges = 1024, BackboneMaxDistance = extended ? 15000 : 0, HighwayMaxEdges = 4096, ArterialMaxEdges = 1024,
        };

        /// <summary>Otoyol önce düz gider, sonra 4 ve 7 km'deki iki dış bağlantıya ayrılır.</summary>
        private static TestCity CreateFork(float forkAt, float near = 4000, float far = 7000)
        {
            var city = new TestCity();
            city.Node(0, 0, 0);
            var fork = Chain(city, 0, 0, 0, forkAt, 1, "O-4", 3);
            var left = Chain(city, fork, 0, forkAt, far - 200, 1000, "O-4", 2);
            city.Outside(9001, 0, far, "Edirne");
            city.Highway(9001, left, 9001, "O-4", 2);
            // Sağ kol önce ayrılır, sonra ana hatta paralel gider.
            city.Node(5000, 100, forkAt + 200);
            city.Highway(5000, fork, 5000, "O-7", 1);
            var right = Chain(city, 5000, 100, forkAt + 200, near - 200, 5001, "O-7", 2);
            city.Outside(9002, 100, near, "Ankara");
            city.Highway(9002, right, 9002, "O-7", 2);

            // Uzaktaki sokaklar: biri otoyoldan ayrılıp yakın bir dış bağlantıya, biri otoyola gider.
            var side = Chain(city, right, 100, near - 200, near - 100, 7000, null, 0);
            city.Outside(9003, 300, near - 200, "Köy Yolu");
            city.Road(9003, side, 9003, "Köy Yolu");
            return city;
        }

        /// <summary>Kuzeye giden parçalar; ilk kenarın ve düğümün kimliği id'dir. Şerit sayısı 0 ise iki yönlü sokaktır.</summary>
        private static int Chain(TestCity city, int from, float x, float start, float end, int id, string name, int lanes)
        {
            for (var z = start; z < end - 1; id++)
            {
                z = Math.Min(z + Segment, end);
                city.Node(id, x, z);
                _ = lanes > 0 ? city.Highway(id, from, id, name, lanes) : city.Road(id, from, id, name);
                from = id;
            }

            return from;
        }

        private static void Fork(float forkAt, string title)
        {
            var city = CreateFork(forkAt);
            var report = Program.Analyze(city, Query());
            var outside = report.Ahead.Concat(report.Exits.SelectMany(e => e.Destinations)).Where(d => d.Kind == DestinationKind.OutsideConnection).ToList();
            float Distance(string name) => outside.Single(d => d.Name == name).Distance;
            Program.Report(title, outside.Count == 2 && Math.Abs(Distance("Edirne") - 7000) < 1 && Distance("Ankara") > 4000 && Distance("Ankara") < 4100
                && (forkAt < 2500
                    ? report.Exits.Count == 2 && report.Exits[0].Destinations[0].Name == "Ankara" && report.Exits[1].Destinations[0].Name == "Edirne"
                    : report.Decision == DecisionKind.None && report.Has(RoadAheadFlags.DecisionOutOfRange) && report.Ahead.Count == 2), report);

            var local = Program.Analyze(city, Query(extended: false));
            Program.Report("without the second stage neither is found, everything else is the same", Strip(report) == local.ToString() && report.VisitedEdges == local.VisitedEdges, local);

            var graph = RoadGraphBuilder.Build(city, Query());
            Program.Report($"only highways are read far away ({graph.Extension.Highways} edges), and no street", graph.Extension.Highways > 50
                && graph.Edges.All(e => (e.Flags & RoadEdgeFlags.Highway) != 0) && report.VisitedBackbone > 0, $"{graph.Extension.Highways} edges");
        }

        private static void Limits()
        {
            var city = CreateFork(1000, near: 14000, far: 16000);
            var report = Program.Analyze(city, Query());
            string Outside(RoadAheadReport r) => string.Join(",", r.Exits.SelectMany(e => e.Destinations).Where(d => d.Kind == DestinationKind.OutsideConnection).Select(d => d.Name));
            Program.Report("14 km is in reach, 16 km is not", Outside(report) == "Ankara", report);

            var few = Query();
            few.HighwayMaxEdges = 10;
            var graph = RoadGraphBuilder.Build(CreateFork(1000), few);
            Program.Report("the second stage has its own edge budget", graph.Extension.Highways > 0 && graph.Extension.Highways <= 10 && graph.Extension.IsTruncated && Outside(TopologyAnalyzer.Analyze(graph, few)) == "", graph.Extension.Highways);

            // Yerel kenar bütçesi mesafeden önce dolarsa da otoyoldan devam edilir.
            var dense = Query();
            dense.MaxEdges = 20;
            Program.Report("it also takes over when the local edge budget runs out", Outside(Program.Analyze(CreateFork(1000), dense)) == "Ankara,Edirne", Program.Analyze(CreateFork(1000), dense));

            // Yasak geçiş uzakta da geçerlidir.
            var closed = CreateFork(1000);
            var last = closed.Edges.Single(e => e.Id == 9002).Start; // Üç kollu son kavşak: yalnızca yan sokağa dönülür.
            closed.Allow(last, (last, 7000));
            Program.Report("a forbidden movement stays forbidden far away", Outside(Program.Analyze(closed, Query())) == "Edirne", Program.Analyze(closed, Query()));
        }

        /// <summary>Son oyun testindeki 7,5 km'lik viyadük: kolları ve katılımları olan hat bir kez, yalnızca kendi boyunca sayılır.</summary>
        private static void LongViaduct()
        {
            Console.WriteLine("20. Viaduct of several kilometres:");
            var city = new TestCity();
            city.Node(0, 0, 0);
            Chain(city, 0, 0, 0, 98 * Segment, 1, "Applegate Highway", 4);
            foreach (var i in Enumerable.Range(0, 8))
            {
                // Her kilometrede yükseltilmiş bir çıkış ve bir katılım.
                int node = 5 + i * 12;
                city.Node(2000 + i, 80, node * Segment + 60);
                city.Highway(2000 + i, node, 2000 + i, "Ramp", 1);
                city.Node(3000 + i, -80, node * Segment - 60);
                city.Highway(3000 + i, 3000 + i, node, "Ramp", 1);
            }

            foreach (var edge in city.Edges)
                edge.Flags |= RoadEdgeFlags.Bridge;
            foreach (var start in new[] { 1, 2, 3 })
            {
                var report = Program.Analyze(city, new GraphQuery(start, 0.5f, true) { MaxDistance = 2500, MaxEdges = 1024, BackboneMaxDistance = 15000, HighwayMaxEdges = 4096 });
                var expected = (98 - start + 0.5f) * Segment;
                var actual = report.Ahead.Single(d => d.Kind == DestinationKind.Bridge).Length;
                Program.Report($"from segment {start} it is {actual:0} m long, branches not included", Math.Abs(actual - expected) < 0.5f, report);
            }

            var ring = new TestCity();
            foreach (var i in Enumerable.Range(0, 20))
                ring.Node(i, 300 * (float)Math.Sin(i * Math.PI / 10), 300 * (float)Math.Cos(i * Math.PI / 10));
            foreach (var i in Enumerable.Range(0, 20))
                ring.Highway(i + 1, i, (i + 1) % 20, "Loop", flags: RoadEdgeFlags.Bridge, length: 100);
            var loop = Program.Analyze(ring, new GraphQuery(1, 0, true));
            Program.Report("an elevated loop is counted once", loop.Ahead.Single().Length == 2000, loop);
        }

        /// <summary>Raporun metni, yerel mesafenin ötesindeki dış bağlantılar olmadan.</summary>
        public static string Strip(RoadAheadReport report, float localDistance = 2500)
        {
            IReadOnlyList<RoadDestination> Local(IEnumerable<RoadDestination> all) => all.Where(d => d.Kind != DestinationKind.OutsideConnection || d.Distance <= localDistance).ToList();
            report.Ahead = Local(report.Ahead);
            foreach (var exit in report.Exits)
                exit.Destinations = Local(exit.Destinations);
            return report.ToString();
        }
    }
}
