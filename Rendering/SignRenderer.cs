using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Rendering
{
    /// <summary>
    /// 2D levha çizim motorunun giriş noktası. Unity'ye ve üçüncü taraf ya da native kütüphanelere bağımlı değildir.
    /// Önbellekler kilitsizdir; tek iş parçacığından çağrılmalıdır.
    /// </summary>
    public static class SignRenderer
    {
        private const string DataUriPrefix = "data:image/png;base64,";

        /// <summary>
        /// Oyunun kaynak işleyicisi adresleri System.Uri'den geçirir ve Uri 65.519 karakterden uzununu reddeder.
        /// </summary>
        private const int MaxDataUriLength = 65000;

        /// <summary>Levhayı en-boy oranını koruyarak verilen sınırların içine sığdırır.</summary>
        public static SignBitmap Render(SignConfig config, int maxWidth, int maxHeight)
        {
            var scene = SignLayout.Build(config);
            return scene.Rasterize(Math.Min(maxWidth / scene.Width, maxHeight / scene.Height));
        }

        /// <summary>3D plakaların dokuları: önce her levha, ardından varsa kendi kavşak plakası.</summary>
        public static List<SignBitmap> RenderPlates(SignConfig config)
        {
            return SignLayout.BuildFace(config).Plates.Select(p => p.Rasterize()).ToList();
        }

        public static byte[] RenderPng(SignConfig config, int maxWidth, int maxHeight)
        {
            return PngEncoder.Encode(Render(config, maxWidth, maxHeight));
        }

        /// <summary>Arayüzde doğrudan kullanılabilen PNG adresi; sınırı aşarsa çözünürlük kademeli düşürülür.</summary>
        public static string RenderDataUri(SignConfig config, int maxWidth, int maxHeight)
        {
            var scene = SignLayout.Build(config);
            var scale = Math.Min(maxWidth / scene.Width, maxHeight / scene.Height);
            while (true)
            {
                var uri = DataUriPrefix + Convert.ToBase64String(PngEncoder.Encode(scene.Rasterize(scale)));
                if (uri.Length <= MaxDataUriLength)
                    return uri;
                scale *= 0.8;
            }
        }
    }
}
