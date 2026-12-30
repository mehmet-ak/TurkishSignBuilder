using System.Collections.Generic;
using System.Linq;

namespace TurkishSignBuilder.Topology
{
    /// <summary>
    /// Kavşaktaki geçiş izinlerini şeritlerden çıkarır. Şeritler uçlarındaki ortak noktalarla birbirine bağlanır; oyun iki ucu
    /// çakışan geçişe hiç şerit koymaz, gelen ve giden şeride aynı noktayı verir. Bu yüzden şeridin sahibine değil noktasına bakılır.
    /// </summary>
    /// <typeparam name="TPoint">Şerit ucunun kimliği.</typeparam>
    internal sealed class JunctionLanes<TPoint>
    {
        private readonly HashSet<(TPoint Point, int Edge)> m_Arrivals = new HashSet<(TPoint Point, int Edge)>();
        private readonly Dictionary<TPoint, HashSet<int>> m_Departures = new Dictionary<TPoint, HashSet<int>>();
        private readonly List<(TPoint From, TPoint To, bool IsForbidden, bool IsUnsafe)> m_Lanes = new List<(TPoint From, TPoint To, bool IsForbidden, bool IsUnsafe)>();

        /// <summary>Şeridi okunamadığı için serbest sayılan gelişler.</summary>
        public int UnresolvedCount { get; private set; }

        /// <summary>Kenarın düğüme varan şeridi.</summary>
        public void AddArrival(TPoint point, int edge) => m_Arrivals.Add((point, edge));

        /// <summary>Kenarın düğümden ayrılan şeridi.</summary>
        public void AddDeparture(TPoint point, int edge)
        {
            if (!m_Departures.TryGetValue(point, out var edges))
                m_Departures.Add(point, edges = new HashSet<int>());
            edges.Add(edge);
        }

        /// <summary>Düğümün içindeki şerit.</summary>
        /// <param name="isForbidden">Oyun yasak dönüşün şeridini de oluşturur, yalnızca işaretler.</param>
        /// <param name="isUnsafe">Oyunun yalnızca zorunlu kalınca kullandığı geçiş; böyle bir U dönüşü gerçek dönüş yeri sayılmaz.</param>
        public void AddLane(TPoint from, TPoint to, bool isForbidden, bool isUnsafe) => m_Lanes.Add((from, to, isForbidden, isUnsafe));

        /// <returns>Yasal geçişler; düğüme varan şerit yoksa null.</returns>
        public IReadOnlyCollection<(int From, int To)> Resolve()
        {
            if (m_Arrivals.Count == 0)
                return null;

            var legal = m_Lanes.Where(l => !l.IsForbidden).ToLookup(l => l.From);
            var known = new HashSet<TPoint>(m_Lanes.Select(l => l.From));
            var result = new HashSet<(int From, int To)>();
            var resolved = new HashSet<int>();
            foreach (var (point, edge) in m_Arrivals)
            {
                if (known.Contains(point) || m_Departures.ContainsKey(point))
                    resolved.Add(edge);
                foreach (var to in Reach(point, legal, unsafeLanes: true).Where(to => to != edge))
                    result.Add((edge, to));
                if (Reach(point, legal, unsafeLanes: false).Contains(edge))
                    result.Add((edge, edge));
            }

            // Hiçbir şeridi bulunamayan kenar kapalı değil, okunamamıştır; çıkmaz sokak gibi görünmesin.
            var unresolved = m_Arrivals.Select(a => a.Edge).Distinct().Where(e => !resolved.Contains(e)).ToList();
            UnresolvedCount = unresolved.Count;
            foreach (var edge in unresolved)
                result.UnionWith(m_Departures.Values.SelectMany(d => d).Where(to => to != edge).Select(to => (edge, to)));
            return result;
        }

        private HashSet<int> Reach(TPoint start, ILookup<TPoint, (TPoint From, TPoint To, bool IsForbidden, bool IsUnsafe)> lanes, bool unsafeLanes)
        {
            var edges = new HashSet<int>();
            var visited = new HashSet<TPoint> { start };
            var points = new List<TPoint>(visited);
            for (var i = 0; i < points.Count; i++)
            {
                var point = points[i];
                if (m_Departures.TryGetValue(point, out var departures))
                    edges.UnionWith(departures);
                foreach (var lane in lanes[point].Where(l => unsafeLanes || !l.IsUnsafe))
                {
                    if (visited.Add(lane.To))
                        points.Add(lane.To);
                }
            }

            return edges;
        }
    }
}
