using System;
using System.Diagnostics;
using System.Linq;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Suggestion;
using TurkishSignBuilder.Topology;
using UnityEngine.InputSystem;

namespace TurkishSignBuilder.Systems
{
    /// <summary>
    /// Akıllı Öneri: imleç gezerken yalnızca yol işareti çizilir; ağ, tıklanınca bir kez okunur. Önerilen levha panele yüklenir
    /// ve tıklanan yerde önizleme olarak durur, onaylanana kadar panelden değiştirilebilir.
    /// </summary>
    public partial class TurkishSignToolSystem
    {
        /// <summary>Tıklanan yer ve oradaki öneri.</summary>
        private sealed class AutoSignTarget
        {
            public RoadTarget Road;
            public SignSite Site;
            public SignSuggestionInput Input;
            public AutoSignResult Result;
        }

        private AutoSignTarget m_AutoSign;

        /// <summary>R, tıklamadan önce imleçteki işareti karşı yöne çevirir.</summary>
        private bool m_FlipHover;

        /// <summary>Son tıklamanın sonucu; henüz tıklanmadıysa null.</summary>
        internal AutoSignResult AutoSign => m_AutoSign?.Result;

        private bool HasAutoSignGhost => m_AutoSign != null && m_AutoSign.Result.Suggestion.HasSuggestion;

        public void Apply(AutoSignAction action)
        {
            if (Mode != SignToolMode.AutoSign)
                return;
            switch (action)
            {
                case AutoSignAction.Confirm:
                    ConfirmAutoSign();
                    break;
                case AutoSignAction.Flip:
                    FlipAutoSign();
                    break;
                case AutoSignAction.Dismiss:
                    ClearAutoSign();
                    break;
                case AutoSignAction.SwitchColor:
                    // Rengin tek sahibi ayardır; öneri değişikliği oradan görür (FollowColorSetting).
                    Mod.Settings.AutoSignColor = MotorwayColors.GetOther(Mod.Settings.AutoSignColor);
                    Mod.Settings.ApplyAndSave();
                    FollowColorSetting();
                    break;
            }
        }

        private void UpdateAutoSign(Keyboard keyboard)
        {
            FollowColorSetting();
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                ConfirmAutoSign();
            else if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
                FlipAutoSign();

            m_TopologySystem.Hovered = null;
            if (!IsCursorOverUI && TryReadRoad(out var target, out _) && target.HasValue)
            {
                var road = target.Value;
                if (m_FlipHover && road.CanFlip)
                    road = road.Flipped();
                m_TopologySystem.Hovered = ToPoint(road);
                if (applyAction.WasPressedThisFrame())
                    SuggestAt(road);
            }

            if (HasAutoSignGhost)
                UpdateGhost(m_AutoSign.Site);
        }

        private static RoadTopologySystem.RoadPoint ToPoint(RoadTarget road) => new RoadTopologySystem.RoadPoint(road.Edge, road.T, !road.Reversed);

        /// <summary>Önceki öneriyi bırakır ve bu nokta için yenisini hesaplar.</summary>
        private void SuggestAt(RoadTarget road)
        {
            ClearAutoSign();
            m_FlipHover = false;
            try
            {
                var watch = Stopwatch.StartNew();
                var analysis = m_TopologySystem.Analyze(ToPoint(road));
                if (analysis == null)
                    return;

                // Kesit, araziye göre yükseltilmiş olduğu anlaşıldıktan sonra kullanılır; tabela da aynı yere konur.
                var site = CreateSite(road, flipped: false).DetectElevation(CreateGroundSampler());
                var track = RoadTrack.Trace(analysis.Reader, analysis.Query, analysis.Reader.SampleAxis, NearbySigns.Range);
                var signs = m_RenderSystem.Placed.Select(s => new SignPose(s.Placement.Site.Position, s.Placement.Forward, s.Config.Template));
                var nearby = NearbySigns.Find(track, site.Road, signs);
                var input = new SignSuggestionInput(analysis.Report, site.Road, nearby, Mod.Localization.Language == SignLanguage.Turkish,
                    MotorwayColors.ToTheme(Mod.Settings.AutoSignColor), site.RoadsideOnLeft);

                m_AutoSign = new AutoSignTarget { Road = road, Site = site, Input = input };
                m_AutoSign.Result = Evaluate(m_AutoSign, watch.Elapsed.TotalMilliseconds);
                m_TopologySystem.Pinned = ToPoint(road);
                if (HasAutoSignGhost)
                    m_UISystem.LoadConfig(m_AutoSign.Result.Suggestion.SuggestedConfig);
            }
            catch (Exception exception)
            {
                // Okunamayan tek bir yol aracı kapatmasın; başka yola tıklanabilir.
                ClearAutoSign();
                Mod.log.Error(exception, $"{Mod.LogPrefix} AutoSign failed at edge {road.Edge.Index}");
            }
        }

        private static AutoSignResult Evaluate(AutoSignTarget target, double readMs)
        {
            var watch = Stopwatch.StartNew();
            var colours = SignColours.Create(target.Input.Report.Road, target.Input.HighwayTheme);
            var result = new AutoSignResult(SignSuggester.Suggest(target.Input), target.Road.CanFlip, colours);
            Mod.log.Info($"{Mod.LogPrefix} {result.Describe(readMs, watch.Elapsed.TotalMilliseconds)}");
            return result;
        }

        /// <summary>
        /// Otoyol rengi paneldeki düğmeyle veya ayarlar ekranında değiştiyse duran öneriyi yeniler. Yol yeniden okunmaz; ince
        /// ayar korunur, panelde elle değiştirilen yazılar öneriye döner.
        /// </summary>
        private void FollowColorSetting()
        {
            var theme = MotorwayColors.ToTheme(Mod.Settings.AutoSignColor);
            if (!HasAutoSignGhost || m_AutoSign.Input.HighwayTheme == theme || m_AutoSign.Result.Colours.Choice == ThemeChoice.RoadCode)
                return;

            m_AutoSign.Input = m_AutoSign.Input.WithHighwayTheme(theme);
            m_AutoSign.Result = Evaluate(m_AutoSign, 0);
            if (HasAutoSignGhost)
                m_UISystem.LoadConfig(m_AutoSign.Result.Suggestion.SuggestedConfig.WithPlacementOf(m_UISystem.CurrentConfig));
            else
                HidePreview();
        }

        private void FlipAutoSign()
        {
            if (m_AutoSign == null)
                m_FlipHover = !m_FlipHover;
            else if (m_AutoSign.Road.CanFlip)
                SuggestAt(m_AutoSign.Road.Flipped());
        }

        private void ConfirmAutoSign()
        {
            if (!HasAutoSignGhost)
                return;

            // Panelden aynı karede gelen son değişiklik de tabelaya girsin.
            UpdateGhost(m_AutoSign.Site);
            if (m_RenderSystem.PlaceGhost(m_Config))
                ClearAutoSign();
        }

        private void ClearAutoSign()
        {
            m_TopologySystem.Pinned = null;
            if (m_AutoSign == null)
                return;
            m_AutoSign = null;
            HidePreview();
        }
    }
}
