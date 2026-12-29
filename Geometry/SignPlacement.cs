using System;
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

        /// <summary>Taşıyıcıyı yere oturtur: pabuçlar ayakların altındaki en alçak zemine kadar uzar, şevde havada kalmaz.</summary>
        /// <param name="groundHeight">Dünya noktasındaki arazi yüksekliği; arazi okunamıyorsa null.</param>
        public static SignPlacement Create(SignSite site, SignConfig config, SignFace face, Func<Vec3, float> groundHeight)
        {
            var heading = site.Flipped ? site.Heading + 180 : site.Heading;
            var result = new SignPlacement(site, site.CreateStructure(config, face), site.Position, heading);
            if (groundHeight == null)
                return result;

            float lowest = float.MaxValue, highest = float.MinValue;
            foreach (var post in result.Structure.Posts)
            {
                var height = groundHeight(result.Position + result.Right * post);
                lowest = Math.Min(lowest, height);
                highest = Math.Max(highest, height);
            }

            // Yol kenarı levhası yarma şevine gömülmesin; yol üstü levhalarda gabari yol yüzeyinden ölçülür.
            var position = result.Position;
            if (config.Carrier == CarrierType.TwinPost || config.Carrier == CarrierType.SinglePost)
                position = new Vec3(position.X, Math.Max(position.Y, highest), position.Z);
            return new SignPlacement(site, result.Structure.WithGroundDrop(position.Y - lowest), position, heading);
        }

        public override string ToString()
        {
            return FormattableString.Invariant($"{Structure}, position=({Position.X:0.0}, {Position.Y:0.0}, {Position.Z:0.0}), heading={Heading:0}°");
        }
    }
}
