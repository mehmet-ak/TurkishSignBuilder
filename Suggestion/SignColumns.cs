using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Suggestion
{
    /// <summary>
    /// Birden çok şeridin üstündeki levhada alt alta duran hedefleri yan yana sütunlara ("Woburn | Hedley") alır. Harfler
    /// küçülecekse levha alt alta kalır.
    /// </summary>
    internal static class SignColumns
    {
        /// <summary>Tarafları bilinmeyen adlar ancak bundan geniş levhada yan yana durur; ayrımın tarafları iki şeritte de yeter.</summary>
        private const int MinUnsidedLanes = 3;

        /// <summary>Metre; ölçüler kayda dört haneli yazılır, bundan küçük fark yuvarlamadır.</summary>
        private const float LetterTolerance = 0.0005f;

        /// <param name="arms">Bölmelerin kolları, aynı sırayla.</param>
        public static SignConfig Arrange(SignConfig config, IReadOnlyList<SignArm> arms, Func<SignConfig, float> getLetterHeight)
        {
            var letter = getLetterHeight(config);
            for (var p = 0; p < arms.Count; p++)
            {
                // Tek yön oku yazının yanındadır; o düzende sütun yoktur, "|" iki adı tek ad gibi birleştirirdi.
                if (!arms[p].IsThrough || config.Panels[p].LaneSpan < 2)
                    continue;

                for (var b = 0; b < config.Panels[p].Blocks.Count; b++)
                {
                    foreach (var rows in GetLayouts(config.Panels[p].Blocks[b].Destinations, config.Panels[p].LaneSpan, arms[p]))
                    {
                        var trial = config.Clone();
                        trial.EditBlock(p, b, block => block.Destinations = rows);
                        if (rows.Any(r => r.Length > SignConfig.MaxDestinationLength) || getLetterHeight(trial) < letter - LetterTolerance)
                            continue;
                        config = trial;
                        break;
                    }
                }
            }

            return config;
        }

        /// <summary>Denenecek dizilişler, tercih sırasıyla.</summary>
        private static IEnumerable<List<string>> GetLayouts(List<string> names, int lanes, SignArm arm)
        {
            if (names.Count < 2)
                yield break;

            // Kolun ilerideki ayrımı adları ayırıyorsa her ad kendi tarafının sütunundadır; başka diziliş yanlış şeridi gösterirdi.
            var sides = names.GroupBy(arm.GetSide).OrderBy(g => g.Key).Select(g => g.ToList()).ToList();
            if (sides.Count > 1)
            {
                yield return ToRows(sides);
                yield break;
            }

            // Şerit sayısı kadar sütun, her ad kendi şeridine aitmiş gibi okunurdu.
            for (var count = lanes < MinUnsidedLanes ? 0 : Math.Min(names.Count, lanes - 1); count > 1; count--)
                yield return ToRows(Enumerable.Range(0, count).Select(c => names.Where((_, i) => i % count == c).ToList()).ToList());
        }

        /// <summary>Sütunları levha düzeninin satırlarına çevirir: "A | B", ardından ilk sütunun artanı "C", ikincininki "| C".</summary>
        private static List<string> ToRows(List<List<string>> columns)
        {
            return Enumerable.Range(0, columns.Max(c => c.Count)).Select(row =>
                string.Join(" | ", columns.Select(c => row < c.Count ? c[row] : string.Empty)).TrimEnd(' ', '|').TrimStart()).ToList();
        }

        /// <summary>Satırlardaki adlar, soldan sağa ve yukarıdan aşağı.</summary>
        public static IEnumerable<string> Split(IEnumerable<string> rows) => rows.SelectMany(r => r.Split('|')).Select(n => n.Trim()).Where(n => n.Length > 0);
    }
}
