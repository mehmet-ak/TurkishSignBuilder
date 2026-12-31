using System;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Tools
{
    /// <summary>GraphCheck ve SuggestCheck'in ortak şehri: art arda iki otoyol çıkışı.</summary>
    internal static class TwoExits
    {
        /// <summary>
        /// Oyun günlüğündeki yer (03:11:19): 4 şeritli otoyoldan sağa Jamesport çıkışı; 3 şeritle süren ana hattan, verilen mesafe
        /// sonra sağa Hedley, düz Woburn.
        /// </summary>
        /// <param name="exitSide">İkinci çıkışın tarafı: 1 sağ, -1 sol.</param>
        /// <param name="district">Ayrımdan önce, ana hattın içinden geçtiği ilçe.</param>
        /// <param name="mainAngle">İkinci ayrımda ana hattın sapması; rampa ondan 15° dışarıdadır.</param>
        public static TestCity Create(float toSplit, int exitSide = 1, float mainAngle = 0, int lanes = 4, string district = null)
        {
            var city = new TestCity();
            city.Node(1, 0, 0);
            city.Node(2, 0, 300);
            city.Node(3, 0, 300 + toSplit / 2);
            city.Node(4, 0, 300 + toSplit);
            city.Outside(5, 0, 3200, "Woburn");
            city.Outside(6, 900, 1500, "Jamesport");
            city.Outside(7, exitSide * 700, 3300, "Hedley");
            city.Highway(1, 1, 2, "Kent Highway", lanes);
            city.Highway(2, 2, 3, "Kent Highway", lanes - 1, length: toSplit / 2).Districts = new DistrictPair(district, district);
            city.Highway(3, 3, 4, "Kent Highway", lanes - 1, length: toSplit / 2);
            city.Highway(4, 4, 5, "Kent Highway", Math.Max(lanes - 2, 1), startAngle: mainAngle);
            city.Highway(5, 2, 6, null, 1, startAngle: 15);
            city.Highway(6, 4, 7, null, 1, startAngle: mainAngle + exitSide * 15);
            return city;
        }
    }
}
