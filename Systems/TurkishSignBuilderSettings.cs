using System.Collections.Generic;
using Colossal.IO.AssetDatabase;
using Colossal.Json;
using Game.Modding;
using Game.Settings;

namespace TurkishSignBuilder.Systems
{
    /// <summary>
    /// Ayarlar ekranındaki mod sayfası ve kalıcı ayar dosyası. Oyun, kaydedilecek ayarı tüm modlar arasında yalnızca sınıf
    /// adıyla arar; "Setting" gibi genel bir ad başka bir modun dosyasıyla karışır.
    /// </summary>
    [FileLocation("ModsSettings/TurkishSignBuilder/TurkishSignBuilder")]
    [SettingsUISection(Tab, "")]
    public sealed class TurkishSignBuilderSettings : ModSetting
    {
        private const string Tab = "General";

        public LanguagePreference Language { get; set; }

        /// <summary>v1.0.0'ın ayar dosyasında yoktur; orada başlangıç değeri geçerli kalır.</summary>
        public GlowLevel NightGlow { get; set; } = GlowLevels.Default;

        // Yalnızca metin gösterir; değerleri yoktur, dosyaya da yazılmaz.
        [Exclude]
        [SettingsUIMultilineText]
        public string Usage => string.Empty;

        [Exclude]
        [SettingsUIMultilineText]
        public string SaveSafety => string.Empty;

        public TurkishSignBuilderSettings(IMod mod) : base(mod)
        {
        }

        public override void SetDefaults()
        {
            Language = LanguagePreference.Auto;
            NightGlow = GlowLevels.Default;
        }

        /// <summary>Sayfanın verilen dildeki metinleri, oyunun yerelleştirme kimlikleriyle.</summary>
        public Dictionary<string, string> GetTexts(SignLanguage language)
        {
            var turkish = language == SignLanguage.Turkish;
            return new Dictionary<string, string>
            {
                [GetSettingsLocaleID()] = turkish ? "Türk Tabela Oluşturucu" : "Turkish Sign Builder",
                [GetOptionTabLocaleID(Tab)] = turkish ? "Genel" : "General",

                [GetOptionLabelLocaleID(nameof(Language))] = turkish ? "Arayüz Dili" : "Interface Language",
                [GetOptionDescLocaleID(nameof(Language))] = turkish
                    ? "Tabela panelinin ve bu sayfanın dili. Otomatik: oyun Türkçeyse Türkçe, değilse İngilizce. "
                        + "Panel başlığındaki TR | EN düğmesi de bu ayarı değiştirir."
                    : "Language of the sign panel and of this page. Auto: Turkish if the game runs in Turkish, English otherwise. "
                        + "The TR | EN switch in the panel header changes this setting too.",
                [GetEnumValueLocaleID(LanguagePreference.Auto)] = turkish ? "Otomatik" : "Auto",
                [GetEnumValueLocaleID(LanguagePreference.Turkish)] = "Türkçe",
                [GetEnumValueLocaleID(LanguagePreference.English)] = "English",

                [GetOptionLabelLocaleID(nameof(NightGlow))] = turkish ? "Gece Parlaklığı" : "Night Brightness",
                [GetOptionDescLocaleID(nameof(NightGlow))] = turkish
                    ? "Levhaların reflektif malzemesi: ışık almayan levhalar da gece okunur. Gündüz görünümünü değiştirmez."
                    : "Reflective sign faces: signs stay readable at night even where no light reaches them. Daytime looks are not affected.",
                [GetEnumValueLocaleID(GlowLevel.Off)] = turkish ? "Kapalı" : "Off",
                [GetEnumValueLocaleID(GlowLevel.Low)] = turkish ? "Düşük" : "Low",
                [GetEnumValueLocaleID(GlowLevel.High)] = turkish ? "Yüksek" : "High",

                [GetOptionLabelLocaleID(nameof(Usage))] = turkish
                    ? "KGM standartlarında 3D yol tabelaları. Şehirdeyken sol üstteki tabela düğmesiyle paneli açın, levhayı "
                        + "hazırlayın, Yerleştir'e basıp bir yola veya boş araziye tıklayın."
                    : "3D road signs to the Turkish highway (KGM) standard. In a city, open the panel with the sign button at the "
                        + "top left, design the sign, press Place and click a road or open terrain.",
                [GetOptionLabelLocaleID(nameof(SaveSafety))] = turkish
                    ? "Kayıt güvenliği: Mod kaldırılırsa şehir sorunsuz açılır, tabelalar görünmez. Modsuzken üzerine kaydetmezseniz "
                        + "mod geri yüklendiğinde tabelalar geri gelir; modsuz kaydederseniz kalıcı olarak silinir."
                    : "Save safety: if the mod is removed, the city still loads normally without the signs. They return when the mod is "
                        + "reinstalled, unless you saved over the city without it; that removes them permanently.",
            };
        }
    }
}
