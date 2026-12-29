using System;

namespace TurkishSignBuilder.Systems
{
    /// <summary>Arayüzün iki dili. Adlar UI/src/locale/index.ts ile aynı olmalıdır.</summary>
    public enum SignLanguage
    {
        English,
        Turkish,
    }

    /// <summary>
    /// Ayarlarda saklanan tercih; ayar dosyasına adıyla yazılır. Oyun, seçeneklerin yerelleştirme kimliğini tip adını
    /// büyük harfe çevirerek kurar; adda "i" bulunmadığı için Türkçe Windows'ta da aynı kimlik çıkar.
    /// </summary>
    public enum LanguagePreference
    {
        /// <summary>Oyun Türkçeyse Türkçe, değilse İngilizce.</summary>
        Auto,
        Turkish,
        English,
    }

    internal static class SignLanguages
    {
        /// <summary>CS2'de resmi Türkçe yoktur; "tr-TR" yalnızca bir çeviri modu eklediyse görülür.</summary>
        public static SignLanguage Resolve(LanguagePreference preference, string gameLocale)
        {
            switch (preference)
            {
                case LanguagePreference.Turkish:
                    return SignLanguage.Turkish;
                case LanguagePreference.English:
                    return SignLanguage.English;
                default:
                    return string.Equals(gameLocale, "tr-TR", StringComparison.OrdinalIgnoreCase) ? SignLanguage.Turkish : SignLanguage.English;
            }
        }

        public static LanguagePreference ToPreference(SignLanguage language)
        {
            return language == SignLanguage.Turkish ? LanguagePreference.Turkish : LanguagePreference.English;
        }
    }
}
