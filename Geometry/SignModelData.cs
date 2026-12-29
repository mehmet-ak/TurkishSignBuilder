using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Rendering;

namespace TurkishSignBuilder.Geometry
{
    /// <summary>Bir plakanın model uzayındaki dış ölçüleri; ön yüzü MinZ'dedir ve -Z'ye, gelen sürücüye bakar.</summary>
    internal readonly struct PlateBox
    {
        public readonly float Left, Right, Bottom, Top, Front;
        public readonly bool IsJunctionPlaque;

        public PlateBox(float left, float right, float bottom, float top, float front, bool isJunctionPlaque)
        {
            Left = left;
            Right = right;
            Bottom = bottom;
            Top = top;
            Front = front;
            IsJunctionPlaque = isJunctionPlaque;
        }

        public float Back => Front + SignModelData.PlateThickness;
        public float Width => Right - Left;
        public float Height => Top - Bottom;
    }

    /// <summary>
    /// Taşıyıcı, beton pabuçlar ve plakaların tek mesh'i. Malzeme sırası: çelik, beton, ardından SignFace.Plates
    /// sırasıyla her plakanın ön yüzü.
    /// </summary>
    internal sealed class SignModelData
    {
        public const int SteelSubmesh = 0;
        public const int ConcreteSubmesh = 1;
        public const int FirstPlateSubmesh = 2;
        public const float PlateThickness = 0.07f;

        // Kafes kirişin yarı derinliği, yüksekliği ve boru yarıçapları.
        private const float TrussHalfDepth = 0.4f, TrussHeight = 1.1f, ChordRadius = 0.06f, BraceRadius = 0.03f;
        private const float LegRadius = 0.1f;

        private const float PoleRadius = 0.2f, ArmSpacing = 0.8f, ArmRadius = 0.09f;
        private const float TwinPostRadius = 0.08f, SinglePostRadius = 0.06f;

        // T konsol: direk, iki yana uzanan kutu kafes kirişin ortasından geçer.
        private const float TeePoleRadius = 0.25f, TeeHalfDepth = 0.35f, TeeHeight = 0.9f, MinTeeArm = 1;

        // Köprü montajı: iki yatay ray ve onları köprünün kenarına bağlayan braketler. Köprü levhanın arkasındadır (+Z).
        private const float RailHalf = 0.05f, HangerDepth = 0.1f, MountReach = 0.7f, MountPlate = 0.02f, MountHalfWidth = 0.15f, MountPitch = 2.2f;

        /// <summary>Plaka ile onu taşıyan boru arasındaki dikey profilin derinliği ve yarı genişliği.</summary>
        private const float BracketDepth = 0.08f, BracketHalfWidth = 0.04f;

        private const float BasePlate = 0.04f;

        /// <summary>Beton pabucun yol yüzeyinden yüksekliği.</summary>
        private float FootingTop => m_Structure.IsCompact ? SignStructure.CompactTop : 0.25f;

        public MeshData Mesh { get; } = new MeshData();
        public IReadOnlyList<PlateBox> Plates { get; }

        /// <summary>Plakaları taşıyan yatay kirişin en önündeki yüzey; bağlantı profilleri buraya oturur.</summary>
        public float BeamFront { get; }

        /// <summary>Tıklama kutuları: plakalar, kiriş, ayaklar ve pabuçlar. Portalın ayakları arasındaki boşluk dışarıda kalır.</summary>
        public IReadOnlyList<Box3> HitBoxes => m_HitBoxes;

        private readonly SignStructure m_Structure;
        private readonly List<Box3> m_HitBoxes = new List<Box3>();

        public SignModelData(SignFace face, SignStructure structure)
        {
            m_Structure = structure;
            BeamFront = GetBeamFront(structure.Carrier);
            Plates = CreatePlates(face);

            Mesh.BeginSubmesh();
            Mesh.BeginSubmesh();
            Mesh.UseSubmesh(SteelSubmesh);

            var panels = Plates.Where(p => !p.IsJunctionPlaque).ToList();
            float bottom = panels.Min(p => p.Bottom), top = panels.Max(p => p.Top), left = panels.Min(p => p.Left), right = panels.Max(p => p.Right);
            switch (structure.Carrier)
            {
                case CarrierType.FullGantry:
                    BuildGantry((bottom + top) / 2);
                    break;
                case CarrierType.CantileverL:
                    BuildCantilever((bottom + top) / 2, left, right);
                    break;
                case CarrierType.CantileverT:
                    BuildTee((bottom + top) / 2, left, right);
                    break;
                case CarrierType.BridgeMount:
                    BuildBridgeMount(bottom, top, left, right);
                    break;
                default:
                    BuildRoadside(bottom, top, left, right);
                    break;
            }

            BuildPlates();
        }

