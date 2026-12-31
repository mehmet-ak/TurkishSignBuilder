using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Suggestion;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Sahnedeki tabelalardan hangilerinin aynı yolda ve aynı sürücüye baktığı; tünel adları. Sürücü 1 numaralı kenarda kuzeye gider.</summary>
    internal static class NearbyRoadChecks
    {
        private static readonly Vec3 s_North = new Vec3(0, 0, 1), s_South = new Vec3(0, 0, -1), s_East = new Vec3(1, 0, 0);

        public static void Run()
        {
            ParallelRoads();
            Junctions();
            Curves();
            TunnelNames();
            Drafts();
        }

        /// <summary>Bölünmüş otoyol: gidiş x = 0'da kuzeye, dönüş x = -14'te güneye; x = 14'te kuzeye giden paralel yol.</summary>
        private static void ParallelRoads()
        {
            Console.WriteLine("23. Nearby signs: the same road and the same driver only");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 200);
            city.Node(3, 0, 400);
            city.Node(4, -14, 400);
            city.Node(5, -14, 0);
            city.Node(6, 14, 0);
            city.Node(7, 14, 400);
            city.Highway(1, 1, 2, "O-4", 3);
            city.Highway(2, 2, 3, "O-4", 3);
            city.Highway(3, 4, 5, "O-4", 3);
            city.Highway(4, 6, 7, "Yan Yol", 3);
            var track = Trace(city, 1, 0.75f); // z = 150
            string Find(Vec3 position, Vec3 forward) => Describe(track, TestReport.OneWay(3), position, forward);

            Is("ahead and behind, across a segment border", Find(new Vec3(0, 0, 210), s_North) == "60" && Find(new Vec3(0, 0, 110), s_North) == "-40", Find(new Vec3(0, 0, 210), s_North));
            Is("the opposite carriageway", Find(new Vec3(-14, 0, 160), s_South) == "", Find(new Vec3(-14, 0, 160), s_South));
            Is("a parallel road in the same direction", Find(new Vec3(14, 0, 160), s_North) == "", Find(new Vec3(14, 0, 160), s_North));
            Is("a sign on this road turned to the other side", Find(new Vec3(0, 0, 160), s_South) == "", Find(new Vec3(0, 0, 160), s_South));
            Is("a sign facing a crossing road", Find(new Vec3(0, 0, 160), s_East) == "", Find(new Vec3(0, 0, 160), s_East));
            Is("a road on the bridge above", Find(new Vec3(0, 8, 160), s_North) == "", Find(new Vec3(0, 8, 160), s_North));
            Is("a slightly turned sign still counts", Find(new Vec3(0, 0, 160), new Vec3(0.5f, 0, 0.87f)) == "10", Find(new Vec3(0, 0, 160), new Vec3(0.5f, 0, 0.87f)));
            Is("beyond the range", Find(new Vec3(0, 0, 260), s_North) == "", Find(new Vec3(0, 0, 260), s_North));

            // Tek yolun iki yönü: eksen ortaktır, sürücüyü yalnızca levhanın yönü ayırır.
            var street = new TestCity();
            street.Node(1, 0, 0);
            street.Node(2, 0, 200);
            street.Road(1, 1, 2, "Lale Caddesi", 2, 2);
            string Both(bool forward) => string.Join(",", NearbySigns.Find(Trace(street, 1, 0.5f, forward), TestReport.TwoWay(2), new[] { Pose(new Vec3(0, 0, 120), s_North), Pose(new Vec3(0, 0, 90), s_South) }).Select(s => $"{s.Distance:0}"));
            Is("on a two-way street each driver sees only the own sign", Both(true) == "20" && Both(false) == "10", Both(true) + " / " + Both(false));

            var near = NearbySigns.Find(track, TestReport.OneWay(3), new[] { Pose(new Vec3(14, 0, 160), s_North), Pose(new Vec3(-14, 0, 160), s_South) });
            var report = new TestReport(DecisionKind.None, 2500, "O-4", highway: true, lanes: 3).Ahead(TestReport.Outside("Bolu", 7000));
            var free = Program.Suggest(new SignSuggestionInput(report.Build(), TestReport.OneWay(3), near));
            var own = NearbySigns.Find(track, TestReport.OneWay(3), new[] { Pose(new Vec3(0, 0, 200), s_North) });
            var blocked = Program.Suggest(new SignSuggestionInput(report.Build(), TestReport.OneWay(3), own));
            Is("signs of the neighbouring roads do not block a suggestion, the own one does", free.HasSuggestion && blocked.SkipReason == SkipReason.DuplicateNearbySign, $"{free} / {blocked}");
        }

        private static void Junctions()
        {
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 100);
            city.Node(3, 0, 200);
            city.Node(4, 0, 300);
            city.Node(5, 100, 200);
            city.Node(6, 60, 0);
            city.Highway(1, 2, 3, "O-4", 3);
            city.Highway(2, 1, 2, "O-4", 2);
            city.Highway(3, 3, 4, "O-4", 2);
            city.Highway(4, 3, 5, null, 1);
            city.Highway(5, 6, 2, null, 1); // Katılım rampası.
            var track = Trace(city, 1, 0.5f); // z = 150
            string Find(float x, float z) => Describe(track, TestReport.OneWay(3), new Vec3(x, 0, z), s_North);
            Is("a sign before a merge is still on the road", Find(0, 90) == "-60", Find(0, 90));
            Is("a sign beyond the exit belongs to the next decision", Find(0, 225) == "", Find(0, 225));
            Is("so does one before the previous exit", Describe(Trace(city, 3, 0.3f), TestReport.OneWay(2), new Vec3(0, 0, 180), s_North) == "", "z = 180");

            var ring = new TestCity();
            ring.Node(1, 0, 0);
            ring.Node(2, 0, 50).IsRoundabout = true;
            ring.Node(3, 0, 100);
            ring.Road(1, 1, 2, "Lale Caddesi");
            ring.Road(2, 2, 3, "Lale Caddesi");
            Is("nor beyond a roundabout", Describe(Trace(ring, 1, 0.5f), TestReport.TwoWay(1), new Vec3(0, 0, 60), s_North) == "", "z = 60");
        }

        /// <summary>40 m yarıçaplı dönemeç: uzaklık kiriş değil yay boyunca ölçülür.</summary>
        private static void Curves()
        {
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 40, 40);
            city.Road(1, 1, 2, null, 1, 0, startAngle: 0, endAngle: 90);
            IReadOnlyList<Vec3> Arc(int _) => Enumerable.Range(0, 21).Select(i => new Vec3(40 - 40 * (float)Math.Cos(i * Math.PI / 40), 0, 40 * (float)Math.Sin(i * Math.PI / 40))).ToList();
            var track = RoadTrack.Trace(city, new GraphQuery(1, 0, true), Arc, NearbySigns.Range);
            var end = NearbySigns.Find(track, TestReport.OneWay(1), new[] { Pose(new Vec3(40, 0, 40), s_East) }).SingleOrDefault();
            Is("on a curve the distance follows the road", Math.Abs(end.Distance - 62.8f) < 0.2f, end.Distance);
        }

        private static void TunnelNames()
        {
            Console.WriteLine("24. Tunnel names:");
            Is("a name given to the segment itself", TunnelName.Find(" Hereke ", "E5 (İST)", false) == "Hereke", "Hereke");
            Is("a road that is nothing but the tunnel", TunnelName.Find(null, "Avrasya", true) == "Avrasya", "Avrasya");
            Is("a road called a tunnel", new[] { "Bolu Dağı Tüneli", "BOLU TÜNELİ", "Lincoln Tunnel" }.All(n => TunnelName.Find(null, n, false) == n), "Tüneli");
            Is("the name of the road through it is not the tunnel's", new[] { "E5 (İST)", "Tünel Caddesi", null }.All(n => TunnelName.Find(null, n, false) == null), "E5");

            // Adsız tünelde genel ad, panelin dilindedir.
            foreach (var (turkish, expected) in new[] { (true, "Tünel"), (false, "Tunnel") })
            {
                var report = new TestReport(DecisionKind.None, 2500, "E5 (İST)", highway: true, lanes: 2).Ahead(TestReport.Tunnel(null, 100, 380));
                var result = Program.Suggest(new SignSuggestionInput(report.Build(), TestReport.OneWay(2), null, turkish));
                Is($"without a name it says {expected}", result.SuggestedConfig?.StructureName == expected, result);
            }
        }

        private static void Drafts()
        {
            Console.WriteLine("25. Changing the template before confirming:");
            var report = new TestReport(DecisionKind.Diverge, 100, "O-4", highway: true, lanes: 3)
                .Exit(TurnDirection.SlightRight, ExitRole.Ramp, null, true, 1, TestReport.District("Kadıköy", 700, landing: true))
                .Exit(TurnDirection.Straight, ExitRole.Mainline, "O-4", true, 2, TestReport.Outside("Ankara", 9000));
            var config = Scenarios.Ask(report, TestReport.OneWay(3)).SuggestedConfig;
            Is("the other templates are not empty", config.Destinations.SequenceEqual(new[] { "Ankara", "Kadıköy" }) && config.PlaceName == "Ankara", config);
            var distance = config.Clone();
            distance.Template = SignTemplate.DistanceKm;
            SignValidity.Check(new SignSuggestionInput(report.Build(), TestReport.OneWay(3)), distance);
        }

        private static RoadTrack Trace(TestCity city, int edge, float t, bool forward = true)
        {
            IReadOnlyList<Vec3> Axis(int id)
            {
                var road = city.Edges.Single(e => e.Id == id);
                return new[] { road.Start, road.End }.Select(n => city.Nodes.Single(x => x.Id == n).Position).ToList();
            }

            return RoadTrack.Trace(city, new GraphQuery(edge, t, forward), Axis, NearbySigns.Range);
        }

        private static SignPose Pose(Vec3 position, Vec3 forward) => new SignPose(position, forward, SignTemplate.DistanceKm);

        private static string Describe(RoadTrack track, RoadProfile road, Vec3 position, Vec3 forward)
        {
            return string.Join(",", NearbySigns.Find(track, road, new[] { Pose(position, forward) }).Select(s => FormattableString.Invariant($"{s.Distance:0}")));
        }

        private static void Is(string title, bool passed, object actual) => Program.Report(title, passed, actual);
    }
}
