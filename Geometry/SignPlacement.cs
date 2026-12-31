using System;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Rendering;

namespace TurkishSignBuilder.Geometry
{
    /// <summary>
    /// Tabelanın dünyadaki yeri ve hesaplanmış ölçüleri. Hiçbir yol varlığına bağlı değildir; yol sonradan değişse de
    /// tabela yerinde kalır.
    /// </summary>
    internal sealed class SignPlacement
    {
        public SignSite Site { get; }
        public SignStructure Structure { get; }

        /// <summary>Model uzayının başlangıç noktası.</summary>
        public Vec3 Position { get; }

        /// <summary>Levhayı okuyan sürücünün gidiş yönü, Y ekseni etrafında derece.</summary>
        public float Heading { get; }

        /// <summary>Model uzayının +X ve +Z eksenleri.</summary>
        public Vec3 Right { get; }
        public Vec3 Forward { get; }

        public SignPlacement(SignSite site, SignStructure structure, Vec3 position, float heading)
        {
            Site = site;
            Structure = structure;
            Position = position;
            Heading = heading;
            var radians = heading * Math.PI / 180;
            float sin = (float)Math.Sin(radians), cos = (float)Math.Cos(radians);
            Right = new Vec3(cos, 0, -sin);
            Forward = new Vec3(sin, 0, cos);
        }

        /// <summary>
        /// Taşıyıcıyı ince yerleşim ayarlarıyla birlikte yere oturtur. Uzayan kaide ayakların altındaki en alçak zemine kadar
        /// iner, şevde veya yükseltilince havada kalmaz; kısa kaide yalnızca bastığı yüzeye gömülür.
        /// </summary>
        /// <param name="groundHeight">Dünya noktasındaki arazi yüksekliği; arazi okunamıyorsa null.</param>
        public static SignPlacement Create(SignSite site, SignConfig config, SignFace face, Func<Vec3, float> groundHeight)
        {
            site = site.DetectElevation(groundHeight);
            var result = Align(site, config, site.CreateStructure(config, face));
            var position = result.Position;
            float lowest = position.Y, highest = position.Y;
            if (groundHeight != null && result.Structure.Posts.Count > 0)
            {
                var heights = result.Structure.Posts.Select(post => groundHeight(result.Position + result.Right * post)).ToList();
                lowest = heights.Min();
                highest = heights.Max();
            }

            // Yol kenarı levhası yarma şevine gömülmesin; yol üstü levhalarda gabari yol yüzeyinden ölçülür.
            var level = position.Y;
            if (!site.IsConfined && (config.Carrier == CarrierType.TwinPost || config.Carrier == CarrierType.SinglePost))
                level = Math.Max(level, highest);
            level += config.HeightOffset / 100f;

            var structure = result.Structure;
            if (structure.Posts.Count == 0)
                structure = structure.WithGroundDrop(0); // Köprü montajının kaidesi yoktur; yüksekliği mesh'ini değiştirmez.
            else if (config.FootingMode == FootingMode.ExtendToGround || config.FootingMode == FootingMode.Auto && !site.IsConfined)
                structure = structure.WithGroundDrop(level - lowest);
            else if (site.IsConfined)
                structure = structure.WithCompactFooting(config.HeightOffset / 100f - GetDeckLevel(site, config, structure), onDeck: true);
            else
                structure = structure.WithCompactFooting(level - lowest, onDeck: false);
            return new SignPlacement(site, structure, new Vec3(position.X, level, position.Z), result.Heading);
        }

        /// <summary>
        /// Eski bir sürümün kaydettiği yol üstü tabelası, bugünkü harflerin genişliğine uydurulmuş. Kayıttaki harf boyu o günkü
        /// levhanındır; aynen kullanılsaydı oklar şeritlerin üstünden kayardı. Ayaklar, kaide ve yer değişmez. Yol kenarı
        /// levhası şeritlere hizalı değildir, yazıldığı gibi kalır.
        /// </summary>
        public SignPlacement FitFace(SignConfig config, SignFace face)
        {
            if (Structure.Carrier == CarrierType.TwinPost || Structure.Carrier == CarrierType.SinglePost)
                return this;

            var current = Site.CreateStructure(config, face);
            // Ayaklar başka yerdeyse tabela başka bir yerleşim kuralıyla konmuştur; ona ancak düzenlenince dokunulur.
            if (!current.Posts.SequenceEqual(Structure.Posts) || (current.Scale == Structure.Scale && current.FaceCenter == Structure.FaceCenter))
                return this;
            return new SignPlacement(Site, Structure.WithFaceOf(current), Position, Heading);
        }

        /// <summary>Ayakların bastığı en alçak tabliye yüzeyinin yol eğrisine göre kotu.</summary>
        private static float GetDeckLevel(SignSite site, SignConfig config, SignStructure structure)
        {
            return structure.Posts.Min(post => site.Road.GetSurfaceAt((site.Flipped ? -post : post) + config.LateralOffset / 100f));
        }

        /// <summary>
        /// Yataydaki yer. Yanal kaydırma yola diktir ve levhanın çevrilmesinden etkilenmez; ince açı taşıyıcıyı kendi
        /// ortasında döndürür, böylece yol kenarındaki levha yol eksenine göre savrulmaz.
        /// </summary>
        private static SignPlacement Align(SignSite site, SignConfig config, SignStructure structure)
        {
            var along = new SignPlacement(site, structure, site.Position, site.Heading);
            var position = site.Position + along.Right * (config.LateralOffset / 100f);
            var straight = new SignPlacement(site, structure, position, site.Flipped ? site.Heading + 180 : site.Heading);
            if (config.AngleOffset == 0)
                return straight;

            var turned = new SignPlacement(site, structure, position, straight.Heading + config.AngleOffset);
            return new SignPlacement(site, structure, position + (straight.Right - turned.Right) * structure.Center, turned.Heading);
        }

        public override string ToString()
        {
            return FormattableString.Invariant($"{Structure}, position=({Position.X:0.0}, {Position.Y:0.0}, {Position.Z:0.0}), heading={Heading:0}°");
        }
    }
}
