using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Rendering;
using UnityEngine;

namespace TurkishSignBuilder.Geometry.Unity
{
    /// <summary>
    /// Bir config'in plaka dokuları ve malzemeleri; <see cref="SignConfig.CreateFaceKey"/> anahtarı aynı olan tüm tabelalar
    /// paylaşır.
    /// </summary>
    internal sealed class SignAppearance : SharedResource
    {
        private const int AnisoLevel = 16;

        private readonly SignMaterials m_Materials;
        private readonly List<Texture2D> m_Textures = new List<Texture2D>();
        private readonly List<Material> m_Faces = new List<Material>();

        public SignFace Face { get; }

        /// <summary>Face.Plates ile aynı sırada.</summary>
        public IReadOnlyList<Material> FaceMaterials => m_Faces;

        public SignAppearance(SignConfig config, SignMaterials materials)
        {
            m_Materials = materials;
            Face = SignLayout.BuildFace(config);
            try
            {
                foreach (var plate in Face.Plates)
                {
                    var texture = CreateTexture(plate.Rasterize());
                    m_Textures.Add(texture);
                    m_Faces.Add(materials.CreateFace(texture));
                }
            }
            catch
            {
                Destroy(); // Yarım kalan görünümün dokularını başka kimse bırakamaz.
                throw;
            }
        }

        private static Texture2D CreateTexture(SignBitmap bitmap)
        {
            var texture = new Texture2D(bitmap.Width, bitmap.Height, TextureFormat.RGBA32, mipChain: true, linear: false)
            {
                name = "TurkishSignFace",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = AnisoLevel,
                ignoreMipmapLimit = true, // Düşük doku kalitesi ayarında yazı bulanıklaşmasın.
            };
            texture.SetPixelData(bitmap.ToBottomUpRgba(), 0);
            texture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return texture;
        }

        public string DescribeTextures() => string.Join(", ", m_Textures.Select(t => $"{t.width}x{t.height}"));

        protected override void Destroy()
        {
            m_Faces.ForEach(m_Materials.DestroyFace);
            m_Textures.ForEach(Object.Destroy);
        }
    }
}
