using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Suggestion
{
    /// <summary>Yönleri levha bölmelerine çevirir: iç kutular, rozetler ve şerit payları.</summary>
    internal static class SignPanels
    {
        /// <summary>Bir bloğun rozetleri; fazlası dar levhada okunmaz.</summary>
        private const int MaxCodes = 2;

        /// <param name="lanes">Gidiş yönündeki şerit sayısı.</param>
        public static List<SignPanelConfig> Create(List<SignArm> arms, RoadTheme ground, int lanes)
        {
            var spans = ShareLanes(arms, lanes);
            return arms.Select((arm, i) => new SignPanelConfig { LaneSpan = spans[i], Theme = ground, ArrowType = arm.Arrow, Blocks = CreateBlocks(arm, ground) }).ToList();
        }

        /// <summary>
        /// Hedefler doğrudan zemine, başka yol sınıfına götürenler o sınıfın kutusuna yazılır: beyaz levhada otoyola giden kol
        /// yeşil, şehir dışına giden cadde mavi kutudur.
        /// </summary>
        public static List<SignContentBlock> CreateBlocks(SignArm arm, RoadTheme ground)
        {
            var road = GetTheme(arm.RoadCodes) ?? (arm.IsHighway ? RoadTheme.HighwayGreen : (RoadTheme?)null);
            var blocks = new List<SignContentBlock> { new SignContentBlock() };
            AddCodes(GetBlock(road), arm.RoadCodes);
            foreach (var target in arm.Targets)
            {
                var isOutside = target.Rank == TargetRank.OutsideConnection;
                var block = GetBlock(GetTheme(target.Codes) ?? road ?? (isOutside && ground == RoadTheme.UrbanWhite ? RoadTheme.StateRoadBlue : (RoadTheme?)null));
                AddCodes(block, target.Codes);
                if (target.Text.Length > 0)
                    block.Destinations.Add(Shorten(target.Text, SignConfig.MaxDestinationLength));
            }

            return blocks.Where(b => b.RoadCode.Length > 0 || b.Destinations.Count > 0).Take(SignPanelConfig.MaxBlocks).ToList();

            SignContentBlock GetBlock(RoadTheme? theme)
            {
                theme = theme == ground ? null : theme;
                var block = blocks.FirstOrDefault(b => b.BoxTheme == theme);
                if (block == null)
                    blocks.Add(block = new SignContentBlock { BoxTheme = theme });
                return block;
            }

            void AddCodes(SignContentBlock block, IReadOnlyList<string> values)
            {
                var codes = block.RoadCode.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Concat(values);
                block.RoadCode = string.Join(" ", codes.Distinct().Take(MaxCodes));
            }
        }

        /// <summary>Yolun kodundan sınıfı. E yolu otoyol da devlet yolu da olabilir; tek başına sınıf belirtmez.</summary>
        public static RoadTheme? GetTheme(IReadOnlyList<string> codes)
        {
            foreach (var code in codes)
            {
                if (code[0] == 'O')
                    return RoadTheme.HighwayGreen;
                if (code[0] == 'D')
                    return RoadTheme.StateRoadBlue;
            }

            return null;
        }

        public static string Shorten(string text, int maxLength) => text.Length <= maxLength ? text : text.Substring(0, maxLength).TrimEnd();

        /// <summary>
        /// Bölmelerin toplamı yolun şerit sayısıdır; her levha kendi şeritlerinin üstüne gelir. Kolların şeritleri buna uymazsa
        /// fazlası en geniş koldan alınır, eksiği düz devam eden kola eklenir. Şerit bölmelere yetmiyorsa hepsi birer şerittir.
        /// </summary>
        private static int[] ShareLanes(List<SignArm> arms, int lanes)
        {
            var total = Math.Min(Math.Max(lanes, arms.Count), SignConfig.MaxLaneCount);
            // Tek yön oku levhanın tamamınındır; şerit payı levhayı boş yere genişletir.
            if (arms.Count == 1)
                return new[] { arms[0].IsThrough ? total : 1 };

            var spans = arms.Select(a => Math.Min(a.Lanes, SignConfig.MaxLaneCount)).ToArray();
            var through = Math.Max(arms.FindIndex(a => a.IsThrough), 0);
            while (spans.Sum() > total)
                spans[Array.IndexOf(spans, spans.Max())]--;
            spans[through] += total - spans.Sum();
            return spans;
        }
    }
}
