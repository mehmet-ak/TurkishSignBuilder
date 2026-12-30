using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Suggestion;
using TurkishSignBuilder.Topology;
using static TurkishSignBuilder.Tools.TestReport;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Gerçek analizciden geçen küçük şehirler ve elle yazılmış raporlar. Sürücü 1 numaralı kenarda kuzeye gider.</summary>
    internal static class Scenarios
    {
        public static void Run()
        {
            HighwayExitNear();
            HighwayExitFar();
            LeftExit();
            HighwayFork();
            LongHighway();
            UrbanJunction();
            MixedJunction();
            StateRoadJunction();
            Roundabout();
            Tunnels();
            Bridges();
            Settlement();
            DeadEnd();
            TooClose();
            NearbySigns();
            Detours();
            RoadCodeParsing();
            NamePriority();
            Carriers();
            Unsupported();
            Confidence();
            Distances();
        }

        /// <summary>Üç şeritli otoyol, 600. metrede sağa tek şeritli rampa; rampa Kadıköy'ün caddesine iner.</summary>
        private static TestCity CreateExitCity(bool mirror = false)
        {
            var side = mirror ? -1 : 1;
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 600);
            city.Outside(3, 0, 1800, "Ankara");
            city.Node(4, side * 80, 800);
            city.Node(5, side * 200, 850);
            city.Node(6, side * 200, 1200);
            city.Highway(1, 1, 2, "O-4", 3);
            city.Highway(2, 2, 3, "O-4", 3);
            city.Highway(3, 2, 4, null, 1, startAngle: side * 5, endAngle: side * 60);
            city.Highway(4, 4, 5, null, 1, startAngle: side * 60, endAngle: side * 80);
            city.Road(5, 5, 6, "Bağdat Caddesi", district: "Kadıköy");
            return city;
        }

        private static void HighwayExitNear()
        {
            Title("1. Highway exit in 90 m");
            var result = Ask(CreateExitCity(), 1 - 90f / 600, OneWay(3));
            Is("two panels on a green gantry", Matches(result, SignTemplate.LaneOverhead, RoadTheme.HighwayGreen, CarrierType.FullGantry), result);
            Is("mainline on the left, exit on the right, over the three lanes", Panels(result) == "DownLane x2 [O-4] Ankara | ExitRight x1 Kadıköy, Bağdat Caddesi", Panels(result));
        }

        private static void HighwayExitFar()
        {
            Title("2. Highway exit in 450 m");
            var result = Ask(CreateExitCity(), 0.25f, OneWay(3));
            Is("roadside advance sign", Matches(result, SignTemplate.ExitDiverge, RoadTheme.HighwayGreen, CarrierType.TwinPost), result);
            Is("the distance is rounded to 500 m and only the exit is named", result.SuggestedConfig?.ExitDistance == "500 m" && Rows(result) == "Kadıköy, Bağdat Caddesi", result.SuggestedConfig);
            Is("300 m further it says 300 m", Ask(CreateExitCity(), 1 - 290f / 600, OneWay(3)).SuggestedConfig?.ExitDistance == "300 m", "290 m");
        }

        private static void LeftExit()
        {
            Title("3. Highway exit on the left");
            var near = Ask(CreateExitCity(mirror: true), 1 - 90f / 600, OneWay(3));
            Is("the exit panel is on the left", Panels(near) == "ExitLeft x1 Kadıköy, Bağdat Caddesi | DownLane x2 [O-4] Ankara", Panels(near));
            var far = Ask(CreateExitCity(mirror: true), 0.25f, OneWay(3));
            Is("the advance sign does not point to the right", Matches(far, SignTemplate.LaneOverhead, RoadTheme.HighwayGreen, CarrierType.FullGantry)
                && far.SuggestedConfig.Panels.Single().ArrowType == ArrowType.ExitLeft && far.SuggestedConfig.Panels[0].ExitDistance == "500 m", far);
        }

        private static void HighwayFork()
        {
            Title("4. Highway fork");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 500);
            city.Outside(3, -300, 1400, "Edirne");
            city.Outside(4, 300, 1400, "İzmir");
            city.Highway(1, 1, 2, "O-7", 4);
            city.Highway(2, 2, 3, "O-3", 2);
            city.Highway(3, 2, 4, "O-5", 2);

            var near = Ask(city, 0.7f, OneWay(4));
            Is("one panel per branch on a gantry", Matches(near, SignTemplate.LaneOverhead, RoadTheme.HighwayGreen, CarrierType.FullGantry)
                && Panels(near) == "ExitLeft x2 [O-3] Edirne | ExitRight x2 [O-5] İzmir", Panels(near));
            var far = Ask(city, 0, OneWay(4));
            Is("500 m before the fork the panels carry the distance", far.SuggestedConfig?.Panels.Count == 2 && far.SuggestedConfig.Panels.All(p => p.ExitDistance == "500 m"), far.SuggestedConfig);
        }

        private static void LongHighway()
        {
            Title("5. Long highway without a decision");
            var report = new TestReport(DecisionKind.None, 2500, "O-4", highway: true, lanes: 3) { Flags = RoadAheadFlags.DecisionOutOfRange }
                .Ahead(Outside("Bolu", 7000), Outside("İzmit", 4000));
            var result = Ask(report, OneWay(3));
            Is("green distance sign on two posts, nearest first", Matches(result, SignTemplate.DistanceKm, RoadTheme.HighwayGreen, CarrierType.TwinPost)
                && Rows(result) == "İzmit 4, Bolu 7" && result.SuggestedConfig.RoadCode == "O-4", result.SuggestedConfig);

            var junction = new TestReport(DecisionKind.Diverge, 900, "O-4", highway: true, lanes: 3).Ahead(District("Gebze", 780))
                .Exit(TurnDirection.SlightRight, ExitRole.Ramp, null, true, 1, Outside("Yalova", 9000), Outside("Bolu", 12000, detour: true))
                .Exit(TurnDirection.Straight, ExitRole.Mainline, "O-4", true, 3, Outside("Bolu", 7400));
            Is("a junction beyond 600 m does not stop it; below 1 km it is metres", Rows(Ask(junction, OneWay(3))) == "Gebze | 800 m, Bolu 7, Yalova 9", Rows(Ask(junction, OneWay(3))));

            var street = new TestReport(DecisionKind.None, 2500, "Lale Sokak") { Flags = RoadAheadFlags.DecisionOutOfRange }.Ahead(Outside("Bolu", 7000));
            Is("a side street gets none", Skips(Ask(street, TwoWay(1)), SkipReason.LowConfidence), Ask(street, TwoWay(1)));
        }

        private static TestCity CreateUrbanCity()
        {
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 200);
            city.Node(3, 0, 500);
            city.Node(4, 300, 200);
            city.Node(5, -300, 200);
            city.Road(1, 1, 2, "Atatürk Caddesi", 2, 2, district: "Merkez").SpeedLimit = 50;
            city.Road(2, 2, 3, "Atatürk Caddesi", 2, 2, district: "Bahçelievler");
            city.Road(3, 2, 4, "Cumhuriyet Caddesi", district: "Çankaya");
            city.Road(4, 2, 5, "İnönü Bulvarı", district: "Merkez").IsCustomName = true;
            return city;
        }

        private static void UrbanJunction()
        {
            Title("6. Four-way urban junction");
            var result = Ask(CreateUrbanCity(), 0.5f, TwoWay(2));
            Is("white, one panel per direction from left to right", result.SuggestedConfig?.Theme == RoadTheme.UrbanWhite
                && Panels(result) == "LeftTurn x1 İnönü Bulvarı | Straight x1 Bahçelievler | RightTurn x1 Çankaya, Cumhuriyet Caddesi", Panels(result));
            Is("three panels do not fit over two lanes: they stand at the roadside", result.SuggestedConfig?.Carrier == CarrierType.TwinPost, result);
            Is("over three lanes they hang on a gantry", Ask(CreateUrbanCity(), 0.5f, TwoWay(3)).SuggestedConfig?.Carrier == CarrierType.FullGantry, "TwoWay(3)");
        }

        private static void MixedJunction()
        {
            Title("7. Urban road leading to a highway and out of the city");
            var result = Ask(new TestReport(DecisionKind.Junction, 100, "Lale Caddesi", lanes: 2, opposing: 2)
                .Exit(TurnDirection.Right, ExitRole.Ramp, "O-4", true, 1, Outside("Ankara", 9000), District("Tuzla", 4000))
                .Exit(TurnDirection.Straight, ExitRole.Ordinary, "Lale Caddesi", false, 2, District("Çankaya", 300))
                .Exit(TurnDirection.Left, ExitRole.Ordinary, "Gül Sokak", false, 1, Outside("Şile", 8000)), TwoWay(3));
            Is("the ground stays white", result.SuggestedConfig?.Theme == RoadTheme.UrbanWhite && result.SuggestedConfig.Panels.All(p => p.Theme == RoadTheme.UrbanWhite), result.SuggestedConfig);
            Is("the highway is a green box, the road out of the city a blue one", Panels(result)
                == "LeftTurn x1 <StateRoadBlue> Şile | Straight x1 Çankaya | RightTurn x1 <HighwayGreen> [O-4] Ankara, Tuzla", Panels(result));
        }

        private static void StateRoadJunction()
        {
            Title("8. State roads");
            TestReport Create(string name, float speed, int lanes, bool leaves) => new TestReport(DecisionKind.Junction, 120, name, lanes: lanes, opposing: lanes, speed: speed)
                .Exit(TurnDirection.Right, ExitRole.Ordinary, "Gül Sokak", false, 1, District("Çankaya", 300))
                .Exit(TurnDirection.Straight, ExitRole.Ordinary, name, false, lanes, leaves ? Outside("Ankara", 9000) : District("Merkez", 400));
            RoadTheme? Theme(TestReport report, int lanes) => Ask(report, TwoWay(lanes)).SuggestedConfig?.Theme;

            Is("80 km/h is blue", Theme(Create("Çevre Yolu", 80, 2, false), 2) == RoadTheme.StateRoadBlue, "80 km/h");
            Is("a wide road that continues out of the city is blue", Theme(Create("Çevre Yolu", 50, 2, true), 2) == RoadTheme.StateRoadBlue, "leaves the city");
            Is("a narrow one is white", Theme(Create("Çevre Yolu", 50, 1, true), 1) == RoadTheme.UrbanWhite, "narrow");
            Is("a wide street inside the city is white", Theme(Create("Çevre Yolu", 60, 2, false), 2) == RoadTheme.UrbanWhite, "60 km/h");
            Is("a road called D100 is blue", Theme(Create("D100 Karayolu", 50, 1, false), 1) == RoadTheme.StateRoadBlue, "D100");
        }

        private static void Roundabout()
        {
            Title("9. Roundabout with three exits");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 200).IsRoundabout = true;
            city.Node(3, 0, 400);
            city.Node(4, 200, 200);
            city.Node(5, -200, 200);
            city.Road(1, 1, 2, "Güney Caddesi");
            city.Road(2, 2, 3, "Kuzey Caddesi", district: "Yenimahalle");
            city.Road(3, 2, 4, "Doğu Caddesi", district: "Mamak");
            city.Road(4, 2, 5, "Batı Caddesi", district: "Etimesgut");
            var result = Ask(city, 0.5f, TwoWay(1));
            Is("three directions, the way back is not one of them", Panels(result)
                == "LeftTurn x1 Etimesgut, Batı Caddesi | Straight x1 Yenimahalle, Kuzey Caddesi | RightTurn x1 Mamak, Doğu Caddesi", Panels(result));
            Is("a narrow street gets no gantry", result.SuggestedConfig?.Carrier == CarrierType.TwinPost, result);
        }

        private static void Tunnels()
        {
            Title("10. Tunnel");
            var city = new TestCity();
            float[] ends = { 0, 200, 580, 2600 };
            for (var i = 0; i < ends.Length; i++)
                city.Node(i + 1, 0, ends[i]);
            city.Highway(1, 1, 2, "O-4", 3);
            city.Highway(2, 2, 3, "O-4", 3, RoadEdgeFlags.Tunnel).StructureName = "Hereke Tüneli";
            city.Highway(3, 3, 4, "O-4", 3);
            var result = Ask(city, 0.25f, OneWay(3));
            Is("name sign with the tunnel figure and its length", Matches(result, SignTemplate.StructureInfo, RoadTheme.HighwayGreen, CarrierType.TwinPost)
                && Structure(result) == "Tunnel Hereke Tüneli 380", Structure(result));

            SignSuggestionResult Tunnel(string name, float distance, float length, bool turkish = true) => Ask(new TestReport(DecisionKind.None, 2500, "O-4", highway: true, lanes: 2).Ahead(TestReport.Tunnel(name, distance, length)), OneWay(2), turkish: turkish);
            Is("the game does not name tunnels: a general word is used", Structure(Tunnel(null, 100, 1234)) == "Tunnel Tünel 1250" && Structure(Tunnel(null, 100, 1234, false)) == "Tunnel Tunnel 1250", Structure(Tunnel(null, 100, 1234)));
            Is("too short or too far", !Tunnel("Kısa", 100, 40).HasSuggestion && !Tunnel("Uzak", 300, 400).HasSuggestion, Tunnel("Uzak", 300, 400));
            Is("inside a tunnel its remaining length is not a name sign", !Tunnel("İçindeyiz", 0, 400).HasSuggestion, Tunnel("İçindeyiz", 0, 400));
        }

        private static void Bridges()
        {
            Title("11. Bridge, and an elevated highway that is not one");
            SignSuggestionResult Bridge(string name, float length, bool asset, float distance = 120) => Ask(new TestReport(DecisionKind.None, 2500, "Applegate Highway", highway: true, lanes: 2).Ahead(TestReport.Bridge(name, distance, length, asset)), OneWay(2));
            Is("a named bridge has a sign", Structure(Bridge("Fevziye Köprüsü", 420, true)) == "Bridge Fevziye Köprüsü 420", Structure(Bridge("Fevziye Köprüsü", 420, true)));
            Is("a viaduct has no figure", Structure(Bridge("Gebze Viyadüğü", 640, false)) == "None Gebze Viyadüğü 650", Structure(Bridge("Gebze Viyadüğü", 640, false)));
            Is("7482 m of unnamed elevated highway is not a bridge", Skips(Bridge(null, 7482, false), SkipReason.NoMeaningfulTargets), Bridge(null, 7482, false));
            Is("nor is a short unnamed viaduct", Skips(Bridge(null, 420, false), SkipReason.NoMeaningfulTargets), Bridge(null, 420, false));
            Is("the game's own bridge without a name is one, unless it is endless", Structure(Bridge(null, 420, true)) == "Bridge Köprü 420" && !Bridge(null, 1600, true).HasSuggestion, Bridge(null, 420, true));

            // Bayrak, yapının herhangi bir parçasından rapora ulaşmalıdır.
            var city = new TestCity();
            float[] ends = { 0, 200, 300, 500, 2600 };
            for (var i = 0; i < ends.Length; i++)
                city.Node(i + 1, 0, ends[i]);
            city.Highway(1, 1, 2, "Applegate");
            city.Highway(2, 2, 3, "Applegate", flags: RoadEdgeFlags.Bridge);
            city.Highway(3, 3, 4, "Applegate", flags: RoadEdgeFlags.Bridge | RoadEdgeFlags.BridgeAsset);
            city.Highway(4, 4, 5, "Applegate");
            Is("the analyzer passes the bridge asset on", Structure(Ask(city, 0.5f, OneWay(2))) == "Bridge Köprü 300", Ask(city, 0.5f, OneWay(2)));
        }

        private static void Settlement()
        {
            Title("12. Entering a district");
            TestReport Create(float junction) => new TestReport(DecisionKind.Junction, junction, "Çınar Caddesi", opposing: 1).Ahead(District("Pendik", 80))
                .Exit(TurnDirection.Right, ExitRole.Ordinary, "Gül Sokak", false, 1, District("Tuzla", junction + 100))
                .Exit(TurnDirection.Straight, ExitRole.Ordinary, "Çınar Caddesi", false, 1, District("Kartal", junction + 200));
            var result = Ask(Create(700), TwoWay(1));
            Is("place name sign on a single post", result.SuggestedConfig?.Template == SignTemplate.Settlement && result.SuggestedConfig.PlaceName == "Pendik"
                && !result.SuggestedConfig.IsSettlementEnd && result.SuggestedConfig.Carrier == CarrierType.SinglePost, result.SuggestedConfig);
            Is("a junction close by comes first", Ask(Create(200), TwoWay(1)).SuggestedConfig?.Template == SignTemplate.LaneOverhead, Ask(Create(200), TwoWay(1)));
            Is("a wide road gets two posts", Ask(Create(700), TwoWay(2)).SuggestedConfig?.Carrier == CarrierType.TwinPost, "TwoWay(2)");
            var highway = new TestReport(DecisionKind.None, 2500, "O-4", highway: true, lanes: 2).Ahead(District("Pendik", 80));
            Is("never on a highway", Ask(highway, OneWay(2)).SuggestedConfig?.Template != SignTemplate.Settlement, Ask(highway, OneWay(2)));
        }

        private static void DeadEnd()
        {
            Title("13. Dead end");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 200);
            city.Road(1, 1, 2, "Çıkmaz Sokak");
            var result = Ask(city, 0.5f, TwoWay(1));
            Is("is skipped", Skips(result, SkipReason.DeadEnd), result);
        }

        private static void TooClose()
        {
            Title("14. Too close to the junction");
            Is("14 m is too close", Skips(Ask(CreateUrbanCity(), 1 - 14f / 200, TwoWay(2)), SkipReason.TooCloseToDecision), "14 m");
            Is("40 m is not", Ask(CreateUrbanCity(), 1 - 40f / 200, TwoWay(2)).HasSuggestion, Ask(CreateUrbanCity(), 1 - 40f / 200, TwoWay(2)));
            var ring = new TestReport(DecisionKind.Roundabout, 0) { Flags = RoadAheadFlags.InsideRoundabout };
            Is("on a roundabout", Skips(Ask(ring, OneWay(1)), SkipReason.TooCloseToDecision), Ask(ring, OneWay(1)));
        }

        private static void NearbySigns()
        {
            Title("15. Signs that are already there");
            SignSuggestionResult Highway(float distance, bool same = true) => Ask(CreateExitCity(), 0.85f, OneWay(3), new NearbySignSnapshot(distance, same, SignTemplate.DistanceKm));
            SignSuggestionResult Street(float distance) => Ask(CreateUrbanCity(), 0.5f, TwoWay(2), new NearbySignSnapshot(distance, true, SignTemplate.LaneOverhead));
            Is("50 m on a highway and 25 m on a street, ahead or behind", new[] { Highway(50), Highway(-50), Street(25), Street(-25) }.All(r => Skips(r, SkipReason.DuplicateNearbySign)), Highway(50));
            Is("a sign for the other direction does not matter", Highway(50, same: false).HasSuggestion, Highway(50, false));
            Is("nor does one further away", Highway(81).HasSuggestion && Street(41).HasSuggestion && Street(50).HasSuggestion, Highway(81));
        }

        private static void Detours()
        {
            Title("16. Detours");
            var only = new TestReport(DecisionKind.Junction, 100, "Lale Caddesi")
                .Exit(TurnDirection.Right, ExitRole.Ordinary, "Gül Sokak", false, 1, Outside("Ankara", 9000, detour: true), District("Tuzla", 900, detour: true))
                .Exit(TurnDirection.Straight, ExitRole.Ordinary, "Lale Caddesi", false, 1);
            Is("nothing but detours is no sign", Skips(Ask(only, TwoWay(1)), SkipReason.NoMeaningfulTargets), Ask(only, TwoWay(1)));

            var mixed = new TestReport(DecisionKind.Junction, 100, "Lale Caddesi")
                .Exit(TurnDirection.Right, ExitRole.Ordinary, "Gül Sokak", false, 1, Outside("Ankara", 9000, detour: true), District("Tuzla", 900))
                .Exit(TurnDirection.Straight, ExitRole.Ordinary, "Lale Caddesi", false, 1, Outside("Ankara", 5000));
            Is("the detour is left out where the direct way is shown", Panels(Ask(mixed, TwoWay(2))) == "Straight x1 Ankara | RightTurn x1 Tuzla", Panels(Ask(mixed, TwoWay(2))));

            var tie = new TestReport(DecisionKind.Junction, 100, "Lale Caddesi")
                .Exit(TurnDirection.Right, ExitRole.Ordinary, "Gül Sokak", false, 1, District("Tuzla", 900), District("Pendik", 1200))
                .Exit(TurnDirection.Straight, ExitRole.Ordinary, "Lale Caddesi", false, 1, District("Tuzla", 900));
            Is("equally far both ways: only straight on", Panels(Ask(tie, TwoWay(1))) == "Straight x1 Tuzla | RightTurn x1 Pendik", Panels(Ask(tie, TwoWay(1))));
        }

        private static void RoadCodeParsing()
        {
            Title("17. Road codes in names");
            foreach (var (name, codes, text) in new[]
            {
                ("E5 (İST)", "E5", "İST"), ("D100", "D.100", ""), ("D-100", "D.100", ""), ("D.100 Karayolu", "D.100", ""), ("O-4", "O-4", ""), ("o4", "O-4", ""), ("E-80", "E80", ""),
                ("O-4 / E80", "O-4 E80", ""), ("O-4 Ankara Otoyolu", "O-4", "Ankara Otoyolu"), ("D.100-12", "D.100", ""),
                ("Applegate Highway", "", "Applegate Highway"), ("Highway 4", "", "Highway 4"), ("Avenue D", "", "Avenue D"), ("D Street 100", "", "D Street 100"), ("Route66", "", "Route66"),
                ("Hotel O4B", "", "Hotel O4B"), ("Road4", "", "Road4"), ("O'Neil Jr.", "", "O'Neil Jr."), ("Kale | Müze", "", "Kale Müze"), (null, "", ""),
            })
            {
                var parsed = RoadCodes.Parse(name);
                Is($"\"{name}\" -> [{codes}] \"{text}\"", string.Join(" ", parsed.Codes) == codes && parsed.Text == text, $"[{string.Join(" ", parsed.Codes)}] \"{parsed.Text}\"");
            }

            var result = Ask(new TestReport(DecisionKind.Diverge, 100, "Applegate Highway", highway: true, lanes: 3)
                .Exit(TurnDirection.SlightRight, ExitRole.Ramp, "Hickory Highway", true, 1, District("Oak Crest", 700, landing: true), Road("D100", 700, custom: true, landing: true))
                .Exit(TurnDirection.Straight, ExitRole.Mainline, "Applegate Highway", true, 2, Outside("Califon", 4000)), OneWay(3));
            Is("no code is invented; D.100 is a blue box on the green sign", Panels(result) == "DownLane x2 Califon | ExitRight x1 Oak Crest <StateRoadBlue> [D.100]", Panels(result));
        }

        private static void NamePriority()
        {
            Title("18. Priority of targets");
            var all = new[]
            {
                Road("Hickory Highway", 100), Road("Özel Yol", 1200, custom: true), Road("Willow Street", 900, landing: true), District("Batıkent", 2200), District("Doğukent", 900, landing: true),
                Outside("Asaph", 11000), Outside("Alnwick", 10000), Outside("Golinda", 13000),
            };
            string Pick(int max, params TargetRank[] without) => string.Join(", ", SignTarget.Select(SignTarget.CreateAll(all).Where(t => !without.Contains(t.Rank)), max).Select(t => t.Name));
            Is("outside connections first, but the landing district keeps its row", Pick(3) == "Alnwick, Asaph, Doğukent" && Pick(2) == "Alnwick, Doğukent", Pick(3));
            Is("then the landing district, districts and the landing street", Pick(3, TargetRank.OutsideConnection) == "Doğukent, Batıkent, Willow Street", Pick(3, TargetRank.OutsideConnection));
            Is("the player's road comes before the game's", Pick(2, TargetRank.OutsideConnection, TargetRank.LandingDistrict, TargetRank.District, TargetRank.LandingRoad) == "Özel Yol, Hickory Highway", "roads");
            Is("a road named by the game does not crowd the sign", Pick(3, TargetRank.OutsideConnection, TargetRank.LandingDistrict, TargetRank.LandingRoad) == "Batıkent, Özel Yol", "crowded");

            var streets = new TestReport(DecisionKind.Junction, 100, "Elm Street").Exit(TurnDirection.Right, ExitRole.Ordinary, "Oak Street", false, 1, Road("Oak Street", 100))
                .Exit(TurnDirection.Left, ExitRole.Ordinary, "Pine Street", false, 1, Road("Pine Street", 100, custom: true));
            Is("street names alone do not justify a sign", Skips(Ask(streets, TwoWay(1)), SkipReason.NoMeaningfulTargets), Ask(streets, TwoWay(1)));
        }

        private static void Carriers()
        {
            Title("19. Carriers");
            TestReport Create(bool highway, int lanes, bool both) => (both
                ? new TestReport(DecisionKind.Diverge, 100, "Ana Yol", highway, lanes).Exit(TurnDirection.SlightRight, highway ? ExitRole.Ramp : ExitRole.Ordinary, null, highway, 1, District("Tuzla", 500, landing: highway))
                    .Exit(TurnDirection.Straight, highway ? ExitRole.Mainline : ExitRole.Ordinary, "Ana Yol", highway, lanes, District("Kartal", 900))
                : new TestReport(DecisionKind.Diverge, 100, "Ana Yol", highway, lanes).Exit(TurnDirection.SlightRight, highway ? ExitRole.Ramp : ExitRole.Ordinary, null, highway, 1, District("Tuzla", 500, landing: highway))
                    .Exit(TurnDirection.Straight, highway ? ExitRole.Mainline : ExitRole.Ordinary, null, highway, lanes));
            var cases = new (string Title, bool Highway, bool Both, RoadProfile Road, CarrierType Expected)[]
            {
                ("one-lane street, two panels", false, true, TwoWay(1), CarrierType.TwinPost),
                ("one-lane street, one panel", false, false, TwoWay(1), CarrierType.TwinPost),
                ("two lanes, one panel", false, false, TwoWay(2), CarrierType.CantileverL),
                ("two lanes, two panels", false, true, TwoWay(2), CarrierType.FullGantry),
                ("two-lane highway, one panel", true, false, OneWay(2), CarrierType.CantileverL),
                ("four-lane highway, one panel", true, false, OneWay(4), CarrierType.FullGantry),
                ("four-lane highway, two panels", true, true, OneWay(4), CarrierType.FullGantry),
                ("wide median", false, true, TwoWay(3, median: 6), CarrierType.FullGantry),
                ("elevated two-lane street, two panels", false, true, TwoWay(2, elevated: true), CarrierType.FullGantry),
                ("elevated highway, two panels", true, true, OneWay(3, elevated: true), CarrierType.FullGantry),
                ("elevated narrow street", false, true, TwoWay(1, elevated: true), CarrierType.TwinPost),
            };
            foreach (var test in cases)
            {
                var result = Ask(Create(test.Highway, test.Road.ForwardLaneCount, test.Both), test.Road);
                Is($"{test.Title}: {test.Expected}", result.SuggestedConfig?.Carrier == test.Expected && result.SuggestedConfig.Panels.Count == (test.Both ? 2 : 1), result);
            }
        }

        private static void Unsupported()
        {
            Title("20. Roads without signs");
            var wrongWay = new TestReport(DecisionKind.None, 0) { Flags = RoadAheadFlags.WrongWay };
            Is("against the traffic", Skips(Ask(wrongWay, OneWay(1)), SkipReason.UnsupportedRoad), Ask(wrongWay, OneWay(1)));
            var path = new TestReport(DecisionKind.None, 500).Ahead(District("Tuzla", 100));
            Is("a path without lanes", Skips(Ask(path, new RoadProfile(-2, 2, new RoadLane[0])), SkipReason.UnsupportedRoad), Ask(path, new RoadProfile(-2, 2, new RoadLane[0])));
            var tunnel = new TestReport(DecisionKind.None, 2500, "O-4", highway: true, flags: RoadEdgeFlags.Tunnel).Ahead(Outside("Bolu", 7000));
            Is("inside a tunnel", Skips(Ask(tunnel, OneWay(2)), SkipReason.UnsupportedRoad), Ask(tunnel, OneWay(2)));
        }

        private static void Confidence()
        {
            Title("21. Confidence");
            TestReport Create(float distance, params RoadDestination[] right) => new TestReport(DecisionKind.Junction, distance, "Lale Caddesi")
                .Exit(TurnDirection.Right, ExitRole.Ordinary, "A", false, 1, right).Exit(TurnDirection.SlightRight, ExitRole.Ordinary, "B", false, 1)
                .Exit(TurnDirection.Straight, ExitRole.Ordinary, "C", false, 1).Exit(TurnDirection.Left, ExitRole.Ordinary, "D", false, 1);
            var weak = Ask(Create(240, District("Tuzla", 500)), TwoWay(1));
            Is("one known direction out of four, far away, is too little", Skips(weak, SkipReason.LowConfidence) && weak.Confidence > 0, weak);
            var kinds = new[] { Outside("Ankara", 500), District("Tuzla", 500), Road("Bağdat Caddesi", 500, landing: true) }.Select(d => Ask(Create(100, d), TwoWay(1)).Confidence).ToList();
            Is("a better target gives more confidence", kinds[0] > kinds[1] && kinds[1] > kinds[2], string.Join(" ", kinds));
            var exits = new[] { 0.5f, 0.9f, 0.97f }.Select(t => Ask(CreateUrbanCity(), t, TwoWay(2)).Confidence).ToList();
            Is("so does a better distance", exits[0] > exits[1] && exits[1] > exits[2], string.Join(" ", exits));
            Is("the weights add up", Math.Abs(SignConfidence.DecisionWeight + SignConfidence.TargetWeight + SignConfidence.DistanceWeight - 1) < 1e-6, "weights");
        }

        private static void Distances()
        {
            Title("22. Rounding");
            Is("structures: 10 m, from 500 m on 50 m", string.Join(" ", new[] { 4f, 384, 496, 512, 1234, 7482 }.Select(SignDistances.ToStructureLength)) == "10 380 500 500 1250 7500", "lengths");
            Is("advance signs: 100 m", string.Join(", ", new[] { 251f, 349, 450, 600 }.Select(SignDistances.ToAdvance)) == "300 m, 300 m, 500 m, 600 m", "advance");
            Is("distance signs: whole kilometres, metres below one", string.Join(", ", new[] { 520f, 949, 950, 1400, 1500, 14766 }.Select(d => SignDistances.ToRow("X", d))) == "X | 500 m, X | 900 m, X 1, X 1, X 2, X 15", string.Join(", ", new[] { 520f, 949, 950, 1400, 1500, 14766 }.Select(d => SignDistances.ToRow("X", d))));
            var name = new string('Ş', 60);
            Is("a long name never pushes its distance off the sign", SignDistances.ToRow(name, 800).EndsWith(" | 800 m") && SignDistances.ToRow(name, 800).Length == SignConfig.MaxDestinationLength, SignDistances.ToRow(name, 800));
        }

        private static void Title(string title) => Console.WriteLine(title + ":");

        private static void Is(string title, bool passed, object actual) => Program.Report(title, passed, actual);

        private static SignSuggestionResult Ask(TestCity city, float t, RoadProfile road, params NearbySignSnapshot[] nearby)
        {
            return Program.Suggest(new SignSuggestionInput(TopologyAnalyzer.Analyze(city.Build(), new GraphQuery(1, t, true)), road, nearby));
        }

        internal static SignSuggestionResult Ask(TestReport report, RoadProfile road, bool turkish = true) => Program.Suggest(new SignSuggestionInput(report.Build(), road, null, turkish));

        private static bool Skips(SignSuggestionResult result, SkipReason reason) => !result.HasSuggestion && result.SkipReason == reason;

        private static bool Matches(SignSuggestionResult result, SignTemplate template, RoadTheme theme, CarrierType carrier)
        {
            return result.HasSuggestion && result.SuggestedConfig.Template == template && result.SuggestedConfig.Theme == theme && result.SuggestedConfig.Carrier == carrier;
        }

        private static string Rows(SignSuggestionResult result) => result.HasSuggestion ? string.Join(", ", result.SuggestedConfig.Destinations) : result.ToString();

        private static string Structure(SignSuggestionResult result)
        {
            var config = result.SuggestedConfig;
            return config?.Template == SignTemplate.StructureInfo ? $"{config.StructureFigure} {config.StructureName} {config.StructureLength}" : result.ToString();
        }

        /// <summary>"DownLane x2 [O-4] Ankara | ExitRight x1 &lt;UrbanWhite&gt; Kadıköy"</summary>
        internal static string Panels(SignSuggestionResult result)
        {
            if (!result.HasSuggestion || result.SuggestedConfig.Template != SignTemplate.LaneOverhead)
                return result.ToString();
            return string.Join(" | ", result.SuggestedConfig.Panels.Select(p => $"{p.ArrowType} x{p.LaneSpan} " + string.Join(" ", p.Blocks.Select(Describe))));
        }

        private static string Describe(SignContentBlock block)
        {
            var parts = new List<string> { block.BoxTheme.HasValue ? $"<{block.BoxTheme}>" : "", block.RoadCode.Length > 0 ? $"[{block.RoadCode}]" : "", string.Join(", ", block.Destinations) };
            return string.Join(" ", parts.Where(p => p.Length > 0));
        }
    }
}
