using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Suggestion
{
    /// <summary>Levha zemininin nereden geldiği.</summary>
    internal enum ThemeChoice
    {
        /// <summary>Yol otoyol değil; rengi kendi sınıfıdır.</summary>
        None,

        /// <summary>Kodsuz otoyol: oyuncunun seçtiği renk.</summary>
        Setting,

        /// <summary>Otoyolun adındaki O- veya D- kodu; ayar onu değiştirmez.</summary>
        RoadCode,
    }

    /// <summary>Bir levhanın zemini ve kodsuz otoyolların o levhadaki sınıfı.</summary>
    internal readonly struct SignColours
    {
        // km/sa. Aradaki hızlarda yalnızca bölünmüş yol devlet yoludur. Oyunun değerleri yuvarlak değildir (59,99).
        private const float StateRoadSpeed = 69.5f, MaxStreetSpeed = 60.5f;

        public readonly RoadTheme Ground;

        /// <summary>Otoyoldayken zeminin kendisi; kodsuz çıkış ve bağlantılar kutuya girmez.</summary>
        public readonly RoadTheme Highway;
        public readonly ThemeChoice Choice;
        public bool IsOnHighway => Choice != ThemeChoice.None;

        private SignColours(RoadTheme ground, RoadTheme highway, ThemeChoice choice)
        {
            Ground = ground;
            Highway = highway;
            Choice = choice;
        }

        /// <summary>
        /// Zemin yalnızca tabelanın durduğu yolun kendi sınıfıdır. İleride nereye gidildiği hesaba katılmaz; yoksa aynı cadde
        /// bir kavşakta mavi, sonrakinde beyaz levha alırdı.
        /// </summary>
        public static SignColours Create(RoadStep road, RoadTheme highwayTheme)
        {
            var coded = SignPanels.GetTheme(RoadCodes.Parse(road.Edge.RoadName).Codes);
            if (road.Has(RoadEdgeFlags.Highway))
            {
                var ground = coded ?? highwayTheme;
                return new SignColours(ground, ground, coded.HasValue ? ThemeChoice.RoadCode : ThemeChoice.Setting);
            }

            var isFast = road.Edge.SpeedLimit >= StateRoadSpeed || (road.Has(RoadEdgeFlags.Divided) && road.Edge.SpeedLimit > MaxStreetSpeed);
            return new SignColours(isFast || coded == RoadTheme.StateRoadBlue ? RoadTheme.StateRoadBlue : RoadTheme.UrbanWhite, highwayTheme, ThemeChoice.None);
        }
    }
}
