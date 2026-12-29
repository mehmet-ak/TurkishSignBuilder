using System;
using System.Collections.Generic;

namespace TurkishSignBuilder.Rendering
{
    /// <summary>
    /// Levhanın fiziksel plakaları. 2D önizleme hepsini tek görselde birleştirir, 3D model her birini ayrı monte eder.
    /// Ölçüler H birimindedir; Y ekseni aşağı bakar.
    /// </summary>
    internal sealed class SignFace
    {
        private readonly List<SignPlate> m_Plates = new List<SignPlate>();

        public IReadOnlyList<SignPlate> Plates => m_Plates;

        /// <summary>Kavşak plakaları hariç ölçüler.</summary>
        public double Width { get; private set; }
        public double Height { get; private set; }

        /// <summary>Ana levhaların üstünde kavşak plakası için ayrılan yükseklik; plaka yoksa 0.</summary>
        public double PlaqueZone { get; }

        /// <summary>Komşu iki şeridin levha üzerindeki aralığı; şerit düzeni yoksa 0.</summary>
        public double LanePitch { get; }

        public SignFace(bool hasPlaque, double lanePitch = 0)
        {
            PlaqueZone = hasPlaque ? KgmStandard.PlaqueHeight + KgmStandard.PlaqueGap : 0;
            LanePitch = lanePitch;
        }

        /// <param name="y">Üstteki levhaya göre konum; yalnızca isim levhasının altındaki uzunluk panelinde sıfırdan büyüktür.</param>
        public void AddPanel(SignScene scene, double x, double y = 0)
        {
            m_Plates.Add(new SignPlate(scene, x, PlaqueZone + y, false));
            Width = Math.Max(Width, x + scene.Width);
            Height = Math.Max(Height, y + scene.Height);
        }

        public void AddJunctionPlaque(SignScene scene, double x)
        {
            m_Plates.Add(new SignPlate(scene, x, 0, true));
        }

        public SignScene Compose()
        {
            var scene = new SignScene { Width = Width, Height = PlaqueZone + Height };
            foreach (var plate in m_Plates)
                scene.Append(plate.Scene, plate.X, plate.Y);
            return scene;
        }
    }

    /// <summary>Tek alüminyum plaka; (X, Y) sol üst köşesidir.</summary>
    internal sealed class SignPlate
    {
        // Harf yüksekliği başına piksel; 35 cm harfte metreye yaklaşık 200 piksel düşer.
        private const double PixelsPerUnit = 72;
        public const int MinTextureSide = 1024;
        public const int MaxTextureSide = 2048;

        public SignScene Scene { get; }
        public double X { get; }
        public double Y { get; }
        public double Width => Scene.Width;
        public double Height => Scene.Height;
        public bool IsJunctionPlaque { get; }

        public SignPlate(SignScene scene, double x, double y, bool isJunctionPlaque)
        {
            Scene = scene;
            X = x;
            Y = y;
            IsJunctionPlaque = isJunctionPlaque;
        }

        /// <summary>3D doku çözünürlüğü: uzun kenar 1024-2048 piksel.</summary>
        public SignBitmap Rasterize()
        {
            var side = Math.Max(Width, Height);
            return Scene.Rasterize(Math.Min(Math.Max(side * PixelsPerUnit, MinTextureSide), MaxTextureSide) / side);
        }
    }
}
