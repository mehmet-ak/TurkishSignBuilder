using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Colossal.Serialization.Entities;
using Game;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Geometry.Unity;

namespace TurkishSignBuilder.Systems
{
    /// <summary>Haritadaki tek tabela.</summary>
    internal sealed class PlacedSign : IPickable
    {
        /// <summary>Yerinde değiştirilmez; düzenlemede yerine yeni nesne geçer.</summary>
        public SignConfig Config { get; set; }
        public SignPlacement Placement { get; set; }

        /// <summary>Kayıttan yeni okunmuş ya da çizilemeyen tabelada null; tabela yine de kayıtta kalır.</summary>
        public SignModel Model { get; set; }

        public IReadOnlyList<Box3> HitBoxes => Model?.HitBoxes ?? Array.Empty<Box3>();
    }

    /// <summary>
    /// Yerleştirilen tabelaların ve imleçteki önizlemenin sahibi; hepsini her karede çizer. Kayda SignSaveSystem yazar.
    /// </summary>
    public partial class SignRenderSystem : GameSystemBase
    {
        private readonly List<PlacedSign> m_Placed = new List<PlacedSign>();

        /// <summary>Bu oturumda konanlar, sırayla. Geri Al yalnızca bunları kaldırır, kayıttan gelenlere dokunmaz.</summary>
        private readonly List<PlacedSign> m_UndoStack = new List<PlacedSign>();

        /// <summary>
        /// Aynı görünen levhalar dokularını, ölçüleri de aynı olanlar mesh'lerini paylaşır. Buradan alınan her kaynak
        /// bırakılmalıdır; son kullanıcıyla birlikte yok olur.
        /// </summary>
        private readonly SharedCache<SignConfig, SignAppearance> m_Appearances = new SharedCache<SignConfig, SignAppearance>();
        private readonly SharedCache<(SignAppearance, SignStructure), SignModel> m_Models = new SharedCache<(SignAppearance, SignStructure), SignModel>();

        private SignModel m_GhostModel;
        private SignPlacement m_GhostPlacement;
        private SignMaterials m_Materials;

        /// <summary>Önizlemesi oluşturulamayan config; her karede yeniden denenip log doldurmasın.</summary>
        private SignConfig m_FailedConfig;

        internal IReadOnlyList<PlacedSign> Placed => m_Placed;
        public int PlacedCount => m_Placed.Count;
        public bool CanUndo => m_UndoStack.Count > 0;

        // Kaldırılan tabela burada hiçbir zaman kalmaz; araç durumunu buradan okur.
        internal PlacedSign Selected { get; set; }
        internal PlacedSign Hovered { get; set; }

        /// <summary>Taşıma sırasında seçili tabelanın yerine imleçteki önizleme görünür.</summary>
        internal bool GhostReplacesSelected { get; set; }

        protected override void OnUpdate()
        {
            // Ayarlar ekranından değişebilir; malzemeler yalnızca değer değişince güncellenir.
            m_Materials?.SetGlow(GlowLevels.GetLuminance(Mod.Settings));

            foreach (var sign in m_Placed)
            {
                if (sign.Model == null || (sign == Selected && GhostReplacesSelected && m_GhostModel != null))
                    continue;
                var look = sign == Selected ? SignLook.Selected : sign == Hovered ? SignLook.Hovered : SignLook.Normal;
                sign.Model.Draw(sign.Placement, m_Materials, look);
            }

            m_GhostModel?.Draw(m_GhostPlacement, m_Materials, SignLook.Ghost);
        }

        /// <summary>Config'in dokularını hazırlar; görünümü aynı olan tabela varsa onunkini paylaşır.</summary>
        /// <returns>Kullanım hakkı çağırana geçer. Çizilemeyen config için null.</returns>
        internal SignAppearance AcquireAppearance(SignConfig config)
        {
            if (ReferenceEquals(config, m_FailedConfig))
                return null;

            try
            {
                return m_Appearances.Acquire(config.CreateFaceKey(), () => CreateAppearance(config));
            }
            catch (Exception exception)
            {
                m_FailedConfig = config;
                Mod.log.Error(exception, $"{Mod.LogPrefix} 3D sign could not be created for {config}");
                return null;
            }
        }

        /// <summary>Tabelaların ve yol işaretlerinin ortak malzemeleri; ilk istendiğinde oluşturulur.</summary>
        internal SignMaterials GetMaterials()
        {
            if (m_Materials == null)
            {
                m_Materials = new SignMaterials();
                Mod.log.Info($"{Mod.LogPrefix} 3D materials created with shader {m_Materials.ShaderName}");
            }

            return m_Materials;
        }

        private SignAppearance CreateAppearance(SignConfig config)
        {
            var materials = GetMaterials();
            var watch = Stopwatch.StartNew();
            var appearance = new SignAppearance(config, materials);
            Mod.log.Info($"{Mod.LogPrefix} 3D face textures created in {watch.ElapsedMilliseconds} ms: {appearance.DescribeTextures()}");
            return appearance;
        }

        private SignModel AcquireModel(SignAppearance appearance, SignStructure structure)
        {
            return m_Models.Acquire((appearance, structure), () => new SignModel(appearance, structure));
        }

        internal void ShowGhost(SignAppearance appearance, SignPlacement placement)
        {
            if (m_GhostModel == null || m_GhostModel.Appearance != appearance || !m_GhostModel.Structure.Equals(placement.Structure))
            {
                var model = AcquireModel(appearance, placement.Structure);
                HideGhost();
                m_GhostModel = model;
            }

            m_GhostPlacement = placement;
        }

