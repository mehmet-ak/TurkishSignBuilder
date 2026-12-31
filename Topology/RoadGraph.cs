using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Geometry;

namespace TurkishSignBuilder.Topology
{
    [Flags]
    internal enum RoadEdgeFlags
    {
        None = 0,

        /// <summary>Otoyol kurallarıyla işleyen yol; rampalar da böyledir.</summary>
        Highway = 1,
        Tunnel = 2,

        /// <summary>Köprü veya viyadük.</summary>
        Bridge = 4,

        /// <summary>Ayrı kenarlardan çizilmiş dönel kavşağın halkası. Tek düğümlük dönel kavşak için <see cref="RoadNode.IsRoundabout"/>.</summary>
        Roundabout = 8,

        /// <summary>İki gidiş yönü refüjle ayrılmış.</summary>
        Divided = 16,

        /// <summary>Oyunun gerçek köprü nesnesi. Yalnızca yükseltilmiş çizilen yol <see cref="Bridge"/>'dir ama bu değildir.</summary>
        BridgeAsset = 32,
    }

    internal sealed class RoadNode
    {
        public int Id { get; }
        public Vec3 Position { get; }

        /// <summary>Tek düğümden oluşan dönel kavşak; oyunun kendi dönel kavşağı böyledir.</summary>
        public bool IsRoundabout { get; set; }

        public bool IsOutsideConnection { get; set; }

        /// <summary>Şehir dışı bağlantının adı; bilinmiyorsa null.</summary>
        public string OutsideName { get; set; }

        /// <summary>Adı oyuncu verdi; değilse oyun üretti.</summary>
        public bool IsCustomName { get; set; }

        /// <summary>
        /// Grafı kuran okuyucu burada durdu: bağlı kenarların bir kısmı (veya otoyol olmayanlar) grafta yoktur. Çıkmaz sokak
        /// sayılmaması için gereklidir.
        /// </summary>
        public bool IsBoundary { get; set; }

        public RoadNode(int id, Vec3 position)
        {
            Id = id;
            Position = position;
        }
    }

    /// <summary>Yolun iki yanındaki ilçeler; ilçe sınırından geçen yolda farklıdır, ilçe yoksa null.</summary>
    internal readonly struct DistrictPair
    {
        public readonly string Left, Right;

        public DistrictPair(string left, string right)
        {
            Left = string.IsNullOrEmpty(left) ? null : left;
            Right = string.IsNullOrEmpty(right) ? null : right;
        }

        public bool IsEmpty => Left == null && Right == null;

        public bool Contains(string name) => name != null && (name == Left || name == Right);

        /// <summary>Yalnızca verilen yoldakilerle ortak ilçeler.</summary>
        public DistrictPair Shared(DistrictPair other) => new DistrictPair(other.Contains(Left) ? Left : null, other.Contains(Right) ? Right : null);

        /// <summary>Aynı yolun karşı yönden görünüşü.</summary>
        public DistrictPair Mirrored() => new DistrictPair(Right, Left);

        public IEnumerable<string> Names => new[] { Left, Right }.Where(n => n != null).Distinct();
    }

    internal sealed class RoadEdge
    {
        public int Id { get; }
        public int Start { get; }
        public int End { get; }
        public float Length { get; }

        /// <summary>Eğrinin iki ucundaki teğet; ikisi de Start'tan End'e doğru bakar.</summary>
        public Vec3 StartTangent { get; }
        public Vec3 EndTangent { get; }

        /// <summary>Start'tan End'e ve tersine giden şerit sayısı; 0, o yönün yasak olduğu anlamına gelir.</summary>
        public int ForwardLanes { get; set; } = 1;
        public int BackwardLanes { get; set; } = 1;

        /// <summary>Yolun adı; bilinmiyorsa null.</summary>
        public string RoadName { get; set; }

        /// <summary>Yolun veya yapının adını oyuncu verdi; değilse oyun üretti.</summary>
        public bool IsCustomName { get; set; }

        /// <summary>Tünelin veya köprünün kendi adı; yoksa null. Tünelinki yolun adıyla aynı olabilir (<see cref="TunnelName"/>).</summary>
        public string StructureName { get; set; }

