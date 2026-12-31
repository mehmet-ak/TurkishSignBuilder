using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace TurkishSignBuilder.Geometry.Unity
{
    internal enum SignLook
    {
        Normal,

        /// <summary>İmleçteki, henüz yerleştirilmemiş tabela.</summary>
        Ghost,
        Hovered,
        Selected,
    }

    /// <summary>Belirli bir görünüm ve ölçü için çizilebilir model.</summary>
    internal sealed class SignModel : SharedResource
    {
        private readonly Mesh m_Mesh;
        private readonly Mesh m_Frame;

        /// <summary>Köprü montajında pabuç yoktur; boş bölüm çizilmez.</summary>
        private readonly bool m_HasConcrete;

        public SignAppearance Appearance { get; }
        public SignStructure Structure { get; }
        public IReadOnlyList<Box3> HitBoxes { get; }

        public SignModel(SignAppearance appearance, SignStructure structure)
        {
            Structure = structure;
            var data = new SignModelData(appearance.Face, structure);
            HitBoxes = data.HitBoxes;
            m_HasConcrete = data.Mesh.Submeshes[SignModelData.ConcreteSubmesh].Count > 0;
            m_Mesh = CreateMesh(data.Mesh);
            try
            {
                m_Frame = CreateMesh(data.CreateHighlightFrame());
            }
            catch
            {
                Object.Destroy(m_Mesh); // Yarım kalan modeli başka kimse bırakamaz.
                throw;
            }

            Appearance = appearance;
            appearance.Acquire();
        }

        public static Mesh CreateMesh(MeshData data)
        {
            var mesh = new Mesh { name = "TurkishSign", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(data.Positions.Select(ToVector).ToList());
            mesh.SetNormals(data.Normals.Select(ToVector).ToList());
            mesh.SetUVs(0, data.Uvs.Select(uv => new Vector2(uv.U, uv.V)).ToList());
            mesh.subMeshCount = data.Submeshes.Count;
            for (var i = 0; i < data.Submeshes.Count; i++)
                mesh.SetTriangles(data.Submeshes[i], i);
            mesh.RecalculateTangents(); // HDRP/Lit köşe girişi teğet bekler.
            mesh.UploadMeshData(markNoLongerReadable: true);
            return mesh;
        }

        private static Vector3 ToVector(Vec3 v) => new Vector3(v.X, v.Y, v.Z);

        /// <summary>Yalnızca içinde bulunulan kare için çizer; her karede çağrılmalıdır.</summary>
        public void Draw(SignPlacement placement, SignMaterials materials, SignLook look)
        {
            var matrix = Matrix4x4.TRS(ToVector(placement.Position), Quaternion.Euler(0, placement.Heading, 0), Vector3.one);
            var shadows = look == SignLook.Ghost ? ShadowCastingMode.Off : ShadowCastingMode.On;

            // Vurguda yalnızca taşıyıcı boyanır; düzenlenen levhanın renkleri gerçekte olduğu gibi görünür.
            var tint = materials.GetTint(look);
            DrawSubmesh(SignModelData.SteelSubmesh, materials.Steel, tint);
            if (m_HasConcrete)
                DrawSubmesh(SignModelData.ConcreteSubmesh, materials.Concrete, tint);
            for (var i = 0; i < Appearance.FaceMaterials.Count; i++)
                DrawSubmesh(SignModelData.FirstPlateSubmesh + i, Appearance.FaceMaterials[i], look == SignLook.Ghost ? tint : materials.NoTint);

            var frame = materials.GetFrame(look);
            if (frame != null)
                Graphics.DrawMesh(m_Frame, matrix, frame, 0, null, 0, materials.NoTint, ShadowCastingMode.Off, false, null, LightProbeUsage.BlendProbes);

            void DrawSubmesh(int submesh, Material material, MaterialPropertyBlock properties)
            {
                Graphics.DrawMesh(m_Mesh, matrix, material, 0, null, submesh, properties, shadows, true, null, LightProbeUsage.BlendProbes);
            }
        }

        protected override void Destroy()
        {
            Object.Destroy(m_Mesh);
            Object.Destroy(m_Frame);
            Appearance.Release();
        }
    }
}
