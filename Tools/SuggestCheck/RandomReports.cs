using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Suggestion;
using TurkishSignBuilder.Topology;
using static TurkishSignBuilder.Tools.TestReport;

namespace TurkishSignBuilder.Tools
{
    /// <summary>
    /// Rastgele raporlar: uzun, tuhaf ve yinelenen adlar, eksik bilgiler, sınırdaki mesafeler. Her öneri çizilebilmeli ve
    /// hiçbir levhada dolaylı, adsız veya raporda olmayan bir ad bulunmamalıdır.
    /// </summary>
    internal static class RandomReports
    {
        private const int Count = 1500;

        private static readonly string[] s_Names =
        {
            "Ankara", "İstanbul", "Çiğdemtepe", "Moonlight Crest", "Blackbird Creek", "Bağdat Caddesi", "E5 (İST)", "D100", "O-4 / E80", "O-4 Ankara Otoyolu", "Highway 4", "D-100 / E-80 Karayolu", "Kale | Müze",
            "Fevziye Köprüsü", "Mustafa Kemal Atatürk Uluslararası Havalimanı Bağlantı Yolu", "X", "Otogar [otogar]", "東京", "|", " ", null, "  Çift  Boşluk ", "D 100", "St. John's Rd.", "Köy 12",
        };

        public static void Run()
        {
            Console.WriteLine($"{Count} random reports:");
            var random = new Random(8);
            var results = Enumerable.Range(0, Count).Select(_ => Check(random)).ToList();
            var suggested = results.Where(r => r.HasSuggestion).ToList();
            Console.WriteLine("       " + string.Join(", ", suggested.GroupBy(r => r.SuggestedConfig.Template.ToString()).Concat(results.Where(r => !r.HasSuggestion).GroupBy(r => r.SkipReason.ToString()))
                .Select(g => $"{g.Key} {g.Count()}")));
            Program.Report("every template and every reason occurs", suggested.Select(r => r.SuggestedConfig.Template).Distinct().Count() == 5 && results.Select(r => r.SkipReason).Distinct().Count() == 7, "");
        }

        private static SignSuggestionResult Check(Random random)
        {
            T Pick<T>(params T[] values) => values[random.Next(values.Length)];
            bool Chance(double p) => random.NextDouble() < p;
            float Distance(float max) => (float)Math.Pow(random.NextDouble(), 2) * max;

            var highway = Chance(0.5);
            var lanes = random.Next(1, 7);
            var decision = Pick(DecisionKind.Junction, DecisionKind.Diverge, DecisionKind.Diverge, DecisionKind.Roundabout, DecisionKind.None, DecisionKind.RoadChange, Chance(0.3) ? DecisionKind.DeadEnd : DecisionKind.OutsideConnection);
            var report = new TestReport(decision, decision == DecisionKind.None ? 2500 : Distance(2000), Pick(s_Names), highway, lanes, highway ? 0 : lanes, Pick(0, 50, 60, 80), Chance(0.02) ? RoadEdgeFlags.Tunnel : 0);
            report.Flags = decision == DecisionKind.None ? RoadAheadFlags.DecisionOutOfRange : RoadAheadFlags.None;
            var all = new List<RoadDestination>();

            RoadDestination[] Targets(int max, bool structures)
            {
                var result = Enumerable.Range(0, random.Next(max + 1)).Select(_ =>
                {
                    var distance = Distance(12000);
                    var name = Pick(s_Names);
                    switch (random.Next(structures ? 7 : 4))
                    {
                        case 0: return Outside(name, distance, Chance(0.3), Chance(0.5), (SplitSide)random.Next(4));
                        case 1: return District(name, distance, highway && Chance(0.5), Chance(0.3), (SplitSide)random.Next(4));
                        case 2: case 3: return Road(name, distance, Chance(0.5), highway && Chance(0.3), Chance(0.3), Chance(0.4));
                        case 4: return Tunnel(name, Distance(500), Distance(9000));
                        case 5: return District(name, Distance(300));
                        default: return Bridge(name, Distance(500), Distance(9000), Chance(0.5), Chance(0.5));
                    }
                }).ToArray();
                all.AddRange(result);
                return result;
            }

            report.Ahead(Targets(4, true));
            var hasMainline = false;
            foreach (var direction in new[] { TurnDirection.Right, TurnDirection.SlightRight, TurnDirection.SlightRight, TurnDirection.Straight, TurnDirection.SlightLeft, TurnDirection.Left, TurnDirection.UTurn })
            {
                if (Chance(0.5) || decision == DecisionKind.None)
                    continue;
                var role = !highway || decision != DecisionKind.Diverge ? ExitRole.Ordinary : direction == TurnDirection.Straight ? ExitRole.Mainline : Chance(0.3) ? ExitRole.Fork : ExitRole.Ramp;
                role = hasMainline && role == ExitRole.Mainline ? ExitRole.Ramp : role;
                hasMainline |= role == ExitRole.Mainline;
                report.Exit(direction, role, Pick(s_Names), highway ? Chance(0.8) : Chance(0.2), random.Next(1, 5), Targets(6, false));
            }

            var profile = Chance(0.03) ? new RoadProfile(-3, 3, new RoadLane[0]) : highway ? OneWayRoad(lanes, Chance(0.2)) : Chance(0.5) ? Street(Math.Min(lanes, 3), lanes == 1 ? 16 : 24, Chance(0.1)) : TestReport.TwoWay(lanes, Pick(0, 0, 2, 6), Chance(0.2));
            var nearby = Enumerable.Range(0, random.Next(3)).Select(_ => new NearbySignSnapshot((float)(random.NextDouble() * 1000 - 500), Chance(0.5), default)).ToArray();
            var input = new SignSuggestionInput(report.Build(), profile, nearby, Chance(0.5), Chance(0.5) ? Domain.RoadTheme.HighwayGreen : Domain.RoadTheme.StateRoadBlue, Chance(0.2));
            var suggestion = Program.Suggest(input, isScenario: false);
            if (suggestion.HasSuggestion)
                CheckNames(suggestion, all.Concat(input.Report.Exits.Select(e => Road(e.RoadName, e.Distance))).ToList());
            return suggestion;

            RoadProfile OneWayRoad(int count, bool elevated) => TestReport.OneWay(count, elevated, Chance(0.2), Chance(0.2));
        }

        /// <summary>Levhadaki her yazı, doğrudan gidilen adlı bir hedeften veya kolun kendi yolundan gelmelidir.</summary>
        private static void CheckNames(SignSuggestionResult result, List<RoadDestination> all)
        {
            var config = result.SuggestedConfig;
            var direct = all.Where(d => d.IsShortest && !string.IsNullOrWhiteSpace(d.Name)).SelectMany(d => new[] { RoadCodes.ToSignText(d.Name), RoadCodes.Parse(d.Name).Text }).ToList();
            // Mesafe levhasında "|" kilometreyi, şerit levhasında yan yana adları ayırır.
            var shared = config.Template == Domain.SignTemplate.LaneOverhead ? SignColumns.Split(config.Destinations) : config.Destinations;
            var rows = shared.Concat(config.SubPanelDestinations).Concat(SignColumns.Split(config.Panels.SelectMany(p => p.Blocks).SelectMany(b => b.Destinations))).Concat(new[] { config.PlaceName }).Where(r => r.Length > 0);
            foreach (var row in rows)
                Program.Check("every name on the sign is a direct destination", direct.Any(name => name.Length > 0 && row.StartsWith(name.Substring(0, Math.Min(name.Length, 30)), StringComparison.Ordinal)), $"{row}, {config}");
        }
    }
}
