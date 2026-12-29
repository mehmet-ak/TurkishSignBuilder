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
    }

    /// <summary>Eksen 2: KGM yol teması.</summary>
    public enum RoadTheme
    {
        HighwayGreen,
        StateRoadBlue,
        UrbanWhite,
    }

    /// <summary>Eksen 3: 2D levha şablonu.</summary>
    public enum SignTemplate
    {
        LaneOverhead,
        ExitDiverge,
        DistanceKm,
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

    /// <summary>Kavşak numarası plakasının zemini.</summary>
    public enum PlaqueColor
    {
        Orange,
        Green,
        Blue,
        White,
    }
}
