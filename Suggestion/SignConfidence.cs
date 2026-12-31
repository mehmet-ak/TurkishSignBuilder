using System;

namespace TurkishSignBuilder.Suggestion
{
    /// <summary>
    /// Önerinin güven puanı: üç ölçünün (0-1) ağırlıklı ortalaması. Hedefler yarısını taşır; kusursuz bir kavşak, yazacak iyi
    /// bir şey olmadan eşiği geçemez.
    /// </summary>
    internal static class SignConfidence
    {
        public const float Threshold = 0.55f;
        public const float DecisionWeight = 0.25f, TargetWeight = 0.5f, DistanceWeight = 0.25f;

        /// <summary>Okunan ağ yarıda kesildiyse daha kısa bir yol görülmemiş olabilir.</summary>
        public const float TruncatedPenalty = 0.2f;

        public static float Combine(float decision, float targets, float distance)
        {
            return Clamp(DecisionWeight * Clamp(decision) + TargetWeight * Clamp(targets) + DistanceWeight * Clamp(distance));
        }

        /// <summary>İdeal aralıkta 1; sınırlara doğru düzgünce iner.</summary>
        public static float FitDistance(float distance, float min, float idealFrom, float idealTo, float max)
        {
            const float atMin = 0.3f, atMax = 0.4f;

            if (distance < idealFrom)
                return idealFrom <= min ? 1 : atMin + (1 - atMin) * Clamp((distance - min) / (idealFrom - min));
            return distance <= idealTo ? 1 : 1 - (1 - atMax) * Clamp((distance - idealTo) / (max - idealTo));
        }

        private static float Clamp(float value) => Math.Min(Math.Max(value, 0), 1);
    }
}
