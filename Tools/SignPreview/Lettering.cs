using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Rendering;

namespace TurkishSignBuilder.Tools
{
    /// <summary>
    /// Otoyol yazısı kalın ve geniş aralıklı, devlet yolununki kalın ve dar aralıklıdır; başka zemindeki kutularında da.
    /// Yazı "IIIIIIII"dir: gövdelerin genişliği kalınlığı, aralarındaki adım harf aralığını verir.
    /// </summary>
    internal static partial class Program
    {
        private const int Stems = 8;

        private static int CheckLettering(Assembly assembly)
        {
            const RoadTheme green = RoadTheme.HighwayGreen, blue = RoadTheme.StateRoadBlue, white = RoadTheme.UrbanWhite, brown = RoadTheme.TouristBrown;
            const double wide = 0.27, narrow = 0.16, street = 0.06;
            var configType = assembly.GetType(typeof(SignConfig).FullName, true);
            var renderer = assembly.GetType(typeof(SignRenderer).FullName, true).GetMethod(nameof(SignRenderer.RenderPlates));
            var failures = 0;
            var measured = new Dictionary<string, (double Stem, double Step)>();

            // Beklenen harf aralığı ve kalınlık burada sabit yazılıdır; çizim motorunun kendi değerlerinden okunmaz.
            foreach (var (name, ground, box, font, tracking) in new[]
            {
                ("green sign", green, (RoadTheme?)null, SignFont.Bold, wide), ("blue sign", blue, null, SignFont.Bold, narrow),
                ("white sign", white, null, SignFont.SemiBold, street), ("brown sign", brown, null, SignFont.Bold, wide),
                ("green box on blue", blue, green, SignFont.Bold, wide), ("green box on white", white, green, SignFont.Bold, wide), ("green box on brown", brown, green, SignFont.Bold, wide),
                ("blue box on green", green, blue, SignFont.Bold, narrow), ("blue box on white", white, blue, SignFont.Bold, street),
            })
            {
                var block = new SignContentBlock { BoxTheme = box, Destinations = { new string('I', Stems) } };
                var config = new SignConfig { Template = SignTemplate.LaneOverhead };
                config.SetPanels(new[] { new SignPanelConfig { LaneSpan = 2, Theme = ground, Blocks = { block } } });

                var plate = ((IList)renderer.Invoke(null, new[] { ConvertTo(configType, config) }))[0];
                object Read(string property) => plate.GetType().GetProperty(property).GetValue(plate);
                var scale = (int)Read("Width") / SignLayout.BuildFace(config).Width;
                var letters = KgmStandard.GetTheme(box ?? ground);
                var (stem, step) = FindStems((byte[])Read("Rgba"), (int)Read("Width"), (int)Read("Height"), letters.Ground, letters.Foreground, (int)(scale / 2));
                stem /= scale;
                step /= scale;
                measured[name] = (stem, step);

                var glyph = SignResources.GetFont(font).GetGlyph('I');
                double expectedStem = glyph.Bounds.Width, expectedStep = glyph.Advance + tracking;
                var passed = Math.Abs(stem - expectedStem) < 0.012 && Math.Abs(step - expectedStep) < 0.008;
                failures += passed ? 0 : 1;
                Console.WriteLine(FormattableString.Invariant($"{(passed ? "  ok  " : " FAIL ")} {name}: stem {stem:0.000} H, step {step:0.000} H; expected {font}, tracking {tracking:0.00}: {expectedStem:0.000}, {expectedStep:0.000}"));
            }

            void Is(string title, bool passed)
            {
                failures += passed ? 0 : 1;
                Console.WriteLine((passed ? "  ok   " : " FAIL  ") + title);
            }

            Is("green and blue letters are equally bold, green ones are further apart", Math.Abs(measured["green sign"].Stem - measured["blue sign"].Stem) < 0.005 && measured["green sign"].Step > measured["blue sign"].Step + 0.1);

            // Ölçüm ile çizim aynı harfleri kullanmazsa uzun ad çerçeveye taşar. Bir şeritlik levhada kutulu ve kutusuz.
            foreach (var (ground, box) in new[] { (green, (RoadTheme?)null), (blue, null), (blue, green), (white, green), (green, blue) })
            {
                foreach (var arrow in new[] { ArrowType.DownLane, ArrowType.ExitRight })
                {
                    var config = new SignConfig { Template = SignTemplate.LaneOverhead };
                    config.SetPanels(new[] { new SignPanelConfig { Theme = ground, ArrowType = arrow, Blocks = { new SignContentBlock { BoxTheme = box, Destinations = { "Kahramanmaraş Çukurova", "Iğdır" } } } } });
                    var plate = ((IList)renderer.Invoke(null, new[] { ConvertTo(configType, config) }))[0];
                    int width = (int)plate.GetType().GetProperty("Width").GetValue(plate), height = (int)plate.GetType().GetProperty("Height").GetValue(plate);
                    var rgba = (byte[])plate.GetType().GetProperty("Rgba").GetValue(plate);
                    // Çerçevenin hemen içindeki iki dikey şerit yazıdan boş kalır.
                    var h = width / SignLayout.BuildFace(config).Width;
                    var inside = KgmStandard.OverheadFrame.Inner + 0.2;
                    var clean = new[] { inside * h, width - 1 - inside * h }.All(x => Enumerable.Range((int)(h * 0.8), (int)(height - h * 1.6)).All(y => Distance(rgba, width, (int)x, y, (int)(h * 0.8), (int)x) < 40));
                    Is($"a long name stays inside the frame: {box?.ToString() ?? "plain"} on {ground}, {arrow}", clean);
                }
            }

            Console.WriteLine(failures == 0 ? "ALL PASSED" : $"{failures} FAILED");
            return failures == 0 ? 0 : 1;
        }

