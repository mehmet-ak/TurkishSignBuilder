using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Suggestion
{
    /// <summary>Sahnedeki bir tabelanın dünyadaki yeri.</summary>
    internal readonly struct SignPose
    {
        /// <summary>Tabelanın hizasında, yolunun eksenindeki nokta.</summary>
        public readonly Vec3 Position;

        /// <summary>Levhayı okuyan sürücünün gidiş yönü.</summary>
        public readonly Vec3 Forward;
        public readonly SignTemplate Template;

        public SignPose(Vec3 position, Vec3 forward, SignTemplate template)
        {
            Position = position;
            Forward = forward;
            Template = template;
        }
    }

    /// <summary>
    /// Sahnedeki tabelalardan yalnızca önerinin yapıldığı yolda ve aynı sürücüye bakanları seçer. Paralel yol, bölünmüş
    /// otoyolun karşı yönü, üstten geçen yol ve bir sonraki kavşağın ötesi öneriyi engellemez.
    /// </summary>
    internal static class NearbySigns
    {
        /// <summary>Yolun iki yönde de izlendiği uzaklık; en büyük tabela aralığından biraz fazladır.</summary>
        public const float Range = SignSuggester.HighwaySignSpacing + 20;

        /// <summary>Tabelanın yolu ile izlenen eksen arasında, yolun yarı genişliğine eklenen pay (metre).</summary>
        public const float LateralTolerance = 1;

        /// <summary>Üst üste geçen yollar arasındaki en küçük yükseklik farkından azdır.</summary>
        public const float HeightTolerance = 3;

        /// <summary>Yönler arasındaki açının kosinüsü; yaklaşık 45 derece.</summary>
        public const float MinAlignment = 0.7f;

        public static List<NearbySignSnapshot> Find(RoadTrack track, RoadProfile road, IEnumerable<SignPose> signs)
        {
            var maxLateral = Math.Max(-road.LeftEdge, road.RightEdge) + LateralTolerance;
            var result = new List<NearbySignSnapshot>();
            foreach (var sign in signs)
            {
                var location = track.Locate(sign.Position);
                if (location.Lateral <= maxLateral && Math.Abs(location.Height) <= HeightTolerance && Math.Abs(location.Distance) <= Range
                    && Vec3.Dot(TurnAngles.Flatten(sign.Forward), location.Direction) > MinAlignment)
                    result.Add(new NearbySignSnapshot(location.Distance, true, sign.Template));
            }

            return result.OrderBy(s => Math.Abs(s.Distance)).ToList();
        }
    }
}