        /// <summary>Seçili tabelada tüm plakaları dışarıdan saran çerçeve; levhanın hiçbir yerini örtmez.</summary>
        public MeshData CreateHighlightFrame()
        {
            const float gap = 0.04f, bar = 0.12f, overhang = 0.03f;

            float left = Plates.Min(p => p.Left) - gap, right = Plates.Max(p => p.Right) + gap;
            float bottom = Plates.Min(p => p.Bottom) - gap, top = Plates.Max(p => p.Top) + gap;
            float front = Plates[0].Front - overhang, back = Plates[0].Back + overhang;
            var mesh = new MeshData();
            mesh.BeginSubmesh();
            mesh.AddBox(new Vec3(left - bar, bottom - bar, front), new Vec3(right + bar, bottom, back));
            mesh.AddBox(new Vec3(left - bar, top, front), new Vec3(right + bar, top + bar, back));
            mesh.AddBox(new Vec3(left - bar, bottom, front), new Vec3(left, top, back));
            mesh.AddBox(new Vec3(right, bottom, front), new Vec3(right + bar, top, back));
            return mesh;
        }

        private void AddHitBox(float left, float right, float bottom, float top, float front, float back)
        {
            m_HitBoxes.Add(new Box3(new Vec3(left, bottom, front), new Vec3(right, top, back)));
        }

        private static float GetBeamFront(CarrierType carrier)
        {
            switch (carrier)
            {
                case CarrierType.FullGantry: return -TrussHalfDepth - ChordRadius;
                case CarrierType.CantileverL: return -ArmRadius;
                case CarrierType.CantileverT: return -TeeHalfDepth - ChordRadius;
                case CarrierType.BridgeMount: return -RailHalf;
                case CarrierType.TwinPost: return -TwinPostRadius;
                default: return -SinglePostRadius;
            }
        }

        private List<PlateBox> CreatePlates(SignFace face)
        {
            var scale = m_Structure.Scale;
            var left = m_Structure.FaceCenter - (float)face.Width * scale / 2;
            var top = m_Structure.FaceBottom + (float)(face.PlaqueZone + face.Height) * scale;
            var front = BeamFront - BracketDepth - PlateThickness;
            return face.Plates.Select(p => new PlateBox(
                left + (float)p.X * scale, left + (float)(p.X + p.Width) * scale,
                top - (float)(p.Y + p.Height) * scale, top - (float)p.Y * scale, front, p.IsJunctionPlaque)).ToList();
        }

        private void BuildPlates()
        {
            Mesh.UseSubmesh(SteelSubmesh);
            float panelTop = Plates.Where(p => !p.IsJunctionPlaque).Max(p => p.Top), panelBottom = Plates.Min(p => p.Bottom);
            foreach (var plate in Plates)
            {
                Mesh.AddBox(new Vec3(plate.Left, plate.Bottom, plate.Front), new Vec3(plate.Right, plate.Top, plate.Back), withFront: false);
                AddHitBox(plate.Left, plate.Right, plate.Bottom, plate.Top, plate.Front, BeamFront);

                // Uzunluk paneli, üstündeki isim levhasının aşağı uzayan profillerine asılır.
                if (!plate.IsJunctionPlaque && plate.Top < panelTop)
                    continue;

                // Kavşak plakasının profilleri ana levhanın arkasına kadar iner; plaka havada kalmaz.
                var margin = Math.Min(0.1f, plate.Height * 0.1f);
                var bottom = plate.IsJunctionPlaque ? Math.Max(panelTop - 0.5f, panelBottom) : panelBottom + margin;
                foreach (var side in new[] { -0.3f, 0.3f })
                    AddBracket((plate.Left + plate.Right) / 2 + side * plate.Width, bottom, plate.Top - margin, plate.Back);
            }

            foreach (var plate in Plates)
            {
                Mesh.BeginSubmesh();
                Mesh.AddQuad(new Vec3(plate.Left, plate.Bottom, plate.Front), new Vec3(plate.Left, plate.Top, plate.Front),
                    new Vec3(plate.Right, plate.Top, plate.Front), new Vec3(plate.Right, plate.Bottom, plate.Front));
            }
        }

        private void AddBracket(float x, float bottom, float top, float plateBack)
        {
            Mesh.AddBox(new Vec3(x - BracketHalfWidth, bottom, plateBack), new Vec3(x + BracketHalfWidth, top, BeamFront));
        }

