using System.Linq;

namespace TurkishSignBuilder.Topology
{
    /// <summary>
    /// Oyun tünellere ad vermez; tünel, içinden geçen yolun adını taşır. Bu ad ancak gerçekten tünelin adıysa levhaya
    /// yazılır, yoksa "E5 (İST)" bir tünel adı sanılırdı.
    /// </summary>
    internal static class TunnelName
    {
        private static readonly string[] s_Words = { "tünel", "tüneli", "tunnel" };

        /// <param name="segmentName">Oyuncunun yalnızca bu parçaya verdiği ad; yoksa null.</param>
        /// <param name="roadName">Oyuncunun yola verdiği ad; oyun ürettiyse null.</param>
        /// <param name="isTunnelOnly">O adı taşıyan yolun bütün parçaları tünel.</param>
        /// <returns>Tünelin kendi adı; yoksa null.</returns>
        public static string Find(string segmentName, string roadName, bool isTunnelOnly)
        {
            if (!string.IsNullOrWhiteSpace(segmentName))
                return segmentName.Trim();
            if (string.IsNullOrWhiteSpace(roadName))
                return null;
            var name = roadName.Trim();
            // "Bolu Tüneli" yaklaşan yolu da kapsasa tünelin adıdır, "Tünel Caddesi" değildir.
            var last = name.Substring(name.LastIndexOf(' ') + 1).Replace('İ', 'i').ToLowerInvariant();
            return isTunnelOnly || s_Words.Contains(last) ? name : null;
        }
    }
}
