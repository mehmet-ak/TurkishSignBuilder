using System;
using System.Collections.Generic;
using System.Diagnostics;
using Colossal.Logging;
using Colossal.UI.Binding;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Rendering;

namespace TurkishSignBuilder.Systems
{
    /// <summary>
    /// Panel durumunun ve aktif SignConfig'in tek sahibi. UI yalnızca trigger gönderir, gösterdiği değerleri her zaman
    /// buradaki binding'lerden okur. Game/Unity'ye bağımlı değildir; Tools/BindingCheck oyunu açmadan test eder.
    /// </summary>
    internal sealed class SignEditor
    {
        /// <summary>Binding grubu; UI/mod.json içindeki id ile aynı olmalıdır.</summary>
        public const string Group = "TurkishSignBuilder";

        // sign-panel.module.scss içindeki önizleme alanının 4K'daki (1rem = 2px) piksel boyutu.
        private const int PreviewMaxWidth = 832;
        private const int PreviewMaxHeight = 360;

        private readonly ILog m_Log;
        private readonly PresetStore m_Presets;
        private readonly ValueBinding<bool> m_PanelVisible;
        private readonly ValueBinding<SignConfig> m_Config;
        private readonly ValueBinding<int> m_ActivePanel;
        private readonly ValueBinding<int> m_ActiveBlock;
        private readonly ValueBinding<string> m_PreviewImage;
        private readonly ValueBinding<string> m_ToolMode;
        private readonly ValueBinding<int> m_PlacedCount;
        private readonly ValueBinding<bool> m_CanUndo;
        private readonly ValueBinding<bool> m_HasSelection;
        private readonly ValueBinding<string> m_Language;
        private readonly ValueBinding<string[]> m_UserPresets;
        private readonly ValueBinding<RoadReading> m_RoadReport;
        private readonly ValueBinding<AutoSignResult> m_AutoSign;

        /// <summary>m_PreviewImage'ın ait olduğu görünüm; panel kapalıyken çizim ertelendiği için geride kalabilir.</summary>
        private SignConfig m_PreviewKey;

        /// <summary>Oyuna kaydedilecek tüm binding ve trigger'lar.</summary>
        public IReadOnlyList<IBinding> Bindings { get; }

        /// <summary>Aktif config. Yerinde değiştirilmez; her değişiklikte yerine yeni nesne geçer.</summary>
        public SignConfig CurrentConfig => m_Config.value;

        public bool IsPanelVisible => m_PanelVisible.value;

        // Yerleştirmeyi, seçimi ve dil tercihini oyun sistemleri tutar; burada yalnızca istek iletilir.
        public event Action<SignToolMode> ToolModeRequested;
        public event Action<SelectionAction> SelectionActionRequested;
        public event Action UndoRequested;
        public event Action ClearRequested;
        public event Action<SignLanguage> LanguageRequested;
        public event Action<RoadReadAction> RoadReadRequested;
        public event Action<AutoSignAction> AutoSignActionRequested;

