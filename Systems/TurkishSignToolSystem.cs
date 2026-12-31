using System;
using System.Linq;
using Colossal.Serialization.Entities;
using Game;
using Game.City;
using Game.Common;
using Game.Input;
using Game.Net;
using Game.Prefabs;
using Game.Simulation;
using Game.Tools;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Geometry.Unity;
using TurkishSignBuilder.Rendering;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using InputManager = Game.Input.InputManager;

namespace TurkishSignBuilder.Systems
{
    /// <summary>
    /// Yerleştir: aktif config'in tabelasını imlecin altındaki yola hizalar veya boş araziye koyar.
    /// Seç / Düzenle: tıklanan tabelayı panele bağlar; paneldeki her değişiklik o tabelayı yeniler, taşınabilir ve silinebilir.
    /// Yoldan Oku: tıklanan yolun ilerisi okunur; önceki mod ve seçim altta bekler, Esc ile geri gelir.
    /// Akıllı Öneri: TurkishSignToolSystem.AutoSign.cs.
    /// Yola yalnızca bakar; hiçbir oyun varlığı oluşturmaz veya değiştirmez.
    /// </summary>
    public partial class TurkishSignToolSystem : ToolBaseSystem
    {
        private const float FreeRotationStep = 45;

        /// <summary>Esc yazı alanından çıkmak için basıldıysa aracı da kapatmasın diye tanınan süre (saniye).</summary>
        private const float TextInputGrace = 0.25f;

        /// <summary>Araziye bu kadar gömülü duran tabela hâlâ görünür sayılır (metre).</summary>
        private const float OcclusionTolerance = 1;

        /// <summary>Batık yolun önünü kapatan arazi ile yol arasındaki en uzak ışın mesafesi (metre).</summary>
        private const float MaxSunkenDepth = 60;

        private RaycastSystem m_RaycastSystem;
        private SignRenderSystem m_RenderSystem;
        private RoadTopologySystem m_TopologySystem;
        private TurkishSignUISystem m_UISystem;
        private TerrainSystem m_TerrainSystem;
        private CityConfigurationSystem m_CityConfigurationSystem;

        /// <summary>R tuşu oyunda kamera yakınlaştırmasına da bağlıdır; araç açıkken klavye için kapatılır.</summary>
        private InputBarrier m_KeyboardZoomBarrier;

        /// <summary>Araç açıkken Place, Edit veya AutoSign.</summary>
        private SignToolMode m_Mode = SignToolMode.Place;
        private bool m_Moving;
        private bool m_Reading;

        /// <summary>Okuma modu araç kapalıyken açıldı; bitince araç yine kapanır.</summary>
        private bool m_ClosesAfterReading;

        /// <summary>Panelin, seçili tabelaya en son uygulanmış config'i.</summary>
        private SignConfig m_AppliedConfig;

        // İmleçteki önizlemenin config'i ve dokuları.
        private SignConfig m_Config;
        private SignAppearance m_Appearance;

        private bool m_Flipped;
        private float m_FreeHeading;
        private float m_LastTextInputTime;

        // İmlecin son geçerli hedefi. Panelde düzenleme yapılırken önizleme burada durmayı sürdürür.
        private bool m_HasTarget;
        private bool m_OnRoad;
        private RoadTarget m_Road;
        private float3 m_FreePosition;
        private (Entity Composition, bool Reversed) m_LoggedRoad;

        public override string toolID => "TurkishSignTool";

        private bool IsActive => m_ToolSystem.activeTool == this;

        public SignToolMode Mode => !IsActive ? SignToolMode.None : m_Reading ? SignToolMode.Read : m_Moving ? SignToolMode.Move : m_Mode;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_RaycastSystem = World.GetOrCreateSystemManaged<RaycastSystem>();
            m_RenderSystem = World.GetOrCreateSystemManaged<SignRenderSystem>();
            m_TopologySystem = World.GetOrCreateSystemManaged<RoadTopologySystem>();
            m_TerrainSystem = World.GetOrCreateSystemManaged<TerrainSystem>();
            m_CityConfigurationSystem = World.GetOrCreateSystemManaged<CityConfigurationSystem>();
        }

