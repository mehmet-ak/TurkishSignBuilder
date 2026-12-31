using System;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Rendering;
using TurkishSignBuilder.Suggestion;
using TurkishSignBuilder.Topology;
using static TurkishSignBuilder.Tools.Scenarios;
using static TurkishSignBuilder.Tools.TestReport;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Geniş bölmede yan yana sütunlar ve 5-6 şeritli otoyollar.</summary>
    internal static class WidePanels
    {
        public static void Run()
        {
            SplitAhead();
            Layouts();
            WideRoads();
        }

        private static void Is(string title, bool passed, object actual) => Program.Report(title, passed, actual);

        /// <summary>Gerçek analizciyle: 4 şerit, sağa Jamesport; 3 şeritli ana hat sonra Woburn ve Hedley'e ayrılır.</summary>
        private static void SplitAhead()
        {
            Console.WriteLine("8h. The next split of the main line decides the columns:");
            string Sign(TestCity city, int lanes = 4) => Panels(Program.Suggest(new SignSuggestionInput(TopologyAnalyzer.Analyze(city.Build(), new GraphQuery(1, 0.5f, true) { MaxDistance = 5000 }), OneWay(lanes), highwayTheme: RoadTheme.StateRoadBlue)));

            var right = Sign(TwoExits.Create(600));
            Is("Hedley leaves to the right 600 m later: right column", right == "DownLane x3 Woburn | Hedley | ExitRight x1 Jamesport", right);
            var left = Sign(TwoExits.Create(600, -1));
            Is("Hedley leaves to the left: left column", left == "DownLane x3 Hedley | Woburn | ExitRight x1 Jamesport", left);
            Is("on a two-lane main line as well", Sign(TwoExits.Create(600, lanes: 3), 3) == "DownLane x2 Woburn | Hedley | ExitRight x1 Jamesport", Sign(TwoExits.Create(600, lanes: 3), 3));
            Is("1000 m is still near", Sign(TwoExits.Create(1000, -1)) == "DownLane x3 Hedley | Woburn | ExitRight x1 Jamesport", Sign(TwoExits.Create(1000, -1)));

            // Ayrım uzaktaysa taraf yoktur; sıra yalnızca önceliktir (yakın olan önce).
            var far = Sign(TwoExits.Create(1010, -1));
            Is("beyond it the columns are only in the order of importance", far == "DownLane x3 Woburn | Hedley | ExitRight x1 Jamesport", far);
            Is("and two lanes keep them one below the other", Sign(TwoExits.Create(1010, lanes: 3), 3) == "DownLane x2 Woburn, Hedley | ExitRight x1 Jamesport", Sign(TwoExits.Create(1010, lanes: 3), 3));
        }

        /// <summary>Sağa tek şeritli çıkışı olan otoyolda ana hattın bölmesi.</summary>
        private static SignSuggestionResult Ask(int through, bool stacked, params RoadDestination[] targets)
        {
            var report = new TestReport(DecisionKind.Diverge, 100, "Kent Highway", highway: true, lanes: through + 1).Exit(TurnDirection.SlightRight, ExitRole.Ramp, null, true, 1, Outside("Jamesport", 9000, highway: true))
                .Exit(TurnDirection.Straight, ExitRole.Mainline, "Kent Highway", true, through, targets);
            var result = Scenarios.Ask(report, OneWay(through + 1));
            // Sütunlar hiçbir levhada harfleri küçültmez.
            var plain = result.SuggestedConfig.Clone();
            for (var p = 0; p < plain.Panels.Count; p++)
                for (var b = 0; b < plain.Panels[p].Blocks.Count; b++)
                    plain.EditBlock(p, b, block => block.Destinations = SignColumns.Split(block.Destinations).ToList());
            float before = SignLegibility.GetLetterHeight(plain, OneWay(through + 1)), after = SignLegibility.GetLetterHeight(result.SuggestedConfig, OneWay(through + 1));
            Program.Check("columns never shrink the letters", after >= before - 0.001f && after >= SignLegibility.MinHighwayLetter && plain.Equals(result.SuggestedConfig) == stacked, $"{before} -> {after}, {result}");
            return result;
        }

        private static void Layouts()
        {
            Console.WriteLine("8i. Side by side or one below the other:");
            string Main(int through, bool stacked, params RoadDestination[] targets) => Panels(Ask(through, stacked, targets)).Replace(" | ExitRight x1 Jamesport", "");
            RoadDestination City(string name, float distance, SplitSide then = SplitSide.None) => Outside(name, distance, highway: true, then: then);
            const SplitSide right = SplitSide.Right, left = SplitSide.Left, straight = SplitSide.Straight;

            Is("three lanes without a known split: two columns", Main(3, false, City("Woburn", 6000), City("Hedley", 11000)) == "DownLane x3 Woburn | Hedley", Main(3, false, City("Woburn", 6000), City("Hedley", 11000)));
            Is("one lane stays stacked even with known sides", Main(1, true, City("Woburn", 6000, straight), City("Hedley", 11000, right)) == "DownLane x1 Woburn, Hedley", "one lane");
            Is("so do names that would shrink the letters", Main(2, true, City("Blackbird Creek", 6000, straight), City("Moonlight Crest", 11000, right)) == "DownLane x2 Blackbird Creek, Moonlight Crest", Main(2, true, City("Blackbird Creek", 6000, straight), City("Moonlight Crest", 11000, right)));
            Is("a single name has nothing beside it", Main(3, true, City("Woburn", 6000)) == "DownLane x3 Woburn", "single");
            Is("three names: two columns over three lanes, three over four", Main(3, false, City("Woburn", 6000), City("Hedley", 7000), City("Califon", 8000)) == "DownLane x3 Woburn | Hedley, Califon"
                && Main(4, false, City("Woburn", 6000), City("Hedley", 7000), City("Califon", 8000)) == "DownLane x4 Woburn | Hedley | Califon", Main(4, false, City("Woburn", 6000), City("Hedley", 7000), City("Califon", 8000)));
            Is("left, straight and right have a column each", Main(3, false, City("Woburn", 6000, right), City("Hedley", 7000, left), City("Califon", 8000, straight)) == "DownLane x3 Hedley | Califon | Woburn", Main(3, false, City("Woburn", 6000, right), City("Hedley", 7000, left), City("Califon", 8000, straight)));
            Is("two names on the right share the right column", Main(3, false, City("Woburn", 6000, straight), City("Hedley", 7000, right), City("Califon", 8000, right)) == "DownLane x3 Woburn | Hedley, | Califon", Main(3, false, City("Woburn", 6000, straight), City("Hedley", 7000, right), City("Califon", 8000, right)));
            Is("a place before the split belongs to the way straight on", Main(3, false, City("Woburn", 6000), City("Hedley", 7000, right)) == "DownLane x3 Woburn | Hedley", "before");
            Is("a box and the ground stay apart, columns are inside one of them", Main(3, false, City("Woburn", 6000, straight), Outside("Şile", 7000, then: right), Outside("Of", 8000, then: straight)) == "DownLane x3 Woburn <StateRoadBlue> Of | Şile",
                Main(3, false, City("Woburn", 6000, straight), Outside("Şile", 7000, then: right), Outside("Of", 8000, then: straight)));

            var fork = new TestReport(DecisionKind.Diverge, 100, "O-7", highway: true, lanes: 4).Exit(TurnDirection.SlightRight, ExitRole.Fork, "O-5", true, 2, City("İzmir", 6000, straight), City("Bursa", 7000, right))
                .Exit(TurnDirection.SlightLeft, ExitRole.Fork, "O-3", true, 2, City("Edirne", 6000));
            Is("beside a single arrow names stay stacked", Panels(Scenarios.Ask(fork, OneWay(4))) == "ExitLeft x2 [O-3] Edirne | ExitRight x2 [O-5] İzmir, Bursa", Panels(Scenarios.Ask(fork, OneWay(4))));

            var street = Scenarios.Ask(new TestReport(DecisionKind.Junction, 100, "Lale Caddesi", lanes: 3, opposing: 3).Exit(TurnDirection.Right, ExitRole.Ordinary, "Gül Sokak", false, 1, District("Tuzla", 900))
                .Exit(TurnDirection.Straight, ExitRole.Ordinary, "Lale Caddesi", false, 2, District("Çankaya", 300, then: right), District("Mamak", 700, then: straight)), TwoWay(3));
            Is("a street follows the same rule", Panels(street) == "Straight x2 Mamak | Çankaya | RightTurn x1 Tuzla", Panels(street));

            // Şablon değişirse taslak alanlarına sütun ayırıcısı taşınmaz; mesafe levhası onu kilometre sanırdı.
            var draft = Ask(3, false, City("Woburn", 6000, straight), City("Hedley", 11000, right)).SuggestedConfig;
            Is("the drafts of the other templates hold single names", string.Join(", ", draft.Destinations) == "Woburn, Hedley, Jamesport" && draft.PlaceName == "Woburn", draft);
        }

        private static void WideRoads()
        {
            Console.WriteLine("8j. Motorways with five and six lanes:");
            foreach (var (through, exit) in new[] { (4, 1), (3, 2), (4, 2), (5, 1) })
            {
                var lanes = through + exit;
                foreach (var elevated in new[] { false, true })
                {
                    var road = OneWay(lanes, elevated);
                    var result = Scenarios.Ask(new TestReport(DecisionKind.Diverge, 100, "O-4", highway: true, lanes: lanes).Exit(TurnDirection.SlightRight, ExitRole.Ramp, null, true, exit, Outside("Jamesport", 9000, highway: true))
                        .Exit(TurnDirection.Straight, ExitRole.Mainline, "O-4", true, through, Outside("Woburn", 6000, highway: true, then: SplitSide.Straight), Outside("Hedley", 11000, highway: true, then: SplitSide.Right)), road);
                    var config = result.SuggestedConfig;
                    Is($"{through}+{exit}{(elevated ? " on a viaduct" : "")}", Panels(result) == $"DownLane x{through} [O-4] Woburn | Hedley | ExitRight x{exit} Jamesport" && config.LaneCount == lanes && config.Carrier == CarrierType.FullGantry, Panels(result));

                    // Her levha kendi şeritlerinin üstündedir; en sağdaki şerit de levhasız kalmaz.
                    var face = SignLayout.BuildFace(config);
                    var structure = SignStructure.ForRoad(config.Carrier, face, road, false);
                    var plates = new SignModelData(face, structure).Plates;
                    var centers = new[] { road.ForwardLanes.Take(through).Average(l => l.Center), road.ForwardLanes.Skip(through).Average(l => l.Center) };
                    Is($"{through}+{exit}: every lane is under its own panel, letters {structure.Scale * 100:0} cm", plates.Zip(centers, (p, c) => Math.Abs((p.Left + p.Right) / 2 - c)).All(d => d < 0.1f)
                        && plates.Last().Right > road.ForwardLanes.Last().Center + 1.4f && structure.Scale >= 0.28f && structure.Posts[1] > road.ForwardLanes.Last().Right, $"{structure}");
                }
            }

            foreach (var lanes in new[] { 5, 6 })
            {
                var single = Scenarios.Ask(new TestReport(DecisionKind.Diverge, 100, "O-4", highway: true, lanes: lanes).Exit(TurnDirection.SlightRight, ExitRole.Ordinary, null, false, 1)
                    .Exit(TurnDirection.SlightLeft, ExitRole.Ordinary, null, false, 1, Outside("Edirne", 9000, highway: true)), OneWay(lanes));
                Is($"{lanes} lanes, a single turn: its panel is not stretched", single.SuggestedConfig == null || single.SuggestedConfig.LaneCount == 1, Panels(single));
                var distances = Scenarios.Ask(new TestReport(DecisionKind.None, 2500, "O-4", highway: true, lanes: lanes).Ahead(Outside("Bolu", 7000)), OneWay(lanes));
                Is($"{lanes} lanes reach the other templates", distances.SuggestedConfig?.LaneCount == lanes, distances.SuggestedConfig);
            }

            var fork = Scenarios.Ask(new TestReport(DecisionKind.Diverge, 100, "O-7", highway: true, lanes: 6).Exit(TurnDirection.SlightRight, ExitRole.Fork, "O-5", true, 3, Outside("İzmir", 6000, highway: true))
                .Exit(TurnDirection.SlightLeft, ExitRole.Fork, "O-3", true, 3, Outside("Edirne", 6000, highway: true)), OneWay(6));
            Is("a 3 + 3 fork", Panels(fork) == "ExitLeft x3 [O-3] Edirne | ExitRight x3 [O-5] İzmir", Panels(fork));
            var narrow = Scenarios.Ask(new TestReport(DecisionKind.Diverge, 100, "O-4", highway: true, lanes: 5).Exit(TurnDirection.SlightRight, ExitRole.Ramp, null, true, 1, Outside("Jamesport", 9000, highway: true))
                .Exit(TurnDirection.Straight, ExitRole.Mainline, "O-4", true, 3, Outside("Woburn", 6000, highway: true)), OneWay(5));
            Is("a lane that belongs to no arm goes to the main line", Panels(narrow) == "DownLane x4 [O-4] Woburn | ExitRight x1 Jamesport", Panels(narrow));
            var eight = Scenarios.Ask(new TestReport(DecisionKind.Diverge, 100, "O-4", highway: true, lanes: 8).Exit(TurnDirection.SlightRight, ExitRole.Ramp, null, true, 2, Outside("Jamesport", 9000, highway: true))
                .Exit(TurnDirection.Straight, ExitRole.Mainline, "O-4", true, 6, Outside("Woburn", 6000, highway: true)), OneWay(8));
            Is("more than six lanes end at six", eight.SuggestedConfig?.LaneCount == 6 && eight.SuggestedConfig.Panels.Sum(p => p.LaneSpan) == 6, Panels(eight));
        }
    }
}
