using System;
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

        /// <summary>Ayaklar yolun içinde durur (<see cref="RoadSurface.IsConfined"/>).</summary>
        public bool IsConfined => Road != null && Road.Surface.IsConfined;

        /// <summary>Tabliye altındaki arazinin en az bu kadar aşağıda olduğu yol, oyun öyle işaretlemese de yükseltilmiştir (metre).</summary>
        public const float ElevatedHeight = 1;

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

        /// <summary>
        /// Kendisi veya araziye göre yükseltilmiş olduğu anlaşılan kopyası. Zemindeki yolun altındaki arazi yolun kotuna
        /// getirilmiştir; kesitin tamamının altında boşluk varsa yol köprüdedir. Eski kayıtların köprüdeki tabelaları da
        /// düzenlenince böyle tanınır.
        /// </summary>
        public SignSite DetectElevation(Func<Vec3, float> groundHeight)
        {
            const float inset = 0.5f;

            if (Road == null || IsConfined || groundHeight == null)
                return this;

            var radians = Heading * Math.PI / 180;
            var right = new Vec3((float)Math.Cos(radians), 0, -(float)Math.Sin(radians));
            foreach (var x in new[] { Road.LeftEdge + inset, (Road.LeftEdge + Road.RightEdge) / 2, Road.RightEdge - inset })
            {
                if (Position.Y - groundHeight(Position + right * x) <= ElevatedHeight)
                    return this;
            }

            var surface = Road.Surface;
            var road = Road.WithSurface(new RoadSurface(true, surface.Left, surface.Right, surface.Lanes));
            return new SignSite(road, RoadsideOnLeft, Flipped, Position, Heading);
        }

        public SignStructure CreateStructure(SignConfig config, SignFace face)
        {
            if (Road == null)
                return SignStructure.Freestanding(config.Carrier, face, config.LaneCount);

            var structure = SignStructure.ForRoad(config.Carrier, face, Road, RoadsideOnLeft);
            return Flipped ? structure.Mirrored() : structure;
        }
    }
}
