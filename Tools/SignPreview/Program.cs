using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Rendering;

namespace TurkishSignBuilder.Tools
{
    /// <summary>
    /// Kullanım: SignPreview [çıktı klasörü] [--mod TurkishSignBuilder.dll] [--size 832x360 | --plates | --aliases | --lettering]
    /// --mod verilirse çizimi bu exe'deki kopya değil, oyundaki gibi bayt dizisinden yüklenen derlenmiş mod yapar.
    /// --plates verilirse birleşik görsel yerine 3D modelin plaka dokuları tek tek yazılır.
    /// --lettering verilirse dosya yazılmaz; otoyol ve devlet yolu harflerinin kalınlığı ve aralığı çizilen piksellerden ölçülür.
    /// --aliases verilirse dosya yazılmaz; İngilizce piktogram etiketlerinin Türkçeleriyle aynı PNG'yi verdiği denetlenir.
    /// </summary>
    internal static partial class Program
    {
        /// <summary>Türkçe etiket ve İngilizce karşılıkları.</summary>
        private static readonly string[][] s_Aliases =
        {
            new[] { "havalimanı", "airport" },
            new[] { "otogar", "bus_station", "coach" },
            new[] { "gar", "train_station" },
            new[] { "köprü", "bridge" },
            new[] { "feribot", "ferry" },
            new[] { "sanayi", "industry" },
            new[] { "kayak", "ski" },
            new[] { "plaj", "beach" },
            new[] { "hastane", "hospital" },
            new[] { "otoyol", "motorway", "highway" },
            new[] { "durak", "stop" },
            new[] { "yakıt", "fuel", "gas" },
            new[] { "lokanta", "food", "restaurant" },
            new[] { "tünel", "tunnel" },
            new[] { "tren", "train" },
            new[] { "otobüs", "bus" },
            new[] { "tramvay", "tram" },
        };

        private static int Main(string[] args)
        {
            try
            {
                var output = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "preview-output";
                var size = (Option(args, "--size") ?? "1600x900").Split('x');
                int maxWidth = int.Parse(size[0]), maxHeight = int.Parse(size[1]);
                var mod = Option(args, "--mod");
                var assembly = mod != null ? LoadMod(mod) : typeof(SignRenderer).Assembly;
                Console.WriteLine("Runtime: " + (Type.GetType("Mono.Runtime") != null ? "Mono" : ".NET Framework") + " " + Environment.Version);
                if (Array.IndexOf(args, "--aliases") >= 0)
                    return CheckAliases(CreateRenderer(assembly));

                if (Array.IndexOf(args, "--lettering") >= 0)
                    return CheckLettering(assembly);

                Directory.CreateDirectory(output);
                if (Array.IndexOf(args, "--plates") >= 0)
                {
                    WritePlates(assembly, output);
                    return 0;
                }

                var render = CreateRenderer(assembly);
                foreach (var sample in CreateSamples())
                {
                    var watch = Stopwatch.StartNew();
                    var png = render(sample.Value, maxWidth, maxHeight);
                    File.WriteAllBytes(Path.Combine(output, sample.Key + ".png"), png);
                    Console.WriteLine($"{sample.Key}: {png.Length} bytes, {watch.ElapsedMilliseconds} ms");
                }

                return 0;
            }
            catch (Exception exception)
            {
                Console.WriteLine("FAILED: " + exception);
                return 1;
            }
        }

