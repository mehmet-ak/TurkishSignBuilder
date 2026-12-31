using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Suggestion
{
    /// <summary>Karar noktasında levhanın bir bölmesine karşılık gelen yön: aynı oku alan bir veya daha çok kol.</summary>
    internal sealed class SignArm
    {
        private readonly List<RoadExit> m_Exits;

        /// <summary>Tabelanın durduğu yolun adı.</summary>
        private readonly string m_RoadName;

        public ArrowType Arrow { get; }

        /// <summary>Şeritler değiştirilmeden sürülünce devam edilen yön.</summary>
        public bool IsThrough => Arrow == ArrowType.DownLane || Arrow == ArrowType.Straight;
        public bool IsRamp => m_Exits.Any(e => e.Role == ExitRole.Ramp);
        public bool IsHighway => m_Exits.All(e => e.IsHighway);
        public bool IsTruncated => m_Exits.Any(e => e.IsTruncated);
        public int Lanes => m_Exits.Sum(e => Math.Max(e.Lanes, 1));

        /// <summary>Kola girilen yolun kendi kodları; sürücü zaten o yoldaysa da levhada durur.</summary>
        public IReadOnlyList<string> RoadCodes { get; }

        /// <summary>Levhaya yazılacaklar, öncelik sırasıyla.</summary>
        public List<SignTarget> Targets { get; private set; }
        public bool HasContent => Targets.Count > 0 || RoadCodes.Count > 0;

        /// <summary>Kolun güven puanındaki değeri: en iyi hedefi. Boş kolun değeri yoktur.</summary>
        public float Quality => Targets.Count > 0 ? Targets.Max(t => t.Quality) : RoadCodes.Count > 0 ? 0.6f : 0;

        private SignArm(ArrowType arrow, List<RoadExit> exits, string roadName)
        {
            Arrow = arrow;
            m_RoadName = roadName;
            m_Exits = exits;
            RoadCodes = exits.SelectMany(e => Suggestion.RoadCodes.Parse(e.RoadName).Codes).Distinct().ToList();

            // Oyunun ürettiği sokak adı yalnızca kolun kendi adıysa yön gösterir; ilerideki rastgele sokaklar göstermez.
            Targets = SignTarget.CreateAll(exits.SelectMany(e => e.Destinations))
                .Where(t => t.Rank != TargetRank.GameRoad || exits.Any(e => e.RoadName == t.Name)).ToList();
        }

        /// <summary>Raporun yasal kolları, soldan sağa. Yola devam edilmeyen U dönüşü levhaya girmez.</summary>
        public static List<SignArm> CreateAll(RoadAheadReport report)
        {
            var exits = report.Exits.Where(e => e.Direction != TurnDirection.UTurn).Reverse().ToList();
            var isHighwayDiverge = report.Decision == DecisionKind.Diverge && report.Road.Has(RoadEdgeFlags.Highway);
            var main = exits.FindIndex(e => e.Role == ExitRole.Mainline);
            var arms = exits.Select((e, i) => (Exit: e, Arrow: isHighwayDiverge ? GetDivergeArrow(i, main, exits.Count) : GetTurnArrow(e.Direction)))
                .GroupBy(e => e.Arrow).Select(g => new SignArm(g.Key, g.Select(e => e.Exit).ToList(), report.Road.Edge.RoadName)).ToList();
            RemoveRepeats(arms);
            arms.ForEach(a => a.NameEmpty());
            return arms;
        }

        /// <summary>
        /// Yazacak hedefi kalmayan kol yolunun adıyla durur. Levhadan düşseydi sürücü, yasal bir dönüşün hiç olmadığını sanırdı.
        /// </summary>
        private void NameEmpty()
        {
            if (!HasContent)
                Targets = m_Exits.Select(SignTarget.CreateRoad).Where(t => t != null).GroupBy(t => t.Name).Select(g => g.First()).ToList();
        }

        /// <summary>
        /// Otoyol ayrımında ok, kolun ana hatta göre tarafıdır: ana hat kıvrılırken düz giden rampa da ↗ alır. Ana hat yoksa
        /// (Y ayrımı) dıştaki kollar yanlara bakar.
        /// </summary>
        private static ArrowType GetDivergeArrow(int index, int main, int count)
        {
            if (main >= 0 ? index == main : index > 0 && index < count - 1)
                return ArrowType.DownLane;
            return main >= 0 ? (index < main ? ArrowType.ExitLeft : ArrowType.ExitRight) : (index == 0 ? ArrowType.ExitLeft : ArrowType.ExitRight);
        }

        private static ArrowType GetTurnArrow(TurnDirection direction)
        {
            switch (direction)
            {
                case TurnDirection.Right: return ArrowType.RightTurn;
                case TurnDirection.SlightRight: return ArrowType.ExitRight;
                case TurnDirection.SlightLeft: return ArrowType.ExitLeft;
                case TurnDirection.Left: return ArrowType.LeftTurn;
                default: return ArrowType.Straight;
            }
        }

        /// <summary>Birden çok kolda bulunan ad yalnızca en önemli, en yakın, eşitse en az dönülen kolda kalır.</summary>
        private static void RemoveRepeats(List<SignArm> arms)
        {
            var best = arms.SelectMany(a => a.Targets.Select(t => (Arm: a, Target: t))).GroupBy(t => t.Target.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderBy(t => t.Target.Rank).ThenBy(t => t.Target.Distance).ThenBy(t => t.Arm.Turn).First().Target, StringComparer.OrdinalIgnoreCase);
            foreach (var arm in arms)
                arm.Targets = arm.Targets.Where(t => best[t.Name] == t).ToList();
        }

        /// <summary>Hedef, sürücünün üzerinde bulunduğu yolun kendisi; sınıfı da levhanın zeminidir.</summary>
        public bool IsOwnRoad(SignTarget target) => target.Name == m_RoadName;

        private float Turn => m_Exits.Min(e => Math.Abs(e.Angle));

        /// <summary>
        /// Levhadaki yazının, kolun bir sonraki ayrımındaki tarafı. Ayrıma varmadan ulaşılan yer yolun devamındadır. Aynı oku
        /// paylaşan kolların ayrımları ayrı yerlerdedir; tarafları karşılaştırılmaz.
        /// </summary>
        public SplitSide GetSide(string text)
        {
            var side = m_Exits.Count > 1 ? SplitSide.None : Targets.FirstOrDefault(t => SignPanels.ToRow(t) == text)?.NextSplit ?? SplitSide.None;
            return side == SplitSide.None ? SplitSide.Straight : side;
        }

        public void KeepBestTargets(int max) => Targets = SignTarget.Select(Targets, max);

        /// <summary>Yanında başka satır da bulunan en uzun yazı; kolun tek satırı için null.</summary>
        public SignTarget LongestSpare
        {
            get
            {
                var rows = Targets.Where(t => t.Text.Length > 0).ToList();
                return rows.Count < 2 ? null : rows.OrderByDescending(t => t.Text.Length).ThenByDescending(t => t.Rank).First();
            }
        }

        public void Remove(SignTarget target) => Targets.Remove(target);

        public override string ToString() => $"{Arrow}: {string.Join(", ", RoadCodes.Select(c => $"[{c}]").Concat(Targets.Select(t => t.Name)))}";
    }
}
