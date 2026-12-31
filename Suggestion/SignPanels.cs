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
        public static List<SignPanelConfig> Create(List<SignArm> arms, SignColours colours, int lanes)
        {
            var spans = ShareLanes(arms, lanes);
            return arms.Select((arm, i) => new SignPanelConfig { LaneSpan = spans[i], Theme = colours.Ground, ArrowType = arm.Arrow, Blocks = CreateBlocks(arm, colours) }).ToList();
        }

        /// <summary>Zeminle aynı sınıftaki hedefler doğrudan zemine, ötekiler kendi sınıflarının kutusuna yazılır.</summary>
        public static List<SignContentBlock> CreateBlocks(SignArm arm, SignColours colours)
        {
            var blocks = new List<SignContentBlock> { new SignContentBlock() };
            AddCodes(GetBlock(GetTheme(arm.RoadCodes) ?? (arm.IsHighway ? colours.Highway : colours.Ground)), arm.RoadCodes);
            foreach (var target in arm.Targets)
            {
                var block = GetBlock(GetTheme(target, arm, colours));
                AddCodes(block, target.Codes);
                if (target.Text.Length > 0)
                    block.Destinations.Add(ToRow(target));
            }

            return blocks.Where(b => b.RoadCode.Length > 0 || b.Destinations.Count > 0).Take(SignPanelConfig.MaxBlocks).ToList();

            SignContentBlock GetBlock(RoadTheme theme)
            {
                var box = theme == colours.Ground ? null : (RoadTheme?)theme;
                var block = blocks.FirstOrDefault(b => b.BoxTheme == box);
                if (block == null)
                    blocks.Add(block = new SignContentBlock { BoxTheme = box });
                return block;
            }

            void AddCodes(SignContentBlock block, IReadOnlyList<string> values)
            {
                var codes = block.RoadCode.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Concat(values);
                block.RoadCode = string.Join(" ", codes.Distinct().Take(MaxCodes));
            }
        }

        /// <summary>
        /// Hedefin sınıfı. Otoyola giren kolun bütün hedefleri otoyoldur; otoyoldayken şehirden otoyolla çıkılanlar ve yalnızca
        /// yanından geçilen ilçeler zeminde kalır, inilen ilçe ve caddeler şehir içidir.
        /// </summary>
        private static RoadTheme GetTheme(SignTarget target, SignArm arm, SignColours colours)
        {
            if (GetTheme(target.Codes) is RoadTheme coded)
                return coded;
            // Kolun kendi kodu, o yolla gidilen otoyol hedeflerinin de sınıfıdır: mavi levhada O-4 ve ulaştığı şehir aynı yeşil kutudadır.
            var highway = GetTheme(arm.RoadCodes) ?? colours.Highway;
            if (arm.IsHighway && !colours.IsOnHighway)
                return highway;
            switch (target.Rank)
            {
                case TargetRank.OutsideConnection:
                    return colours.IsOnHighway && target.IsHighway ? highway : RoadTheme.StateRoadBlue;
                case TargetRank.District:
                    return colours.IsOnHighway && arm.IsHighway ? highway : RoadTheme.UrbanWhite;
                case TargetRank.LandingDistrict:
                    return RoadTheme.UrbanWhite;
                default:
                    return arm.IsOwnRoad(target) ? colours.Ground : target.IsHighway ? highway : RoadTheme.UrbanWhite;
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

        /// <summary>Hedefin levhadaki satırı.</summary>
        public static string ToRow(SignTarget target) => Shorten(target.Text, SignConfig.MaxDestinationLength);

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
