using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Geometry;

namespace TurkishSignBuilder.Topology
{
    /// <summary>
    /// Tabelanın önündeki yolu izler: ara düğümleri atlayıp ilk gerçek karar noktasını bulur, yasal çıkış kollarını yönlerine
    /// göre sınıflandırır ve her koldan ulaşılan hedefleri toplar. Aynı graf her zaman aynı raporu verir.
    /// </summary>
    internal static class TopologyAnalyzer
    {
        public const float NearJunctionDistance = 15;

        /// <summary>Karar noktasından sonra, kolun bir sonraki ayrımının arandığı mesafe (metre).</summary>
        public const float NextSplitRange = 1000;

        /// <summary>Eşdeğer iki otoyol kolunun sapmaları arasındaki en büyük fark (derece); üstünde biri ana hattır.</summary>
        private const float ForkBalance = 15;

        private static readonly TurnDirection[] s_RightToLeft =
        {
            TurnDirection.Right, TurnDirection.SlightRight, TurnDirection.Straight, TurnDirection.SlightLeft, TurnDirection.Left, TurnDirection.UTurn,
        };

        /// <exception cref="ArgumentException">Kenar grafta yok.</exception>
        public static RoadAheadReport Analyze(RoadGraph graph, GraphQuery query)
        {
            if (!graph.TryGetEdge(query.Edge, out var edge))
                throw new ArgumentException($"Unknown edge {query.Edge}");

            var road = new RoadStep(edge, query.Forward);
            var report = new RoadAheadReport(road);
            if (!road.IsLegal)
            {
                report.Flags = RoadAheadFlags.WrongWay;
                return report;
            }

            var remaining = query.GetRemaining(edge);
            var ahead = new DestinationSearch(graph, query, Named(edge.RoadName), edge.Districts.Names, road.Has(RoadEdgeFlags.Highway));
            ahead.Start(road, remaining);

            var approach = road.Has(RoadEdgeFlags.Roundabout)
                ? new Approach(road, remaining, edge.Districts, edge.RoadName)
                : FollowRoad(graph, query, report, ahead, new Approach(road, remaining, edge.Districts, edge.RoadName));
            var blocked = new HashSet<int> { approach.Step.EndNode };
            if (road.Has(RoadEdgeFlags.Roundabout))
            {
                report.Decision = DecisionKind.Roundabout;
                report.Flags |= RoadAheadFlags.InsideRoundabout;
                var t = query.Forward ? query.T : 1 - query.T;
                var heading = TurnAngles.Flatten(road.EntryHeading) * (1 - t) + TurnAngles.Flatten(road.ExitHeading) * t;
                report.Exits = FindRingExits(graph, approach, heading, blocked);
            }
            else
            {
                report.Exits = FindExits(graph, report.Decision, approach, blocked);
            }

            if (report.Has(RoadAheadFlags.DecisionOutOfRange))
            {
                ahead.StopAt(approach.Step, approach.Distance);
                ahead.ExploreBackbone(new int[0]);
            }

            report.Ahead = ahead.GetResult();
            if (report.Decision != DecisionKind.None)
            {
                report.DecisionNode = approach.Step.EndNode;
                report.DecisionDistance = report.Has(RoadAheadFlags.InsideRoundabout) ? 0 : approach.Distance;
            }

            if (report.DecisionDistance < NearJunctionDistance && IsJunction(report.Decision))
                report.Flags |= RoadAheadFlags.NearJunction;
            var (visited, backbone) = CollectDestinations(graph, query, report.Exits, approach, ahead, blocked);
            report.VisitedEdges = ahead.Visited + visited;
            report.VisitedBackbone = ahead.VisitedBackbone + backbone;
            if (string.IsNullOrEmpty(edge.RoadName) && !report.Ahead.Concat(report.Exits.SelectMany(e => e.Destinations)).Any(d => d.Kind == DestinationKind.NamedRoad))
                report.Flags |= RoadAheadFlags.Unnamed;
            return report;
        }

