using System;
using System.Collections.Generic;
using System.Linq;

namespace TurkishSignBuilder.Topology
{
    [Flags]
    internal enum RoadAheadFlags
    {
        None = 0,

        /// <summary>Kavşağa <see cref="TopologyAnalyzer.NearJunctionDistance"/> metreden yakın; tabela için geç kalınmış yer.</summary>
        NearJunction = 1,

        /// <summary>Tabelanın yeri dönel kavşağın halkasında.</summary>
        InsideRoundabout = 2,

        /// <summary>Yolun sonu; ileride seçilecek kol yok.</summary>
        DeadEnd = 4,

        /// <summary>Karar noktası arama sınırının veya okunan grafın dışında.</summary>
        DecisionOutOfRange = 8,

        /// <summary>Hiç çıkışı olmayan kapalı halka yol.</summary>
        ClosedLoop = 16,

        /// <summary>Raporda hiçbir yol adı yok.</summary>
        Unnamed = 32,

        /// <summary>Sorulan yönde trafik akmıyor; rapor yalnızca yolu anlatır.</summary>
        WrongWay = 64,
    }

    internal enum DecisionKind
    {
        None,

        /// <summary>En az iki yasal kolu olan kavşak.</summary>
        Junction,

        /// <summary>Hafif açılarla ikiye ayrılan yol: çıkış rampası veya otoyol ayrımı.</summary>
        Diverge,
        Roundabout,

        /// <summary>Tek yönde devam eden yolun adı veya sınıfı değişiyor.</summary>
        RoadChange,
        OutsideConnection,
        DeadEnd,
    }

    /// <summary>Çıkış kolunun, kavşağa giren sürücüye göre yönü.</summary>
    internal enum TurnDirection
    {
        Straight,
        SlightRight,
        Right,
        SlightLeft,
        Left,
        UTurn,
    }

    /// <summary>Çıkış kolunun otoyol ayrımındaki görevi.</summary>
    internal enum ExitRole
    {
        /// <summary>Otoyol ayrımı değil.</summary>
        Ordinary,

        /// <summary>Otoyolun devamı.</summary>
        Mainline,

        /// <summary>Otoyoldan ayrılan rampa.</summary>
        Ramp,

        /// <summary>Eşdeğer iki otoyol kolundan biri (Y ayrımı).</summary>
        Fork,
    }

    /// <summary>
    /// Kolun kendi ilk ayrımında hedefe giden taraf; ancak ayrım karar noktasından en çok
    /// <see cref="TopologyAnalyzer.NextSplitRange"/> metre sonraysa bilinir.
    /// </summary>
    internal enum SplitSide
    {
        /// <summary>Menzilde ayrım yok, hedefe ayrımdan önce varılıyor veya ayrım parçalı bir dönel kavşak halkası.</summary>
        None,
        Left,
        Straight,
        Right,
    }

    /// <summary>Sıra, hedeflerin önceliğidir.</summary>
    internal enum DestinationKind
    {
        OutsideConnection,
        District,
        NamedRoad,
        Tunnel,
        Bridge,
    }

    internal sealed class RoadDestination
    {
        public DestinationKind Kind { get; }

        /// <summary>Bilinmiyorsa null.</summary>
        public string Name { get; }

        /// <summary>Tabeladan itibaren metre.</summary>
        public float Distance { get; }

        /// <summary>Tünel ve köprüde ardışık parçaların toplam uzunluğu; tabela yapının içindeyse kalan kısmı. Diğerlerinde 0.</summary>
        public float Length { get; }

        /// <summary>Adı geçen yol otoyol; dış bağlantıda şehirden otoyolla çıkılıyor.</summary>
        public bool IsHighway { get; }

        /// <summary>Adı oyuncu verdi; değilse oyun üretti. İlçelerde bilinmez.</summary>
        public bool IsCustomName { get; }

        /// <summary>
        /// Tabela otoyoldayken, otoyoldan inilen sokakların ilçesi veya inilen ilk adlı cadde. İlçe, otoyolun yalnızca
        /// içinden geçtiklerinden önce gelir.
        /// </summary>
        public bool IsLanding { get; }

        /// <summary>Köprünün en az bir parçası oyunun gerçek köprü nesnesi; değilse yalnızca yükseltilmiş yoldur.</summary>
        public bool IsBridgeAsset { get; }

        /// <summary>Kola girdikten sonraki ilk ayrımda hedefe en kısa yoldan giden taraf.</summary>
        public SplitSide NextSplit { get; }

        /// <summary>Aynı hedefe başka bir çıkış kolundan daha kısa yoldan gidilmiyor.</summary>
        public bool IsShortest { get; internal set; } = true;

        /// <summary>Hedefin bulunduğu düğüm (dış bağlantı) veya kenar (diğerleri).</summary>
        public int SourceId { get; }