        /// <param name="presetPath">Kullanıcı şablonlarının dosyası; henüz bulunmayabilir.</param>
        public SignEditor(ILog log, string presetPath)
        {
            m_Log = log;
            m_Presets = new PresetStore(log, presetPath);
            m_PanelVisible = new ValueBinding<bool>(Group, "panelVisible", false);
            m_Config = new ValueBinding<SignConfig>(Group, "config", SignConfig.CreateDefault(), new SignConfigWriter());
            m_ActivePanel = new ValueBinding<int>(Group, "activePanel", 0);
            m_ActiveBlock = new ValueBinding<int>(Group, "activeBlock", 0);
            m_PreviewImage = new ValueBinding<string>(Group, "previewImage", string.Empty);
            m_ToolMode = new ValueBinding<string>(Group, "toolMode", nameof(SignToolMode.None));
            m_PlacedCount = new ValueBinding<int>(Group, "placedCount", 0);
            m_CanUndo = new ValueBinding<bool>(Group, "canUndo", false);
            m_HasSelection = new ValueBinding<bool>(Group, "hasSelection", false);
            m_Language = new ValueBinding<string>(Group, "language", nameof(SignLanguage.English));
            m_UserPresets = new ValueBinding<string[]>(Group, "userPresets", m_Presets.Names, new ArrayWriter<string>(new StringWriter()));
            m_RoadReport = new ValueBinding<RoadReading>(Group, "roadReport", null, new RoadReadingWriter());
            m_AutoSign = new ValueBinding<AutoSignResult>(Group, "autoSign", null, new AutoSignWriter());

            Bindings = new IBinding[]
            {
                m_PanelVisible,
                m_Config,
                m_ActivePanel,
                m_ActiveBlock,
                m_PreviewImage,
                m_ToolMode,
                m_PlacedCount,
                m_CanUndo,
                m_HasSelection,
                m_Language,
                m_UserPresets,
                m_RoadReport,
                m_AutoSign,

                new TriggerBinding<bool>(Group, "setPanelVisible", SetPanelVisible),
                new TriggerBinding<string>(Group, "setCarrier", v => SetEnum<CarrierType>(v, (c, e) => c.Carrier = e)),
                new TriggerBinding<string>(Group, "setTemplate", v => SetEnum<SignTemplate>(v, (c, e) => c.Template = e)),
                new TriggerBinding<int>(Group, "setLaneCount", v => Change(c => c.SetLaneCount(v))),
                new TriggerBinding<string>(Group, "setTheme", v => SetEnum<RoadTheme>(v, (c, e) => c.SetTheme(e))),
                new TriggerBinding<string>(Group, "setRoadCode", v => Change(c => c.RoadCode = SignConfig.NormalizeRoadCode(v))),
                // Okuyucu açıkça verilmeli: ValueReaders.Create<string[]>(), ArrayReader'ın parametresiz
                // yapıcısı olmadığı için MissingMethodException fırlatır.
                new TriggerBinding<string[]>(Group, "setDestinations", v => Change(c => c.Destinations = SignConfig.NormalizeDestinations(v)),
                    new ArrayReader<string>()),
                new TriggerBinding<string>(Group, "setExitDistance", v => Change(c => c.ExitDistance = SignConfig.NormalizeExitDistance(v))),
                new TriggerBinding<string>(Group, "setExitNumber", v => Change(c => c.ExitNumber = SignConfig.NormalizeExitNumber(v))),
                new TriggerBinding<string>(Group, "setSubBoxTheme", v => SetEnum<RoadTheme>(v, SetSubBoxTheme)),
                new TriggerBinding<string>(Group, "setSubPanelRoadCode", v => Change(c => c.SubPanelRoadCode = SignConfig.NormalizeRoadCode(v))),
                new TriggerBinding<string[]>(Group, "setSubPanelDestinations",
                    v => Change(c => c.SubPanelDestinations = SignConfig.NormalizeDestinations(v, SignConfig.MaxSubPanelDestinations)),
                    new ArrayReader<string>()),

                new TriggerBinding<string>(Group, "setPlaceName", v => Change(c => c.PlaceName = SignConfig.NormalizeName(v))),
                new TriggerBinding<string>(Group, "setPopulation", v => Change(c => c.Population = SignConfig.NormalizePopulation(v))),
                new TriggerBinding<string>(Group, "setElevation", v => Change(c => c.Elevation = SignConfig.NormalizeMetres(v))),
                new TriggerBinding<bool>(Group, "setSettlementEnd", v => Change(c => c.IsSettlementEnd = v)),
                new TriggerBinding<string>(Group, "setStructureFigure", v => SetEnum<StructureFigure>(v, (c, e) => c.StructureFigure = e)),
                new TriggerBinding<string>(Group, "setStructureName", v => Change(c => c.StructureName = SignConfig.NormalizeName(v))),
                new TriggerBinding<string>(Group, "setStructureLength", v => Change(c => c.StructureLength = SignConfig.NormalizeMetres(v))),

                // Bölme trigger'ları sırayı açıkça alır: gecikmeli gönderilen yazı, o sırada seçili olana değil ait olduğu
                // bölmeye işlenir. Nesne dizisi okumak gerekmediği için özel okuyucu ya da JSON ayrıştırma da gerekmez.
                new TriggerBinding<int>(Group, "selectPanel", SelectPanel),
                new TriggerBinding(Group, "addPanel", AddPanel),
                new TriggerBinding<int>(Group, "removePanel", RemovePanel),
                new TriggerBinding<int, int>(Group, "setPanelLaneSpan", (i, v) => Change(c => c.SetPanelLaneSpan(i, v))),
                new TriggerBinding<int, string>(Group, "setPanelTheme", (i, v) => SetEnum<RoadTheme>(v, (c, e) => c.EditPanel(i, p => p.Theme = e))),
                new TriggerBinding<int, string>(Group, "setPanelArrowType", (i, v) => SetEnum<ArrowType>(v, (c, e) => c.EditPanel(i, p => p.ArrowType = e))),
                new TriggerBinding<int, string>(Group, "setPanelExitDistance",
                    (i, v) => Change(c => c.EditPanel(i, p => p.ExitDistance = SignConfig.NormalizeExitDistance(v)))),
                new TriggerBinding<int, string>(Group, "setPanelJunctionNo",
                    (i, v) => Change(c => c.EditPanel(i, p => p.JunctionNo = SignConfig.NormalizeExitNumber(v)))),
                new TriggerBinding<int, string>(Group, "setPanelJunctionColor",
                    (i, v) => SetEnum<PlaqueColor>(v, (c, e) => c.EditPanel(i, p => p.JunctionColor = e))),

                // İçerik blokları: (bölme, blok, değer).
                new TriggerBinding<int>(Group, "selectBlock", SelectBlock),
                new TriggerBinding<int>(Group, "addBlock", AddBlock),
                new TriggerBinding<int, int>(Group, "removeBlock", RemoveBlock),
                new TriggerBinding<int, int, string>(Group, "setBlockBoxTheme", SetBlockBoxTheme),
                new TriggerBinding<int, int, string>(Group, "setBlockRoadCode",
                    (i, b, v) => Change(c => c.EditBlock(i, b, x => x.RoadCode = SignConfig.NormalizeRoadCode(v)))),
                new TriggerBinding<int, int, string[]>(Group, "setBlockDestinations",
                    (i, b, v) => Change(c => c.EditBlock(i, b, x => x.Destinations = SignConfig.NormalizeDestinations(v))),
                    null, null, new ArrayReader<string>()),

                // Adımlar toplam değil fark olarak gelir; hızlı tıklamalarda arayüzün eski değeri kullanılıp adım yutulmaz.
                new TriggerBinding<int, int, int>(Group, "nudge", (height, lateral, angle) =>
                    Change(c => c.SetOffsets(c.HeightOffset + height, c.LateralOffset + lateral, c.AngleOffset + angle))),
                new TriggerBinding<string>(Group, "setFootingMode", v => SetEnum<FootingMode>(v, (c, e) => c.FootingMode = e)),
                new TriggerBinding(Group, "resetOffsets", () => Change(c => c.SetOffsets(0, 0, 0))),

                new TriggerBinding<string>(Group, "loadBuiltInPreset", LoadBuiltInPreset),
                new TriggerBinding<string>(Group, "loadPreset", LoadPreset),
                new TriggerBinding<string>(Group, "savePreset", SavePreset),
                new TriggerBinding<string>(Group, "deletePreset", DeletePreset),

                new TriggerBinding<string>(Group, "setToolMode", RequestToolMode),
                new TriggerBinding<string>(Group, "selectionAction", RequestSelectionAction),
                new TriggerBinding(Group, "undoPlacement", () => UndoRequested?.Invoke()),
                new TriggerBinding(Group, "clearPlacements", () => ClearRequested?.Invoke()),
                new TriggerBinding<string>(Group, "setLanguage", RequestLanguage),
                new TriggerBinding<string>(Group, "readRoad", RequestRoadRead),
                new TriggerBinding<string>(Group, "autoSignAction", RequestAutoSignAction),
            };
        }

