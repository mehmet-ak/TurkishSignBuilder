using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Game;
using Game.Modding;
using Game.SceneFlow;
using TurkishSignBuilder.Systems;

namespace TurkishSignBuilder
{
    public class Mod : IMod
    {
        public const string LogPrefix = "[TRSign]";

        public static ILog log = LogManager.GetLogger($"{nameof(TurkishSignBuilder)}.{nameof(Mod)}").SetShowsErrorsInUI(false);

        internal static TurkishSignBuilderSettings Settings { get; private set; }

        /// <summary>Geçerli arayüz dili ve dil seçimi.</summary>
        internal static ModLocalization Localization { get; private set; }

        public void OnLoad(UpdateSystem updateSystem)
        {
            log.Info($"{LogPrefix} {nameof(OnLoad)}");

            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
                log.Info($"{LogPrefix} Current mod asset at {asset.path}");

            Settings = new TurkishSignBuilderSettings(this);
            Settings.RegisterInOptionsUI();
            AssetDatabase.global.LoadSettings(nameof(TurkishSignBuilder), Settings, new TurkishSignBuilderSettings(this));
            Localization = new ModLocalization(GameManager.instance.localizationManager, Settings);

            // Hiçbir evrede güncellenmez; oyun serileştirilecek sistemleri dünyadaki tüm sistemler arasından bulur.
            updateSystem.World.GetOrCreateSystemManaged<SignSaveSystem>();
            updateSystem.UpdateAt<SignRenderSystem>(SystemUpdatePhase.Rendering);
            updateSystem.UpdateAt<RoadTopologySystem>(SystemUpdatePhase.Rendering);
            updateSystem.UpdateAt<TurkishSignToolSystem>(SystemUpdatePhase.ToolUpdate);
            updateSystem.UpdateAt<TurkishSignUISystem>(SystemUpdatePhase.UIUpdate);
        }

        public void OnDispose()
        {
            log.Info($"{LogPrefix} {nameof(OnDispose)}");
            Localization?.Dispose();
            Localization = null;
            Settings?.UnregisterInOptionsUI();
            Settings = null;
        }
    }
}
