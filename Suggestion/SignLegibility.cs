using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Rendering;

namespace TurkishSignBuilder.Suggestion
{
    /// <summary>
    /// Levha yolda gerçekten okunur mu? Uzun adlar levhayı değil, yolun genişliği sabit olduğu için harfleri değiştirir; boyu
    /// tahmin etmek yerine levha düzeni ve taşıyıcı ölçülerinden alınır.
    /// </summary>
    internal static class SignLegibility
    {
        /// <summary>En küçük büyük harf (metre); otoyolda sürücü daha uzaktan okur.</summary>
        public const float MinHighwayLetter = 0.18f, MinStreetLetter = 0.12f;

        public static float GetLetterHeight(SignConfig config, RoadProfile road)
        {
            return SignStructure.ForRoad(config.Carrier, SignLayout.BuildFace(config), road, false).Scale;
        }

        public static bool IsReadable(SignConfig config, RoadProfile road, bool isHighway)
        {
            return GetLetterHeight(config, road) >= (isHighway ? MinHighwayLetter : MinStreetLetter);
        }
    }
}
