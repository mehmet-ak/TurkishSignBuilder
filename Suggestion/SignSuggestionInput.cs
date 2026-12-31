using System;
using System.Collections.Generic;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Suggestion
{
    /// <summary>Önerinin yapılacağı noktanın yakınında, aynı yolda duran mevcut tabela.</summary>
    internal readonly struct NearbySignSnapshot
    {
        /// <summary>Yol boyunca metre; ileridekiler artı, geride kalanlar eksi.</summary>
        public readonly float Distance;

        /// <summary>Levha, önerinin yapıldığı gidiş yönündeki sürücüye bakıyor.</summary>
        public readonly bool FacesSameTraffic;
        public readonly SignTemplate Template;

        public NearbySignSnapshot(float distance, bool facesSameTraffic, SignTemplate template)
        {
            Distance = distance;
            FacesSameTraffic = facesSameTraffic;
            Template = template;
        }
    }

    internal sealed class SignSuggestionInput
    {
        public RoadAheadReport Report { get; }

        /// <summary>Tabelanın duracağı yerin, gidiş yönünden bakan kesiti.</summary>
        public RoadProfile RoadProfile { get; }
        public IReadOnlyList<NearbySignSnapshot> NearbySigns { get; }

        /// <summary>Adı olmayan yapıya yazılan genel ad Türkçedir ("Tünel"); değilse İngilizce.</summary>
        public bool PreferTurkish { get; }

        /// <summary>Adında kod bulunmayan otoyolların rengi: HighwayGreen veya StateRoadBlue. Oyunda ikisi ayrı yol sınıfı değildir.</summary>
        public RoadTheme HighwayTheme { get; }

        /// <summary>Soldan akan trafikte yol kenarı soldadır.</summary>
        public bool RoadsideOnLeft { get; }

        /// <summary>Levhanın duracağı kenarda ses bariyeri var.</summary>
        public bool HasBarrier => RoadsideOnLeft ? RoadProfile.Sides.LeftBarrier : RoadProfile.Sides.RightBarrier;

        public SignSuggestionInput(RoadAheadReport report, RoadProfile roadProfile, IReadOnlyList<NearbySignSnapshot> nearbySigns = null, bool preferTurkish = true,
            RoadTheme highwayTheme = RoadTheme.HighwayGreen, bool roadsideOnLeft = false)
        {
            if (highwayTheme != RoadTheme.HighwayGreen && highwayTheme != RoadTheme.StateRoadBlue)
                throw new ArgumentOutOfRangeException(nameof(highwayTheme));
            HighwayTheme = highwayTheme;
            RoadsideOnLeft = roadsideOnLeft;
            Report = report ?? throw new ArgumentNullException(nameof(report));
            RoadProfile = roadProfile ?? throw new ArgumentNullException(nameof(roadProfile));
            NearbySigns = nearbySigns ?? new NearbySignSnapshot[0];
            PreferTurkish = preferTurkish;
        }

        /// <summary>Aynı nokta, otoyollar için başka renkle; yol yeniden okunmaz.</summary>
        public SignSuggestionInput WithHighwayTheme(RoadTheme theme) => new SignSuggestionInput(Report, RoadProfile, NearbySigns, PreferTurkish, theme, RoadsideOnLeft);
    }
}
