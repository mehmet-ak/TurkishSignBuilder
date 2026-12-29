using System;
using Colossal.Json;

namespace TurkishSignBuilder.Systems
{
    /// <summary>
    /// Levhaların gece parlaklığı; ayar dosyasına adıyla yazılır. Tip adında "i" bulunmaz
    /// (nedeni <see cref="LanguagePreference"/>'tadır).
    /// </summary>
    [JsonConverter(typeof(GlowLevelConverter))]
    public enum GlowLevel
    {
        Off,
        Low,
        High,
    }

    /// <summary>
    /// Bilinmeyen adları (v1.1.0'ın geliştirme sürümündeki "Normal") varsayılan değere çevirir. Oyunun kendi okuyucusu
    /// tanımadığı adı loglayıp enum'un ilk değerine, yani "Off"a düşürür.
    /// </summary>
    public sealed class GlowLevelConverter : IJsonConverter
    {
        public Variant ObjectToJson(object value) => new ProxyString(value.ToString());

        public object ObjectFromJson(Variant data)
        {
            var name = data is ProxyString ? data.ToString() : null;
            return Enum.TryParse(name, out GlowLevel level) && Enum.IsDefined(typeof(GlowLevel), level) ? level : GlowLevels.Default;
        }
    }

    internal static class GlowLevels
    {
        public const GlowLevel Default = GlowLevel.Low;

        /// <summary>
        /// Beyaz yazının kendi ışığı (cd/m²). Oyunun gece ışığı 4-5 lükstür ve karşıdan aydınlanan beyaz bir yüzeyi yaklaşık
        /// 1,2 cd/m² yapar; oyun içi denemede 1,6 fazla parlak kaldı, iki seçenek de bu yüzeyin altındadır. Gündüz aynı
        /// yüzey binlerce cd/m² olduğundan etkisi görünmez, saatle orantılamak gerekmez.
        /// </summary>
        public static float GetLuminance(TurkishSignBuilderSettings settings)
        {
            switch (settings?.NightGlow)
            {
                case GlowLevel.High: return 0.95f;
                case GlowLevel.Low: return 0.5f;
                default: return 0;
            }
        }
    }
}
