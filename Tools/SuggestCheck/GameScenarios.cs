using System;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Topology;
using static TurkishSignBuilder.Tools.TestReport;

namespace TurkishSignBuilder.Tools
{
    /// <summary>v1.2.0 oyun testinin günlüğündeki gerçek okumalar.</summary>
    internal static class GameScenarios
    {
        public static void Run()
        {
            Console.WriteLine("Readings from the game:");
            var connector = Scenarios.Ask(new TestReport(DecisionKind.Diverge, 114, "E5 (İST)", highway: true, lanes: 4)
                .Exit(TurnDirection.SlightRight, ExitRole.Ramp, "Washington Highway", true, 2, District("Doğukent", 935, landing: true), Outside("Haddon", 7161, detour: true), Outside("Alnwick", 10553, highway: true),
                    Outside("Asaph", 11663, highway: true), Outside("Golinda", 13395, highway: true), District("Gerdaniye", 958, landing: true, detour: true), District("Batı Pafistan", 1763, landing: true), Road("Willow Street", 935, landing: true),
                    Road("Washington Highway", 114, highway: true), Tunnel(null, 1654, 113), Bridge(null, 776, 467), Bridge("Fevziye Köprüsü", 1338, 367, custom: true))
                .Exit(TurnDirection.Straight, ExitRole.Mainline, "E5 (İST)", true, 2, Outside("Haddon", 6463, highway: true), District("Gerdaniye", 354), Road("Brook Highway", 2409, detour: true, highway: true)), OneWay(4));
            Program.Report("three cities behind a ramp do not hide the district it leads to", Scenarios.Panels(connector) == "DownLane x2 [E5] Haddon, Gerdaniye | ExitRight x2 Alnwick, Asaph <UrbanWhite> Doğukent", Scenarios.Panels(connector));

            var ramp = Scenarios.Ask(new TestReport(DecisionKind.Diverge, 50, "E5 (İST)", highway: true, lanes: 4)
                .Exit(TurnDirection.SlightRight, ExitRole.Ramp, "E6 (İZM)", true, 1, Outside("Haddon", 11478, detour: true), Outside("Alnwick", 14280, highway: true), District("Ali Paşa", 2226), Road("E6 (İZM)", 50, custom: true, highway: true))
                .Exit(TurnDirection.Straight, ExitRole.Mainline, "E5 (İST)", true, 3, Outside("Haddon", 779, highway: true)), OneWay(4));
            Program.Report("both roads show their own code", Scenarios.Panels(ramp) == "DownLane x3 [E5] Haddon | ExitRight x1 [E6] Alnwick, Ali Paşa, İZM", Scenarios.Panels(ramp));

            var far = Scenarios.Ask(new TestReport(DecisionKind.Diverge, 1984, "E5 (İST)", highway: true, lanes: 4)
                .Exit(TurnDirection.SlightRight, ExitRole.Ramp, "Brook Highway", true, 2, Outside("Haddon", 6966, detour: true), Outside("Alnwick", 14766), Road("Brook Highway", 1984, highway: true))
                .Exit(TurnDirection.Straight, ExitRole.Mainline, "E5 (İST)", true, 2, Outside("Haddon", 6039), District("Ataman", 2208)), OneWay(4));
            Program.Report("two kilometres before the exit there is a distance sign", far.SuggestedConfig?.Template == SignTemplate.DistanceKm && far.SuggestedConfig.RoadCode == "E5"
                && far.SuggestedConfig.Destinations.SequenceEqual(new[] { "Ataman 2", "Haddon 6", "Alnwick 15" }), far.SuggestedConfig);

            var edge = Scenarios.Ask(new TestReport(DecisionKind.OutsideConnection, 129, "E5 (İST)", highway: true, lanes: 2).Ahead(Outside("Haddon", 129)), OneWay(2));
            Program.Report("the last metres of the map get no sign", !edge.HasSuggestion, edge);

            CloverleafAndStreets();
        }