        /// <summary>Karar noktasına gelen kenar ve oradaki durum.</summary>
        private readonly struct Approach
        {
            public readonly RoadStep Step;

            /// <summary>Tabeladan kenarın sonuna metre.</summary>
            public readonly float Distance;
            public readonly DistrictPair Districts;

            /// <summary>Sürücünün izlediği yolun bilinen son adı.</summary>
            public readonly string RoadName;

            public Approach(RoadStep step, float distance, DistrictPair districts, string roadName)
            {
                Step = step;
                Distance = distance;
                Districts = districts;
                RoadName = roadName;
            }
        }

        private static bool IsJunction(DecisionKind kind) => kind == DecisionKind.Junction || kind == DecisionKind.Diverge || kind == DecisionKind.Roundabout;

        private static IEnumerable<string> Named(string name) => string.IsNullOrEmpty(name) ? new string[0] : new[] { name };

        /// <summary>
        /// Tek yasal devamı olan düğümleri geçerek ilk karar noktasına ilerler. Sürücünün giremediği kolların bağlandığı düğüm
        /// (otoyola katılım, ters yönlü sokak) karar noktası değildir.
        /// </summary>
        private static Approach FollowRoad(RoadGraph graph, GraphQuery query, RoadAheadReport report, DestinationSearch ahead, Approach at)
        {
            var visited = new HashSet<RoadStep> { at.Step };
            while (true)
            {
                var node = graph.GetNode(at.Step.EndNode);
                report.DecisionDistance = Math.Min(at.Distance, query.MaxDistance);
                if (at.Distance > query.MaxDistance)
                    return Stop(DecisionKind.None, RoadAheadFlags.DecisionOutOfRange);
                if (ahead.Arrive(node, at.Distance, at.Step))
                    return Stop(DecisionKind.OutsideConnection);
                if (node.IsBoundary)
                    return Stop(DecisionKind.None, RoadAheadFlags.DecisionOutOfRange);

                var next = graph.GetNext(at.Step, uTurns: false).ToList();
                if (node.IsRoundabout || next.Any(s => s.Has(RoadEdgeFlags.Roundabout)))
                    return Stop(DecisionKind.Roundabout);
                if (next.Count == 0)
                    return Stop(DecisionKind.DeadEnd, RoadAheadFlags.DeadEnd);
                if (next.Count > 1)
                {
                    return Stop(IsDiverge(graph, at.Step, next) ? DecisionKind.Diverge : DecisionKind.Junction);
                }

                if (IsRoadChange(at.Step, next[0]))
                    return Stop(DecisionKind.RoadChange);
                if (!visited.Add(next[0]))
                    return Stop(DecisionKind.None, RoadAheadFlags.ClosedLoop);
                if (visited.Count > query.MaxEdges)
                    return Stop(DecisionKind.None, RoadAheadFlags.DecisionOutOfRange);

                var districts = ahead.Enter(next[0], at.Step, at.Distance, at.Districts);
                var name = next[0].Edge.RoadName;
                at = new Approach(next[0], at.Distance + next[0].Edge.Length, districts, string.IsNullOrEmpty(name) ? at.RoadName : name);
            }

            Approach Stop(DecisionKind kind, RoadAheadFlags flags = RoadAheadFlags.None)
            {
                report.Decision = kind;
                report.Flags |= flags;
                return at;
            }
        }

        private static bool IsDiverge(RoadGraph graph, RoadStep from, IReadOnlyList<RoadStep> next)
        {
            var heading = Heading(graph, from, atEnd: true);
            return next.All(s => s.OpposingLanes == 0 && Math.Abs(TurnAngles.Between(heading, Heading(graph, s, atEnd: false))) <= TurnAngles.Slight);
        }

