using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Systems
{
    /// <summary>
    /// Akıllı Öneri'nin otoyol levhası rengi; ayar dosyasına adıyla yazılır. Oyunda devlet yolu diye ayrı bir yol sınıfı
    /// yoktur, seçimi oyuncu yapar. İlk değer varsayılandır: oyunun okuyucusu tanımadığı adı ona düşürür. Tip adında "i"
    /// bulunmaz (nedeni <see cref="LanguagePreference"/>'tadır).
    /// </summary>
    public enum MotorwayColor
    {
        /// <summary>Devlet yolu.</summary>
        Blue,

        /// <summary>Otoyol.</summary>
        Green,
    }

    internal static class MotorwayColors
    {
        public static RoadTheme ToTheme(MotorwayColor color) => color == MotorwayColor.Green ? RoadTheme.HighwayGreen : RoadTheme.StateRoadBlue;

        public static MotorwayColor GetOther(MotorwayColor color) => color == MotorwayColor.Green ? MotorwayColor.Blue : MotorwayColor.Green;
    }
}
