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

        private SignModel m_GhostModel;
        private SignPlacement m_GhostPlacement;
        private SignMaterials m_Materials;

        /// <summary>Önizlemesi oluşturulamayan config; her karede yeniden denenip log doldurmasın.</summary>
        private SignConfig m_FailedConfig;

        public int PlacedCount => m_Placed.Count;
        public bool CanUndo => m_UndoStack.Count > 0;

        // Kaldırılan tabela burada hiçbir zaman kalmaz; araç durumunu buradan okur.
        internal PlacedSign Selected { get; set; }
        internal PlacedSign Hovered { get; set; }

        /// <summary>Taşıma sırasında seçili tabelanın yerine imleçteki önizleme görünür.</summary>
        internal bool GhostReplacesSelected { get; set; }

        protected override void OnUpdate()
        {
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

            var key = SignAppearance.CreateKey(config);
            var shared = m_Placed.Select(s => s.Model?.Appearance).FirstOrDefault(a => a != null && a.Matches(key));
            if (shared != null)
            {
                shared.Acquire();
                return shared;
            }

            try
            {
                if (m_Materials == null)
                {
                    m_Materials = new SignMaterials();
                    Mod.log.Info($"{Mod.LogPrefix} 3D materials created with shader {m_Materials.ShaderName}");
                }

                var watch = Stopwatch.StartNew();
                var appearance = new SignAppearance(config, m_Materials);
                Mod.log.Info($"{Mod.LogPrefix} 3D face textures created in {watch.ElapsedMilliseconds} ms: {appearance.DescribeTextures()}");
                return appearance;
            }
            catch (Exception exception)
            {
                m_FailedConfig = config;
                Mod.log.Error(exception, $"{Mod.LogPrefix} 3D sign could not be created for {config}");
                return null;
            }
        }

        internal void ShowGhost(SignAppearance appearance, SignPlacement placement)
        {
            if (m_GhostModel == null || m_GhostModel.Appearance != appearance || !m_GhostModel.Structure.Equals(placement.Structure))
            {
                var model = new SignModel(appearance, placement.Structure);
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
        internal void PlaceGhost(SignConfig config)
        {
            if (m_GhostModel == null)
                return;

            m_GhostModel.Acquire();
            var sign = new PlacedSign { Config = config, Placement = m_GhostPlacement, Model = m_GhostModel };
            m_Placed.Add(sign);
            m_UndoStack.Add(sign);
            Mod.log.Info($"{Mod.LogPrefix} Sign #{m_Placed.Count} placed: {sign.Placement}");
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
            var model = new SignModel(appearance, placement.Structure);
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
            if (m_Placed.Count == 0)
                return;

            var watch = Stopwatch.StartNew();
            foreach (var sign in m_Placed.Where(s => s.Model == null))
                CreateModel(sign);
            Mod.log.Info($"{Mod.LogPrefix} {m_Placed.Count(s => s.Model != null)} of {m_Placed.Count} saved signs rebuilt in {watch.ElapsedMilliseconds} ms");
        }

        private void CreateModel(PlacedSign sign)
        {
            var appearance = AcquireAppearance(sign.Config);
            if (appearance == null)
                return;

            try
            {
                sign.Model = new SignModel(appearance, sign.Placement.Structure);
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
            m_Materials?.Destroy();
            m_Materials = null;
            base.OnDestroy();
        }
    }
}