        private static string Option(string[] args, string name)
        {
            var index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        /// <summary>Her karşılık üç temada, renkli ve tek renkli çizimde, büyük ve küçük harfle bayt bayt karşılaştırılır.</summary>
        private static int CheckAliases(Func<SignConfig, int, int, byte[]> render)
        {
            byte[] Render(string tag, RoadTheme theme)
            {
                var config = new SignConfig { Theme = theme, Template = SignTemplate.ExitDiverge, Destinations = { $"Kartal [{tag}]" }, SubPanelDestinations = { $"[{tag}] Moda" } };
                config.SubBoxTheme = theme == RoadTheme.UrbanWhite ? RoadTheme.StateRoadBlue : RoadTheme.UrbanWhite;
                return render(config, 416, 180);
            }

            int compared = 0, failed = 0;
            foreach (RoadTheme theme in Enum.GetValues(typeof(RoadTheme)))
            {
                var seen = new HashSet<string>();
                var unknown = Convert.ToBase64String(Render("xyz", theme));
                foreach (var names in s_Aliases)
                {
                    var expected = Convert.ToBase64String(Render(names[0], theme));
                    if (expected == unknown || !seen.Add(expected))
                    {
                        failed++;
                        Console.WriteLine($" FAIL [{names[0]}] has no picture of its own on {theme}");
                    }

                    for (var i = 1; i < names.Length; i++)
                    {
                        foreach (var alias in new[] { names[i], names[i].ToUpperInvariant() })
                        {
                            compared++;
                            if (Convert.ToBase64String(Render(alias, theme)) == expected)
                                continue;
                            failed++;
                            Console.WriteLine($" FAIL [{alias}] differs from [{names[0]}] on {theme}");
                        }
                    }
                }
            }

            Console.WriteLine($"{compared} alias pictures compared: " + (failed == 0 ? "ALL IDENTICAL" : $"{failed} FAILED"));
            return failed == 0 ? 0 : 1;
        }

        private static IEnumerable<KeyValuePair<string, SignConfig>> CreateSamples()
        {
            foreach (RoadTheme theme in Enum.GetValues(typeof(RoadTheme)))
            {
                foreach (var template in new[] { SignTemplate.LaneOverhead, SignTemplate.ExitDiverge, SignTemplate.DistanceKm })
                {
                    var config = CreateSample(theme, template);
                    config.Theme = theme;
                    config.Template = template;
                    yield return new KeyValuePair<string, SignConfig>($"{theme}_{template}", config);
                }
            }

            yield return Extra("Extra_Highway_BlueSubPanel", new SignConfig
            {
                Theme = RoadTheme.HighwayGreen, Template = SignTemplate.ExitDiverge, ExitDistance = "550m",
                SubBoxTheme = RoadTheme.StateRoadBlue, SubPanelRoadCode = "D.575", SubPanelDestinations = { "Çiftlikköy" },
            });
            yield return Extra("Extra_Highway_OwnTextAndSubPanel", new SignConfig
            {
                Theme = RoadTheme.HighwayGreen, Template = SignTemplate.ExitDiverge, ExitDistance = "1000 m", ExitNumber = "K4", RoadCode = "O-7",
                Destinations = { "Kınalı" }, SubBoxTheme = RoadTheme.StateRoadBlue, SubPanelRoadCode = "D.100", SubPanelDestinations = { "Büyükçekmece", "Silivri" },
            });
            yield return Extra("Extra_Lanes1", new SignConfig
            {
                Theme = RoadTheme.HighwayGreen, Template = SignTemplate.LaneOverhead, LaneCount = 1, RoadCode = "O-4 E80", Destinations = { "Gebze" },
            });
            yield return Extra("Extra_Lanes2_TwoBadges", new SignConfig
            {
                Theme = RoadTheme.HighwayGreen, Template = SignTemplate.LaneOverhead, LaneCount = 2, RoadCode = "O-4 / E 80", Destinations = { "İzmit", "Ankara" },
            });
            yield return Extra("Extra_Lanes4_LongRows", new SignConfig
            {
                Theme = RoadTheme.StateRoadBlue, Template = SignTemplate.LaneOverhead, LaneCount = 4, RoadCode = "D.100 O-3 E.80",
                Destinations = { "Afyonkarahisar Şehir Merkezi | Kahramanmaraş", "Eskişehir | Iğdır", "Uşak" },
            });
            foreach (var portal in CreatePortalSamples())
                yield return portal;
            foreach (var sample in CreateNameSamples())
                yield return sample;
            foreach (BuiltInPreset preset in Enum.GetValues(typeof(BuiltInPreset)))
                yield return Extra("Preset_" + preset, SignPresets.Create(preset));

            yield return Extra("Extra_TurkishGlyphs", new SignConfig
            {
                Theme = RoadTheme.HighwayGreen, Template = SignTemplate.DistanceKm, Destinations = { "ĞÜŞİÖÇ ğüşiöç 1", "Iğdır IİŞÇ âîû 20", "Ankara | 1.450" },
            });
            yield return Extra("Extra_Icons1", new SignConfig
            {
                Theme = RoadTheme.StateRoadBlue, Template = SignTemplate.DistanceKm,
                Destinations = { "[havalimanı][otogar][gar][köprü]", "[feribot][sanayi][kayak][plaj]", "[hastane][otoyol][durak][yakıt]", "[lokanta][tünel][tren][otobüs][tramvay]", "Bilinmeyen [xyz] 5" },
            });
            yield return Extra("SubBox_Blue_White", new SignConfig
            {
                Theme = RoadTheme.StateRoadBlue, SubBoxTheme = RoadTheme.UrbanWhite, Template = SignTemplate.ExitDiverge, RoadCode = "D.100",
                Destinations = { "Kartal" }, SubPanelRoadCode = "D.100 E.80 O-4", SubPanelDestinations = { "Şehir Merkezi", "İskele [feribot]", "Havalimanı [havalimanı]" },
            });
            yield return Extra("SubBox_Blue_White_Roadside", new SignConfig
            {
                Theme = RoadTheme.StateRoadBlue, SubBoxTheme = RoadTheme.UrbanWhite, Template = SignTemplate.ExitDiverge, ExitDistance = "500 m",
                SubPanelDestinations = { "Çiğli Üçkuyular" },
            });
            yield return Extra("SubBox_Green_White", new SignConfig
            {
                Theme = RoadTheme.HighwayGreen, SubBoxTheme = RoadTheme.UrbanWhite, Template = SignTemplate.ExitDiverge, ExitNumber = "K4", SubPanelDestinations = { "Şehir Merkezi" },
            });
            yield return Extra("SubBox_White_Blue", new SignConfig
            {
                Theme = RoadTheme.UrbanWhite, SubBoxTheme = RoadTheme.StateRoadBlue, Template = SignTemplate.ExitDiverge,
                SubPanelRoadCode = "D.100", SubPanelDestinations = { "Büyükçekmece", "Otogar [otogar]" },
            });
            yield return Extra("SubBox_White_Green", new SignConfig
            {
                Theme = RoadTheme.UrbanWhite, SubBoxTheme = RoadTheme.HighwayGreen, Template = SignTemplate.ExitDiverge, ExitDistance = "750 m",
                Destinations = { "Göztepe" }, SubPanelRoadCode = "O-4 E80", SubPanelDestinations = { "Ankara" },
            });
            yield return Extra("SubBox_WhiteIcons", new SignConfig
            {
                Theme = RoadTheme.StateRoadBlue, SubBoxTheme = RoadTheme.UrbanWhite, Template = SignTemplate.ExitDiverge,
                SubPanelDestinations = { "[havalimanı][otogar][gar][köprü][feribot][sanayi]", "[kayak][plaj][hastane][otoyol][durak][yakıt]", "[lokanta][tünel][tren][otobüs][tramvay]" },
            });
            yield return Extra("Extra_Empty", new SignConfig { Theme = RoadTheme.UrbanWhite, Template = SignTemplate.ExitDiverge });
        }

        private static IEnumerable<KeyValuePair<string, SignConfig>> CreatePortalSamples()
        {
            const RoadTheme green = RoadTheme.HighwayGreen, blue = RoadTheme.StateRoadBlue, white = RoadTheme.UrbanWhite;

            yield return Portal("Portal_4_Blue3_White1",
                Bay(3, blue, ArrowType.DownLane, "D.100", "Kadıköy | Kartal"),
                Bay(1, white, ArrowType.ExitRight, "", "Göztepe"));
            yield return Portal("Portal_3_Green2_BlueExit1",
                Bay(2, green, ArrowType.DownLane, "O-4 E80", "Ankara"),
                Bay(1, blue, ArrowType.ExitRight, "D.100", "Gebze").With("500 m", "K4"));
            yield return Portal("Portal_3_Green_Blue_White",
                Bay(1, green, ArrowType.DownLane, "O-4", "Ankara"),
                Bay(1, blue, ArrowType.DownLane, "D.100", "Kartal"),
                Bay(1, white, ArrowType.ExitRight, "", "Şehir Merkezi", "Otogar [otogar]"));
            yield return Portal("Portal_Arrows1",
                Bay(1, white, ArrowType.LeftTurn, "", "Şişli"),
                Bay(1, blue, ArrowType.Straight, "D.100", "İzmit"),
                Bay(1, green, ArrowType.DownAndExitRight, "O-4", "Ankara"),
                Bay(1, white, ArrowType.RightTurn, "", "İskele"));
            yield return Portal("Portal_Arrows2",
                Bay(1, white, ArrowType.ExitLeft, "D.100", "Beşiktaş").With("300m", "K12"),
                Bay(2, blue, ArrowType.DownAndExitRight, "D.100 E.80", "Kadıköy").With("1000 m", ""),
                Bay(1, green, ArrowType.None, "O-4", "Ankara").With("", "K4"));
            yield return Portal("Portal_LongNames",
                Bay(2, blue, ArrowType.DownLane, "D.100 O-3 E.80", "Afyonkarahisar", "Eskişehir | Iğdır", "Uşak"),
                Bay(2, white, ArrowType.ExitRight, "D.565 D.100", "Kahramanmaraş Merkez", "Büyükçekmece").With("1000 m", "K4"));
            yield return Portal("Portal_EmptyBays",
                Bay(2, blue, ArrowType.DownLane, ""), Bay(1, white, ArrowType.ExitRight, ""), Bay(1, green, ArrowType.None, ""));
            yield return Portal("Blocks_3_Blue2_GreenBox1_Down",
                Bay(2, blue, ArrowType.DownLane, "D.100", "Ankara", "İstanbul"),
                Bay(1, blue, ArrowType.DownLane, Block(green, "E80", "Sakarya")).With("", "K8"));
            yield return Portal("Blocks_3_Blue2_GreenBox1_Exit",
                Bay(2, blue, ArrowType.DownLane, "D.100", "Ankara", "İstanbul"),
                Bay(1, blue, ArrowType.ExitRight, Block(green, "E80", "Sakarya")).With("", "K8", PlaqueColor.Green));
            yield return Portal("Blocks_Mixed_Plain_WhiteBox",
                Bay(2, blue, ArrowType.DownLane, "D.100", "Ankara"),
                Bay(1, blue, ArrowType.ExitRight, Block(null, "", "İzmit"), Block(white, "", "[hastane] Şehir Hastanesi")).With("500 m", "K8", PlaqueColor.Blue));
            yield return Portal("Blocks_Single_Mixed", Bay(2, blue, ArrowType.DownLane,
                Block(null, "D.100", "İzmit"), Block(white, "", "[hastane] Şehir Hastanesi")));
            yield return Portal("Blocks_Three",
                Bay(2, green, ArrowType.DownLane, Block(null, "O-4 E80", "Ankara"), Block(blue, "D.100", "Gebze | Kartal"), Block(white, "", "Otogar [otogar]")),
                Bay(1, white, ArrowType.ExitLeft, Block(null, "", "Şişli"), Block(green, "O-3", "Edirne")).With("", "K12", PlaqueColor.White),
                Bay(1, white, ArrowType.DownLane, Block(null, "D.100", "Kadıköy"), Block(null, "", "Moda")));
            for (var badges = 1; badges <= 5; badges++)
            {
                var codes = string.Join(" ", new[] { "D.100", "O-3", "E.80", "O-4", "D.575" }, 0, badges);
                yield return Portal($"Badges_{badges}_Lanes4", Bay(4, blue, ArrowType.DownLane, codes, "Ankara"));
                yield return Portal($"Badges_{badges}_Lanes3", Bay(3, blue, ArrowType.DownLane, codes, "Ankara"));
                yield return Portal($"Badges_{badges}_Lanes2", Bay(2, blue, ArrowType.DownAndExitRight, codes, "Ankara"));
            }

            foreach (var lanes in new[] { 5, 6 })
            {
                for (var badges = 1; badges <= 3; badges++)
                    yield return Portal($"Badges_{badges}_Lanes{lanes}", Bay(lanes, blue, ArrowType.DownLane, string.Join(" ", new[] { "D.100", "E.80", "D.575" }, 0, badges), "Ankara"));
            }

            yield return Portal("Lanes_4_1", Bay(4, blue, ArrowType.DownLane, "E80", "Woburn | Hedley"), Bay(1, blue, ArrowType.ExitRight, "", "Jamesport", "Barnegat Light"));
            yield return Portal("Lanes_3_2", Bay(3, green, ArrowType.DownLane, "O-4", "Woburn | Hedley"), Bay(2, green, ArrowType.ExitRight, "O-7", "Kınalı", "Edirne"));
            yield return Portal("Lanes_4_2", Bay(4, green, ArrowType.DownLane, "O-4 E80", "Ankara", "Bolu"), Bay(2, blue, ArrowType.ExitRight, "D.100", "Gebze"));
            yield return Portal("Lanes_5_1", Bay(5, green, ArrowType.DownLane, "O-4 E80", "Ankara | Bolu | Düzce"), Bay(1, green, ArrowType.ExitRight, Block(white, "", "Kadıköy")));
            yield return Portal("Lanes_5", Bay(5, blue, ArrowType.DownLane, "D.100 E80", "Ankara | İzmit"));
            yield return Portal("Lanes_6", Bay(6, green, ArrowType.DownLane, "O-4", "Ankara | Bolu"));
            yield return Portal("Lettering", Bay(2, green, ArrowType.DownLane, Block(null, "O-4", "Ankara"), Block(blue, "D.100", "Kartal")), Bay(2, blue, ArrowType.DownLane, Block(null, "D.100", "Ankara"), Block(green, "O-4", "Kartal")),
                Bay(1, white, ArrowType.DownLane, Block(green, "", "Ankara"), Block(blue, "", "Kartal")));
            yield return Portal("Columns_6", Bay(4, blue, ArrowType.DownLane, "D.100", "Ankara | İzmit", "Bolu", "Düzce", "Sakarya", "Gebze"));
            yield return Portal("Portal_Single_Exit", Bay(2, green, ArrowType.ExitRight, "O-7 E80", "Kınalı", "Edirne").With("", "K4"));
            yield return Portal("Portal_Single_Straight", Bay(3, blue, ArrowType.Straight, "D.100", "Sakarya"));
        }

        /// <summary>Meskûn mahal, tünel, viyadük ve köprü levhaları ile turistik zemin ve kutular.</summary>
        private static IEnumerable<KeyValuePair<string, SignConfig>> CreateNameSamples()
        {
            const RoadTheme green = RoadTheme.HighwayGreen, blue = RoadTheme.StateRoadBlue, white = RoadTheme.UrbanWhite, brown = RoadTheme.TouristBrown;

            yield return Settlement("Settlement_Full", "Ankara", "5864049", "938");
            yield return Settlement("Settlement_NameOnly", "Nallıhan", "", "");
            yield return Settlement("Settlement_PopulationOnly", "İğneada", "2.150", "");
            yield return Settlement("Settlement_ElevationOnly", "Şavşat", "", "1100 m");
            yield return Settlement("Settlement_Short", "Of", "43000", "10");
            yield return Settlement("Settlement_Long", "Mustafakemalpaşa Çeltikçi", "1250", "25");
            yield return Settlement("Settlement_Glyphs", "ğüşiöçı ĞÜŞİÖÇ", "", "");
            yield return Settlement("Settlement_Empty", "", "", "");
            yield return Settlement("SettlementEnd_NameOnly", "Sarıyar", "", "", true);
            yield return Settlement("SettlementEnd_Full", "Kırıkkale", "283053", "747", true);
            yield return Settlement("SettlementEnd_Short", "Of", "", "10", true);

            yield return Structure("Structure_Tunnel_Green", green, StructureFigure.Tunnel, "Hereke Tüneli", "1250");
            yield return Structure("Structure_Tunnel_Blue", blue, StructureFigure.Tunnel, "Ovit Tüneli", "14346 m");
            yield return Structure("Structure_Tunnel_White", white, StructureFigure.Tunnel, "Dolmabahçe Bomonti Tüneli", "2310");
            yield return Structure("Structure_Tunnel_Brown", brown, StructureFigure.Tunnel, "Kapuzbaşı Tüneli", "");
            yield return Structure("Structure_Bridge_Green", green, StructureFigure.Bridge, "15 Temmuz Şehitler Köprüsü", "1560");
            yield return Structure("Structure_Bridge_Blue", blue, StructureFigure.Bridge, "Fatih Köprüsü", "1510");
            yield return Structure("Structure_Bridge_White", white, StructureFigure.Bridge, "Galata Köprüsü", "490");
            yield return Structure("Structure_Bridge_Brown", brown, StructureFigure.Bridge, "Malabadi", "");
            yield return Structure("Structure_Viaduct_Green", green, StructureFigure.None, "Ortaköy Viyadüğü", "400");
            yield return Structure("Structure_Viaduct_White", white, StructureFigure.None, "Beylerderesi | Viyadüğü", "2,5 km");
            yield return Structure("Structure_LengthOnly", green, StructureFigure.Tunnel, "", "750");
            yield return Structure("Structure_Empty", blue, StructureFigure.None, "", "");

            yield return Portal("Brown_Bays",
                Bay(2, blue, ArrowType.DownLane, "D.550", "Çanakkale"),
                Bay(1, brown, ArrowType.ExitRight, "", "Truva Ören Yeri").With("500 m", "K4"));
            yield return Portal("Brown_Boxes",
                Bay(1, blue, ArrowType.DownLane, Block(null, "D.300", "Nevşehir"), Block(brown, "", "Göreme")),
                Bay(1, green, ArrowType.ExitRight, Block(null, "O-21", "Aksaray"), Block(brown, "", "Ihlara Vadisi")),
                Bay(1, white, ArrowType.ExitRight, Block(null, "", "Ürgüp"), Block(brown, "", "Peribacaları")),
                Bay(1, brown, ArrowType.ExitRight, Block(null, "", "Kapadokya"), Block(white, "", "[hastane] Hastane"), Block(green, "O-21", "Adana")));
            yield return Extra("SubBox_Blue_Brown", new SignConfig
            {
                Theme = blue, SubBoxTheme = brown, Template = SignTemplate.ExitDiverge, ExitDistance = "500 m", RoadCode = "D.550", Destinations = { "Selçuk" }, SubPanelDestinations = { "Efes Antik Kenti" },
            });
        }

        private static KeyValuePair<string, SignConfig> Settlement(string name, string place, string population, string elevation, bool end = false)
        {
            return Extra(name, new SignConfig { Template = SignTemplate.Settlement, PlaceName = place, Population = population, Elevation = elevation, IsSettlementEnd = end });
        }

        private static KeyValuePair<string, SignConfig> Structure(string name, RoadTheme theme, StructureFigure figure, string title, string length)
        {
            return Extra(name, new SignConfig { Template = SignTemplate.StructureInfo, Theme = theme, StructureFigure = figure, StructureName = title, StructureLength = length });
        }

        private static KeyValuePair<string, SignConfig> Portal(string name, params SignPanelConfig[] panels)
        {
            var config = new SignConfig { Carrier = CarrierType.FullGantry, Template = SignTemplate.LaneOverhead };
            config.SetPanels(panels);
            return Extra(name, config);
        }

        private static SignPanelConfig Bay(int span, RoadTheme theme, ArrowType arrow, string roadCode, params string[] destinations)
        {
            return new SignPanelConfig { LaneSpan = span, Theme = theme, ArrowType = arrow, Blocks = { Block(null, roadCode, destinations) } };
        }

        private static SignContentBlock Block(RoadTheme? box, string roadCode, params string[] destinations)
        {
            return new SignContentBlock { BoxTheme = box, RoadCode = roadCode, Destinations = new List<string>(destinations) };
        }

        private static SignPanelConfig Bay(int span, RoadTheme theme, ArrowType arrow, params SignContentBlock[] blocks)
        {
            return new SignPanelConfig { LaneSpan = span, Theme = theme, ArrowType = arrow, Blocks = new List<SignContentBlock>(blocks) };
        }

        private static SignPanelConfig With(this SignPanelConfig panel, string distance, string junction, PlaqueColor color = PlaqueColor.Orange)
        {
            panel.JunctionColor = color;
            panel.ExitDistance = distance;
            panel.JunctionNo = junction;
            return panel;
        }

        private static KeyValuePair<string, SignConfig> Extra(string name, SignConfig config)
        {
            return new KeyValuePair<string, SignConfig>(name, config);
        }

        private static SignConfig CreateSample(RoadTheme theme, SignTemplate template)
        {
            switch (theme)
            {
                case RoadTheme.HighwayGreen when template == SignTemplate.LaneOverhead:
                    return new SignConfig { LaneCount = 3, RoadCode = "O.20 E.90", Destinations = { "Kırıkkale | Havalimanı [havalimanı]" } };
                case RoadTheme.HighwayGreen when template == SignTemplate.ExitDiverge:
                    return new SignConfig { RoadCode = "O.21 E.90", ExitNumber = "K. 8", Destinations = { "Konya", "Adana" } };
                case RoadTheme.HighwayGreen:
                    return new SignConfig { Destinations = { "Sakarya 78", "Ankara 362" } };
                case RoadTheme.StateRoadBlue when template == SignTemplate.LaneOverhead:
                    return new SignConfig { LaneCount = 3, RoadCode = "D.100", Destinations = { "Sakarya" } };
                case RoadTheme.StateRoadBlue when template == SignTemplate.ExitDiverge:
                    return new SignConfig { SubBoxTheme = RoadTheme.HighwayGreen, SubPanelRoadCode = "O.4 E.80", SubPanelDestinations = { "İstanbul", "Ankara" } };
                case RoadTheme.StateRoadBlue:
                    return new SignConfig { RoadCode = "D.750", Destinations = { "Ulukışla 12", "Adana 167" } };
                case RoadTheme.UrbanWhite when template == SignTemplate.LaneOverhead:
                    return new SignConfig { LaneCount = 2, Destinations = { "Çağlayan | Şişli", "| Mecidiyeköy" } };
                case RoadTheme.UrbanWhite when template == SignTemplate.ExitDiverge:
                    return new SignConfig { SubBoxTheme = RoadTheme.HighwayGreen, SubPanelDestinations = { "FSM Köp.", "2.Çevreyolu [köprü]", "YSS Köp." } };
                case RoadTheme.TouristBrown when template == SignTemplate.LaneOverhead:
                    return new SignConfig { LaneCount = 2, Destinations = { "Efes | Meryem Ana" } };
                case RoadTheme.TouristBrown when template == SignTemplate.ExitDiverge:
                    return new SignConfig { RoadCode = "D.550", Destinations = { "Pamukkale", "Hierapolis" }, SubBoxTheme = RoadTheme.StateRoadBlue, SubPanelDestinations = { "Denizli" } };
                case RoadTheme.TouristBrown:
                    return new SignConfig { Destinations = { "Nemrut Dağı 42", "Truva 5" } };
                default:
                    return new SignConfig { RoadCode = "D.100 E.80", Destinations = { "Göztepe 3", "Üsküdar 11", "Beşiktaş 14 km" } };
            }
        }

        private static Assembly LoadMod(string modPath)
        {
            var assembly = Assembly.Load(File.ReadAllBytes(modPath));
            Console.WriteLine($"Rendering with {assembly.FullName}, Location=\"{assembly.Location}\"");
            return assembly;
        }

        private static void WritePlates(Assembly assembly, string output)
        {
            var configType = assembly.GetType(typeof(SignConfig).FullName, true);
            var method = assembly.GetType(typeof(SignRenderer).FullName, true).GetMethod(nameof(SignRenderer.RenderPlates));
            foreach (var sample in CreateSamples())
            {
                var config = ConvertTo(configType, sample.Value);
                var watch = Stopwatch.StartNew();
                var plates = (IList)method.Invoke(null, new[] { config });
                var elapsed = watch.ElapsedMilliseconds;
                var sizes = new List<string>();
                foreach (var plate in plates)
                {
                    object Read(string name) => plate.GetType().GetProperty(name).GetValue(plate);
                    var bitmap = new SignBitmap((int)Read("Width"), (int)Read("Height"));
                    ((byte[])Read("Rgba")).CopyTo(bitmap.Rgba, 0);
                    File.WriteAllBytes(Path.Combine(output, $"{sample.Key}_plate{sizes.Count + 1}.png"), PngEncoder.Encode(bitmap));
                    sizes.Add($"{bitmap.Width}x{bitmap.Height}");
                }

                Console.WriteLine($"{sample.Key}: {string.Join(", ", sizes)}, {elapsed} ms");
            }
        }

        private static Func<SignConfig, int, int, byte[]> CreateRenderer(Assembly assembly)
        {
            var configType = assembly.GetType(typeof(SignConfig).FullName, true);
            var method = assembly.GetType(typeof(SignRenderer).FullName, true).GetMethod(nameof(SignRenderer.RenderPng));
            return (config, width, height) =>
                (byte[])method.Invoke(null, new[] { ConvertTo(configType, config), width, height });
        }

        /// <summary>Bu exe'deki model nesnesini, mod DLL'indeki aynı adlı tipe özellik özellik kopyalar.</summary>
        private static object ConvertTo(Type type, object source)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (source == null)
                return null;
            if (type.IsEnum)
                return Enum.Parse(type, source.ToString());
            if (source is string || type.IsPrimitive)
                return source;

            var target = Activator.CreateInstance(type);
            if (target is IList list)
            {
                foreach (var item in (IEnumerable)source)
                    list.Add(ConvertTo(type.GetGenericArguments()[0], item));
                return target;
            }

            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                property.SetValue(target, ConvertTo(property.PropertyType, source.GetType().GetProperty(property.Name).GetValue(source)));
            return target;
        }
    }
}