        public void SetPanelVisible(bool visible)
        {
            if (m_PanelVisible.value == visible)
                return;

            m_PanelVisible.Update(visible);
            UpdatePreview();
            m_Log.Info($"{Mod.LogPrefix} Panel {(visible ? "opened" : "closed")}");
        }

        public void SetPlacementState(SignToolMode mode, int placedCount, bool canUndo, bool hasSelection)
        {
            m_ToolMode.Update(mode.ToString());
            m_PlacedCount.Update(placedCount);
            m_CanUndo.Update(canUndo);
            m_HasSelection.Update(hasSelection);
        }

        public void SetLanguage(SignLanguage language) => m_Language.Update(language.ToString());

        /// <param name="reading">Son yol okuması; yoksa null.</param>
        public void SetRoadReading(RoadReading reading) => m_RoadReport.Update(reading);

        /// <param name="result">Akıllı Öneri'nin son sonucu; yoksa null.</param>
        public void SetAutoSign(AutoSignResult result) => m_AutoSign.Update(result);

        /// <summary>Paneli kapatır ve taslağı varsayılana döndürür; bir şehrin taslağı diğerine taşınmaz.</summary>
        public void Reset()
        {
            SetPanelVisible(false);
            m_Config.Update(SignConfig.CreateDefault());
            SelectPanel(0);
            SetPlacementState(SignToolMode.None, 0, false, false);
            SetRoadReading(null);
            SetAutoSign(null);
            m_PreviewImage.Update(string.Empty);
            m_PreviewKey = null;
            m_Log.Info($"{Mod.LogPrefix} Editor reset: {CurrentConfig}");
        }

