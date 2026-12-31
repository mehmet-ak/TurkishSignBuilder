using System;
using System.Linq;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Tools
{
    /// <summary>
    /// Yol grafı analizini sentetik yol ağlarında, oyunu açmadan doğrular. Kullanım: GraphCheck [--print]
    /// --print her senaryonun raporunu da yazar.
    /// </summary>
    internal static class Program
    {
        private static int s_Failures;
        private static int s_Checks;

        public static bool Print { get; private set; }

        private static int Main(string[] args)
        {
            Print = args.Contains("--print");
            try
            {
                Console.WriteLine("Runtime: " + (Type.GetType("Mono.Runtime") != null ? "Mono" : ".NET Framework"));
                Scenarios.Run();
                NextSplitChecks.Run();
                ReaderChecks.Run();
                LongRangeChecks.Run();
                DenseCityChecks.Run();
                RandomChecks.Run();
            }
            catch (Exception exception)
            {
                Console.WriteLine("FAILED: " + exception);
                return 1;
            }

            Console.WriteLine(s_Failures == 0 ? $"ALL PASSED ({s_Checks} checks)" : $"{s_Failures} of {s_Checks} FAILED");
            return s_Failures == 0 ? 0 : 1;
        }

        /// <summary>
        /// Senaryoyu çözer. Her senaryoda ayrıca denetlenir: karışık sırayla kurulan graf aynı raporu, aynadaki graf sağı solu
        /// değişmiş aynı raporu verir, yalnızca yakın çevresi okunan şehir aynı raporu verir ve kenar bütçesi aşılmaz.
        /// </summary>
        public static RoadAheadReport Analyze(TestCity city, GraphQuery query)
        {
            var report = TopologyAnalyzer.Analyze(city.Build(), query);
            if (Print)
                Console.WriteLine("  " + report);

            var shuffled = TopologyAnalyzer.Analyze(city.Build(new Random(7)), query);
            Check("same report for any insertion order", shuffled.ToString() == report.ToString(), shuffled.ToString());
            Check("same report when only the surroundings are read", Describe(TopologyAnalyzer.Analyze(RoadGraphBuilder.Build(city, query), query)) == Describe(report), report.ToString());
            var mirrored = TopologyAnalyzer.Analyze(city.Build(mirror: true), query);
            Check("mirrored city mirrors every exit", report.Exits.Count == mirrored.Exits.Count && report.Exits.All(e =>
                mirrored.Exits.Any(m => m.Step.ToString() == e.Step.ToString() && m.Direction == Mirror(e.Direction) && m.Role == e.Role)), mirrored.ToString());
            // Eşit uzaklıktaki iki yoldan hangisinin seçildiği tarafa göre değişebilir; adı ve uzaklığı eşleşenler karşılaştırılır.
            string Sides(RoadAheadReport r, bool flip) => string.Join(";", r.Exits.OrderBy(e => e.Step.ToString()).SelectMany(e => e.Destinations.OrderBy(d => $"{d.Kind} {d.Name} {d.SourceId}").Select(d =>
                $"{e.Step} {d.Name} {(!flip || d.NextSplit == SplitSide.Straight || d.NextSplit == SplitSide.None ? d.NextSplit : d.NextSplit == SplitSide.Left ? SplitSide.Right : SplitSide.Left)}")));
            Check("and the sides of the next split", Sides(report, false) == Sides(mirrored, true), $"{report}{Environment.NewLine}{mirrored}");
            Check("edge budget is respected", report.VisitedEdges <= query.MaxEdges, $"{report.VisitedEdges} edges");
            return report;
        }

        /// <summary>Raporun metninde görünmeyen alanlarla birlikte.</summary>
        public static string Describe(RoadAheadReport report) => $"{report} {report.VisitedEdges} {string.Join(",", report.Exits.Select(e => e.IsTruncated))}";

        private static TurnDirection Mirror(TurnDirection direction)
        {
            return direction switch
            {
                TurnDirection.Right => TurnDirection.Left,
                TurnDirection.Left => TurnDirection.Right,
                TurnDirection.SlightRight => TurnDirection.SlightLeft,
                TurnDirection.SlightLeft => TurnDirection.SlightRight,
                _ => direction,
            };
        }

        /// <summary>Yalnızca başarısızsa yazar.</summary>
        public static void Check(string title, bool passed, string actual)
        {
            s_Checks++;
            if (passed)
                return;
            s_Failures++;
            Console.WriteLine($" FAIL  {title}{Environment.NewLine}       {actual}");
        }

        public static void Report(string title, bool passed, object actual)
        {
            if (passed)
                Console.WriteLine("  ok   " + title);
            Check(title, passed, actual?.ToString());
        }
    }
}
