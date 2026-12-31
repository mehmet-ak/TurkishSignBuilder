using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Suggestion
{
    /// <summary>Hedefin levhadaki önceliği; küçük olan önce yazılır.</summary>
    internal enum TargetRank
    {
        OutsideConnection,

        /// <summary>Otoyoldan inilen ilçe.</summary>
        LandingDistrict,
        District,

        /// <summary>Otoyoldan inilen ilk adlı cadde.</summary>
        LandingRoad,
        CustomRoad,
        GameRoad,
    }

    /// <summary>Levhaya yazılabilecek tek hedef. Dolaylı (detour), adsız ve yapı hedeflerinden oluşturulmaz.</summary>
    internal sealed class SignTarget
    {
        private static readonly float[] s_Quality = { 1, 0.9f, 0.85f, 0.75f, 0.6f, 0.35f };

        public TargetRank Rank { get; }

        /// <summary>Oyundaki ad; aynı hedefi başka kollarda tanımak içindir.</summary>
        public string Name { get; }

        /// <summary>Levha yazısı. Ad yalnızca bir yol koduysa boştur; hedef levhada rozet olarak görünür.</summary>
        public string Text { get; }
        public IReadOnlyList<string> Codes { get; }
        public float Distance { get; }

        /// <summary>Yolun kendisi otoyol veya şehirden otoyolla çıkılıyor.</summary>
        public bool IsHighway { get; }

        /// <summary>Kola girdikten sonraki ilk ayrımda hedefe giden taraf.</summary>
        public SplitSide NextSplit { get; }

        /// <summary>Güven puanındaki değeri, 0-1.</summary>
        public float Quality => s_Quality[(int)Rank];

        /// <summary>Tek başına bir levhayı haklı çıkarır. Yalnızca adı bilinen bir sokak çıkarmaz.</summary>
        public bool IsMeaningful => Rank <= TargetRank.LandingRoad;

        private SignTarget(TargetRank rank, RoadDestination source)
        {
            var codes = rank == TargetRank.LandingDistrict || rank == TargetRank.District ? default : RoadCodes.Parse(source.Name);
            Rank = rank;
            Name = source.Name;
            Codes = codes.Codes ?? new string[0];
            Text = codes.Text ?? RoadCodes.ToSignText(source.Name);
            Distance = source.Distance;
            IsHighway = source.IsHighway;
            NextSplit = source.NextSplit;
        }

        /// <summary>Kolun kendi yolu. Rapordaki hedeflerde bulunmasa da (sürücü o yolda veya liste dolu) yön olarak yazılabilir.</summary>
        public static SignTarget CreateRoad(RoadExit exit)
        {
            var name = exit.RoadName ?? exit.Step.Edge.StructureName;
            return Create(new RoadDestination(DestinationKind.NamedRoad, name, exit.Distance, exit.Step.Edge.Id, isHighway: exit.IsHighway, isCustomName: exit.Step.Edge.IsCustomName));
        }

        /// <summary>Levhaya yazılamayacak hedefte null.</summary>
        public static SignTarget Create(RoadDestination source)
        {
            if (!source.IsShortest || string.IsNullOrWhiteSpace(source.Name) || !(GetRank(source) is TargetRank rank))
                return null;
            var target = new SignTarget(rank, source);
            return target.Text.Length > 0 || target.Codes.Count > 0 ? target : null;
        }

        private static TargetRank? GetRank(RoadDestination source)
        {
            switch (source.Kind)
            {
                case DestinationKind.OutsideConnection:
                    return TargetRank.OutsideConnection;
                case DestinationKind.District:
                    return source.IsLanding ? TargetRank.LandingDistrict : TargetRank.District;
                case DestinationKind.NamedRoad:
                    return source.IsLanding ? TargetRank.LandingRoad : source.IsCustomName ? TargetRank.CustomRoad : TargetRank.GameRoad;
                default:
                    return null;
            }
        }

        public static IEnumerable<SignTarget> Order(IEnumerable<SignTarget> targets)
        {
            return targets.OrderBy(t => t.Rank).ThenBy(t => t.Distance).ThenBy(t => t.Name, StringComparer.Ordinal);
        }

        public static IEnumerable<SignTarget> CreateAll(IEnumerable<RoadDestination> destinations) => destinations.Select(Create).Where(t => t != null);

        /// <summary>
        /// Önceliğe göre en çok verilen sayıda hedef. Bir kol pek çok şehir dışı bağlantıya gidebilir; hemen inilen ilçe onların
        /// arasında kaybolmasın diye bir satır ilçeye ayrılır. Oyunun ürettiği sokak adı yalnızca boş levhayı doldurur.
        /// </summary>
        public static List<SignTarget> Select(IEnumerable<SignTarget> targets, int max)
        {
            const int enoughWithoutGameRoads = 2;

            var ordered = Order(targets).ToList();
            var maxOutside = max > 1 && ordered.Any(t => t.Rank == TargetRank.LandingDistrict || t.Rank == TargetRank.District) ? max - 1 : max;
            var result = new List<SignTarget>();
            foreach (var target in ordered)
            {
                // Yalnızca rozetten oluşan hedef satır kaplamaz.
                var rows = result.Count(r => r.Text.Length > 0);
                if (rows >= max || (target.Rank == TargetRank.GameRoad && rows >= enoughWithoutGameRoads))
                    break;
                if (target.Rank == TargetRank.OutsideConnection && rows >= maxOutside)
                    continue;
                if (target.Text.Length == 0 || !result.Any(r => string.Equals(r.Text, target.Text, StringComparison.OrdinalIgnoreCase)))
                    result.Add(target);
            }

            return result;
        }
    }
}
