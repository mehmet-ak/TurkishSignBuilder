using System;
using System.Collections.Generic;
using System.Linq;

namespace TurkishSignBuilder.Topology
{
    /// <summary>
    /// Yol boyunca rastlanan hedefleri toplar. Sürücünün zaten üzerinde olduğu yol ve ilçe hedef sayılmaz.
    /// </summary>
    internal sealed class DestinationSearch
    {
        private readonly RoadGraph m_Graph;
        private readonly GraphQuery m_Query;
        private readonly bool m_StartsOnHighway;
        private readonly HashSet<string> m_KnownRoads;
        private readonly HashSet<string> m_KnownDistricts;
        private readonly Dictionary<(DestinationKind, string, int), RoadDestination> m_Found = new Dictionary<(DestinationKind, string, int), RoadDestination>();

        private readonly HashSet<RoadStep> m_Settled = new HashSet<RoadStep>();

        /// <summary>Varılan dış bağlantı düğümleri.</summary>
        private readonly HashSet<int> m_OutsideNodes = new HashSet<int>();

        /// <summary>Yerel sınırların durdurduğu otoyol ve arter kenarları, sonlarına mesafeyle; ikinci kademe buradan sürer.</summary>
        private readonly List<(float End, RoadStep Step, SplitSide Side)> m_Frontier = new List<(float End, RoadStep Step, SplitSide Side)>();

        /// <summary>Otoyoldan inilen, henüz adlı bir caddeye varmamış adsız sokaklar.</summary>
        private readonly HashSet<RoadStep> m_UnnamedLandings = new HashSet<RoadStep>();

        /// <param name="startsOnHighway">Tabela otoyolda: otoyoldan inilen ilçe, otoyol da onun içinden geçse bile hedeftir.</param>
        public DestinationSearch(RoadGraph graph, GraphQuery query, IEnumerable<string> knownRoads, IEnumerable<string> knownDistricts, bool startsOnHighway)
        {
            m_StartsOnHighway = startsOnHighway;
            m_Graph = graph;
            m_Query = query;
            m_KnownRoads = new HashSet<string>(knownRoads);
            m_KnownDistricts = new HashSet<string>(knownDistricts);
        }

        public IEnumerable<RoadDestination> Found => m_Found.Values;
        public IEnumerable<string> KnownRoads => m_KnownRoads;
        public IEnumerable<string> KnownDistricts => m_KnownDistricts;

        /// <summary>Ziyaret edilen kenar sayısı.</summary>
        public int Visited { get; private set; }

        /// <summary>İkinci kademede dolaşılan kenarlar.</summary>
        public int VisitedBackbone { get; private set; }

        /// <summary>Kenar bütçesi veya okunan graf bitti.</summary>
        public bool IsTruncated { get; private set; }

        /// <summary>Hedefleri önceliğe göre sıralar ve her türü sınırlar.</summary>
        /// <param name="landingFirst">
        /// Otoyoldan inilen en yakın ilçe, daha kısa yolu yoksa, bütün listenin; en yakın cadde de adlı yolların başına alınır.
        /// </param>
        public IReadOnlyList<RoadDestination> GetResult(bool landingFirst = false)
        {
            // Yalnızca tek cadde öne geçer; ilerideki çıkışların caddeleri de geçseydi otoyolları listeden düşürürlerdi.
            var street = !landingFirst ? null : m_Found.Values.Where(d => d.Kind == DestinationKind.NamedRoad && d.IsLanding)
                .OrderByDescending(d => d.IsShortest).ThenBy(d => d.Distance).ThenBy(d => d.Name, StringComparer.Ordinal).FirstOrDefault();
            var result = m_Found.Values.GroupBy(d => d.Kind).OrderBy(g => g.Key).SelectMany(g => g
                .OrderByDescending(d => d == street).ThenByDescending(d => d.IsHighway || (d.IsLanding && d.Kind == DestinationKind.District)).ThenBy(d => d.Distance).ThenBy(d => d.Name, StringComparer.Ordinal).ThenBy(d => d.SourceId)
                .Take(m_Query.MaxTargetsPerKind)).ToList();
            var landing = landingFirst ? result.FirstOrDefault(d => d.Kind == DestinationKind.District && d.IsLanding && d.IsShortest) : null;
            return landing == null ? result : result.OrderByDescending(d => d == landing).ToList();
        }

