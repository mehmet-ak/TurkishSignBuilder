using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Rendering;

namespace TurkishSignBuilder.Geometry
{
    /// <summary>
    /// Tabelanın konduğu yerin, yoldan bağımsız kopyası. Taşıyıcı veya levha sonradan değişince ölçüler buradan yeniden
    /// hesaplanır; yolun kendisi o sırada değişmiş ya da silinmiş olabilir.
    /// </summary>
    internal sealed class SignSite
    {
        /// <summary>Gidiş yönünden bakan yol kesiti; boş arazide null.</summary>
        public RoadProfile Road { get; }

        /// <summary>Soldan akan trafikte yol kenarı soldadır.</summary>
        public bool RoadsideOnLeft { get; }

        /// <summary>Levha karşı yöne çevrilmiştir; ayaklar yerinde kalır.</summary>
        public bool Flipped { get; }

        /// <summary>Yol ekseninde tabelanın hizasındaki nokta; boş arazide taşıyıcının ortası.</summary>
        public Vec3 Position { get; }

        /// <summary>Çevrilmemiş levhayı okuyan sürücünün gidiş yönü, Y ekseni etrafında derece.</summary>
        public float Heading { get; }

        private SignSite(RoadProfile road, bool roadsideOnLeft, bool flipped, Vec3 position, float heading)
        {
            Road = road;
            RoadsideOnLeft = roadsideOnLeft;
            Flipped = flipped;
            Position = position;
            Heading = heading;
        }

        public static SignSite OnRoad(RoadProfile road, bool roadsideOnLeft, bool flipped, Vec3 position, float heading)
        {
            return new SignSite(road, roadsideOnLeft, flipped, position, heading);
        }

        public static SignSite OnTerrain(Vec3 position, float heading) => new SignSite(null, false, false, position, heading);

        public SignStructure CreateStructure(SignConfig config, SignFace face)
        {
            if (Road == null)
                return SignStructure.Freestanding(config.Carrier, face, config.LaneCount);

            var structure = SignStructure.ForRoad(config.Carrier, face, Road, RoadsideOnLeft);
            return Flipped ? structure.Mirrored() : structure;
        }
    }
}
