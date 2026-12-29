using System.IO;
using Colossal.PSI.Environment;
using Colossal.Serialization.Entities;
using Game;
using Game.UI;
using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Systems
{
    /// <summary><see cref="SignEditor"/>'ı oyunun arayüzüne ve yükleme olaylarına bağlar.</summary>
    public partial class TurkishSignUISystem : UISystemBase
    {
        private SignEditor m_Editor;
        private TurkishSignToolSystem m_ToolSystem;
        private SignRenderSystem m_RenderSystem;

        public override GameMode gameMode => GameMode.Game;

        /// <summary>Aktif config. Yerinde değiştirilmez; her değişiklikte yerine yeni nesne geçer.</summary>
        public SignConfig CurrentConfig => m_Editor.CurrentConfig;

        /// <summary>Seçilen tabelanın ayarlarını panele yükler.</summary>
        public void LoadConfig(SignConfig config) => m_Editor.Load(config);

        protected override void OnCreate()
        {
            // base.OnCreate() sistemi oyunun yükleme olaylarına kaydeder. Binding'ler ondan sonra oluşturulup hata
            // verirse yarım kalan sistem kayıtlı kalır ve kayıt yüklemesini LOADING ekranında kilitler.
            m_Editor = new SignEditor(Mod.log, Path.Combine(EnvPath.kUserDataPath, "ModsData", nameof(TurkishSignBuilder), "presets.json"));
            m_ToolSystem = World.GetOrCreateSystemManaged<TurkishSignToolSystem>();
            m_RenderSystem = World.GetOrCreateSystemManaged<SignRenderSystem>();
            m_Editor.ToolModeRequested += m_ToolSystem.SetMode;
            m_Editor.SelectionActionRequested += m_ToolSystem.Apply;
            m_Editor.UndoRequested += m_RenderSystem.RemoveLast;
            m_Editor.ClearRequested += m_RenderSystem.RemoveAll;
            m_Editor.LanguageRequested += Mod.Localization.Select;
            m_Editor.SetLanguage(Mod.Localization.Language);

            base.OnCreate();

            foreach (var binding in m_Editor.Bindings)
                AddBinding(binding);

            Mod.log.Info($"{Mod.LogPrefix} UI bindings registered. Config: {m_Editor.CurrentConfig}");
        }

        protected override void OnUpdate()
        {
            // Araç Esc ile veya başka bir araç seçilerek de kapanabildiği için durum her karede kaynağından okunur;
            // binding yalnızca değer değişince UI'a gönderir.
            m_Editor.SetPlacementState(m_ToolSystem.Mode, m_RenderSystem.PlacedCount, m_RenderSystem.CanUndo, m_RenderSystem.Selected != null);
            m_Editor.SetLanguage(Mod.Localization.Language); // Ayarlar ekranından ve oyun dilinden de değişebilir.
            base.OnUpdate();
        }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            m_Editor.Reset();
        }
    }
}