        /// <summary>
        /// Bir çıkış kolundan ileriye, en kısa mesafe sırasıyla (Dijkstra) yayılır. Her kenara her yönde bir kez girildiği için
        /// halkalarda takılmaz.
        /// </summary>
        /// <param name="districts">Sürücünün kavşağa girerken bulunduğu ilçe.</param>
        /// <param name="blocked">Geri dönülmeyecek düğümler; yoksa kol, kavşaktan geçip öteki kolların hedeflerini toplar.</param>
        public void Explore(RoadStep entry, RoadExit exit, DistrictPair districts, ICollection<int> blocked, int maxEdges)
        {
            var queue = new SortedSet<Label> { new Label(exit.Step, entry, exit.Distance, districts, SplitSide.None) };
            // Kolun, ilk ayrımına kadar tek parça giden başı; ayrım geçilince veya menzilde kalmayınca null.
            RoadStep? trunk = exit.Step;
            var trunkName = exit.RoadName;
            while (queue.Count > 0)
            {
                var label = queue.Min;
                if (label.Distance > m_Query.MaxDistance)
                    break;
                if (Visited >= maxEdges && !m_Settled.Contains(label.Step))
                {
                    IsTruncated = true;
                    break;
                }

                queue.Remove(label);
                if (!m_Settled.Add(label.Step))
                    continue;
                var current = Enter(label.Step, label.Previous, label.Distance, label.Districts, label.Side);
                var distance = label.Distance + label.Step.Edge.Length;
                if (blocked.Contains(label.Step.EndNode))
                    continue;
                if (distance > m_Query.MaxDistance)
                {
                    StopAt(label.Step, distance, label.Side);
                    continue;
                }

                var node = m_Graph.GetNode(label.Step.EndNode);
                if (Arrive(node, distance, label.Step, label.Side))
                    continue;
                if (node.IsBoundary)
                {
                    IsTruncated = true;
                    StopAt(label.Step, distance, label.Side);
                    continue;
                }

                var steps = m_Graph.GetNext(label.Step, uTurns: false).ToList();
                var sides = trunk?.Equals(label.Step) == true ? FollowTrunk(steps, distance) : null;
                for (var i = 0; i < steps.Count; i++)
                {
                    if (!m_Settled.Contains(steps[i]))
                        queue.Add(new Label(steps[i], label.Step, distance, current, sides?[i] ?? label.Side));
                }
            }

            foreach (var label in queue.Where(l => !m_Settled.Contains(l.Step)))
                StopAt(label.Step, label.Distance + label.Step.Edge.Length, label.Side);

            // Ayrıma varıldıysa her devamın tarafını verir; varılmadıysa kolu bir kenar ilerletir.
            SplitSide[] FollowTrunk(List<RoadStep> next, float distance)
            {
                var from = trunk.Value;
                trunk = null;
                if (next.Count == 0 || distance - exit.Distance > TopologyAnalyzer.NextSplitRange)
                    return null;
                if (next.Count > 1)
                    return TopologyAnalyzer.GetSplitSides(m_Graph, from, trunkName, next);
                trunk = next[0];
                trunkName = string.IsNullOrEmpty(next[0].Edge.RoadName) ? trunkName : next[0].Edge.RoadName;
                return null;
            }
        }

        /// <summary>Yerel arama bu kenarda durdu; kenar otoyol veya arterse ikinci kademe sonundan devam edebilir.</summary>
        /// <param name="end">Tabeladan kenarın sonuna metre.</param>
        public void StopAt(RoadStep step, float end, SplitSide side = SplitSide.None)
        {
            if (step.IsBackbone)
                m_Frontier.Add((end, step, side));
        }