        /// <summary>
        /// Bir kolun ileride ayrıldığı düğümde her devamın tarafı, verilen sırayla. Karar noktasının kurallarıyla bulunur: otoyol
        /// ayrımında taraf ana hatta göredir, kıvrılan ana hattan düz ayrılan rampa da sağdadır.
        /// </summary>
        /// <param name="roadName">Kolun bilinen son adı.</param>
        public static SplitSide[] GetSplitSides(RoadGraph graph, RoadStep from, string roadName, IReadOnlyList<RoadStep> next)
        {
            // Halkanın kolları ancak dolaşılarak bulunur; halkaya giriş kenarının yönü hiçbirini anlatmaz.
            if (next.Any(s => s.Has(RoadEdgeFlags.Roundabout)))
                return new SplitSide[next.Count];

            var heading = Heading(graph, from, atEnd: true);
            var isDiverge = IsDiverge(graph, from, next);
            var exits = Classify(graph, next.Select(s => new RoadExit(s, TurnAngles.Between(heading, Heading(graph, s, atEnd: false)), 0)).ToList(),
                new Approach(from, 0, default, roadName), isDiverge).ToList();
            var main = exits.FindIndex(e => e.Role == ExitRole.Mainline);
            return next.Select(s => GetSide(exits.FindIndex(e => e.Step.Equals(s)))).ToArray();

            // Kollar sağdan sola sıralıdır.
            SplitSide GetSide(int index)
            {
                if (isDiverge && from.Has(RoadEdgeFlags.Highway))
                {
                    if (main >= 0)
                        return index == main ? SplitSide.Straight : index < main ? SplitSide.Right : SplitSide.Left;
                    return index == 0 ? SplitSide.Right : index == exits.Count - 1 ? SplitSide.Left : SplitSide.Straight;
                }

                switch (exits[index].Direction)
                {
                    case TurnDirection.Straight: return SplitSide.Straight;
                    case TurnDirection.SlightRight: case TurnDirection.Right: return SplitSide.Right;
                    case TurnDirection.SlightLeft: case TurnDirection.Left: return SplitSide.Left;
                    default: return exits[index].Angle > 0 ? SplitSide.Right : SplitSide.Left; // Keskin dönüş.
                }
            }
        }

        /// <summary>Oyun köprülere kendi adını verir; köprüye girip çıkmak yolun değişmesi değildir.</summary>
        private static bool IsRoadChange(RoadStep from, RoadStep to)
        {
            if (from.Has(RoadEdgeFlags.Highway) != to.Has(RoadEdgeFlags.Highway))
                return true;
            return from.Structure == RoadEdgeFlags.None && to.Structure == RoadEdgeFlags.None
                && !string.IsNullOrEmpty(from.Edge.RoadName) && !string.IsNullOrEmpty(to.Edge.RoadName) && from.Edge.RoadName != to.Edge.RoadName;
        }

        private static IReadOnlyList<RoadExit> FindExits(RoadGraph graph, DecisionKind decision, Approach approach, HashSet<int> blocked)
        {
            if (decision == DecisionKind.None || decision == DecisionKind.OutsideConnection)
                return new RoadExit[0];

            var heading = Heading(graph, approach.Step, atEnd: true);
            if (decision == DecisionKind.Roundabout && !graph.GetNode(approach.Step.EndNode).IsRoundabout)
                return FindRingExits(graph, approach, heading, blocked);

            var exits = graph.GetNext(approach.Step, uTurns: true)
                .Select(s => new RoadExit(s, TurnAngles.Between(heading, Heading(graph, s, atEnd: false)), approach.Distance)).ToList();
            return Classify(graph, exits, approach, decision == DecisionKind.Diverge);
        }