        private void BuildGantry(float beamCenter)
        {
            float left = m_Structure.Posts[0], right = m_Structure.Posts[1];
            float low = Math.Max(beamCenter - TrussHeight / 2, SignStructure.OverheadClearance + ChordRadius), high = low + TrussHeight;

            const float depth = TrussHalfDepth + LegRadius;
            AddHitBox(left, right, low - ChordRadius, high + ChordRadius, -depth, depth);

            BuildTruss(left, right, low, high, TrussHalfDepth, Math.Max(2, (int)Math.Round((right - left) / TrussHeight)));

            foreach (var x in m_Structure.Posts)
            {
                foreach (var z in new[] { -TrussHalfDepth, TrussHalfDepth })
                    Mesh.AddTube(new Vec3(x, FootingTop, z), new Vec3(x, high + ChordRadius, z), LegRadius, 12);

                AddHitBox(x - LegRadius, x + LegRadius, FootingTop, high + ChordRadius, -depth, depth);
                var legBays = (int)Math.Round((low - FootingTop) / 0.9f);
                var legStep = (low - FootingTop) / legBays;
                for (var i = 0; i < legBays; i++)
                {
                    float y0 = FootingTop + i * legStep, z0 = i % 2 == 0 ? -TrussHalfDepth : TrussHalfDepth;
                    Mesh.AddTube(new Vec3(x, y0, z0), new Vec3(x, y0 + legStep, -z0), BraceRadius, 6);
                }

                AddFooting(x);
            }
        }

        /// <summary>Dört borulu kutu kafes kiriş. <paramref name="to"/>, <paramref name="from"/>'un solunda da olabilir.</summary>
        private void BuildTruss(float from, float to, float low, float high, float halfDepth, int bays)
        {
            var step = (to - from) / bays;
            foreach (var z in new[] { -halfDepth, halfDepth })
            {
                Mesh.AddTube(new Vec3(from, low, z), new Vec3(to, low, z), ChordRadius, 8);
                Mesh.AddTube(new Vec3(from, high, z), new Vec3(to, high, z), ChordRadius, 8);
                for (var i = 0; i < bays; i++)
                {
                    float x0 = from + i * step, x1 = x0 + step;
                    var rising = i % 2 == 0;
                    Mesh.AddTube(new Vec3(x0, rising ? low : high, z), new Vec3(x1, rising ? high : low, z), BraceRadius, 6);
                }
            }

            for (var i = 0; i <= bays; i++)
            {
                var x = from + i * step;
                Mesh.AddTube(new Vec3(x, low, -halfDepth), new Vec3(x, low, halfDepth), BraceRadius, 6);
                Mesh.AddTube(new Vec3(x, high, -halfDepth), new Vec3(x, high, halfDepth), BraceRadius, 6);
            }
        }

        private void BuildTee(float beamCenter, float faceLeft, float faceRight)
        {
            const float depth = TeeHalfDepth + ChordRadius, collar = 0.04f;

            var post = m_Structure.Posts[0];
            float low = Math.Max(beamCenter - TeeHeight / 2, SignStructure.OverheadClearance + ChordRadius), high = low + TeeHeight, poleTop = high + 0.2f;

            // İki kol direkten dışa doğru ayrı kurulur; çaprazlar birbirinin aynası olur.
            float left = Math.Min(faceLeft + 0.1f, post - MinTeeArm), right = Math.Max(faceRight - 0.1f, post + MinTeeArm);
            foreach (var tip in new[] { left, right })
            {
                BuildTruss(post, tip, low, high, TeeHalfDepth, Math.Max(1, (int)Math.Round(Math.Abs(tip - post) / TeeHeight)));
                foreach (var z in new[] { -TeeHalfDepth, TeeHalfDepth })
                    Mesh.AddTube(new Vec3(tip, low, z), new Vec3(tip, high, z), BraceRadius, 6);
            }

            AddHitBox(left, right, low - ChordRadius, high + ChordRadius, -depth, depth);
            AddHitBox(post - TeePoleRadius, post + TeePoleRadius, FootingTop, poleTop, -TeePoleRadius, TeePoleRadius);
            Mesh.AddTube(new Vec3(post, FootingTop, 0), new Vec3(post, poleTop, 0), TeePoleRadius, 20);

            // Kirişi direğe bağlayan iki flanş; boruların kalınlığı içinde kalır, gabariye inmez.
            foreach (var y in new[] { low, high })
                Mesh.AddBox(new Vec3(post - TeeHalfDepth, y - collar, -TeeHalfDepth), new Vec3(post + TeeHalfDepth, y + collar, TeeHalfDepth));

            AddFooting(post);
        }

