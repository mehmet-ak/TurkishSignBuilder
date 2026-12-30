namespace TurkishSignBuilder.Topology
{
    /// <summary>Tabelanın yol üzerindeki yeri ve ileriye doğru aramanın sınırları.</summary>
    internal sealed class GraphQuery
    {
        public const float DefaultMaxDistance = 2000;
        public const int DefaultMaxEdges = 256;

        public int Edge { get; }

        /// <summary>Kenarın Start ucundan End ucuna doğru yer (0-1); gidiş yönüne göre değişmez.</summary>
        public float T { get; }

        /// <summary>Trafik Start'tan End'e doğru akıyor.</summary>
        public bool Forward { get; }

        /// <summary>Tabeladan itibaren toplam mesafe (metre).</summary>
        public float MaxDistance { get; set; } = DefaultMaxDistance;

        /// <summary>Ziyaret edilen toplam kenar; karar noktasından sonra kalanı çıkış kolları arasında paylaştırılır.</summary>
        public int MaxEdges { get; set; } = DefaultMaxEdges;

        /// <summary>Bir listede her türden en çok bu kadar hedef bulunur.</summary>
        public int MaxTargetsPerKind { get; set; } = 4;

        public GraphQuery(int edge, float t, bool forward)
        {
            Edge = edge;
            T = t;
            Forward = forward;
        }
    }
}