        /// <summary>km/sa</summary>
        public float SpeedLimit { get; set; }

        /// <summary>Start'tan End'e bakan sürücünün solu ve sağı.</summary>
        public DistrictPair Districts { get; set; }
        public RoadEdgeFlags Flags { get; set; }

        public RoadEdge(int id, int start, int end, float length, Vec3 startTangent, Vec3 endTangent)
        {
            Id = id;
            Start = start;
            End = end;
            Length = length;
            StartTangent = startTangent;
            EndTangent = endTangent;
        }
    }

    /// <summary>Bir kenarın belli bir yönde gidilen hali.</summary>
    internal readonly struct RoadStep : IEquatable<RoadStep>
    {
        public readonly RoadEdge Edge;
        public readonly bool Forward;

        public RoadStep(RoadEdge edge, bool forward)
        {
            Edge = edge;
            Forward = forward;
        }

        public int StartNode => Forward ? Edge.Start : Edge.End;
        public int EndNode => Forward ? Edge.End : Edge.Start;
        public int Lanes => Forward ? Edge.ForwardLanes : Edge.BackwardLanes;
        public int OpposingLanes => Forward ? Edge.BackwardLanes : Edge.ForwardLanes;
        public bool IsLegal => Lanes > 0;

        /// <summary>Bu yönde giden sürücünün solundaki ve sağındaki ilçeler.</summary>
        public DistrictPair Districts => Forward ? Edge.Districts : Edge.Districts.Mirrored();

        /// <summary>Kenara girerken ve kenardan çıkarken gidiş yönü.</summary>
        public Vec3 EntryHeading => Forward ? Edge.StartTangent : Edge.EndTangent * -1;
        public Vec3 ExitHeading => Forward ? Edge.EndTangent : Edge.StartTangent * -1;

        public bool Has(RoadEdgeFlags flag) => (Edge.Flags & flag) != 0;

        /// <summary>
        /// Şehrin dışına kadar izlenmeye değer yol: otoyol, 60 km/sa ve üstü veya bu yönde en az iki şeritli 50 km/sa'lik yol
        /// (bölünmüş devlet yolu). Ara sokaklar değildir.
        /// </summary>
        public bool IsBackbone => IsLegal && (Has(RoadEdgeFlags.Highway) || Edge.SpeedLimit > 59 || (Edge.SpeedLimit > 49 && Lanes > 1));

        /// <summary>Kenar tünel veya köprüyse o bayrak, değilse None.</summary>
        public RoadEdgeFlags Structure => Has(RoadEdgeFlags.Tunnel) ? RoadEdgeFlags.Tunnel : Edge.Flags & RoadEdgeFlags.Bridge;

        public bool Equals(RoadStep other) => Edge == other.Edge && Forward == other.Forward;
        public override bool Equals(object other) => other is RoadStep step && Equals(step);
        public override int GetHashCode() => Edge.Id * 2 + (Forward ? 1 : 0);
        public override string ToString() => $"{Edge.Id}{(Forward ? ">" : "<")}";
    }

    /// <summary>İkinci kademenin özeti; yalnızca günlük ve test içindir.</summary>
    internal sealed class BackboneExtension
    {
        public int Highways { get; set; }
        public int Arterials { get; set; }

        /// <summary>Yerel okumanın açık bıraktığı otoyol ve arter uçları.</summary>
        public int OpenEnds { get; set; }

        /// <summary>Ağın tamamının okunduğu mesafe (metre); ana hatlar bunun ötesine de uzanır.</summary>
        public float Distance { get; set; }

        /// <summary>Otoyol bütçesi, menzildeki ağ bitmeden doldu.</summary>
        public bool IsTruncated { get; set; }
        public double Milliseconds { get; set; }
    }

