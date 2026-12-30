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
        private readonly HashSet<string> m_KnownRoads;
        private readonly HashSet<string> m_KnownDistricts;
        private readonly Dictionary<(DestinationKind, string, int), RoadDestination> m_Found = new Dictionary<(DestinationKind, string, int), RoadDestination>();

        public DestinationSearch(RoadGraph graph, GraphQuery query, IEnumerable<string> knownRoads, IEnumerable<string> knownDistricts)
        {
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

        /// <summary>Kenar bütçesi veya okunan graf bitti.</summary>
        public bool IsTruncated { get; private set; }

        /// <summary>Hedefleri önceliğe göre sıralar ve her türü sınırlar.</summary>
        public IReadOnlyList<RoadDestination> GetResult()
        {
            return m_Found.Values.GroupBy(d => d.Kind).OrderBy(g => g.Key).SelectMany(g => g
                .OrderByDescending(d => d.IsHighway).ThenBy(d => d.Distance).ThenBy(d => d.Name, StringComparer.Ordinal).ThenBy(d => d.SourceId)
                .Take(m_Query.MaxTargetsPerKind)).ToList();
        }

        /// <summary>
        /// Bir çıkış kolundan ileriye, en kısa mesafe sırasıyla (Dijkstra) yayılır. Her kenara her yönde bir kez girildiği için
        /// halkalarda takılmaz.
        /// </summary>
        /// <param name="districts">Sürücünün kavşağa girerken bulunduğu ilçe.</param>
        /// <param name="blocked">Geri dönülmeyecek düğümler; yoksa kol, kavşaktan geçip öteki kolların hedeflerini toplar.</param>
        public void Explore(RoadStep entry, RoadExit exit, DistrictPair districts, ICollection<int> blocked, int maxEdges)
        {
            var queue = new SortedSet<Label> { new Label(exit.Step, entry, exit.Distance, districts) };
            var settled = new HashSet<RoadStep>();
            while (queue.Count > 0)
            {
                var label = queue.Min;
                queue.Remove(label);
                if (label.Distance > m_Query.MaxDistance)
                    break;
                if (settled.Contains(label.Step))
                    continue;
                if (Visited >= maxEdges)
                {
                    IsTruncated = true;
                    break;
                }

                settled.Add(label.Step);
                var current = Enter(label.Step, label.Previous, label.Distance, label.Districts);
                var distance = label.Distance + label.Step.Edge.Length;
                if (distance > m_Query.MaxDistance || blocked.Contains(label.Step.EndNode))
                    continue;

                var node = m_Graph.GetNode(label.Step.EndNode);
                if (Arrive(node, distance))
                    continue;
                if (node.IsBoundary)
                {
                    IsTruncated = true;
                    continue;
                }

                foreach (var next in m_Graph.GetNext(label.Step, uTurns: false).Where(s => !settled.Contains(s)))
                    queue.Add(new Label(next, label.Step, distance, current));
            }
        }

        /// <summary>Tabelanın içinde durduğu tünel veya köprüyü, kalan uzunluğuyla ekler.</summary>
        public void Start(RoadStep step, float remaining)
        {
            Visited++;
            if (step.Structure != RoadEdgeFlags.None)
                AddStructure(step, 0, remaining);
        }

        /// <summary>Kenarın başına varıldı.</summary>
        /// <returns>Bundan sonra sürücünün bulunduğu ilçe.</returns>
        public DistrictPair Enter(RoadStep step, RoadStep previous, float distance, DistrictPair current)
        {
            Visited++;
            var edge = step.Edge;
            if (!string.IsNullOrEmpty(edge.RoadName) && !m_KnownRoads.Contains(edge.RoadName))
                Add(new RoadDestination(DestinationKind.NamedRoad, edge.RoadName, distance, edge.Id, isHighway: step.Has(RoadEdgeFlags.Highway)));
            if (step.Structure != RoadEdgeFlags.None && !IsSameStructure(previous, step))
                AddStructure(step, distance, edge.Length);

            // Bir yanı hâlâ eski ilçede olan yol sınır boyunca gidiyordur; ilçeye ancak iki yanı da ayrılınca girilir.
            if (edge.Districts.IsEmpty)
                return current;
            var shared = edge.Districts.Shared(current);
            if (!shared.IsEmpty)
                return shared;
            foreach (var name in edge.Districts.Names.Where(n => !m_KnownDistricts.Contains(n)))
                Add(new RoadDestination(DestinationKind.District, name, distance, edge.Id));
            return edge.Districts;
        }

        /// <summary>Düğüme varıldı.</summary>
        /// <returns>Düğüm şehrin dışına çıkıyor; daha ilerisi yok.</returns>
        public bool Arrive(RoadNode node, float distance)
        {
            if (node.IsOutsideConnection)
                Add(new RoadDestination(DestinationKind.OutsideConnection, string.IsNullOrEmpty(node.OutsideName) ? null : node.OutsideName, distance, node.Id));
            return node.IsOutsideConnection;
        }

        private void Add(RoadDestination destination)
        {
            if (!m_Found.TryGetValue(destination.Key, out var known) || destination.Distance < known.Distance)
                m_Found[destination.Key] = destination;
        }

        /// <summary>Yapının sonuna kadar gider; uzunluk mesafe sınırına takılmaz, yoksa uzun tünel levhada kısa görünür.</summary>
        private void AddStructure(RoadStep first, float distance, float length)
        {
            var visited = new HashSet<RoadStep> { first };
            var name = first.Edge.StructureName;
            for (var step = first; visited.Count < m_Query.MaxEdges;)
            {
                var from = step;
                var next = m_Graph.GetNext(from, uTurns: false).Where(s => IsSameStructure(from, s))
                    .OrderBy(s => Math.Abs(TurnAngles.Between(from.ExitHeading, s.EntryHeading))).ThenBy(s => s.Edge.Id).FirstOrDefault();
                if (next.Edge == null || !visited.Add(next))
                    break;
                length += next.Edge.Length;
                name = string.IsNullOrEmpty(name) ? next.Edge.StructureName : name;
                step = next;
            }

            Add(new RoadDestination(first.Structure == RoadEdgeFlags.Tunnel ? DestinationKind.Tunnel : DestinationKind.Bridge,
                string.IsNullOrEmpty(name) ? null : name, distance, first.Edge.Id, length));
        }

        /// <summary>Art arda gelen, ikisinin de adı varsa aynı adı taşıyan tünel veya köprü parçaları tek yapıdır.</summary>
        private static bool IsSameStructure(RoadStep a, RoadStep b)
        {
            return a.Structure != RoadEdgeFlags.None && a.Structure == b.Structure
                && (string.IsNullOrEmpty(a.Edge.StructureName) || string.IsNullOrEmpty(b.Edge.StructureName) || a.Edge.StructureName == b.Edge.StructureName);
        }

        /// <summary>Sıra tümüyle içerikten gelir: eşit mesafelerde sonuç, kenarların eklenme sırasına bağlı kalmaz.</summary>
        private readonly struct Label : IComparable<Label>
        {
            public readonly RoadStep Step, Previous;
            public readonly float Distance;
            public readonly DistrictPair Districts;

            public Label(RoadStep step, RoadStep previous, float distance, DistrictPair districts)
            {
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
