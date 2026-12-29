using System;
using Colossal.Localization;
using Game.Settings;

namespace TurkishSignBuilder.Systems
{
    /// <summary>
    /// Geçerli arayüz dilini belirler ve ayar sayfasının metinlerini oyunun sözlüğünde bu dilde tutar. Panel metinleri
    /// UI/src/locale içindedir; panel dili <see cref="Language"/>'ı izler.
    /// </summary>
    internal sealed class ModLocalization : IDisposable
    {
        private readonly LocalizationManager m_Manager;
        private readonly TurkishSignBuilderSettings m_Settings;

        /// <summary>Oyunun etkin sözlüğüne en son eklenen metinler.</summary>
        private (string Locale, SignLanguage Language) m_Shown;

        public SignLanguage Language => SignLanguages.Resolve(m_Settings.Language, m_Manager.activeLocaleId);

        public ModLocalization(LocalizationManager manager, TurkishSignBuilderSettings settings)
        {
            m_Manager = manager;
            m_Settings = settings;
            m_Manager.onActiveDictionaryChanged += UpdateTexts;
            m_Settings.onSettingsApplied += OnSettingsApplied;
            UpdateTexts();
        }

        /// <summary>Paneldeki TR | EN düğmesi: seçimi kalıcı ayara yazar.</summary>
        public void Select(SignLanguage language)
        {
            var preference = SignLanguages.ToPreference(language);
            if (m_Settings.Language == preference)
                return;

            m_Settings.Language = preference;
            m_Settings.ApplyAndSave();
        }

        public void Dispose()
        {
            m_Manager.onActiveDictionaryChanged -= UpdateTexts;
            m_Settings.onSettingsApplied -= OnSettingsApplied;
        }

        private void OnSettingsApplied(Setting setting) => UpdateTexts();

        /// <summary>
        /// Sayfanın dili oyununkinden farklı olabildiği için metinler oyunun o an etkin diline eklenir; sonra eklenen
        /// öncekinin üzerine yazar. Oyun aynı kaynağı ikinci kez eklemeyi yok saydığından her değişimde yeni kaynak
        /// verilir. Ekleme bu olayı yeniden tetikler, m_Shown döngüyü keser.
        /// </summary>
        private void UpdateTexts()
        {
            var next = (m_Manager.activeLocaleId, Language);
            if (m_Shown == next)
                return;

            m_Shown = next;
            m_Manager.AddSource(next.activeLocaleId, new MemorySource(m_Settings.GetTexts(next.Language)));
            Mod.log.Info($"{Mod.LogPrefix} Interface language: {next.Language} (preference {m_Settings.Language}, game locale {next.activeLocaleId})");
        }
    }
}