        /// <summary>
        /// Halkayı yalnızca bir kez dolaşıp halkadan ayrılan yasal kolları çıkarır; halkanın tamamı tek kavşak sayılır.
        /// </summary>
        /// <param name="heading">Sürücünün halkaya girerkenki yönü.</param>
        private static IReadOnlyList<RoadExit> FindRingExits(RoadGraph graph, Approach approach, Vec3 heading, HashSet<int> blocked)
        {
            var exits = new Dictionary<RoadStep, float>();
            var ring = new HashSet<RoadStep>();
            var queue = new List<(RoadStep Step, float Distance)> { (approach.Step, approach.Distance) };
            while (queue.Count > 0)
            {
                var (step, distance) = queue.OrderBy(q => q.Distance).ThenBy(q => q.Step.Edge.Id).First();
                queue.Remove((step, distance));
                blocked.Add(step.EndNode);
                var node = graph.GetNode(step.EndNode);
                if (node.IsOutsideConnection || node.IsBoundary)
                    continue;

                foreach (var next in graph.GetNext(step, uTurns: false))
                {
                    if (!next.Has(RoadEdgeFlags.Roundabout))
                        exits[next] = exits.TryGetValue(next, out var known) ? Math.Min(known, distance) : distance;
                    else if (next.Equals(approach.Step) || !ring.Add(next))
                        continue;
                    else
                        queue.Add((next, distance + next.Edge.Length));
                }
            }

            // Kolun ucu halkaya teğet, bağlandığı nokta merkezden kaymış olabilir; ikisinin ortası kolun gerçek yönüne en yakındır.
            var center = blocked.Aggregate(default(Vec3), (sum, id) => sum + graph.GetNode(id).Position) * (1f / blocked.Count);
            var result = exits.Select(e =>
            {
                var outward = TurnAngles.Flatten(graph.GetNode(e.Key.StartNode).Position - center);
                return new RoadExit(e.Key, TurnAngles.Between(heading, outward + Heading(graph, e.Key, atEnd: false)), e.Value);
            }).ToList();
            return Classify(graph, result, approach, isDiverge: false);
        }

        /// <summary>Kenarın ucundaki gidiş yönü; teğet yoksa iki ucu birleştiren doğru.</summary>
        private static Vec3 Heading(RoadGraph graph, RoadStep step, bool atEnd)
        {
            var tangent = TurnAngles.Flatten(atEnd ? step.ExitHeading : step.EntryHeading);
            return tangent.Length > 0 ? tangent : Chord(graph, step);
        }

        private static Vec3 Chord(RoadGraph graph, RoadStep step) => TurnAngles.Flatten(graph.GetNode(step.EndNode).Position - graph.GetNode(step.StartNode).Position);

        private static IReadOnlyList<RoadExit> Classify(RoadGraph graph, List<RoadExit> exits, Approach approach, bool isDiverge)
        {
            var onHighway = approach.Step.Has(RoadEdgeFlags.Highway);
            foreach (var exit in exits)
            {
                exit.Direction = exit.Step.Edge == approach.Step.Edge ? TurnDirection.UTurn : TurnAngles.Classify(exit.Angle);
                exit.Role = !onHighway && exit.IsHighway && exit.IsOneWay ? ExitRole.Ramp : ExitRole.Ordinary;
            }

            // Yolun devamı: önce aynı ad, otoyol ayrımında sonra çok şeritli kol, sonra en düz kol.
            var forward = exits.Where(e => e.Direction != TurnDirection.UTurn).OrderByDescending(e => IsContinuation(e, approach))
                .ThenByDescending(e => isDiverge && onHighway ? e.Lanes : 0).ThenBy(e => Math.Abs(e.Angle)).ThenBy(e => e.Step.Edge.Id).ToList();
            if (forward.Count > 1)
            {
                var main = forward[0];
                if (isDiverge && onHighway)
                {
                    main.Role = ExitRole.Mainline;
                    foreach (var other in forward.Skip(1))
                    {
                        other.Role = IsFork(main, other, approach) ? ExitRole.Fork : ExitRole.Ramp;
                        main.Role = other.Role == ExitRole.Fork ? ExitRole.Fork : main.Role;
                    }
                }

                SeparateStraights(graph, forward, main);
            }

            return exits.OrderBy(e => Array.IndexOf(s_RightToLeft, e.Direction)).ThenByDescending(e => e.Angle).ThenBy(e => e.Step.Edge.Id).ToList();
        }

