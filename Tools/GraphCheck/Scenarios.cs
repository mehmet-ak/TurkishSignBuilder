using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Sürücü her senaryoda, aksi yazmadıkça, 1 numaralı kenarda kuzeye gider.</summary>
    internal static class Scenarios
    {
        private const RoadEdgeFlags Tunnel = RoadEdgeFlags.Tunnel, Bridge = RoadEdgeFlags.Bridge, Ring = RoadEdgeFlags.Roundabout;

        public static void Run()
        {
            HighwayExit();
            HighwayFork();
            UrbanJunction();
            OneWayStreets();
            RingRoundabout();
            NodeRoundabout();
            Structures();
            ViaductToBridge();
            DistrictBorder();
            LandingDistrict();
            LandingStreet();
            DeadEnd();
            Cloverleaf();
            LongHighway();
            WindingRoad();
            NearJunction();
            MergesAndRoadChanges();
            TurnRestrictions();
            EdgeCases();
        }

        private static void HighwayExit()
        {
            Title("1. Highway exit ramp");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 600);
            city.Outside(3, 0, 1800, "Ankara");
            city.Node(4, 80, 800);
            city.Node(5, 200, 850);
            city.Node(6, 200, 1200);
            city.Node(7, 200, 500);
            city.Highway(1, 1, 2, "O-4", 3);
            city.Highway(2, 2, 3, "O-4", 3);
            city.Highway(3, 2, 4, null, 1, startAngle: 5, endAngle: 60); // Oyundaki gibi ana hattan küçük açıyla ayrılır.
            city.Highway(4, 4, 5, null, 1, startAngle: 60, endAngle: 80);
            city.Road(5, 5, 6, "Bağdat Caddesi", district: "Kadıköy");
            city.Road(6, 5, 7, "Bağdat Caddesi", district: "Kadıköy");

            var report = Analyze(city, 0.5f);
            Is("decision is a diverge 300 m ahead", report.Decision == DecisionKind.Diverge && Near(report.DecisionDistance, 300) && report.DecisionNode == 2, report);
            Is("exits are the ramp on the right and the mainline straight on", Directions(report, TurnDirection.SlightRight, TurnDirection.Straight), report);
            var ramp = report.Exits[0];
            Is("roles are ramp and mainline", ramp.Role == ExitRole.Ramp && report.Exits[1].Role == ExitRole.Mainline, report);
            var toStreet = 300 + ramp.Step.Edge.Length + (float)Math.Sqrt(120 * 120 + 50 * 50);
            Is("unnamed ramp leads to the named street and the district", ramp.RoadName == null
                && Has(ramp, DestinationKind.NamedRoad, "Bağdat Caddesi", toStreet) && Has(ramp, DestinationKind.District, "Kadıköy", toStreet), report);
            Is("it leaves the city as a highway", report.Exits[1].Destinations[0].IsHighway && !ramp.Destinations.Any(d => d.Kind == DestinationKind.OutsideConnection), report);
            Is("mainline leads out of the city at 1500 m", Has(report.Exits[1], DestinationKind.OutsideConnection, "Ankara", 1500) && report.Exits[1].Destinations.Count == 1, report);
        }

        private static void HighwayFork()
        {
            Title("2. Highway fork");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 500);
            city.Outside(3, -300, 1400, "Edirne");
            city.Outside(4, 300, 1400, "İzmir");
            city.Highway(1, 1, 2, "O-7", 4);
            city.Highway(2, 2, 3, "O-3", 2);
            city.Highway(3, 2, 4, "O-5", 2);

            var report = Analyze(city, 0);
            Is("both branches are slight turns of equal rank", report.Decision == DecisionKind.Diverge
                && Directions(report, TurnDirection.SlightRight, TurnDirection.SlightLeft) && report.Exits.All(e => e.Role == ExitRole.Fork), report);
            Is("each branch has its own outside connection", Names(report.Exits[0], DestinationKind.OutsideConnection) == "İzmir" && Names(report.Exits[1], DestinationKind.OutsideConnection) == "Edirne", report);
        }

        private static void UrbanJunction()
        {
            Title("3. Four-way urban junction");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 200);
            city.Node(3, 0, 500);
            city.Node(4, 300, 200);
            city.Node(5, -300, 200);
            city.Road(1, 1, 2, "Atatürk Caddesi", district: "Merkez");
            city.Road(2, 3, 2, "Atatürk Caddesi", district: "Bahçelievler"); // Ters çizilmiş kenar.
            city.Road(3, 2, 4, "Cumhuriyet Caddesi", district: "Çankaya");
            city.Road(4, 2, 5, "İnönü Bulvarı", district: "Merkez");

            var report = Analyze(city, 0.25f);
            Is("right, straight and left exits, no way back", report.Decision == DecisionKind.Junction && Near(report.DecisionDistance, 150)
                && Directions(report, TurnDirection.Right, TurnDirection.Straight, TurnDirection.Left), report);
            Is("each exit has its district and street", Has(report.Exits[0], DestinationKind.District, "Çankaya", 150) && Has(report.Exits[0], DestinationKind.NamedRoad, "Cumhuriyet Caddesi", 150)
                && Has(report.Exits[1], DestinationKind.District, "Bahçelievler", 150) && Has(report.Exits[2], DestinationKind.NamedRoad, "İnönü Bulvarı", 150), report);
            Is("the driver's own road and district are not destinations", report.Exits.All(e => e.Destinations.All(d => d.Name != "Atatürk Caddesi" && d.Name != "Merkez")), report);

            var opposite = Program.Analyze(city, new GraphQuery(1, 0.25f, forward: false));
            Is("the other direction looks the other way", opposite.Decision == DecisionKind.DeadEnd && Near(opposite.DecisionDistance, 50), opposite);
        }

        private static void OneWayStreets()
        {
            Title("4. Junction with one-way streets");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 200);
            city.Node(3, 0, 400);
            city.Node(4, 200, 200);
            city.Node(5, -200, 200);
            city.Road(1, 1, 2, "Ana Cadde");
            city.Road(2, 2, 3, "Ana Cadde");
            city.Road(3, 4, 2, "Doğu Sokak", 1, 0); // Kavşağa doğru akar.
            city.Road(4, 5, 2, "Batı Sokak", 0, 1); // Kavşaktan uzağa akar.

            var report = Analyze(city, 0.5f);
            Is("the street flowing towards the junction is not an exit", Directions(report, TurnDirection.Straight, TurnDirection.Left) && report.Exits.All(e => e.RoadName != "Doğu Sokak"), report);
            Is("the exit against the drawing direction is one-way", report.Exits[1].RoadName == "Batı Sokak" && report.Exits[1].IsOneWay, report);
            var wrongWay = Program.Analyze(city, new GraphQuery(3, 0.5f, forward: false));
            Is("a question against the traffic is flagged", wrongWay.Has(RoadAheadFlags.WrongWay) && wrongWay.Exits.Count == 0, wrongWay);
        }

        /// <summary>Yarıçapı 30 m, saat yönünün tersine dönen dört kollu halka; güney kolu 1 numaralı kenardır.</summary>
        private static TestCity CreateRing()
        {
            var city = new TestCity();
            city.Node(1, 0, -230);
            city.Node(11, 0, -30);
            city.Node(12, 30, 0);
            city.Node(13, 0, 30);
            city.Node(14, -30, 0);
            city.Node(2, 230, 0);
            city.Node(3, 0, 230);
            city.Node(4, -230, 0);
            city.Road(1, 1, 11, "Güney Caddesi");
            city.Road(2, 12, 2, "Doğu Caddesi", district: "Doğu Mahallesi");
            city.Road(3, 13, 3, "Kuzey Caddesi");
            city.Road(4, 14, 4, "Batı Caddesi");
            const float quarter = 47.1f;
            city.Road(21, 11, 12, null, 1, 0, Ring, length: quarter, startAngle: 90, endAngle: 0);
            city.Road(22, 12, 13, null, 1, 0, Ring, length: quarter, startAngle: 0, endAngle: -90);
            city.Road(23, 13, 14, null, 1, 0, Ring, length: quarter, startAngle: -90, endAngle: 180);
            city.Road(24, 14, 11, null, 1, 0, Ring, length: quarter, startAngle: 180, endAngle: 90);
            return city;
        }

        private static void RingRoundabout()
        {
            Title("5. Roundabout drawn as a ring");
            var report = Analyze(CreateRing(), 0.5f);
            Is("the ring is one junction with right, straight, left and U-turn", report.Decision == DecisionKind.Roundabout && report.DecisionNode == 11 && Near(report.DecisionDistance, 100)
                && Directions(report, TurnDirection.Right, TurnDirection.Straight, TurnDirection.Left, TurnDirection.UTurn), report);
            Is("names follow the directions", string.Join(",", report.Exits.Select(e => e.RoadName.Split(' ')[0])) == "Doğu,Kuzey,Batı,Güney", report);
            Is("exit distances include the way around the ring", Enumerable.Range(0, 4).All(i => Near(report.Exits[i].Distance, 100 + 47.1f * (i + 1))), report);
            Is("no exit collects the names behind the other exits", report.Exits.Take(3).All(e => Names(e, DestinationKind.NamedRoad) == e.RoadName), report);

            var inside = Program.Analyze(CreateRing(), new GraphQuery(21, 0.5f, true));
            Is("a sign on the ring is inside the junction", inside.Has(RoadAheadFlags.InsideRoundabout) && inside.Has(RoadAheadFlags.NearJunction) && inside.Exits.Count == 4 && inside.DecisionDistance == 0, inside);
        }

        private static void NodeRoundabout()
        {
            Title("5b. The game's own single-node roundabout");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 200).IsRoundabout = true;
            city.Node(3, 0, 400);
            city.Node(4, 200, 200);
            city.Node(5, -200, 200);
            city.Road(1, 1, 2, "Güney Caddesi");
            city.Road(2, 2, 3, "Kuzey Caddesi");
            city.Road(3, 2, 4, "Doğu Caddesi");
            city.Road(4, 2, 5, "Batı Caddesi");
            var report = Analyze(city, 0.5f);
            Is("same exits as the ring", report.Decision == DecisionKind.Roundabout && Directions(report, TurnDirection.Right, TurnDirection.Straight, TurnDirection.Left, TurnDirection.UTurn), report);
        }

        private static void Structures()
        {
            Title("6. Tunnel and viaduct in several segments");
            var city = new TestCity();
            float[] ends = { 0, 400, 700, 1100, 1350, 1500, 1620, 1700, 2200 };
            for (var i = 0; i < ends.Length; i++)
                city.Node(i + 1, 0, ends[i]);
            var flags = new[] { RoadEdgeFlags.None, Tunnel, Tunnel, Tunnel, RoadEdgeFlags.None, Bridge, Bridge, RoadEdgeFlags.None };
            for (var i = 0; i < flags.Length; i++)
                city.Highway(i + 1, i + 1, i + 2, (flags[i] & Bridge) != 0 ? null : "O-4", flags: flags[i]);
            city.Edges[2].StructureName = "Bolu Dağı Tüneli"; // Ad yalnızca ortadaki parçada.
            city.Edges[5].StructureName = city.Edges[6].StructureName = "Mavi Köprü";

            var report = Analyze(city, 0.25f);
            var tunnel = report.Ahead.Single(d => d.Kind == DestinationKind.Tunnel);
            var viaduct = report.Ahead.Single(d => d.Kind == DestinationKind.Bridge);
            Is("tunnel starts in 300 m and is 950 m long", Near(tunnel.Distance, 300) && Near(tunnel.Length, 950) && tunnel.Name == "Bolu Dağı Tüneli", report);
            Is("viaduct starts in 1400 m and is 200 m long", Near(viaduct.Distance, 1400) && Near(viaduct.Length, 200) && viaduct.Name == "Mavi Köprü" && report.Ahead.Count == 2, report);
            city.Edges[5].RoadName = city.Edges[6].RoadName = "Mavi Köprü Yolu";
            var renamed = Program.Analyze(city, new GraphQuery(1, 0.25f, true) { MaxDistance = 3000 });
            Is("a different road name on the bridge does not end the road", renamed.Decision == DecisionKind.DeadEnd && Near(renamed.DecisionDistance, 2100), renamed);

            var inside = Program.Analyze(city, new GraphQuery(3, 0.5f, true)).Ahead.Single(d => d.Kind == DestinationKind.Tunnel);
            Is("inside the tunnel the remaining length is given", inside.Distance == 0 && Near(inside.Length, 450), inside);
            var near = Program.Analyze(city, new GraphQuery(1, 0, true) { MaxDistance = 600 }).Ahead.Single();
            Is("the length is not cut by the search distance", Near(near.Distance, 400) && Near(near.Length, 950), near);
        }

        /// <summary>Viyadükteki sürücü, ilerideki gerçek köprünün henüz üstünde değildir.</summary>
        private static void ViaductToBridge()
        {
            Title("6b. Viaduct leading to a real bridge");
            var city = new TestCity();
            float[] ends = { 0, 400, 700, 1000, 1200, 2600 };
            for (var i = 0; i < ends.Length; i++)
                city.Node(i + 1, 0, ends[i]);
            const RoadEdgeFlags asset = Bridge | RoadEdgeFlags.BridgeAsset;
            var flags = new[] { Bridge, asset, asset, Bridge, RoadEdgeFlags.None };
            for (var i = 0; i < flags.Length; i++)
                city.Highway(i + 1, i + 1, i + 2, "O-4", flags: flags[i]);

            string Bridges(RoadAheadReport report) => string.Join(" | ", report.Ahead.Where(d => d.Kind == DestinationKind.Bridge).Select(d => $"{d.Name ?? "?"} @{d.Distance:0} L{d.Length:0}{(d.IsBridgeAsset ? " real" : "")}"));
            var report = Analyze(city, 0.5f);
            Is("the bridge starts where the viaduct ends and has its own length", Bridges(report) == "? @0 L200 | ? @200 L600 real | ? @800 L200", report);
            city.Edges[2].StructureName = "Emerald Bridge";
            Is("a name on one part of it belongs to all of it", Bridges(Analyze(city, 0.5f)) == "? @0 L200 | Emerald Bridge @200 L600 real | ? @800 L200", Bridges(Analyze(city, 0.5f)));
            city.Edges[0].StructureName = city.Edges[1].StructureName = "Emerald Bridge";
            Is("an approach with the same name is part of it", Bridges(Analyze(city, 0.5f)) == "Emerald Bridge @0 L800 real | ? @800 L200", Bridges(Analyze(city, 0.5f)));
        }

        private static void DistrictBorder()
        {
            Title("7. District border on a straight road");
            var city = new TestCity();
            for (var i = 0; i < 6; i++)
                city.Node(i + 1, 0, i * 200);
            city.Road(1, 1, 2, "D.100", district: "Kartal");
            city.Road(2, 2, 3, "D.100").Districts = new DistrictPair("Kartal", "Pendik"); // Sınır boyunca.
            city.Road(3, 3, 4, "D.100", district: "Pendik");
            city.Road(4, 4, 5, "D.100");
            city.Road(5, 5, 6, "D.100", district: "Tuzla");

            var report = Analyze(city, 0.5f);
            Is("districts are entered in order, without a junction", report.Ahead.Count == 2 && report.Ahead[0].Name == "Pendik" && Near(report.Ahead[0].Distance, 300)
                && report.Ahead[1].Name == "Tuzla" && Near(report.Ahead[1].Distance, 700), report);
        }

        /// <summary>Oyundaki Oak Crest durumu: otoyol ilçenin içinden geçer, rampa aynı ilçenin sokağına iner.</summary>
        private static void LandingDistrict()
        {
            Title("7b. Exit into the district the highway runs through");
            TestCity Create(DistrictPair highway, string firstStreet)
            {
                var city = new TestCity();
                city.Node(1, 0, 0);
                city.Node(2, 0, 200);
                city.Outside(3, 0, 1900, "Califon");
                city.Node(4, 60, 400);
                city.Node(5, 120, 600);
                city.Node(6, 320, 600);
                city.Node(7, 520, 600);
                city.Node(8, 520, 900);
                city.Highway(1, 1, 2, "Applegate", 4).Districts = highway;
                city.Highway(2, 2, 3, "Applegate", 3).Districts = highway;
                // Rampa, sokağa inmeden önce otoyol olarak başka bir ilçenin üstünden geçer.
                city.Highway(3, 2, 4, "Hickory", 1).Districts = highway;
                city.Highway(4, 4, 5, "Hickory", 1).Districts = new DistrictPair("Blackbird Creek", "Blackbird Creek");
                city.Road(5, 5, 6, "Highland Street", district: firstStreet);
                city.Road(6, 6, 7, "Highland Street", district: "Oak Crest");
                city.Road(7, 7, 8, "Sunset Street", district: "Moonlight Crest");
                return city;
            }

            foreach (var (title, highway) in new[] { ("inside", new DistrictPair("Oak Crest", "Oak Crest")), ("along the border of", new DistrictPair(null, "Oak Crest")) })
            {
                var report = Analyze(Create(highway, "Oak Crest"), 0);
                var ramp = report.Exits[0];
                Is($"highway {title} the district: the ramp leads to that district first", ramp.Role == ExitRole.Ramp && ramp.Destinations[0].Name == "Oak Crest" && ramp.Destinations[0].IsLanding
                    && Near(ramp.Destinations[0].Distance, 200 + ramp.Step.Edge.Length * 2), report);
                Is("streets come before a district that is only passed on the highway", Names(ramp, DestinationKind.District) == "Oak Crest,Moonlight Crest,Blackbird Creek", report);
                Is("the mainline does not lead to it", Names(report.Exits[1], DestinationKind.District) == "" && Names(report.Exits[1], DestinationKind.OutsideConnection) == "Califon", report);
            }

            var gap = Analyze(Create(new DistrictPair("Oak Crest", "Oak Crest"), null), 0);
            Is("a first street outside any district does not hide it", gap.Exits[0].Destinations[0].Name == "Oak Crest" && gap.Exits[0].Destinations[0].IsLanding, gap);

            var borderStreet = Create(new DistrictPair(null, "Oak Crest"), "Oak Crest");
            borderStreet.Edges[4].Districts = new DistrictPair("Oak Crest", "Palmer Croft");
            var border = Analyze(borderStreet, 0);
            Is("a street on a border counts for both sides", Names(border.Exits[0], DestinationKind.District).StartsWith("Oak Crest,Palmer Croft"), border);

            var ends = Create(new DistrictPair("Oak Crest", "Oak Crest"), "Oak Crest");
            var last = Program.Analyze(ends, new GraphQuery(4, 0.5f, true));
            Is("the end of the ramp names the district it reaches", last.Decision == DecisionKind.RoadChange && Names(last.Exits[0], DestinationKind.District).StartsWith("Oak Crest"), last);

            var street = Program.Analyze(ends, new GraphQuery(5, 0.5f, true));
            Is("for a street the driver's own district is still no destination", street.Ahead.Concat(street.Exits.SelectMany(e => e.Destinations)).All(d => d.Name != "Oak Crest" && !d.IsLanding), street);
        }

        /// <summary>Rampa caddeye inmeden önce ve indikten sonra pek çok otoyola bağlanır; caddenin adı yine de öndedir.</summary>
        private static void LandingStreet()
        {
            Title("7c. Street the ramp comes down to");
            TestCity Create(string firstStreet)
            {
                var city = new TestCity();
                city.Node(1, 0, 0);
                city.Node(2, 0, 200);
                city.Outside(3, 0, 1900, "Califon");
                city.Highway(1, 1, 2, "Applegate", 4);
                city.Highway(2, 2, 3, "Applegate", 3);
                // Bağlantı yolu boyunca, cadde görünmeden beş ayrı otoyol kolu ayrılır.
                var from = 2;
                for (var i = 0; i < 5; i++)
                {
                    city.Node(10 + i, 60 + i * 60, 300 + i * 60);
                    city.Node(20 + i, 60 + i * 60, 600 + i * 60);
                    city.Highway(10 + i, from, 10 + i, "Hickory", 2);
                    city.Highway(20 + i, 10 + i, 20 + i, "Highway " + i, 1);
                    from = 10 + i;
                }

                city.Node(30, 400, 540);
                city.Node(31, 500, 540);
                city.Node(32, 700, 540);
                city.Node(33, 700, 800);
                city.Highway(30, from, 30, "Hickory", 1);
                city.Road(31, 30, 31, firstStreet);
                city.Road(32, 31, 32, "Highland Street").IsCustomName = true;
                city.Road(33, 32, 33, "Sunset Street");
                return city;
            }

            var report = Analyze(Create("Highland Street"), 0);
            var ramp = report.Exits[0];
            var roads = ramp.Destinations.Where(d => d.Kind == DestinationKind.NamedRoad).ToList();
            Is("the street comes before every connecting highway", ramp.Role == ExitRole.Ramp && roads[0].Name == "Highland Street" && roads[0].IsLanding && !roads[0].IsHighway
                && roads.Count == 4 && roads.Skip(1).All(d => d.IsHighway && !d.IsLanding), report);
            Is("the log text marks it", roads[0].ToString().Contains("(landing)"), roads[0]);
            Is("only the first street is a landing", report.Exits.SelectMany(e => e.Destinations).All(d => d.Name != "Sunset Street" || !d.IsLanding), report);

            var unnamed = Analyze(Create(null), 0).Exits[0].Destinations.First(d => d.Kind == DestinationKind.NamedRoad);
            Is("an unnamed first street passes the landing on to the next named one, with its custom name", unnamed.Name == "Highland Street" && unnamed.IsLanding && unnamed.IsCustomName, unnamed);

            var many = Program.Analyze(Create("Highland Street"), new GraphQuery(1, 0, true) { MaxTargetsPerKind = 100 });
            Is("the streets after it keep their usual place behind the highways", many.Exits[0].Destinations.Last().Name == "Sunset Street" && !many.Exits[0].Destinations.Last().IsLanding, many);

            // Rampanın sonu iki yöne açılan bir cadde: iki kol da aynı caddeye iner.
            var end = Create("Highland Street");
            end.Node(34, 400, 300);
            end.Road(34, 30, 34, "Mulberry Street");
            var last = Program.Analyze(end, new GraphQuery(30, 0.5f, true));
            Is("at the end of the ramp each street is its own landing", last.Exits.Count == 2 && last.Exits.All(e => e.Destinations.First(d => d.Kind == DestinationKind.NamedRoad).Name == e.RoadName
                && e.Destinations.First(d => d.Kind == DestinationKind.NamedRoad).IsLanding), last);

            var street = Program.Analyze(Create("Highland Street"), new GraphQuery(33, 0.5f, false));
            Is("nothing is a landing for a sign on a street", street.Ahead.Concat(street.Exits.SelectMany(e => e.Destinations)).All(d => !d.IsLanding), street);
        }

        private static void DeadEnd()
        {
            Title("8. Dead end");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 80);
            city.Node(3, 20, 160);
            city.Road(1, 1, 2, "Çıkmaz Sokak");
            city.Road(2, 2, 3, "Çıkmaz Sokak");
            var report = Analyze(city, 0.5f);
            Is("the end of the road is found, with no exits and no destinations", report.Decision == DecisionKind.DeadEnd && report.Has(RoadAheadFlags.DeadEnd) && report.DecisionNode == 3
                && report.Exits.Count == 0 && report.Ahead.Count == 0 && !report.Has(RoadAheadFlags.NearJunction), report);

            city.Node(4, 20, 400);
            city.Road(3, 4, 3, "Karşı Sokak", 1, 0);
            Is("a road that only comes towards the driver is a dead end too", Analyze(city, 0.5f).Decision == DecisionKind.DeadEnd, "one-way");
        }

        private static void Cloverleaf()
        {
            Title("9. Cloverleaf");
            var city = new TestCity();
            // İki yönlü iki otoyol; dört halka rampa ve dört dış rampa. Kenar adları sürücünün gittiği yöndür.
            string[] names = { "O-1 Kuzey", "O-2 Doğu", "O-1 Güney", "O-2 Batı" };
            (float X, float Z) Turn(int quarter, float right, float ahead)
            {
                for (var i = 0; i < quarter; i++)
                    (right, ahead) = (ahead, -right);
                return (right, ahead);
            }

            float[] stops = { -900, -200, -40, 40, 200, 900 }; // giriş, dış rampa ayrımı, halka katılımı, halka ayrımı, dış rampa katılımı, çıkış
            for (var q = 0; q < 4; q++)
            {
                for (var i = 0; i < stops.Length; i++)
                {
                    var (x, z) = Turn(q, 10, stops[i]);
                    if (i == stops.Length - 1)
                        city.Outside(q * 10 + i, x, z, names[q]);
                    else
                        city.Node(q * 10 + i, x, z);
                }

                for (var i = 0; i < stops.Length - 1; i++)
                    city.Highway(q * 10 + i + 1, q * 10 + i, q * 10 + i + 1, names[q], 3);
            }

            for (var q = 0; q < 4; q++)
            {
                int right = (q + 1) % 4, left = (q + 3) % 4;
                city.Highway(100 + q, q * 10 + 1, right * 10 + 4, null, 1, startAngle: q * 90 + 15, endAngle: q * 90 + 75);
                city.Highway(110 + q, q * 10 + 3, left * 10 + 2, null, 1, length: 250, startAngle: q * 90 + 15, endAngle: q * 90 + 255);
            }

            var report = Program.Analyze(city, new GraphQuery(1, 0.5f, true));
            Is("the first exit is the outer ramp to the right", report.Decision == DecisionKind.Diverge && Directions(report, TurnDirection.SlightRight, TurnDirection.Straight)
                && report.Exits[0].Role == ExitRole.Ramp && Names(report.Exits[0], DestinationKind.OutsideConnection) == "O-2 Doğu", report);
            Is("the search ends within the budget", !report.Exits.Any(e => e.IsTruncated) && report.VisitedEdges < 64, report.VisitedEdges);
            Is("the mainline reaches the way ahead and, through the loop ramp, the left", Names(report.Exits[1], DestinationKind.OutsideConnection).Split(',').Take(2).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(new[] { "O-1 Kuzey", "O-2 Batı" }), report);

            var second = Program.Analyze(city, new GraphQuery(3, 0.5f, true));
            Is("the loop ramp is an exit to the right that leads left", second.Exits.Count == 2 && second.Exits[0].Direction == TurnDirection.SlightRight
                && Names(second.Exits[0], DestinationKind.OutsideConnection).StartsWith("O-2 Batı"), second);
            var detour = Program.Analyze(city, new GraphQuery(1, 0.5f, true) { MaxDistance = 5000 });
            Is("a longer way to the same destination is marked as a detour", detour.Exits.SelectMany(e => e.Destinations).GroupBy(d => (d.Kind, d.Name)).All(g => g.Count(d => d.IsShortest) == 1), detour);
        }

        private static void LongHighway()
        {
            Title("10. Destination beyond the search distance");
            var city = new TestCity();
            for (var i = 0; i < 10; i++)
                city.Node(i + 1, 0, i * 250);
            city.Outside(11, 0, 2500, "Gaziantep");
            for (var i = 1; i <= 10; i++)
                city.Highway(i, i, i + 1, "O-52");

            var report = Analyze(city, 0);
            Is("nothing is invented within 2000 m", report.Decision == DecisionKind.None && report.Has(RoadAheadFlags.DecisionOutOfRange) && report.DecisionNode == null
                && Near(report.DecisionDistance, 2000) && report.Ahead.Count == 0 && report.Exits.Count == 0, report);
            var wider = Program.Analyze(city, new GraphQuery(1, 0, true) { MaxDistance = 3000 });
            Is("a wider search finds it at 2500 m", wider.Decision == DecisionKind.OutsideConnection && Near(wider.Ahead.Single().Distance, 2500), wider);
            var fewer = Program.Analyze(city, new GraphQuery(1, 0, true) { MaxDistance = 3000, MaxEdges = 4 });
            Is("the edge budget stops it as well", fewer.Decision == DecisionKind.None && fewer.Has(RoadAheadFlags.DecisionOutOfRange) && fewer.VisitedEdges == 4, fewer);
        }

        private static void WindingRoad()
        {
            Title("11. Winding road with many in-between nodes");
            var city = new TestCity();
            const int count = 40;
            for (var i = 0; i <= count; i++)
                city.Node(i + 1, 60 * (float)Math.Sin(i * 0.6), i * 30);
            for (var i = 1; i <= count; i++)
            {
                // Kenarların yarısı ters çizilmiş, bir kısmı adsız.
                var name = i % 7 == 0 ? null : "Sahil Yolu";
                _ = i % 2 == 0 ? city.Road(i, i + 1, i, name) : city.Road(i, i, i + 1, name);
            }

            var end = city.Nodes[count].Position;
            city.Node(50, end.X + 200, end.Z);
            city.Node(51, end.X - 200, end.Z);
            city.Road(60, count + 1, 50, "Liman Caddesi");
            city.Road(61, count + 1, 51, "Kale Caddesi");
            var report = Analyze(city, 0);
            Is("all 39 nodes are skipped up to the real junction", report.Decision == DecisionKind.Junction && report.DecisionNode == count + 1 && report.VisitedEdges == count + 2
                && Near(report.DecisionDistance, city.Edges.Take(count).Sum(e => e.Length)), report);
            Is("it is a T-junction", Directions(report, TurnDirection.Right, TurnDirection.Left), report);
        }

        private static void NearJunction()
        {
            Title("12. Sign right before the junction");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 100);
            city.Node(3, 0, 200);
            city.Node(4, 100, 100);
            city.Road(1, 1, 2, "Ana Cadde");
            city.Road(2, 2, 3, "Ana Cadde");
            city.Road(3, 2, 4, "Yan Sokak");
            Is("14 m is too close", Analyze(city, 0.86f).Has(RoadAheadFlags.NearJunction), "14 m");
            Is("16 m is not", !Analyze(city, 0.84f).Has(RoadAheadFlags.NearJunction), "16 m");
            var back = Program.Analyze(city, new GraphQuery(2, 0.1f, forward: false));
            Is("the distance is measured in the driving direction", back.Has(RoadAheadFlags.NearJunction) && Near(back.DecisionDistance, 10) && Directions(back, TurnDirection.Straight, TurnDirection.Left), back);
        }

        private static void MergesAndRoadChanges()
        {
            Title("13. Merges, road changes and unnamed roads");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 300);
            city.Node(3, 60, 100);
            city.Outside(4, 0, 900, "Bursa");
            city.Highway(1, 1, 2, "O-5");
            city.Highway(2, 2, 4, "O-5");
            city.Highway(3, 3, 2, "Katılım", 1);
            var mainline = Analyze(city, 0);
            Is("a merging ramp is no decision for the mainline", mainline.Decision == DecisionKind.OutsideConnection && Near(mainline.Ahead.Single().Distance, 900), mainline);
            var ramp = Program.Analyze(city, new GraphQuery(3, 0, true));
            Is("for the ramp, joining the highway is a road change", ramp.Decision == DecisionKind.RoadChange && ramp.Exits.Count == 1 && Names(ramp.Exits[0], DestinationKind.OutsideConnection) == "Bursa"
                && Names(ramp.Exits[0], DestinationKind.NamedRoad) == "O-5", ramp);

            var rural = new TestCity();
            rural.Node(1, 0, 0);
            rural.Node(2, 0, 100);
            rural.Node(3, 100, 200);
            rural.Node(4, -100, 200);
            rural.Road(1, 1, 2);
            rural.Road(2, 2, 3);
            rural.Road(3, 2, 4);
            var unnamed = Analyze(rural, 0);
            Is("an unnamed rural junction still has its exits", unnamed.Has(RoadAheadFlags.Unnamed) && unnamed.Decision == DecisionKind.Junction && unnamed.Exits.Count == 2 && unnamed.Exits.All(e => e.Destinations.Count == 0), unnamed);
            Is("two-way branches are a junction, not a highway diverge", Directions(unnamed, TurnDirection.SlightRight, TurnDirection.SlightLeft) && unnamed.Exits.All(e => e.Role == ExitRole.Ordinary), unnamed);
        }

        private static void TurnRestrictions()
        {
            Title("14. Turn restrictions");
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 200);
            city.Node(3, 0, 400);
            city.Node(4, 200, 200);
            city.Node(5, -200, 200);
            city.Road(1, 1, 2, "Ana Cadde");
            city.Road(2, 2, 3, "Ana Cadde");
            city.Road(3, 2, 4, "Doğu Sokak");
            city.Road(4, 2, 5, "Batı Sokak");
            city.Allow(2, (1, 2), (1, 3), (4, 1));
            Is("a forbidden left turn is not an exit", Directions(Analyze(city, 0), TurnDirection.Right, TurnDirection.Straight), Analyze(city, 0));
            city.Allow(2, (1, 2), (1, 3), (1, 1));
            Is("a real U-turn lane is an exit", Directions(Analyze(city, 0), TurnDirection.Right, TurnDirection.Straight, TurnDirection.UTurn), Analyze(city, 0));
            city.Allow(2, (1, 2));
            Is("with a single way on, the junction is no decision", Analyze(city, 0).DecisionNode == 3, Analyze(city, 0));
        }

        private static void EdgeCases()
        {
            Title("15. Limits of the graph");
            var loop = new TestCity();
            loop.Node(1, 0, 0);
            loop.Node(2, 0, 100);
            loop.Node(3, 100, 50);
            loop.Road(1, 1, 2, "Pist", 1, 0);
            loop.Road(2, 2, 3, "Pist", 1, 0);
            loop.Road(3, 3, 1, "Pist", 1, 0);
            var circle = Analyze(loop, 0.5f);
            Is("a closed loop without exits ends", circle.Decision == DecisionKind.None && circle.Has(RoadAheadFlags.ClosedLoop), circle);

            var cut = new TestCity();
            cut.Node(1, 0, 0);
            cut.Node(2, 0, 100).IsBoundary = true;
            cut.Road(1, 1, 2, "Yol");
            var boundary = Analyze(cut, 0.5f);
            Is("where the reader stopped is not a dead end", boundary.Decision == DecisionKind.None && boundary.Has(RoadAheadFlags.DecisionOutOfRange) && !boundary.Has(RoadAheadFlags.DeadEnd), boundary);

            var skew = new TestCity();
            skew.Node(1, 0, 0);
            skew.Node(2, 0, 100);
            skew.Node(3, 10, 300);
            skew.Node(4, 40, 300);
            skew.Highway(1, 1, 2, "O-6", 3);
            skew.Highway(2, 2, 3, "O-6", 3, startAngle: 0);
            skew.Highway(3, 2, 4, "Rampa", 1, startAngle: 0); // Ayrılma noktasında iki teğet aynı.
            Is("parallel tangents are told apart by where the roads go", Directions(Analyze(skew, 0), TurnDirection.SlightRight, TurnDirection.Straight), Analyze(skew, 0));

            var threw = false;
            try
            {
                TopologyAnalyzer.Analyze(cut.Build(), new GraphQuery(99, 0, true));
            }
            catch (ArgumentException)
            {
                threw = true;
            }

            Is("an unknown edge is rejected", threw, "no exception");
        }

        private static void Title(string title) => Console.WriteLine(title + ":");

        private static void Is(string title, bool passed, object actual) => Program.Report(title, passed, actual);

        private static RoadAheadReport Analyze(TestCity city, float t) => Program.Analyze(city, new GraphQuery(1, t, true));

        private static bool Directions(RoadAheadReport report, params TurnDirection[] directions) => report.Exits.Select(e => e.Direction).SequenceEqual(directions);

        private static string Names(RoadExit exit, DestinationKind kind) => string.Join(",", exit.Destinations.Where(d => d.Kind == kind).Select(d => d.Name));

        private static bool Has(RoadExit exit, DestinationKind kind, string name, float distance) => exit.Destinations.Any(d => d.Kind == kind && d.Name == name && Near(d.Distance, distance));

        private static bool Near(float a, float b) => Math.Abs(a - b) < 0.5f;
    }
}
