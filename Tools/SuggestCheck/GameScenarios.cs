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
                .Exit(TurnDirection.SlightRight, ExitRole.Ramp, "Washington Highway", true, 2, District("Doğukent", 935, landing: true), Outside("Haddon", 7161, detour: true), Outside("Alnwick", 10553),
                    Outside("Asaph", 11663), Outside("Golinda", 13395), District("Gerdaniye", 958, landing: true, detour: true), District("Batı Pafistan", 1763, landing: true), Road("Willow Street", 935, landing: true),
                    Road("Washington Highway", 114, highway: true), Tunnel(null, 1654, 113), Bridge(null, 776, 467), Bridge("Fevziye Köprüsü", 1338, 367, custom: true))
                .Exit(TurnDirection.Straight, ExitRole.Mainline, "E5 (İST)", true, 2, Outside("Haddon", 6463), District("Gerdaniye", 354), Road("Brook Highway", 2409, detour: true, highway: true)), OneWay(4));
            Program.Report("three cities behind a ramp do not hide the district it leads to", Scenarios.Panels(connector) == "DownLane x2 [E5] Haddon, Gerdaniye | ExitRight x2 Alnwick, Asaph, Doğukent", Scenarios.Panels(connector));

            var ramp = Scenarios.Ask(new TestReport(DecisionKind.Diverge, 50, "E5 (İST)", highway: true, lanes: 4)
                .Exit(TurnDirection.SlightRight, ExitRole.Ramp, "E6 (İZM)", true, 1, Outside("Haddon", 11478, detour: true), Outside("Alnwick", 14280), District("Ali Paşa", 2226), Road("E6 (İZM)", 50, custom: true, highway: true))
                .Exit(TurnDirection.Straight, ExitRole.Mainline, "E5 (İST)", true, 3, Outside("Haddon", 779)), OneWay(4));
            Program.Report("both roads show their own code", Scenarios.Panels(ramp) == "DownLane x3 [E5] Haddon | ExitRight x1 [E6] Alnwick, Ali Paşa, İZM", Scenarios.Panels(ramp));

            var far = Scenarios.Ask(new TestReport(DecisionKind.Diverge, 1984, "E5 (İST)", highway: true, lanes: 4)
                .Exit(TurnDirection.SlightRight, ExitRole.Ramp, "Brook Highway", true, 2, Outside("Haddon", 6966, detour: true), Outside("Alnwick", 14766), Road("Brook Highway", 1984, highway: true))
                .Exit(TurnDirection.Straight, ExitRole.Mainline, "E5 (İST)", true, 2, Outside("Haddon", 6039), District("Ataman", 2208)), OneWay(4));
            Program.Report("two kilometres before the exit there is a distance sign", far.SuggestedConfig?.Template == SignTemplate.DistanceKm && far.SuggestedConfig.RoadCode == "E5"
                && far.SuggestedConfig.Destinations.SequenceEqual(new[] { "Ataman 2", "Haddon 6", "Alnwick 15" }), far.SuggestedConfig);

            var edge = Scenarios.Ask(new TestReport(DecisionKind.OutsideConnection, 129, "E5 (İST)", highway: true, lanes: 2).Ahead(Outside("Haddon", 129)), OneWay(2));
            Program.Report("the last metres of the map get no sign", !edge.HasSuggestion, edge);
        }
    }
}