        /// <summary>Aynı sütundaki iki pikselin renk farkı.</summary>
        private static int Distance(byte[] rgba, int width, int x, int y, int referenceY, int referenceX)
        {
            int a = (y * width + x) * 4, b = (referenceY * width + referenceX) * 4;
            return Math.Abs(rgba[a] - rgba[b]) + Math.Abs(rgba[a + 1] - rgba[b + 1]) + Math.Abs(rgba[a + 2] - rgba[b + 2]);
        }

        /// <summary>
        /// Eşit genişlikte ve eşit aralıklı <see cref="Stems"/> gövdenin bulunduğu satır. Kenar yumuşatması, pikselin örtülen
        /// payı olarak sayılır; ölçüm böylece pikselden incedir.
        /// </summary>
        /// <param name="half">Yarım harf boyu; ölçüm, gövdenin yarım örtülen üst kenarından değil ortasından yapılır.</param>
        private static (double Stem, double Step) FindStems(byte[] rgba, int width, int height, SignColor ground, SignColor foreground, int half)
        {
            for (var y = height / 10; y + half < height; y++)
            {
                if (Measure(y).Stem > 0)
                    return Measure(y + half);
            }

            return (0, 0);

            // Pikselin zeminden yazı rengine giden payı; ikisinin karışımı olmayan renk (çerçeve, levhanın geri kalanı) 0'dır.
            double Share(int x, int y)
            {
                var i = (y * width + x) * 4;
                double r = foreground.R - ground.R, g = foreground.G - ground.G, b = foreground.B - ground.B;
                double pr = rgba[i] - ground.R, pg = rgba[i + 1] - ground.G, pb = rgba[i + 2] - ground.B;
                var share = (pr * r + pg * g + pb * b) / (r * r + g * g + b * b);
                var error = Math.Abs(pr - share * r) + Math.Abs(pg - share * g) + Math.Abs(pb - share * b);
                return share < 0.02 || error > 12 ? 0 : Math.Min(share, 1);
            }

            (double Stem, double Step) Measure(int y)
            {
                var runs = new List<(double Center, double Size)>();
                for (var x = 0; x < width; x++)
                {
                    double sum = 0, moment = 0;
                    for (double share; x < width && (share = Share(x, y)) > 0; x++)
                    {
                        sum += share;
                        moment += share * (x + 0.5);
                    }

                    if (sum > 0)
                        runs.Add((moment / sum, sum));
                }

                for (var i = 0; i + Stems <= runs.Count; i++)
                {
                    var stems = runs.Skip(i).Take(Stems).ToList();
                    var step = (stems[Stems - 1].Center - stems[0].Center) / (Stems - 1);
                    var size = stems.Average(s => s.Size);
                    if (size < step && stems.All(s => Math.Abs(s.Size - size) < 0.6) && stems.Select((s, k) => Math.Abs(s.Center - stems[0].Center - k * step)).Max() < 0.6)
                        return (size, step);
                }

                return (0, 0);
            }
        }
    }
}