        /// <summary>Seçilen tabelanın veya önerinin ayarlarını panele alır ve paneli açar.</summary>
        public void Load(SignConfig config)
        {
            m_Config.Update(config);
            SelectPanel(0);
            m_Log.Info($"{Mod.LogPrefix} Config loaded into the panel: {config}");
            UpdatePreview();
            SetPanelVisible(true);
        }

        private void LoadBuiltInPreset(string name)
        {
            if (TryParseEnum(name, out BuiltInPreset preset))
                LoadDesign(SignPresets.Create(preset), name);
        }

        private void LoadPreset(string name)
        {
            var design = m_Presets.Find(name);
            if (design != null)
                LoadDesign(design, name);
            else
                m_Log.Warn($"{Mod.LogPrefix} Ignored unknown preset: \"{name}\"");
        }

        /// <summary>Tasarımı panele alır; ince yerleşim olduğu gibi kalır, seçili tabela yerinden oynamaz.</summary>
        private void LoadDesign(SignConfig design, string name)
        {
            m_Log.Info($"{Mod.LogPrefix} Preset loaded: \"{name}\"");
            SetConfig(design.WithPlacementOf(m_Config.value));
            SelectPanel(0);
        }

        private void SavePreset(string name)
        {
            if (m_Presets.Save(name, m_Config.value))
                m_UserPresets.Update(m_Presets.Names);
        }

        private void DeletePreset(string name)
        {
            if (m_Presets.Delete(name))
                m_UserPresets.Update(m_Presets.Names);
        }

        private void RequestToolMode(string name)
        {
            if (TryParseEnum(name, out SignToolMode mode) && mode != SignToolMode.Move && mode != SignToolMode.Read)
                ToolModeRequested?.Invoke(mode);
        }

        private void RequestSelectionAction(string name)
        {
            if (TryParseEnum(name, out SelectionAction action))
                SelectionActionRequested?.Invoke(action);
        }

        private void RequestLanguage(string name)
        {
            if (TryParseEnum(name, out SignLanguage language))
                LanguageRequested?.Invoke(language);
        }

        private void RequestRoadRead(string name)
        {
            if (TryParseEnum(name, out RoadReadAction action))
                RoadReadRequested?.Invoke(action);
        }

        private void RequestAutoSignAction(string name)
        {
            if (TryParseEnum(name, out AutoSignAction action))
                AutoSignActionRequested?.Invoke(action);
        }

        private void SelectPanel(int index)
        {
            m_ActivePanel.Update(Math.Min(Math.Max(index, 0), m_Config.value.GetLanePanels().Count - 1));
            SelectBlock(0);
        }

        private void SelectBlock(int index)
        {
            var blocks = m_Config.value.GetLanePanels()[m_ActivePanel.value].Blocks;
            m_ActiveBlock.Update(Math.Min(Math.Max(index, 0), blocks.Count - 1));
        }