        public RoadDestination(DestinationKind kind, string name, float distance, int sourceId, float length = 0, bool isHighway = false, bool isCustomName = false, bool isLanding = false, bool isBridgeAsset = false,
            SplitSide nextSplit = SplitSide.None)
        {
            Kind = kind;
            Name = name;
            Distance = distance;
            SourceId = sourceId;
            Length = length;
            IsHighway = isHighway;
            IsCustomName = isCustomName;
            IsLanding = isLanding;
            IsBridgeAsset = isBridgeAsset;
            NextSplit = nextSplit;
        }

        /// <summary>Aynı hedefi anlatan kayıtlarda aynıdır.</summary>
        internal (DestinationKind Kind, string Name, int Source) Key => (Kind, Name, Name == null ? SourceId : 0);

        public override string ToString() => FormattableString.Invariant($"{Kind} {Name ?? "?"} @{Distance:0}{(Length > 0 ? $" L{Math.Round(Length)}" : "")}{(IsLanding ? " (landing)" : "")}{(NextSplit == SplitSide.None ? "" : $" (then {NextSplit})")}{(IsShortest ? "" : " (detour)")}");
    }

    internal sealed class RoadExit
    {
        public TurnDirection Direction { get; internal set; }
        public ExitRole Role { get; internal set; }

        /// <summary>Giriş yönünden sapma (derece); sağa artı.</summary>
        public float Angle { get; }

        public RoadStep Step { get; }

        /// <summary>Tabeladan kolun başına kadar metre; dönel kavşakta halkada gidilen yol dahildir.</summary>
        public float Distance { get; }

        /// <summary>
        /// Önce türüne, sonra uzaklığına göre; adlı yollarda önce otoyollar, ilçelerde önce sokaklarına inilenler. Otoyol
        /// rampasının indiği en yakın ilçe bütün listenin, en yakın cadde adlı yolların başındadır.
        /// </summary>
        public IReadOnlyList<RoadDestination> Destinations { get; internal set; } = new RoadDestination[0];

        /// <summary>Kenar bütçesi veya okunan graf bitti; daha uzakta başka hedefler olabilir.</summary>
        public bool IsTruncated { get; internal set; }

        public string RoadName => Step.Edge.RoadName;
        public int Lanes => Step.Lanes;
        public bool IsHighway => Step.Has(RoadEdgeFlags.Highway);
        public bool IsOneWay => Step.OpposingLanes == 0;

        public RoadExit(RoadStep step, float angle, float distance)
        {
            Step = step;
            Angle = angle;
            Distance = distance;
        }

        public override string ToString() => FormattableString.Invariant($"{Direction} ({Angle:0}°, {Role}) {RoadName ?? "?"} @{Distance:0}: {string.Join(", ", Destinations)}");
    }

    /// <summary>Tabelanın önündeki yolun özeti; yön ve mesafeler tabelayı okuyan sürücüye göredir.</summary>
    internal sealed class RoadAheadReport
    {
        /// <summary>Tabelanın durduğu yol, gidiş yönünde.</summary>
        public RoadStep Road { get; }

        public RoadAheadFlags Flags { get; internal set; }
        public DecisionKind Decision { get; internal set; }

        /// <summary>Karar noktasının düğümü; dönel kavşakta halkaya girilen düğüm. Karar yoksa null.</summary>
        public int? DecisionNode { get; internal set; }

        /// <summary>Karar noktasına metre; karar yoksa bakılabilen yolun uzunluğu.</summary>
        public float DecisionDistance { get; internal set; }

        /// <summary>
        /// Karar noktasına varmadan geçilen ilçe sınırları, tünel ve köprüler, yol adları; varılan dış bağlantı. Karar noktası
        /// menzil dışındaysa, yolun daha ileride ulaştığı bütün dış bağlantılar.
        /// </summary>
        public IReadOnlyList<RoadDestination> Ahead { get; internal set; } = new RoadDestination[0];

        /// <summary>Sağdan sola; U dönüşü sonda.</summary>
        public IReadOnlyList<RoadExit> Exits { get; internal set; } = new RoadExit[0];

        public int VisitedEdges { get; internal set; }

        /// <summary>İkinci kademede, bütün kollarda dolaşılan otoyol ve arter kenarları.</summary>
        public int VisitedBackbone { get; internal set; }

        public RoadAheadReport(RoadStep road)
        {
            Road = road;
        }

        public bool Has(RoadAheadFlags flag) => (Flags & flag) != 0;

        public override string ToString()
        {
            return FormattableString.Invariant($"{Decision} @{DecisionDistance:0} [{Flags}] ahead: {string.Join(", ", Ahead)}")
                + string.Concat(Exits.Select(e => Environment.NewLine + "    " + e));
        }
    }
}