        /// <summary>v2.0.0 (8B) oyun testinin günlüğü; kolların hiçbirinde görünmeyenler, güven puanından boş oldukları anlaşılan kollardır.</summary>
        private static void CloverleafAndStreets()
        {
            // 01:22:38: ana hattın bütün hedefleri rampadan daha kısaydı; ana hat levhadan düşmüş, tek bölmeli L konsol kalmıştı.
            var cloverleaf = Scenarios.Ask(new TestReport(DecisionKind.Diverge, 87, "Kent Highway", highway: true, lanes: 2)
                .Exit(TurnDirection.SlightRight, ExitRole.Ramp, "Hickory Highway", true, 1, Outside("Jamesport", 4000, highway: true), Outside("Barnegat Light", 5000, highway: true), Outside("Hawthorn", 6000, highway: true))
                .Exit(TurnDirection.Straight, ExitRole.Mainline, "Kent Highway", true, 1, Outside("Jamesport", 9000, detour: true, highway: true)), OneWay(2));
            Program.Report("both sides of the cloverleaf get a panel for the mainline", cloverleaf.SuggestedConfig?.Carrier == CarrierType.FullGantry
                && Scenarios.Panels(cloverleaf) == "DownLane x1 Kent Highway | ExitRight x1 Jamesport, Barnegat Light, Hawthorn", Scenarios.Panels(cloverleaf));

            // 01:26:06 ve 01:26:14: aynı caddede dış bağlantı bir kavşakta sağda, sonrakinde düzdü; zemin beyazdan maviye dönmüştü.
            var targets = new[] { Outside("Jamesport", 4000, highway: true), Outside("Barnegat Light", 5000, highway: true) };
            var right = Scenarios.Ask(new TestReport(DecisionKind.Junction, 141, "Spruce Street", lanes: 2, opposing: 2)
                .Exit(TurnDirection.Right, ExitRole.Ordinary, "Kent Street", false, 1, targets).Exit(TurnDirection.Straight, ExitRole.Ordinary, "Spruce Street", false, 2), TwoWay(2));
            var straight = Scenarios.Ask(new TestReport(DecisionKind.Junction, 104, "Spruce Street", lanes: 2, opposing: 2)
                .Exit(TurnDirection.Straight, ExitRole.Ordinary, "Spruce Street", false, 2, targets).Exit(TurnDirection.Left, ExitRole.Ordinary, "Pearl Street", false, 1), TwoWay(2));
            Program.Report("the same street keeps its white ground from junction to junction", new[] { right, straight }.All(r => r.SuggestedConfig?.Theme == RoadTheme.UrbanWhite), straight);
            Program.Report("the left turn into a street without destinations stays on the sign", Scenarios.Panels(straight) == "LeftTurn x1 Pearl Street | Straight x1 <StateRoadBlue> Jamesport, Barnegat Light", Scenarios.Panels(straight));

            // 01:33:46: 2 şeritli yaklaşım, üç kol; sürücünün kendi caddesi olan düz kol düşmüştü.
            var roundabout = Scenarios.Ask(new TestReport(DecisionKind.Roundabout, 40, "Valley Street", lanes: 2, opposing: 2)
                .Exit(TurnDirection.Right, ExitRole.Ordinary, "Kent Street", false, 1, targets).Exit(TurnDirection.Straight, ExitRole.Ordinary, "Valley Street", false, 2)
                .Exit(TurnDirection.Left, ExitRole.Ordinary, "Evergreen Street", false, 1, Road("Evergreen Street", 40)).Exit(TurnDirection.UTurn, ExitRole.Ordinary, "Valley Street", false, 2), TwoWay(2));
            Program.Report("a roundabout shows all three ways at the roadside", roundabout.SuggestedConfig?.Carrier == CarrierType.TwinPost
                && Scenarios.Panels(roundabout) == "LeftTurn x1 Evergreen Street | Straight x1 Valley Street | RightTurn x1 <StateRoadBlue> Jamesport, Barnegat Light", Scenarios.Panels(roundabout));
        }
    }
}