        private void AddPanel()
        {
            var index = -1;
            Change(c => index = c.AddPanel(m_ActivePanel.value));
            if (index >= 0)
                SelectPanel(index);
            else
                m_Log.Warn($"{Mod.LogPrefix} Ignored add panel: the sign already has {SignConfig.MaxPanels} panels");
        }

        private void RemovePanel(int index)
        {
            var removed = false;
            Change(c => removed = c.RemovePanel(index));
            if (removed)
                SelectPanel(index - 1);
            else
                m_Log.Warn($"{Mod.LogPrefix} Ignored remove panel: {index}");
        }

        private void AddBlock(int panel)
        {
            var index = -1;
            Change(c => index = c.AddBlock(panel));
            if (index >= 0)
                SelectBlock(index);
            else
                m_Log.Warn($"{Mod.LogPrefix} Ignored add block to panel {panel}");
        }

        private void RemoveBlock(int panel, int block)
        {
            var removed = false;
            Change(c => removed = c.RemoveBlock(panel, block));
            if (removed)
                SelectBlock(block - 1);
            else
                m_Log.Warn($"{Mod.LogPrefix} Ignored remove block {block} from panel {panel}");
        }

        private void SetBlockBoxTheme(int panel, int block, string name)
        {
            // Bölme zeminiyle aynı tema, config tarafında zaten düz bloğa indirgenir.
            if (name == SignConfigWriter.NoBox)
                Change(c => c.EditBlock(panel, block, b => b.BoxTheme = null));
            else
                SetEnum<RoadTheme>(name, (c, theme) => c.EditBlock(panel, block, b => b.BoxTheme = theme));
        }

        private void SetEnum<T>(string name, Action<SignConfig, T> apply) where T : struct, Enum
        {
            if (TryParseEnum(name, out T value))
                Change(config => apply(config, value));
        }

        private bool TryParseEnum<T>(string name, out T value) where T : struct, Enum
        {
            // TryParse "7" gibi sayısal metinleri de kabul ettiği için IsDefined ayrıca gereklidir.
            if (Enum.TryParse(name, out value) && Enum.IsDefined(typeof(T), value))
                return true;

            m_Log.Warn($"{Mod.LogPrefix} Ignored invalid {typeof(T).Name} from UI: \"{name}\"");
            return false;
        }

        private void SetSubBoxTheme(SignConfig config, RoadTheme theme)
        {
            // UI bu seçeneği pasif gösterir; yine de gelirse geçersiz kombinasyon config'e yazılmaz.
            if (theme == config.Theme)
                m_Log.Warn($"{Mod.LogPrefix} Ignored sub box theme equal to the sign theme: {theme}");
            else
                config.SubBoxTheme = theme;
        }

        private void Change(Action<SignConfig> mutate)
        {
            // ValueBinding eski ve yeni değeri karşılaştırdığı için mevcut nesne yerinde değiştirilmez.
            var next = m_Config.value.Clone();
            mutate(next);
            next.SyncSinglePanel();
            SetConfig(next);
        }

        private void SetConfig(SignConfig next)
        {
            if (next.Equals(m_Config.value))
                return;

            m_Config.Update(next);
            m_Log.Info($"{Mod.LogPrefix} Config changed: {next}");
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            var config = m_Config.value;
            var key = config.CreateFaceKey();
            if (!m_PanelVisible.value || key.Equals(m_PreviewKey))
                return;

            // Hata veren config her panel açılışında yeniden denenmesin diye sonuçtan bağımsız işaretlenir.
            m_PreviewKey = key;
            try
            {
                var watch = Stopwatch.StartNew();
                var uri = SignRenderer.RenderDataUri(config, PreviewMaxWidth, PreviewMaxHeight);
                m_PreviewImage.Update(uri);
                m_Log.Info($"{Mod.LogPrefix} Preview rendered in {watch.ElapsedMilliseconds} ms ({uri.Length} chars)");
            }
            catch (Exception exception)
            {
                m_PreviewImage.Update(string.Empty);
                m_Log.Error(exception, $"{Mod.LogPrefix} Preview rendering failed for {config}");
            }
        }
    }
}
