using UnityEngine;
using UnityEngine.Rendering;

namespace TurkishSignBuilder.Geometry.Unity
{
    /// <summary>Sahnedeki tek yol işareti; mesh'i yalnızca gösterdiği yer değişince yenilenir.</summary>
    internal sealed class RoadMarker
    {
        private Mesh m_Mesh;
        private (Vec3 A, Vec3 B, Vec3 C, Vec3 D, float T, bool Forward) m_Key;

        /// <summary>Yalnızca içinde bulunulan kare için çizer; her karede çağrılmalıdır.</summary>
        /// <param name="position">Eğrinin t noktası.</param>
        public void Draw((Vec3 A, Vec3 B, Vec3 C, Vec3 D, float T, bool Forward) curve, Vector3 position, Material material, MaterialPropertyBlock properties)
        {
            if (m_Mesh == null || !m_Key.Equals(curve))
            {
                Destroy();
                m_Mesh = SignModel.CreateMesh(RoadMarkerMesh.Create(curve.A, curve.B, curve.C, curve.D, curve.T, curve.Forward));
                m_Key = curve;
            }

            Graphics.DrawMesh(m_Mesh, Matrix4x4.Translate(position), material, 0, null, 0, properties, ShadowCastingMode.Off, false, null, LightProbeUsage.BlendProbes);
        }

        public void Destroy()
        {
            if (m_Mesh != null)
                Object.Destroy(m_Mesh);
            m_Mesh = null;
        }
    }
}