        /// <summary>Place, Edit veya AutoSign aracı açar, None kapatır. Süren taşıma ve onaylanmamış öneri iptal olur.</summary>
        public void SetMode(SignToolMode mode)
        {
            EndReading();
            if (mode == Mode)
                return;

            StopMoving();
            ClearAutoSign();
            m_FlipHover = false;
            if (mode != SignToolMode.Edit)
                ReleaseSelection();
            HidePreview();

            if (mode == SignToolMode.None)
            {
                if (IsActive)
                    m_ToolSystem.activeTool = m_DefaultToolSystem;
                return;
            }

            m_Mode = mode;
            m_RenderSystem.Hovered = null;
            m_ToolSystem.activeTool = this;
            Mod.log.Info($"{Mod.LogPrefix} Tool mode: {mode}");
        }

        /// <summary>Haritadan yol okuma modunu açar; açıksa önceki moda döner. Seçim ve panel değişmez.</summary>
        public void ToggleReading()
        {
            if (m_Reading)
            {
                StopReading();
                return;
            }

            StopMoving();
            HidePreview();
            m_RenderSystem.Hovered = null;
            m_ClosesAfterReading = !IsActive;
            m_Reading = true;
            m_ToolSystem.activeTool = this;
            Mod.log.Info($"{Mod.LogPrefix} Tool mode: {Mode}");
        }

        /// <summary>Seçili tabelanın önündeki yolu, tabelayı okuyan sürücünün yönünde okur.</summary>
        public void ReadRoadOfSelection()
        {
            var sign = m_RenderSystem.Selected;
            if (sign == null)
                return;

            var site = sign.Placement.Site;
            m_TopologySystem.ReadNearest(new float3(site.Position.X, site.Position.Y, site.Position.Z), site.Heading + (site.Flipped ? 180 : 0));
        }

        private void StopReading()
        {
            if (m_ClosesAfterReading)
                SetMode(SignToolMode.None);
            else
                EndReading();
        }

        private void EndReading()
        {
            m_Reading = false;
            m_TopologySystem.Hovered = null;
        }

        /// <summary>Seçili tabelaya panelden veya klavyeden istenen işlemi uygular.</summary>
        public void Apply(SelectionAction action)
        {
            var sign = m_RenderSystem.Selected;
            if (sign == null)
                return;

            Mod.log.Info($"{Mod.LogPrefix} Selection action: {action}");
            switch (action)
            {
                case SelectionAction.Move:
                    ApplyEdits();
                    TakeOrientation(sign.Placement.Site);
                    m_RenderSystem.Hovered = null;
                    m_Moving = true;
                    break;
                case SelectionAction.Clone:
                    TakeOrientation(sign.Placement.Site);
                    SetMode(SignToolMode.Place);
                    break;
                case SelectionAction.Delete:
                    StopMoving();
                    m_RenderSystem.Remove(sign);
                    break;
                case SelectionAction.Release:
                    StopMoving();
                    ReleaseSelection();
                    break;
            }
        }

        public override PrefabBase GetPrefab() => null;
        public override bool TrySetPrefab(PrefabBase prefab) => false;

        public override void InitializeRaycast()
        {
            base.InitializeRaycast();
            // Seçimde yalnızca tabelanın önünü kapatan arazi aranır.
            m_ToolRaycastSystem.typeMask = Mode == SignToolMode.Edit ? TypeMask.Terrain : TypeMask.Net | TypeMask.Terrain;
            m_ToolRaycastSystem.netLayerMask = Layer.Road | Layer.PublicTransportRoad;

            var camera = Camera.main;
            if (Mode == SignToolMode.Edit || camera == null)
                return;

            // Oyun iki duvar arasındaki batık yolun üstünde araziyi yalnızca görüntüde keser; ışın görünmeyen araziye çarpar ve
            // yakındaki isabet kazanır. Aynı ışın bu yüzden bir de yalnızca yollar için atılır (TryReadRoad).
            m_RaycastSystem.AddInput(this, new RaycastInput
            {
                m_Line = ToolRaycastSystem.CalculateRaycastLine(camera),
                m_TypeMask = TypeMask.Net,
                m_Flags = m_ToolRaycastSystem.raycastFlags,
                m_CollisionMask = CollisionMask.OnGround | CollisionMask.Overground,
                m_NetLayerMask = m_ToolRaycastSystem.netLayerMask,
            });
        }