    /// <summary>Yolların düğüm ve kenar grafı. Kimlikler çağıranındır; sonuçlar ekleme sırasına bağlı değildir.</summary>
    internal sealed class RoadGraph
    {
        private readonly Dictionary<int, RoadNode> m_Nodes = new Dictionary<int, RoadNode>();
        private readonly Dictionary<int, RoadEdge> m_Edges = new Dictionary<int, RoadEdge>();
        private readonly Dictionary<int, List<RoadEdge>> m_Connected = new Dictionary<int, List<RoadEdge>>(); // Kimlik sırasıyla.
        private readonly List<RoadNode> m_OutsideNodes = new List<RoadNode>();
        private readonly Dictionary<int, HashSet<(int From, int To)>> m_Movements = new Dictionary<int, HashSet<(int From, int To)>>();

        public IReadOnlyCollection<RoadNode> Nodes => m_Nodes.Values;
        public IReadOnlyCollection<RoadEdge> Edges => m_Edges.Values;

        public IReadOnlyList<RoadNode> OutsideNodes => m_OutsideNodes;

        /// <summary>İkinci kademede okunanlar; kademe çalışmadıysa boş.</summary>
        public BackboneExtension Extension { get; } = new BackboneExtension();

        public RoadNode AddNode(RoadNode node)
        {
            m_Nodes.Add(node.Id, node);
            m_Connected.Add(node.Id, new List<RoadEdge>(4));
            if (node.IsOutsideConnection)
                m_OutsideNodes.Add(node);
            return node;
        }

        public RoadEdge AddEdge(RoadEdge edge)
        {
            if (!m_Nodes.ContainsKey(edge.Start) || !m_Nodes.ContainsKey(edge.End))
                throw new ArgumentException($"Edge {edge.Id} connects an unknown node");
            if (!(edge.Length >= 0) || float.IsInfinity(edge.Length))
                throw new ArgumentException($"Edge {edge.Id} has an invalid length");

            m_Edges.Add(edge.Id, edge);
            Connect(edge.Start, edge);
            if (edge.End != edge.Start)
                Connect(edge.End, edge);
            return edge;
        }

        private void Connect(int node, RoadEdge edge)
        {
            var edges = m_Connected[node];
            var index = edges.Count;
            while (index > 0 && edges[index - 1].Id > edge.Id)
                index--;
            edges.Insert(index, edge);
        }

        /// <summary>
        /// Düğümde izin verilen geçişler (gelinen kenar, gidilen kenar). Verilirse yalnızca bunlar yasaldır; iki kenarın aynı
        /// olması gerçek bir U dönüşü demektir. Hiç verilmeyen düğümde U dışındaki her geçiş serbesttir.
        /// </summary>
        public void SetMovements(int node, IEnumerable<(int From, int To)> movements)
        {
            if (!m_Nodes.ContainsKey(node))
                throw new ArgumentException($"Unknown node {node}");
            m_Movements[node] = new HashSet<(int From, int To)>(movements);
        }

        public bool Contains(int node) => m_Nodes.ContainsKey(node);
        public RoadNode GetNode(int id) => m_Nodes[id];
        public bool TryGetEdge(int id, out RoadEdge edge) => m_Edges.TryGetValue(id, out edge);

        /// <summary>Kenarın sonundaki düğümden yasal olarak devam edilebilen kenarlar, kimlik sırasıyla.</summary>
        /// <param name="uTurns">Gelinen kenara, gerçekten dönülebiliyorsa, geri dönüş de sayılır.</param>
        public IEnumerable<RoadStep> GetNext(RoadStep from, bool uTurns)
        {
            var node = from.EndNode;
            m_Movements.TryGetValue(node, out var movements);
            var edges = m_Connected[node];
            for (var i = 0; i < edges.Count; i++)
            {
                var edge = edges[i];
                for (var side = 0; side < 2; side++)
                {
                    var forward = side == 0;
                    var step = new RoadStep(edge, forward);
                    if (step.StartNode != node || !step.IsLegal)
                        continue;

                    var isUTurn = edge == from.Edge && forward != from.Forward;
                    if (isUTurn && !uTurns)
                        continue;
                    if (movements != null ? movements.Contains((from.Edge.Id, edge.Id)) : !isUTurn || m_Nodes[node].IsRoundabout)
                        yield return step;
                }
            }
        }
    }
}