        internal void HideGhost()
        {
            m_GhostModel?.Release();
            m_GhostModel = null;
            m_GhostPlacement = null;
        }

        /// <summary>Önizlemeyi bulunduğu yerde kalıcı tabelaya çevirir; önizleme aynı modeli paylaşarak sürer.</summary>
        /// <returns>Çizilemeyen tasarımın önizlemesi yoktur; tabela konmaz.</returns>
        internal bool PlaceGhost(SignConfig config)
        {
            if (m_GhostModel == null)
                return false;

            m_GhostModel.Acquire();
            var sign = new PlacedSign { Config = config, Placement = m_GhostPlacement, Model = m_GhostModel };
            m_Placed.Add(sign);
            m_UndoStack.Add(sign);
            Mod.log.Info($"{Mod.LogPrefix} Sign #{m_Placed.Count} placed: {sign.Placement}");
            return true;
        }

        /// <summary>Seçili tabelayı önizlemenin yerine taşır.</summary>
        internal bool MoveSelectedToGhost()
        {
            if (Selected == null || m_GhostModel == null)
                return false;

            m_GhostModel.Acquire();
            Selected.Model?.Release();
            Selected.Model = m_GhostModel;
            Selected.Placement = m_GhostPlacement;
            Mod.log.Info($"{Mod.LogPrefix} Sign moved: {Selected.Placement}");
            return true;
        }

        /// <summary>Tabelanın içeriğini ve ölçülerini yeniler; yeni model hazır olmadan eskisi bırakılmaz.</summary>
        internal void Change(PlacedSign sign, SignConfig config, SignAppearance appearance, SignPlacement placement)
        {
            var model = AcquireModel(appearance, placement.Structure);
            sign.Model?.Release();
            sign.Model = model;
            sign.Config = config;
            sign.Placement = placement;
        }

        internal PlacedSign FindNearest(Vec3 origin, Vec3 direction, float maxDistance)
        {
            return SignPicker.FindNearest(m_Placed, origin, direction, maxDistance);
        }

        internal void Remove(PlacedSign sign)
        {
            if (!m_Placed.Remove(sign))
                return;

            m_UndoStack.Remove(sign);
            if (Selected == sign)
                Selected = null;
            if (Hovered == sign)
                Hovered = null;
            sign.Model?.Release();
            Mod.log.Info($"{Mod.LogPrefix} Sign removed, {m_Placed.Count} left: {sign.Placement}");
        }

        internal void RemoveLast()
        {
            if (CanUndo)
                Remove(m_UndoStack[m_UndoStack.Count - 1]);
        }

        internal void RemoveAll()
        {
            Selected = null;
            Hovered = null;
            m_UndoStack.Clear();
            if (m_Placed.Count == 0)
                return;

            Mod.log.Info($"{Mod.LogPrefix} All {m_Placed.Count} signs removed");
            m_Placed.ForEach(s => s.Model?.Release());
            m_Placed.Clear();
        }

        internal List<SignRecord> GetRecords() => m_Placed.Select(s => new SignRecord(s.Config, s.Placement)).ToList();

        /// <summary>Kayıttan okunan tabelaları listeye alır. Dokuları ve mesh'leri OnGameLoadingComplete oluşturur.</summary>
        internal void Restore(IEnumerable<SignRecord> records)
        {
            RemoveAll();
            m_Placed.AddRange(records.Select(r => new PlacedSign { Config = r.Config, Placement = r.Placement }));
        }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            // Dünya nesnesi kayıtlar arasında yaşar; önceki şehrin tabelaları yenisine taşınmamalı.
            HideGhost();
            RemoveAll();
            m_FailedConfig = null;
        }

        protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            // Önceki şehrin tabelaları, önizlemesi ve aracı bu noktada bırakılmış olmalı.
            if (m_Placed.All(s => s.Model == null))
                CheckReleased();
            if (m_Placed.Count == 0)
                return;

            var watch = Stopwatch.StartNew();
            foreach (var sign in m_Placed.Where(s => s.Model == null))
                CreateModel(sign);
            Mod.log.Info($"{Mod.LogPrefix} {m_Placed.Count(s => s.Model != null)} of {m_Placed.Count} saved signs rebuilt in {watch.ElapsedMilliseconds} ms, "
                + $"sharing {m_Appearances.Count} face texture sets and {m_Models.Count} meshes");
        }

        /// <summary>Kullanılmayan GPU kaynağı kalmadığını denetler; kaldıysa loglar ve yok eder.</summary>
        private void CheckReleased()
        {
            // Modeller görünümlerini kendileri bırakır; bu yüzden önce onlar.
            int models = m_Models.DestroyAll(), appearances = m_Appearances.DestroyAll();
            if (models + appearances > 0)
                Mod.log.Warn($"{Mod.LogPrefix} {models} meshes and {appearances} face texture sets were still in use and have been destroyed");
        }

        private void CreateModel(PlacedSign sign)
        {
            var appearance = AcquireAppearance(sign.Config);
            if (appearance == null)
                return;

            try
            {
                sign.Placement = sign.Placement.FitFace(sign.Config, appearance.Face);
                sign.Model = AcquireModel(appearance, sign.Placement.Structure);
            }
            catch (Exception exception)
            {
                Mod.log.Error(exception, $"{Mod.LogPrefix} Saved sign could not be rebuilt: {sign.Placement}");
            }
            finally
            {
                appearance.Release();
            }
        }

        protected override void OnDestroy()
        {
            HideGhost();
            RemoveAll();
            CheckReleased();
            m_Materials?.Destroy();
            m_Materials = null;
            base.OnDestroy();
        }
    }
}
