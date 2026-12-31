using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace TurkishSignBuilder.Suggestion
{
    /// <summary>
    /// Bir adın içindeki gerçek yol kodları ve geriye kalan yazı: "E5 (İST)" → "E5" ve "İST". Kod yalnızca harfi ve rakamı
    /// bitişik veya "-" ya da "." ile ayrılmışsa koddur; "Highway 4" veya "Avenue D" için kod uydurulmaz.
    /// </summary>
    internal readonly struct RoadCodes
    {
        private const int MaxCodes = 2;

        // Sondaki "-12", "D.100-12" gibi kodların kesim numarasıdır; levhaya yazılmaz.
        private static readonly Regex s_Code = new Regex(@"(?<![\p{L}\p{N}])(?<class>[OED])[-.]?(?<number>[1-9]\d{0,2})(?:-\d{1,2})?(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex s_Punctuation = new Regex(@"[()\[\]|\s]+");
        private static readonly char[] s_Edges = { ' ', '-', '/', ',', '.', ';', '+' };

        /// <summary>Rozeti olan yolda tek başına kalınca hiçbir şey söylemeyen sözcükler.</summary>
        private static readonly HashSet<string> s_Generic = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Otoyol", "Otoyolu", "Otoban", "Otobanı", "Karayolu", "Yolu", "Yol", "Highway", "Motorway", "Freeway", "Road", "Route",
        };

        /// <summary>KGM yazımıyla: "O-4", "E80", "D.100".</summary>
        public IReadOnlyList<string> Codes { get; }

        /// <summary>Kodlar çıkınca kalan yazı; kalmadıysa boş.</summary>
        public string Text { get; }

        private RoadCodes(IReadOnlyList<string> codes, string text)
        {
            Codes = codes;
            Text = text;
        }

        public static RoadCodes Parse(string name)
        {
            name = name ?? string.Empty;
            var codes = s_Code.Matches(name).Cast<Match>().Select(Format).Distinct().Take(MaxCodes).ToList();
            if (codes.Count == 0)
                return new RoadCodes(codes, ToSignText(name));

            var text = s_Punctuation.Replace(s_Code.Replace(name, " "), " ").Trim(s_Edges);
            return new RoadCodes(codes, s_Generic.Contains(text) ? string.Empty : text);
        }

        /// <summary>Levhada "|" sütun ayırır; oyuncunun verdiği adda düz yazı sayılmaz.</summary>
        public static string ToSignText(string name) => Regex.Replace(name.Replace('|', ' '), @"\s+", " ").Trim();

        private static string Format(Match match)
        {
            var kind = char.ToUpperInvariant(match.Groups["class"].Value[0]);
            return kind + (kind == 'O' ? "-" : kind == 'D' ? "." : "") + match.Groups["number"].Value;
        }
    }
}
