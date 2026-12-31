using System;
using System.Linq;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Karar noktasından sonra kolun 1 km içindeki ilk ayrımı ve hedeflerin o ayrımdaki tarafları.</summary>
    internal static class NextSplitChecks
    {
        public static void Run()
        {
            Console.WriteLine("15b. The next split of an arm:");
            var query = new GraphQuery(1, 0.5f, true) { MaxDistance = 5000 };
            string Main(TestCity city) => Sides(Program.Analyze(city, query), e => e.Role == ExitRole.Mainline);

            var report = Program.Analyze(TwoExits.Create(600, district: "Merkez"), query);
            Program.Report("Woburn goes straight on, Hedley right", Sides(report, e => e.Role == ExitRole.Mainline) == "Hedley Right, Merkez None, Woburn Straight", report);
            Program.Report("the exit itself has no further split", Sides(report, e => e.Role == ExitRole.Ramp) == "Jamesport None", report);
            Program.Report("a left exit is on the left", Main(TwoExits.Create(600, -1, district: "Merkez")) == "Hedley Left, Merkez None, Woburn Straight", Main(TwoExits.Create(600, -1, district: "Merkez")));
            Program.Report("1000 m after the decision still counts, 1010 m does not", Main(TwoExits.Create(1000, district: "Merkez")).Contains("Hedley Right") && Main(TwoExits.Create(1010, district: "Merkez")) == "Hedley None, Merkez None, Woburn None", Main(TwoExits.Create(1010, district: "Merkez")));
            Program.Report("sides follow the main line, not the compass", Main(TwoExits.Create(600, 1, -15, district: "Merkez")) == "Hedley Right, Merkez None, Woburn Straight" && Main(TwoExits.Create(600, -1, 15, district: "Merkez")) == "Hedley Left, Merkez None, Woburn Straight",
                Main(TwoExits.Create(600, 1, -15, district: "Merkez")));

            // Uzaktaki dış bağlantı ikinci kademede bulunur; tarafı yerel aramadan taşınır.
            var far = new GraphQuery(1, 0.5f, true) { MaxDistance = 1200, BackboneMaxDistance = 15000, HighwayMaxEdges = 100, ArterialMaxEdges = 100 };
            var extended = Program.Analyze(TwoExits.Create(600, district: "Merkez"), far);
            Program.Report("cities found by the second stage keep their side", Sides(extended, e => e.Role == ExitRole.Mainline) == "Hedley Right, Merkez None, Woburn Straight", extended);

            var fork = new TestCity();
            fork.Node(1, 0, 0);
            fork.Node(2, 0, 200);
            fork.Node(3, 0, 500);
            fork.Outside(4, -300, 1400, "Edirne");
            fork.Outside(5, 300, 1400, "İzmir");
            fork.Outside(6, 900, 700, "Şile");
            fork.Highway(1, 1, 2, "O-7", 4);
            fork.Highway(2, 2, 3, "O-7", 4);
            fork.Highway(3, 3, 4, "O-3", 2);
            fork.Highway(4, 3, 5, "O-5", 2);
            fork.Highway(5, 2, 6, null, 1, startAngle: 15);
            Program.Report("a fork has a left and a right side", Main(fork) == "Edirne Left, O-3 Left, O-5 Right, İzmir Right", Main(fork));

            // Rampanın sonundaki kavşak: üç yön; dönel kavşak tek düğümse aynı, kenarlardan çizilmiş halkaysa belirsiz.
            foreach (var kind in new[] { "junction", "roundabout", "ring" })
            {
                var city = new TestCity();
                city.Node(1, 0, 0);
                city.Node(2, 0, 200);
                city.Outside(3, 0, 2000, "Ankara");
                city.Node(4, 200, 500).IsRoundabout = kind == "roundabout";
                city.Node(5, 200, 800);
                city.Node(6, 500, 500);
                city.Node(7, -100, 500);
                city.Highway(1, 1, 2, "O-4", 3);
                city.Highway(2, 2, 3, "O-4", 3);
                city.Highway(3, 2, 4, null, 1, startAngle: 10, endAngle: 0);
                city.Road(4, 4, 5, "Kuzey Caddesi");
                city.Road(5, 4, 6, "Doğu Caddesi", flags: kind == "ring" ? RoadEdgeFlags.Roundabout : RoadEdgeFlags.None);
                city.Road(6, 4, 7, "Batı Caddesi");
                var actual = Sides(Program.Analyze(city, new GraphQuery(1, 0, true)), e => e.Role == ExitRole.Ramp);
                Program.Report($"a {kind} at the end of the ramp", actual == (kind == "ring" ? "Batı Caddesi None, Doğu Caddesi None, Kuzey Caddesi None" : "Batı Caddesi Left, Doğu Caddesi Right, Kuzey Caddesi Straight"), actual);
            }
        }

        private static string Sides(RoadAheadReport report, Func<RoadExit, bool> which)
        {
            return string.Join(", ", report.Exits.Where(which).SelectMany(e => e.Destinations).Select(d => $"{d.Name} {d.NextSplit}").OrderBy(s => s, StringComparer.Ordinal));
        }
    }
}