        /// <summary>
        /// İkinci kademe: yerel aramanın durduğu yerlerden yalnızca otoyol ve arterlerle ilerler ve yalnızca şehir dışı
        /// bağlantıları toplar. Kenar bütçesi yoktur; graf zaten sınırlı okunmuştur. Kavşakların sokakları burada bilinmediği
        /// için yeni ayrım aranmaz, yerel aramanın bulduğu taraf taşınır.
        /// </summary>
        public void ExploreBackbone(ICollection<int> blocked)
        {
            var steps = new Dictionary<(int Edge, bool Forward), RoadStep>();
            var queue = new SortedSet<(float End, int Edge, bool Forward, SplitSide Side)>();
            m_Frontier.ForEach(f => Push(f.End, f.Step, f.Side));
            var done = new HashSet<RoadStep>();
            var missing = m_Graph.OutsideNodes.Count(n => !m_OutsideNodes.Contains(n.Id));
            while (queue.Count > 0 && missing > 0)
            {
                var item = queue.Min;
                queue.Remove(item);
                var step = steps[(item.Edge, item.Forward)];
                if (item.End > m_Query.BackboneMaxDistance)
                    break;
                if (!done.Add(step))
                    continue;

                VisitedBackbone++;
                if (blocked.Contains(step.EndNode))
                    continue;
                var node = m_Graph.GetNode(step.EndNode);
                missing -= node.IsOutsideConnection && !m_OutsideNodes.Contains(node.Id) ? 1 : 0;
                if (Arrive(node, item.End, step, item.Side))
                    continue;
                foreach (var next in m_Graph.GetNext(step, uTurns: false).Where(s => s.IsBackbone && !m_Settled.Contains(s) && !done.Contains(s)))
                    Push(item.End + next.Edge.Length, next, item.Side);
            }

            void Push(float end, RoadStep step, SplitSide side)
            {
                steps[(step.Edge.Id, step.Forward)] = step;
                queue.Add((end, step.Edge.Id, step.Forward, side));
            }
        }

        /// <summary>Tabelanın içinde durduğu tünel veya köprüyü, kalan uzunluğuyla ekler.</summary>
        public void Start(RoadStep step, float remaining)
        {
            Visited++;
            if (step.Structure != RoadEdgeFlags.None)
                AddStructure(step, 0, remaining, SplitSide.None);
        }

        /// <summary>Kenarın başına varıldı.</summary>
        /// <returns>Bundan sonra sürücünün bulunduğu ilçe.</returns>
        public DistrictPair Enter(RoadStep step, RoadStep previous, float distance, DistrictPair current, SplitSide side = SplitSide.None)
        {
            Visited++;
            var edge = step.Edge;
            var isLanding = m_StartsOnHighway && !step.Has(RoadEdgeFlags.Highway);
            var isFirstStreet = isLanding && (previous.Has(RoadEdgeFlags.Highway) || m_UnnamedLandings.Contains(previous));
            if (string.IsNullOrEmpty(edge.RoadName))
            {
                if (isFirstStreet)
                    m_UnnamedLandings.Add(step);
            }
            else if (!m_KnownRoads.Contains(edge.RoadName))
            {
                Add(new RoadDestination(DestinationKind.NamedRoad, edge.RoadName, distance, edge.Id, isHighway: step.Has(RoadEdgeFlags.Highway),
                    isCustomName: edge.IsCustomName, isLanding: isFirstStreet, nextSplit: side));
            }

            if (step.Structure != RoadEdgeFlags.None && !IsSameStructure(previous, step))
                AddStructure(step, distance, edge.Length, side);

            // Otoyoldan inen sürücü için içinden geçtiği ilçe de yeni bir hedeftir: ilçeye ilk sokağında girilir.
            if (isLanding && previous.Has(RoadEdgeFlags.Highway))
                current = default;

            // Bir yanı hâlâ eski ilçede olan yol sınır boyunca gidiyordur; ilçeye ancak iki yanı da ayrılınca girilir.
            if (edge.Districts.IsEmpty)
                return current;
            var shared = edge.Districts.Shared(current);
            if (!shared.IsEmpty)
                return shared;
            foreach (var name in edge.Districts.Names.Where(n => isLanding || !m_KnownDistricts.Contains(n)))
                Add(new RoadDestination(DestinationKind.District, name, distance, edge.Id, isLanding: isLanding, nextSplit: side));
            return edge.Districts;
        }

        /// <summary>Düğüme varıldı.</summary>
        /// <param name="by">Düğüme gelen kenar; şehir dışına otoyolla mı çıkıldığını belirler.</param>
        /// <returns>Düğüm şehrin dışına çıkıyor; daha ilerisi yok.</returns>
        public bool Arrive(RoadNode node, float distance, RoadStep by, SplitSide side = SplitSide.None)
        {
            if (!node.IsOutsideConnection)
                return false;
            m_OutsideNodes.Add(node.Id);
            Add(new RoadDestination(DestinationKind.OutsideConnection, string.IsNullOrEmpty(node.OutsideName) ? null : node.OutsideName, distance, node.Id,
                isHighway: by.Has(RoadEdgeFlags.Highway), isCustomName: node.IsCustomName, nextSplit: side));
            return true;
        }

