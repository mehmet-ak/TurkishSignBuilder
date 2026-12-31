using System;
using System.Globalization;
using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Suggestion
{
    /// <summary>Ölçülen metrelerin levhaya yuvarlanmış hali.</summary>
    internal static class SignDistances
    {
        /// <summary>Yapı uzunluğu: 500 metreye kadar 10, sonrasında 50 metre hassasiyet; birimi şablon ekler.</summary>
        public static string ToStructureLength(float metres) => ToText(Math.Max(Round(metres, metres < 500 ? 10 : 50), 10));

        /// <summary>Çıkışa kalan mesafe: "300 m", "500 m".</summary>
        public static string ToAdvance(float metres) => ToText(Round(metres, 100)) + " m";

        /// <summary>Mesafe levhasının satırı: "Ankara 4"; bir kilometrenin altında "Ankara | 800 m".</summary>
        public static string ToRow(string name, float metres)
        {
            var hundreds = Round(metres, 100);
            var distance = hundreds < 1000 ? " | " + ToText(hundreds) + " m" : " " + ToText(Round(metres, 1000) / 1000);
            // Uzun adı burada kısaltmak gerekir; satır sonradan kesilseydi mesafesi giderdi.
            return SignPanels.Shorten(name, SignConfig.MaxDestinationLength - distance.Length) + distance;
        }

        private static int Round(float metres, int step) => (int)Math.Round(metres / step, MidpointRounding.AwayFromZero) * step;

        private static string ToText(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