        private void BuildBridgeMount(float bottom, float top, float left, float right)
        {
            var margin = (top - bottom) * 0.2f;
            float low = bottom + margin, high = top - margin;
            foreach (var y in new[] { low, high })
                Mesh.AddBox(new Vec3(left + 0.05f, y - RailHalf, -RailHalf), new Vec3(right - 0.05f, y + RailHalf, RailHalf));
            AddHitBox(left, right, low - RailHalf, high + RailHalf, -RailHalf, RailHalf);

            var count = Math.Max(2, (int)Math.Round((right - left) / MountPitch));
            const float back = RailHalf + HangerDepth;
            var plate = Math.Min(0.18f, (high - low) * 0.3f);
            for (var i = 0; i < count; i++)
            {
                var x = left + (i + 0.5f) * (right - left) / count;
                Mesh.AddBox(new Vec3(x - RailHalf, low - 0.1f, RailHalf), new Vec3(x + RailHalf, high + 0.1f, back));
                foreach (var y in new[] { low, high })
                {
                    Mesh.AddTube(new Vec3(x, y, back), new Vec3(x, y, MountReach - MountPlate), RailHalf * 0.8f, 8);
                    Mesh.AddBox(new Vec3(x - MountHalfWidth, y - plate, MountReach - MountPlate), new Vec3(x + MountHalfWidth, y + plate, MountReach));
                }

                Mesh.AddTube(new Vec3(x, low, back), new Vec3(x, high, MountReach - MountPlate), BraceRadius, 6);
                AddHitBox(x - MountHalfWidth, x + MountHalfWidth, low - 0.18f, high + 0.18f, RailHalf, MountReach);
            }
        }

        private void BuildCantilever(float beamCenter, float faceLeft, float faceRight)
        {
            var post = m_Structure.Posts[0];
            float low = Math.Max(beamCenter - ArmSpacing / 2, SignStructure.OverheadClearance + ArmRadius), high = low + ArmSpacing;

            // Kol, direğin hangi yanında olursa olsun levhanın uzak kenarına kadar uzanır.
            var tip = Math.Abs(faceLeft - post) > Math.Abs(faceRight - post) ? faceLeft + 0.1f : faceRight - 0.1f;
            AddHitBox(post - PoleRadius, post + PoleRadius, FootingTop, high + 0.35f, -PoleRadius, PoleRadius);
            AddHitBox(Math.Min(post, tip), Math.Max(post, tip), low - ArmRadius, high + ArmRadius, -ArmRadius, ArmRadius);
            Mesh.AddTube(new Vec3(post, FootingTop, 0), new Vec3(post, high + 0.35f, 0), PoleRadius, 16);
            Mesh.AddTube(new Vec3(post, low, 0), new Vec3(tip, low, 0), ArmRadius, 10);
            Mesh.AddTube(new Vec3(post, high, 0), new Vec3(tip, high, 0), ArmRadius, 10);
            Mesh.AddTube(new Vec3(tip, low, 0), new Vec3(tip, high, 0), BraceRadius, 6);

            var bays = Math.Max(1, (int)Math.Round(Math.Abs(tip - post) / 1.1f));
            for (var i = 0; i < bays; i++)
            {
                float x0 = post + (tip - post) * i / bays, x1 = post + (tip - post) * (i + 1) / bays;
                Mesh.AddTube(new Vec3(x0, i % 2 == 0 ? low : high, 0), new Vec3(x1, i % 2 == 0 ? high : low, 0), BraceRadius, 6);
            }

            AddFooting(post);
        }

        private void BuildRoadside(float bottom, float top, float left, float right)
        {
            var twin = m_Structure.Carrier == CarrierType.TwinPost;
            var radius = twin ? TwinPostRadius : SinglePostRadius;
            foreach (var x in m_Structure.Posts)
            {
                AddHitBox(x - radius, x + radius, FootingTop, top, -radius, radius);
                Mesh.AddTube(new Vec3(x, FootingTop, 0), new Vec3(x, top - 0.05f, 0), radius, 12);
                AddFooting(x);
            }

            // Plakaların dikey profilleri, direklere kelepçelenen iki yatay raya oturur.
            var margin = (top - bottom) * 0.2f;
            foreach (var y in new[] { bottom + margin, top - margin })
                Mesh.AddBox(new Vec3(left + 0.05f, y - 0.04f, BeamFront), new Vec3(right - 0.05f, y + 0.04f, BeamFront + 0.05f));
        }

        private void AddFooting(float x)
        {
            var (halfWidth, halfDepth) = SignStructure.GetFooting(m_Structure.Carrier, m_Structure.IsCompact);
            float plateWidth = halfWidth * 0.75f, plateDepth = halfDepth * 0.85f;
            AddHitBox(x - halfWidth, x + halfWidth, -m_Structure.FoundationDepth, FootingTop + BasePlate, -halfDepth, halfDepth);
            Mesh.AddBox(new Vec3(x - plateWidth, FootingTop, -plateDepth), new Vec3(x + plateWidth, FootingTop + BasePlate, plateDepth));
            Mesh.UseSubmesh(ConcreteSubmesh);
            Mesh.AddBox(new Vec3(x - halfWidth, -m_Structure.FoundationDepth, -halfDepth), new Vec3(x + halfWidth, FootingTop, halfDepth));
            Mesh.UseSubmesh(SteelSubmesh);
        }
    }
}