        private void Add(RoadDestination destination)
        {
            // İlçenin sokağına inilen yer, otoyolun oradan geçtiği yerden önemlidir.
            var isKnown = m_Found.TryGetValue(destination.Key, out var known);
            if (isKnown && destination.Kind == DestinationKind.District && destination.IsLanding != known.IsLanding ? destination.IsLanding : !isKnown || destination.Distance < known.Distance)
                m_Found[destination.Key] = destination;
        }

        /// <summary>Yapının sonuna kadar gider; uzunluk mesafe sınırına takılmaz, yoksa uzun tünel levhada kısa görünür.</summary>
        private void AddStructure(RoadStep first, float distance, float length, SplitSide side)
        {
            var visited = new HashSet<RoadStep> { first };
            var named = first.Edge;
            var isAsset = first.Has(RoadEdgeFlags.BridgeAsset);
            for (var step = first; visited.Count < m_Query.MaxEdges;)
            {
                var from = step;
                var node = m_Graph.GetNode(from.EndNode);
                if (node.IsOutsideConnection || node.IsBoundary)
                    break;
                var next = m_Graph.GetNext(from, uTurns: false).Where(s => IsSameStructure(from, s))
                    .OrderBy(s => Math.Abs(TurnAngles.Between(from.ExitHeading, s.EntryHeading))).ThenBy(s => s.Edge.Id).FirstOrDefault();
                if (next.Edge == null || !visited.Add(next))
                    break;
                length += next.Edge.Length;
                isAsset |= next.Has(RoadEdgeFlags.BridgeAsset);
                named = string.IsNullOrEmpty(named.StructureName) ? next.Edge : named;
                step = next;
            }

            var isNamed = !string.IsNullOrEmpty(named.StructureName);
            Add(new RoadDestination(first.Structure == RoadEdgeFlags.Tunnel ? DestinationKind.Tunnel : DestinationKind.Bridge,
                isNamed ? named.StructureName : null, distance, first.Edge.Id, length, isCustomName: isNamed && named.IsCustomName, isBridgeAsset: isAsset, nextSplit: side));
        }

        /// <summary>
        /// Art arda gelen, ikisinin de adı varsa aynı adı taşıyan tünel veya köprü parçaları tek yapıdır. Yükseltilmiş yoldan
        /// oyunun gerçek köprüsüne geçiş ise yeni bir yapıdır; yoksa viyadükteki sürücü köprünün zaten üstünde sayılırdı.
        /// </summary>
        private static bool IsSameStructure(RoadStep a, RoadStep b)
        {
            if (a.Structure == RoadEdgeFlags.None || a.Structure != b.Structure)
                return false;
            var isNamed = !string.IsNullOrEmpty(a.Edge.StructureName) && !string.IsNullOrEmpty(b.Edge.StructureName);
            return isNamed ? a.Edge.StructureName == b.Edge.StructureName : a.Has(RoadEdgeFlags.BridgeAsset) == b.Has(RoadEdgeFlags.BridgeAsset);
        }

        /// <summary>Sıra tümüyle içerikten gelir: eşit mesafelerde sonuç, kenarların eklenme sırasına bağlı kalmaz.</summary>
        private readonly struct Label : IComparable<Label>
        {
            public readonly RoadStep Step, Previous;
            public readonly float Distance;
            public readonly DistrictPair Districts;

            /// <summary>Kolun ilk ayrımında seçilen taraf.</summary>
            public readonly SplitSide Side;

            public Label(RoadStep step, RoadStep previous, float distance, DistrictPair districts, SplitSide side)
            {
                Side = side;
                Step = step;
                Previous = previous;
                Distance = distance;
                Districts = districts;
            }

            public int CompareTo(Label other)
            {
                var order = Distance.CompareTo(other.Distance);
                order = order != 0 ? order : Compare(Step, other.Step);
                return order != 0 ? order : Compare(Previous, other.Previous);
            }

            private static int Compare(RoadStep a, RoadStep b)
            {
                var order = a.Edge.Id.CompareTo(b.Edge.Id);
                return order != 0 ? order : a.Forward.CompareTo(b.Forward);
            }
        }
    }
}