        /// <summary>İmlecin altındaki yol. Batık yol, üstünde görünmeyen arazi olsa da bulunur; kapalı tünel bulunmaz.</summary>
        /// <param name="ground">Yol yoksa imlecin değdiği arazi.</param>
        /// <returns>İmleç bir yere değiyor.</returns>
        private bool TryReadRoad(out RoadTarget? road, out float3 ground)
        {
            road = null;
            ground = default;
            if (!GetRaycastResult(out Entity _, out RaycastHit hit))
                return false;

            // Kavşak yüzeyinde sahip düğümdür, ama m_HitEntity orada da eğriyi taşıyan yol parçasıdır.
            ground = hit.m_HitPosition;
            if (RoadReader.TryRead(EntityManager, hit.m_HitEntity, hit.m_HitPosition, m_CityConfigurationSystem.leftHandTraffic, out var target))
            {
                road = target;
                return true;
            }

            var roads = m_RaycastSystem.GetResult(this);
            if (roads.Length == 0 || roads[0].m_Owner == Entity.Null || EntityManager.HasComponent<Deleted>(roads[0].m_Owner))
                return true;
            var sunken = roads[0].m_Hit;
            if (math.distance(sunken.m_HitPosition, hit.m_HitPosition) <= MaxSunkenDepth && RoadReader.IsSunken(EntityManager, sunken.m_HitEntity)
                && RoadReader.TryRead(EntityManager, sunken.m_HitEntity, sunken.m_HitPosition, m_CityConfigurationSystem.leftHandTraffic, out target))
                road = target;
            return true;
        }

        protected override void OnStartRunning()
        {
            base.OnStartRunning();
            m_UISystem = World.GetOrCreateSystemManaged<TurkishSignUISystem>();

            // Boş araziye ilk konan tabela kameraya baksın.
            var camera = Camera.main;
            m_FreeHeading = camera != null ? Mathf.Round(camera.transform.eulerAngles.y / FreeRotationStep) * FreeRotationStep : 0;
            m_Flipped = false;
            m_HasTarget = false;
            m_LoggedRoad = default;

            if (m_KeyboardZoomBarrier == null && InputManager.instance.TryFindAction("Camera", "Zoom", out var zoom))
                m_KeyboardZoomBarrier = new InputBarrier("TurkishSignTool", zoom, InputManager.DeviceType.Keyboard);
            if (m_KeyboardZoomBarrier != null)
                m_KeyboardZoomBarrier.blocked = true;
            Mod.log.Info($"{Mod.LogPrefix} Sign tool started");
        }