        private static bool IsContinuation(RoadExit exit, Approach approach) => !string.IsNullOrEmpty(exit.RoadName) && exit.RoadName == approach.RoadName;

        private static bool IsFork(RoadExit main, RoadExit other, Approach approach)
        {
            return main.IsHighway && other.IsHighway && main.Lanes == other.Lanes && IsContinuation(main, approach) == IsContinuation(other, approach)
                && Math.Abs(Math.Abs(main.Angle) - Math.Abs(other.Angle)) < ForkBalance;
        }

        /// <summary>
        /// Rampalar ana hattan çok küçük açıyla ayrılır; açıya bakılsa iki kol da düz çıkardı. En çok bir kol düzdür, ötekilerin
        /// tarafı ona göre belirlenir. Y ayrımında hiçbiri düz değildir.
        /// </summary>
        private static void SeparateStraights(RoadGraph graph, List<RoadExit> exits, RoadExit main)
        {
            var straights = exits.Where(e => e.Direction == TurnDirection.Straight).ToList();
            if (straights.Count < 2)
                return;

            var reference = straights.Contains(main) ? main : straights[0];
            foreach (var exit in straights.Where(e => e != reference))
                exit.Direction = IsRightOf(graph, exit, reference) ? TurnDirection.SlightRight : TurnDirection.SlightLeft;
            if (straights.Count == 2 && reference.Role == ExitRole.Fork)
                reference.Direction = straights.First(e => e != reference).Direction == TurnDirection.SlightRight ? TurnDirection.SlightLeft : TurnDirection.SlightRight;
        }

        private static bool IsRightOf(RoadGraph graph, RoadExit exit, RoadExit reference)
        {
            var difference = exit.Angle - reference.Angle;
            return Math.Abs(difference) >= 1 ? difference > 0 : TurnAngles.Between(Chord(graph, reference.Step), Chord(graph, exit.Step)) >= 0;
        }

        /// <summary>Kalan kenar bütçesini kollara eşit böler; kolun kullanmadığı pay sonrakilere kalır.</summary>
        /// <returns>Yerel aramada ve ikinci kademede ziyaret edilen kenar sayıları.</returns>
        private static (int Visited, int Backbone) CollectDestinations(RoadGraph graph, GraphQuery query, IReadOnlyList<RoadExit> exits, Approach approach, DestinationSearch ahead, ICollection<int> blocked)
        {
            var left = Math.Max(0, query.MaxEdges - ahead.Visited);
            var roads = ahead.KnownRoads.Concat(Named(approach.RoadName));
            var districts = ahead.KnownDistricts.Concat(ahead.Found.Where(d => d.Kind == DestinationKind.District).Select(d => d.Name)).ToList();
            var searches = new List<DestinationSearch>();
            var startsOnHighway = graph.TryGetEdge(query.Edge, out var start) && (start.Flags & RoadEdgeFlags.Highway) != 0;
            for (var i = 0; i < exits.Count; i++)
            {
                var search = new DestinationSearch(graph, query, roads, districts, startsOnHighway);
                search.Explore(approach.Step, exits[i], approach.Districts, blocked, left / (exits.Count - i));
                search.ExploreBackbone(blocked);
                left -= search.Visited;
                exits[i].IsTruncated = search.IsTruncated;
                searches.Add(search);
            }

            foreach (var same in searches.SelectMany(s => s.Found).GroupBy(d => d.Key))
            {
                var shortest = same.Min(d => d.Distance);
                foreach (var destination in same)
                    destination.IsShortest = destination.Distance <= shortest;
            }

            for (var i = 0; i < exits.Count; i++)
                exits[i].Destinations = searches[i].GetResult(landingFirst: startsOnHighway && (exits[i].Role == ExitRole.Ramp || !exits[i].IsHighway));
            return (searches.Sum(s => s.Visited), searches.Sum(s => s.VisitedBackbone));
        }
    }
}
