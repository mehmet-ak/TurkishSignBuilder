// Bu değerler kayıt dosyasına sıra numarasıyla yazılır (Systems/SignSaveFormat.cs): sıra değiştirilmez, yeni değer sona eklenir.
namespace TurkishSignBuilder.Domain
{
    /// <summary>Eksen 1: 3D taşıyıcı tipi.</summary>
    public enum CarrierType
    {
        FullGantry,
        CantileverL,
        TwinPost,
        SinglePost,

        /// <summary>Orta refüjdeki tek direkten iki yana açılan konsol.</summary>
        CantileverT,

        /// <summary>Direksiz; üstgeçit veya viyadük kenarına asılır.</summary>
        BridgeMount,
    }

    /// <summary>Beton kaidenin ne kadar uzayacağı.</summary>
    public enum FootingMode
    {
        /// <summary>Yükseltilmiş yolda <see cref="Compact"/>, zemindeki yolda ve arazide <see cref="ExtendToGround"/>.</summary>
        Auto,

        /// <summary>Yalnızca bastığı yüzeye oturan kısa kaide; köprünün altından sarkmaz.</summary>
        Compact,

        /// <summary>Ayağın altındaki araziye kadar iner.</summary>
        ExtendToGround,
    }

    /// <summary>Eksen 2: KGM yol teması.</summary>
    public enum RoadTheme
    {
        HighwayGreen,
        StateRoadBlue,
        UrbanWhite,

        /// <summary>Turistik yol ve ören yeri.</summary>
        TouristBrown,
    }

    /// <summary>Eksen 3: 2D levha şablonu.</summary>
    public enum SignTemplate
    {
        LaneOverhead,
        ExitDiverge,
        DistanceKm,

        /// <summary>Meskûn mahal levhası (B-9) ve sonu (B-10).</summary>
        Settlement,

        /// <summary>Tünel, viyadük ve köprü isim levhası.</summary>
        StructureInfo,
    }

    /// <summary>Şerit yönlendirme bölmesinin oku.</summary>
    public enum ArrowType
    {
        /// <summary>Her şeride bir ↓.</summary>
        DownLane,

        /// <summary>↗</summary>
        ExitRight,

        /// <summary>↖</summary>
        ExitLeft,

        /// <summary>→</summary>
        RightTurn,

        /// <summary>←</summary>
        LeftTurn,

        /// <summary>Her şeride bir ↑.</summary>
        Straight,

        /// <summary>Her şeride ↓, en sağ şeride ayrıca ↗ (hem devam eden hem ayrılan şerit).</summary>
        DownAndExitRight,

        None,
    }

    /// <summary>Yapı isim levhasının figürü.</summary>
    public enum StructureFigure
    {
        /// <summary>B-49 tünel figürü, adın solunda.</summary>
        Tunnel,

        /// <summary>Köprü figürü, adın üstünde.</summary>
        Bridge,

        /// <summary>Figürsüz; KGM'nin viyadük ve köprü isim levhaları böyledir.</summary>
        None,
    }

    /// <summary>Kavşak numarası plakasının zemini.</summary>
    public enum PlaqueColor
    {
        Orange,
        Green,
        Blue,
        White,
    }
}