        protected override void OnStopRunning()
        {
            // Araç panelden, Esc ile veya başka bir araç seçilerek kapanabilir; hepsi buradan geçer.
            if (m_KeyboardZoomBarrier != null)
                m_KeyboardZoomBarrier.blocked = false;
            EndReading();
            StopMoving();
            ClearAutoSign();
            ReleaseSelection();
            HidePreview();
            m_RenderSystem.Hovered = null;
            Mod.log.Info($"{Mod.LogPrefix} Sign tool stopped");
            base.OnStopRunning();
        }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            // Seçim önce bırakılır: panel bu sırada varsayılana dönmüş olabilir, eski şehrin tabelasına işlenmemeli.
            m_RenderSystem.Selected = null;
            m_AppliedConfig = null;
            m_Road = default;
            ClearAutoSign();
            SetMode(SignToolMode.None);
        }

        protected override void OnDestroy()
        {
            m_KeyboardZoomBarrier?.Dispose();
            base.OnDestroy();
        }

        protected override JobHandle OnUpdate(JobHandle inputDeps)
        {
            applyMode = ApplyMode.Clear; // Önceki aracın geçici nesneleri kalmasın.

            var typing = InputManager.instance.hasInputFieldFocus;
            if (typing)
                m_LastTextInputTime = UnityEngine.Time.unscaledTime;
            applyAction.shouldBeEnabled = !typing;
            secondaryApplyAction.shouldBeEnabled = !typing;
            cancelAction.shouldBeEnabled = !typing;

            var justTyped = UnityEngine.Time.unscaledTime - m_LastTextInputTime < TextInputGrace;
            var cancel = secondaryApplyAction.WasPressedThisFrame() || (!justTyped && cancelAction.WasPressedThisFrame());
            var keyboard = typing || justTyped ? null : Keyboard.current;

            try
            {
                // Geri Al ve Tümünü Sil, taşınan tabelayı da kaldırabilir.
                if (m_RenderSystem.Selected == null)
                    StopMoving();
                ApplyEdits();

                if (cancel)
                    Cancel();
                else if (m_Reading)
                    UpdateReading();
                else if (keyboard != null && keyboard.deleteKey.wasPressedThisFrame)
                    Apply(SelectionAction.Delete);
                else if (Mode == SignToolMode.Edit)
                    UpdateSelection();
                else if (Mode == SignToolMode.AutoSign)
                    UpdateAutoSign(keyboard);
                else
                    UpdatePlacement(keyboard);
            }
            catch (Exception exception)
            {
                // Hata her karede yinelenmesin; araç kapanır, yerleştirilmiş tabelalar kalır.
                Mod.log.Error(exception, $"{Mod.LogPrefix} Sign tool failed and was closed");
                m_ToolSystem.activeTool = m_DefaultToolSystem;
            }

            return inputDeps;
        }

        private bool IsCursorOverUI => (m_ToolRaycastSystem.raycastFlags & (RaycastFlags.UIDisable | RaycastFlags.DebugDisable)) != 0;

        /// <summary>Sağ Tık / Esc her basışta bir adım geri gider: yol okuma, taşıma, seçim, öneri, araç.</summary>
        private void Cancel()
        {
            if (m_Reading)
                StopReading();
            else if (m_Moving)
                StopMoving();
            else if (m_RenderSystem.Selected != null)
                Apply(SelectionAction.Release);
            else if (HasAutoSignGhost)
                ClearAutoSign();
            else
                SetMode(SignToolMode.None);
        }

        private void UpdatePlacement(Keyboard keyboard)
        {
            var overUI = IsCursorOverUI;
            if (!overUI)
                UpdateTarget();
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
                Rotate();

            UpdateGhost(m_HasTarget ? GetSite() : null);
            if (overUI || !applyAction.WasPressedThisFrame())
                return;

            if (!m_Moving)
                m_RenderSystem.PlaceGhost(m_Config);
            else if (m_RenderSystem.MoveSelectedToGhost())
                StopMoving();
        }

        private void UpdateReading()
        {
            m_TopologySystem.Hovered = null;
            if (IsCursorOverUI || !TryReadRoad(out var road, out _) || !road.HasValue)
                return;

            var point = ToPoint(road.Value);
            m_TopologySystem.Hovered = point;
            if (applyAction.WasPressedThisFrame())
                m_TopologySystem.Read(point);
        }

        private void UpdateSelection()
        {
            m_RenderSystem.Hovered = IsCursorOverUI ? null : FindSignUnderCursor();
            var sign = m_RenderSystem.Hovered;
            if (sign == null || sign == m_RenderSystem.Selected || !applyAction.WasPressedThisFrame())
                return;

            m_RenderSystem.Selected = sign;
            m_UISystem.LoadConfig(sign.Config);
            m_AppliedConfig = m_UISystem.CurrentConfig;
            Mod.log.Info($"{Mod.LogPrefix} Sign selected: {sign.Placement}");
        }

        private PlacedSign FindSignUnderCursor()
        {
            var camera = Camera.main;
            if (camera == null)
                return null;

            var line = ToolRaycastSystem.CalculateRaycastLine(camera);
            var length = math.distance(line.a, line.b);
            var limit = GetRaycastResult(out Entity _, out RaycastHit hit) ? math.distance(line.a, hit.m_HitPosition) + OcclusionTolerance : length;
            return m_RenderSystem.FindNearest(ToVec3(line.a), ToVec3((line.b - line.a) / length), limit);
        }

        /// <summary>
        /// Paneldeki son değişikliği seçili tabelaya uygular. Yazılar panelden zaten gecikmeli geldiği için burada ayrıca
        /// beklenmez. Seçim değişmeden önce de çağrılır; bekleyen değişiklik kaybolmaz ve yeni seçilene işlenmez.
        /// </summary>
        private void ApplyEdits()
        {
            var sign = m_RenderSystem.Selected;
            if (sign == null || ReferenceEquals(m_AppliedConfig, m_UISystem.CurrentConfig))
                return;

            var config = m_AppliedConfig = m_UISystem.CurrentConfig;
            if (config.Equals(sign.Config))
                return;

            var appearance = m_RenderSystem.AcquireAppearance(config);
            if (appearance == null)
                return;

            try
            {
                m_RenderSystem.Change(sign, config, appearance, Place(sign.Placement.Site, config, appearance.Face));
            }
            finally
            {
                appearance.Release();
            }
        }

        private void ReleaseSelection()
        {
            ApplyEdits();
            m_RenderSystem.Selected = null;
        }

        /// <summary>Taşımayı bırakır; tabela onaylanmadıysa eski yerinde yeniden görünür.</summary>
        private void StopMoving()
        {
            if (!m_Moving)
                return;

            m_Moving = false;
            HidePreview();
        }

        private void HidePreview()
        {
            m_HasTarget = false;
            m_RenderSystem.GhostReplacesSelected = false;
            m_RenderSystem.HideGhost();
            m_Appearance?.Release();
            m_Appearance = null;
            m_Config = null;
        }

        /// <summary>Taşınan veya kopyalanan tabela, kaynağıyla aynı yöne bakarak başlar.</summary>
        private void TakeOrientation(SignSite site)
        {
            m_Flipped = site.Flipped;
            if (site.Road == null)
                m_FreeHeading = site.Heading;
        }

        private void UpdateTarget()
        {
            m_HasTarget = TryReadRoad(out var target, out var ground);
            if (!m_HasTarget)
                return;

            m_OnRoad = target.HasValue;
            if (!target.HasValue)
            {
                m_FreePosition = ground;
                return;
            }

            var road = m_Road = target.Value;
            if (m_LoggedRoad == (road.Composition, road.Reversed))
                return;

            m_LoggedRoad = (road.Composition, road.Reversed);
            var profile = road.Profile;
            Mod.log.Info(FormattableString.Invariant($"{Mod.LogPrefix} Road read: {(profile.IsTwoWay ? "two-way" : "one-way")}, ")
                + FormattableString.Invariant($"width={profile.RightEdge - profile.LeftEdge:0.0} m [{profile.LeftEdge:0.0}; {profile.RightEdge:0.0}], ")
                + FormattableString.Invariant($"lanes in cursor direction={profile.ForwardLaneCount} of {profile.Lanes.Count} ")
                + $"[{string.Join("; ", profile.ForwardLanes.Select(l => FormattableString.Invariant($"{l.Center:0.0}")))}], "
                + $"direction={(road.Reversed ? "against" : "along")} the curve, "
                + FormattableString.Invariant($"{(profile.Surface.IsConfined ? "posts inside the road" : "ground")}, zoned={profile.Sides.IsZoned}, barrier left={profile.Sides.LeftBarrier}, right={profile.Sides.RightBarrier}, surface left={profile.Surface.Left:0.00} m, right={profile.Surface.Right:0.00} m, lanes={profile.Surface.Lanes:0.00} m"));
        }

        private void Rotate()
        {
            if (m_OnRoad)
            {
                m_Flipped = !m_Flipped;
                Mod.log.Info($"{Mod.LogPrefix} Sign flipped: {m_Flipped}");
                return;
            }

            m_FreeHeading = Mathf.Repeat(m_FreeHeading + (Keyboard.current.shiftKey.isPressed ? 2 : 1) * FreeRotationStep, 360);
        }

        /// <summary>Paneldeki tasarımı verilen yerde gösterir; yer yoksa gizler.</summary>
        private void UpdateGhost(SignSite site)
        {
            var config = m_UISystem.CurrentConfig;
            if (!ReferenceEquals(config, m_Config))
            {
                // Görünüm değişmediyse önbellek aynı dokuları verir; eskisi bu yüzden sonra bırakılır.
                var previous = m_Appearance;
                m_Config = config;
                m_Appearance = m_RenderSystem.AcquireAppearance(config);
                previous?.Release();
            }

            m_RenderSystem.GhostReplacesSelected = m_Moving;
            if (site != null && m_Appearance != null)
                m_RenderSystem.ShowGhost(m_Appearance, Place(site, m_Config, m_Appearance.Face));
            else
                m_RenderSystem.HideGhost();
        }

        private SignSite GetSite() => m_OnRoad ? CreateSite(m_Road, m_Flipped) : SignSite.OnTerrain(ToVec3(m_FreePosition), m_FreeHeading);

        private SignSite CreateSite(RoadTarget road, bool flipped)
        {
            var heading = math.degrees(math.atan2(road.Direction.x, road.Direction.z));
            return SignSite.OnRoad(road.Profile, m_CityConfigurationSystem.leftHandTraffic, flipped, ToVec3(road.Position), heading);
        }

        private SignPlacement Place(SignSite site, SignConfig config, SignFace face) => SignPlacement.Create(site, config, face, CreateGroundSampler());

        /// <summary>Dünya noktasındaki arazi yüksekliği; arazi okunamıyorsa null.</summary>
        private Func<Vec3, float> CreateGroundSampler()
        {
            var heights = m_TerrainSystem.GetHeightData();
            return heights.isCreated ? p => TerrainUtils.SampleHeight(ref heights, new float3(p.X, p.Y, p.Z)) : (Func<Vec3, float>)null;
        }

        private static Vec3 ToVec3(float3 v) => new Vec3(v.x, v.y, v.z);
    }
}
