using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Colossal.Serialization.Entities;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Rendering;
using TurkishSignBuilder.Systems;

namespace TurkishSignBuilder.Tools
{
    /// <summary>
    /// Kayıt biçimini ve oyunun kaydetme düzenine uyumunu oyunu açmadan doğrular.
    /// Kullanım: MonoCheck SaveCheck.exe TurkishSignBuilder.dll [bir kayıttan çıkarılmış tabela verisi ...]
    /// </summary>
    internal static class Program
    {
        /// <summary>
        /// Sürüm 1 ile yazılmış örnek (CreateGolden). Hiç değiştirilmez: bu kontrol bozulursa yayımlanmış kayıtlar da
        /// açılmaz demektir. Biçim değişecekse SchemaVersion artırılır ve bu örnek okunmaya devam eder.
        /// </summary>
        private const string GoldenV1 =
            "AQAAAAEAAAAUAQAAAAEABAAAAAAAAAACAAADAgAAAAAGBTUwMCBtAks1AQMAB08tNCBFODACBkFua2FyYRTFnmnFn2xpIHwgw4dhxJ9sYXlhbgEBBUQuMTAw" +
            "ARrEnsOcxZ7EsMOWw4cgxJ/DvMWfacO2w6fEsQECAAEcW2hhc3RhbmVdIEfDtsSfw7xzIEhhc3RhbmVzaQEAAAACBAAAAAEBAANPLTcBCEvEsW5hbMSxAQAA" +
            "AAEHAANLMTIDAQAAAQdJxJ9kxLFyAQEBAAAQwQAAEEECAABAwAAAYEAAAABAQAAAYEABAAAgQQAAoEEAAPDBAAA0QgJmZh7BZmYeQQAAoD8zM7M+AACwQDMz" +
            "E0AAACBBAACkQQAA8MEAAGFD";

        /// <summary>Sürüm 2 ile yazılmış örnek (CreateGoldenV2); v1.1.0'ın geliştirme sürümü bununla kaydetti, değiştirilmez.</summary>
        private const string GoldenV2 =
            "AgAAAAEAAADUAAAAAAEAAwAAAAAAAAACAAACAgAAAAEAAAAAAgAFRC41NTABB1NlbMOndWsBAwABEEVmZXMgQW50aWsgS2VudGkBAAAAAwEAAAABAAABCMWe" +
            "aXJpbmNlAQEBAAAQwQAAEEECAABAwAAAYEAAAABAQAAAYEABAAAgQQAAoEEAAPDBAAA0QgJmZh7BZmYeQQAAoD8zM7M+AACwQDMzE0AAACBBAACkQQAA8MEA" +
            "AGFDCcSwxJ9uZWFkYQQyMTUwATUBARFHYWxhdGEgS8O2cHLDvHPDvAM0OTA=";

        /// <summary>Yayımlanan v1.0.0 kodunun CreateVersion1Signs için yazdığı baytlar; hiç değiştirilmez.</summary>
        private const string Version1Sample = "signs-v1.0.0.bin";

        /// <summary>v1.1.0'ın geliştirme sürümünün (Aşama 6A, şema 2) kodunun yazdığı baytlar; hiç değiştirilmez.</summary>
        private const string Version2Sample = "signs-6a.bin";

        /// <summary>Aşama 6B'nin (şema 3) kodunun yazdığı baytlar; hiç değiştirilmez.</summary>
        private const string Version3Sample = "signs-6b.bin";

        /// <summary>Şema 4, köprüdeki portal ve kısa kaide (CreateGoldenV4); v1.1.0 yayımlandıktan sonra değiştirilmez.</summary>
        private const string GoldenV4 =
            "BAAAAAEAAACYAAAAAAEDAgAAAAAAAAACAAAAAQAAAADgwM3MzEACAADAvwAAQEAAAADAPwAAQEABAAAgQQAAoEEAAPDBAAA0QgIAAMjAzcy0QAAAwD+amZk+AACw" +
            "QM3MTD4AACBBZmagQQAA8MEAADRCB0nEn2TEsXIGMTAxNzAwAzg1MAAAAAAFAAAAAAAAAAAAAAABAQHNzEw9AAAAAM3MTL4=";

        /// <summary>Şema 3, köprü montajı ve T konsol (CreateGoldenV3); geliştirme sürümü bununla kaydetti, değiştirilmez.</summary>
        private const string GoldenV3 =
            "AwAAAAIAAABkAAAABQEDAgAAAAAAAAACAAAAAAAAIEEAAKBBAADwwQAANEIAAAAAP5qZmT4AALBAzcxMPwAAEEHNzKJBAADowQAAGEIHScSfZMSxcgYxMDE3MDAD" +
            "ODUwAAAAACMAAAAe+///+f///2gAAAAEAQMCAAAAAAAAAAIAAAAAAAAgQQAAoEEAAPDBAAA0QgEAAMA/AADAP5qZmT4AALBAZmamPwAAEEHNzKJBAADowQAAGEIH" +
            "ScSfZMSxcgYxMDE3MDADODUwAAAAACMAAAAe+///+f///w==";

        private static int s_Failures;
        private static int s_Checks;

        private static int Main(string[] args)
        {
            try
            {
                Console.WriteLine("Runtime: " + (Type.GetType("Mono.Runtime") != null ? "Mono" : ".NET Framework"));
                CheckRoundTrip();
                CheckWideRoads();
                CheckSamples();
                CheckGolden();
                foreach (var path in args.Skip(1))
                    CheckUpgrade(Path.GetFileName(path), File.ReadAllBytes(path));
                CheckOffsetLimits();
                CityChecks.Run(Check);
                CheckEmptyAndUnknown();
                CheckDamage();
                CheckBlock();
                CheckTypeLookup(args[0]);
            }
            catch (Exception exception)
            {
                Console.WriteLine("FAILED: " + exception);
                return 1;
            }

            Console.WriteLine(s_Failures == 0 ? $"ALL PASSED ({s_Checks} checks)" : $"{s_Failures} of {s_Checks} FAILED");
            return s_Failures == 0 ? 0 : 1;
        }

        private static SignContentBlock Block(RoadTheme? box, string code, params string[] destinations)
        {
            return new SignContentBlock { BoxTheme = box, RoadCode = code, Destinations = destinations.ToList() };
        }

        /// <summary>v1.0.0'ın kendi testindeki config'ler; Version1Sample bunlardan yazıldığı için değiştirilmez.</summary>
        private static List<SignConfig> CreateVersion1Configs()
        {
            var portal = new SignConfig { Template = SignTemplate.LaneOverhead };
            portal.SetPanels(new[]
            {
                new SignPanelConfig
                {
                    LaneSpan = 2, Theme = RoadTheme.HighwayGreen, ArrowType = ArrowType.DownAndExitRight, ExitDistance = "500 m", JunctionNo = "K5", JunctionColor = PlaqueColor.Green,
                    Blocks = { Block(null, "O-4 E80", "Ankara", "Şişli | Çağlayan"), Block(RoadTheme.StateRoadBlue, "D.100", "ĞÜŞİÖÇ ğüşiöçı"), Block(RoadTheme.UrbanWhite, "", "[hastane] Göğüs Hastanesi") },
                },
                new SignPanelConfig { LaneSpan = 1, Theme = RoadTheme.UrbanWhite, ArrowType = ArrowType.LeftTurn, Blocks = { Block(RoadTheme.HighwayGreen, "O-7", "Kınalı") } },
                new SignPanelConfig { LaneSpan = 1, Theme = RoadTheme.StateRoadBlue, ArrowType = ArrowType.None, JunctionNo = "K12", JunctionColor = PlaqueColor.White, Blocks = { Block(null, "", "Iğdır") } },
            });
            var exit = new SignConfig
            {
                Template = SignTemplate.ExitDiverge, LaneCount = 3, RoadCode = "O-7", Destinations = { "Kınalı", "İğneada" }, ExitDistance = "1000 m", ExitNumber = "K4",
                SubPanelRoadCode = "D.575", SubPanelDestinations = { "Büyükçekmece" },
            };
            exit.SetTheme(RoadTheme.HighwayGreen);
            exit.SubBoxTheme = RoadTheme.StateRoadBlue;
            var standard = new SignConfig { RoadCode = "D.100", Destinations = { "Ankara 190", "İstanbul 262" } };
            return new List<SignConfig> { portal, exit, standard, new SignConfig { RoadCode = "", LaneCount = 1 } };
        }

        private static List<SignConfig> CreateVersion2Configs()
        {
            var brown = new SignConfig { Template = SignTemplate.LaneOverhead };
            brown.SetPanels(new[]
            {
                new SignPanelConfig { LaneSpan = 2, Theme = RoadTheme.StateRoadBlue, Blocks = { Block(null, "D.550", "Selçuk"), Block(RoadTheme.TouristBrown, "", "Efes Antik Kenti") } },
                new SignPanelConfig { LaneSpan = 1, Theme = RoadTheme.TouristBrown, ArrowType = ArrowType.ExitRight, Blocks = { Block(null, "", "Şirince") } },
            });
            var exit = new SignConfig { Template = SignTemplate.ExitDiverge, SubBoxTheme = RoadTheme.TouristBrown, SubPanelDestinations = { "Truva" } };
            var configs = new List<SignConfig>
            {
                brown, exit,
                new SignConfig { Template = SignTemplate.Settlement, PlaceName = "Iğdır", Population = "101700", Elevation = "850" },
                new SignConfig { Template = SignTemplate.Settlement, PlaceName = "ĞÜŞİÖÇ ğüşiöçı", IsSettlementEnd = true },
                new SignConfig { Template = SignTemplate.StructureInfo, Theme = RoadTheme.TouristBrown, StructureFigure = StructureFigure.None, StructureName = "Beylerderesi Viyadüğü" },
            };
            foreach (StructureFigure figure in Enum.GetValues(typeof(StructureFigure)))
                configs.Add(new SignConfig { Template = SignTemplate.StructureInfo, Theme = RoadTheme.HighwayGreen, StructureFigure = figure, StructureName = "Hereke Tüneli", StructureLength = "1250 m" });
            return configs;
        }

        /// <summary>Tüm taşıyıcılar, her tabelada başka bir ince yerleşimle.</summary>
        private static List<SignRecord> CreateSigns()
        {
            var configs = CreateVersion3Configs();
            for (var i = 0; i < configs.Count; i++)
                configs[i].FootingMode = (FootingMode)(i % 3);

            // Aynı tabelalar bir de köprüde: ölçülmüş ve şeritleri kaldırımdan alçak bir tabliye.
            var deck = new RoadProfile(-7, 6.4f, new[] { new RoadLane(-1.5f, 3, false), new RoadLane(1.5f, 3, true) }, new RoadSurface(true, 0.05f, 0, -0.25f));
            var signs = CreateSigns(configs, s_AllCarriers);
            return signs.Concat(signs.Where(s => s.Placement.Site.Road != null && !s.Placement.Site.RoadsideOnLeft).Select(s =>
                new SignRecord(s.Config, SignPlacement.Create(SignSite.OnRoad(deck, false, s.Placement.Site.Flipped, s.Placement.Site.Position, 12), s.Config, SignLayout.BuildFace(s.Config), Ground)))).ToList();
        }

        private static readonly CarrierType[] s_AllCarriers = (CarrierType[])Enum.GetValues(typeof(CarrierType));

        private static List<SignConfig> CreateVersion3Configs()
        {
            var configs = CreateVersion1Configs().Concat(CreateVersion2Configs()).ToList();
            for (var i = 0; i < configs.Count; i++)
                configs[i].SetOffsets(i * 35 - 150, 120 - i * 65, i * 7 - 40);
            return configs;
        }

        /// <summary>Sürüm 1 ve 2'nin taşıyıcıları; dondurulmuş örnekler bunlarla yazıldı.</summary>
        private static readonly CarrierType[] s_OldCarriers = { CarrierType.FullGantry, CarrierType.CantileverL, CarrierType.TwinPost, CarrierType.SinglePost };

        private static List<SignRecord> CreateSigns(IEnumerable<SignConfig> configs, CarrierType[] carriers)
        {
            var twoWay = new RoadProfile(-12.25f, 11.5f, new[] { new RoadLane(-5.2f, 3.5f, false), new RoadLane(1.75f, 3.5f, true), new RoadLane(5.25f, 3, true) });
            var oneWay = RoadProfile.CreateDefault(4);
            var signs = new List<SignRecord>();
            foreach (var config in configs)
            {
                foreach (var carrier in carriers)
                {
                    var copy = config.Clone();
                    copy.Carrier = carrier;
                    var position = new Vec3(2918.83f - signs.Count * 211.7f, 514.12f + signs.Count, -4002.4f + signs.Count * 97.3f);
                    foreach (var site in new[]
                    {
                        SignSite.OnRoad(twoWay, false, false, position, -84.7f), SignSite.OnRoad(oneWay, false, true, position, 31.3f),
                        SignSite.OnRoad(twoWay, true, false, position, 179.9f), SignSite.OnTerrain(position, 135),
                    })
                        signs.Add(new SignRecord(copy, SignPlacement.Create(site, copy, SignLayout.BuildFace(copy), Ground)));
                }
            }

            return signs;
        }

        /// <summary>Engebeli arazi; pabuç derinliği ve yükseklik tabeladan tabelaya değişir.</summary>
        private static float Ground(Vec3 p) => 512 + (float)Math.Sin(p.X * 0.05f) * 9 + p.Z * 0.001f;

        /// <summary>Ölçüleri hesaplanmadan elle verilmiş örnek; çizim kuralları değişse de baytları aynı kalır.</summary>
        private static List<SignRecord> CreateGolden()
        {
            var config = CreateVersion1Configs()[0];
            config.Carrier = CarrierType.FullGantry;
            return CreateGolden(config);
        }

        private static List<SignRecord> CreateGoldenV2()
        {
            var config = CreateVersion2Configs()[0];
            config.Carrier = CarrierType.FullGantry;
            config.PlaceName = "İğneada";
            config.Population = "2150";
            config.Elevation = "5";
            config.IsSettlementEnd = true;
            config.StructureFigure = StructureFigure.Bridge;
            config.StructureName = "Galata Köprüsü";
            config.StructureLength = "490";
            return CreateGolden(config);
        }

        private static List<SignRecord> CreateGoldenV3()
        {
            var config = CreateVersion2Configs()[2];
            config.Carrier = CarrierType.BridgeMount;
            config.SetOffsets(35, -1250, -7);
            var site = SignSite.OnTerrain(new Vec3(10, 20, -30), 45);
            var mount = SignStructure.Restore(CarrierType.BridgeMount, new float[0], 0.5f, 0.3f, 5.5f, 0.8f, compact: false);
            var tee = config.Clone();
            tee.Carrier = CarrierType.CantileverT;
            var pole = SignStructure.Restore(CarrierType.CantileverT, new[] { 1.5f }, 1.5f, 0.3f, 5.5f, 1.3f, compact: false);
            return new List<SignRecord>
            {
                new SignRecord(config, new SignPlacement(site, mount, new Vec3(9, 20.35f, -29), 38)),
                new SignRecord(tee, new SignPlacement(site, pole, new Vec3(9, 20.35f, -29), 38)),
            };
        }

        private static List<SignRecord> CreateGoldenV4()
        {
            var config = CreateVersion2Configs()[2];
            config.Carrier = CarrierType.FullGantry;
            config.SetOffsets(5, 0, 0);
            config.FootingMode = FootingMode.Compact;
            var deck = new RoadProfile(-7, 6.4f, new[] { new RoadLane(-1.5f, 3, false), new RoadLane(1.5f, 3, true) }, new RoadSurface(true, 0.05f, 0, -0.2f));
            var site = SignSite.OnRoad(deck, false, false, new Vec3(10, 20, -30), 45);
            var structure = SignStructure.Restore(CarrierType.FullGantry, new[] { -6.25f, 5.65f }, 1.5f, 0.3f, 5.5f, 0.2f, compact: true);
            return new List<SignRecord> { new SignRecord(config, new SignPlacement(site, structure, new Vec3(10, 20.05f, -30), 45)) };
        }

        private static List<SignRecord> CreateGolden(SignConfig config)
        {
            var road = new RoadProfile(-9, 9, new[] { new RoadLane(-3, 3.5f, false), new RoadLane(3, 3.5f, true) });
            var structure = SignStructure.Restore(CarrierType.FullGantry, new[] { -9.9f, 9.9f }, 1.25f, 0.35f, 5.5f, 2.3f, compact: false);
            var site = SignSite.OnRoad(road, true, true, new Vec3(10, 20, -30), 45);
            return new List<SignRecord> { new SignRecord(config, new SignPlacement(site, structure, new Vec3(10, 20.5f, -30), 225)) };
        }

        private static void CheckRoundTrip()
        {
            Console.WriteLine("Round trip:");
            var signs = CreateSigns();
            var data = SignSaveFormat.Encode(signs);
            var content = SignSaveFormat.Decode(data);
            Check($"{signs.Count} signs in {data.Length} bytes, no problems", content.Signs.Count == signs.Count && content.Problems.Count == 0 && !content.Unreadable);

            // Özellikler yansımayla gezilir: modele sonradan eklenen ama kayda yazılmayan bir alan burada yakalanır.
            var covered = new Dictionary<string, HashSet<string>>();
            var differences = new List<string>();
            for (var i = 0; i < signs.Count; i++)
            {
                Compare($"#{i}.Config", signs[i].Config, content.Signs[i].Config, differences, covered);
                Compare($"#{i}.Placement", signs[i].Placement, content.Signs[i].Placement, differences, covered);
            }

            differences.Take(10).ToList().ForEach(d => Console.WriteLine("      " + d));
            Check($"every field matches ({covered.Count} properties compared)", differences.Count == 0);
            var constant = covered.Where(p => p.Value.Count < 2).Select(p => p.Key).ToList();
            Check("every property takes different values in the samples: " + string.Join(", ", constant), constant.Count == 0);
            Check("configs are equal", signs.Zip(content.Signs, (a, b) => a.Config.Equals(b.Config) && a.Config.GetHashCode() == b.Config.GetHashCode()).All(e => e));
            Check("writing again gives the same bytes", SignSaveFormat.Encode(content.Signs).SequenceEqual(data));
            Check("restored signs build the same mesh", signs.Zip(content.Signs, SameMesh).All(e => e));
            Check("restored sites recompute the same structure", content.Signs.All(s =>
                SignPlacement.Create(s.Placement.Site, s.Config, SignLayout.BuildFace(s.Config), Ground).Structure.Equals(s.Placement.Structure)));
        }

        /// <summary>
        /// 5 ve 6 şeritli tabelalar biçimi değiştirmez: şerit sayısı baştan beri tam sayıdır, yalnızca kabul edilen aralık genişledi.
        /// </summary>
        private static void CheckWideRoads()
        {
            Console.WriteLine("Five and six lanes:");
            var signs = new List<SignRecord>();
            foreach (var spans in new[] { new[] { 4, 1 }, new[] { 3, 2 }, new[] { 4, 2 }, new[] { 5, 1 }, new[] { 3, 1, 1, 1 }, new[] { 5 }, new[] { 6 } })
            {
                var config = new SignConfig { Template = SignTemplate.LaneOverhead };
                config.SetPanels(spans.Select((s, i) => new SignPanelConfig { LaneSpan = s, Theme = RoadTheme.HighwayGreen, ArrowType = i == 0 ? ArrowType.DownLane : ArrowType.ExitRight, Blocks = { Block(null, "O-4", "Woburn | Hedley") } }));
                Check($"{string.Join("+", spans)} is kept by the panel", config.Panels.Select(p => p.LaneSpan).SequenceEqual(spans) && config.LaneCount == spans.Sum());
                foreach (var carrier in new[] { CarrierType.FullGantry, CarrierType.CantileverL, CarrierType.BridgeMount })
                {
                    config.Carrier = carrier;
                    var site = SignSite.OnRoad(RoadProfile.CreateDefault(spans.Sum()), false, false, new Vec3(100, 512, -200), 30);
                    signs.Add(new SignRecord(config.Clone(), SignPlacement.Create(site, config, SignLayout.BuildFace(config), Ground)));
                }
            }

            var data = SignSaveFormat.Encode(signs);
            var content = SignSaveFormat.Decode(data);
            Check($"{signs.Count} signs are read back field by field", content.Problems.Count == 0 && SameFields(signs, content.Signs) && SignSaveFormat.Encode(content.Signs).SequenceEqual(data));
            Check("the version of the format does not change", BitConverter.ToInt32(data, 0) == 4);

            // Son tabelanın (tek levha, 6 şerit) sayısı 7 yapılınca yalnızca o atlanır. Taşıyıcı, tema ve şablondan sonra gelir.
            var broken = (byte[])data.Clone();
            var last = data.Length - SplitSigns(data).Last().Length + 3;
            var before = BitConverter.ToInt32(broken, last);
            BitConverter.GetBytes(7).CopyTo(broken, last);
            content = SignSaveFormat.Decode(broken);
            Check($"seven lanes are refused, only for that sign: {string.Join(" ", content.Problems)}", before == 6 && content.Problems.Count == 1 && content.Signs.Count == signs.Count - 1 && !content.Unreadable);
        }

        private static bool SameFields(IReadOnlyList<SignRecord> expected, IReadOnlyList<SignRecord> actual)
        {
            var differences = new List<string>();
            for (var i = 0; i < Math.Min(expected.Count, actual.Count); i++)
            {
                Compare($"#{i}.Config", expected[i].Config, actual[i].Config, differences, new Dictionary<string, HashSet<string>>());
                Compare($"#{i}.Placement", expected[i].Placement, actual[i].Placement, differences, new Dictionary<string, HashSet<string>>());
            }

            differences.Take(10).ToList().ForEach(d => Console.WriteLine("      " + d));
            return expected.Count == actual.Count && differences.Count == 0;
        }

        /// <summary>Eski kodların kendisinin yazdığı kayıtlar: her alan aynen gelir, yeni alanlar boş kalır.</summary>
        private static void CheckSamples()
        {
            foreach (var (name, configs, carriers) in new[]
            {
                (Version1Sample, CreateVersion1Configs(), s_OldCarriers), (Version2Sample, CreateVersion2Configs(), s_OldCarriers), (Version3Sample, CreateVersion3Configs(), s_AllCarriers),
            })
            {
                byte[] data;
                using (var stream = typeof(Program).Assembly.GetManifestResourceStream(name))
                using (var memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    data = memory.ToArray();
                }

                CheckUpgrade(name, data);
                var expected = CreateSigns(configs, carriers);
                var signs = SignSaveFormat.Decode(data).Signs;

                // Örneklerin engebeli arazisinde bazı yollar 1 m'den yüksektedir. Kayıttan okunan tabela yazıldığı gibi durur; kısa kaideye ancak düzenlenince geçer.
                var ground = expected.Select((s, i) => !s.Placement.Site.IsConfined ? i : -1).Where(i => i >= 0).ToList();
                Check($"all {signs.Count} signs keep the geometry they were saved with", signs.Count == expected.Count && signs.All(s => !s.Placement.Structure.IsCompact && !s.Placement.Site.IsConfined));

                // v2.0.0'da yazı genişlikleri değişti. Oyun gibi yüklenen yol üstü tabelası bugün konmuş gibi durur: oklar yine şeritlerin üstündedir.
                var loaded = signs.Select(s => new SignRecord(s.Config, s.Placement.FitFace(s.Config, SignLayout.BuildFace(s.Config)))).ToList();
                bool IsRoadside(int i) => signs[i].Config.Carrier == CarrierType.TwinPost || signs[i].Config.Carrier == CarrierType.SinglePost;
                var overhead = ground.Where(i => !IsRoadside(i)).ToList();
                Check($"the {overhead.Count} overhead signs on ground roads and terrain load as if placed today ({overhead.Count(i => loaded[i].Placement != signs[i].Placement)} refitted to the new letters)", overhead.Count > signs.Count / 8
                    && SameFields(overhead.Select(i => expected[i]).ToList(), overhead.Select(i => loaded[i]).ToList()) && overhead.All(i => SameMesh(expected[i], loaded[i])));
                Check("no post, footing or position moves while loading, on the ground or on a bridge", signs.Zip(loaded, (a, b) => a.Placement.Structure.Posts.SequenceEqual(b.Placement.Structure.Posts)
                    && a.Placement.Structure.FoundationDepth == b.Placement.Structure.FoundationDepth && a.Placement.Structure.FaceBottom == b.Placement.Structure.FaceBottom
                    && a.Placement.Position.Equals(b.Placement.Position) && a.Placement.Heading == b.Placement.Heading).All(e => e));
                var roadside = Enumerable.Range(0, signs.Count).Where(IsRoadside).ToList();
                Check($"the {roadside.Count} roadside signs stay as written and still cover their posts", roadside.All(i => ReferenceEquals(loaded[i].Placement, signs[i].Placement)
                    && new SignModelData(SignLayout.BuildFace(signs[i].Config), signs[i].Placement.Structure).Plates is var plates
                    && signs[i].Placement.Structure.Posts.All(p => p > plates.Min(b => b.Left) + 0.05f && p < plates.Max(b => b.Right) - 0.05f)));
                Check("loading twice changes nothing more", loaded.All(s => ReferenceEquals(s.Placement.FitFace(s.Config, SignLayout.BuildFace(s.Config)), s.Placement)));
                Check("configs are unchanged", expected.Zip(signs, (a, b) => a.Config.Equals(b.Config)).All(e => e));
            }
        }

        /// <summary>Eski sürüm verisi hiçbir bayt kaybetmeden bugünkü sürüme geçer. Gerçek kayıtlardan çıkarılan veriyle de çalışır.</summary>
        private static void CheckUpgrade(string name, byte[] data)
        {
            Console.WriteLine($"Upgrade of {name}:");
            var version = BitConverter.ToInt32(data, 0);
            Check($"the data is version {version}, older than the current one", version >= 1 && version < SignSaveFormat.SchemaVersion);
            var old = SignSaveFormat.Decode(data);
            Check($"{old.Signs.Count} of {BitConverter.ToInt32(data, 4)} signs read without problems",
                old.Version == version && old.Signs.Count == BitConverter.ToInt32(data, 4) && old.Problems.Count == 0 && !old.Unreadable);
            if (version == 1)
                Check("the fields of version 2 are empty", old.Signs.All(s => s.Config.PlaceName == "" && s.Config.Population == "" && s.Config.Elevation == "" && !s.Config.IsSettlementEnd
                    && s.Config.StructureFigure == StructureFigure.Tunnel && s.Config.StructureName == "" && s.Config.StructureLength == ""));
            if (version <= 2)
                Check("height, sideways and angle offsets are 0", old.Signs.All(s => s.Config.HeightOffset == 0 && s.Config.LateralOffset == 0 && s.Config.AngleOffset == 0));
            Check("the footing mode is Auto", old.Signs.All(s => s.Config.FootingMode == FootingMode.Auto));

            var upgraded = SignSaveFormat.Encode(old.Signs);
            List<byte[]> before = SplitSigns(data), after = SplitSigns(upgraded);
            // Sürüm 2: beş boş metin, bir mantıksal değer ve bir enum. Sürüm 3: üç tam sayı. Sürüm 4: kaide modu, kısa kaide, yükseltilmiş yol ve üç kot.
            var level = BitConverter.GetBytes(-0.2f);
            var empty = new byte[(version == 1 ? 7 : 0) + (version <= 2 ? 3 * sizeof(int) : 0) + 3].Concat(level).Concat(level).Concat(level).ToArray();
            Check("saving again keeps every old byte and only appends the empty new fields", BitConverter.ToInt32(upgraded, 0) == SignSaveFormat.SchemaVersion
                && before.Count == after.Count && before.Zip(after, (a, b) => b.SequenceEqual(a.Concat(empty))).All(e => e));
            var again = SignSaveFormat.Decode(upgraded);
            Check("the upgraded save holds the same signs", again.Version == SignSaveFormat.SchemaVersion && again.Problems.Count == 0 && SameFields(old.Signs, again.Signs));

            // Eski bir tabelaya ince ayar yapılınca eski baytları değişmez.
            old.Signs.ForEach(s => s.Config.FootingMode = FootingMode.Compact);
            Check("filling the new fields leaves the old bytes alone", before.Zip(SplitSigns(SignSaveFormat.Encode(old.Signs)), (a, b) => b.Take(a.Length).SequenceEqual(a)).All(e => e));
            Check("every sign can be drawn", old.Signs.All(s => new SignModelData(SignLayout.BuildFace(s.Config), s.Placement.Structure).Mesh.Positions.Count > 0));
        }

        private const int Version4Bytes = 3 + 3 * sizeof(float);

        private static void CheckOffsetLimits()
        {
            var data = SignSaveFormat.Encode(CreateGolden());
            var refused = Enumerable.Range(1, 3).All(i =>
            {
                var damaged = (byte[])data.Clone();
                BitConverter.GetBytes(1000000).CopyTo(damaged, data.Length - Version4Bytes - i * sizeof(int));
                var content = SignSaveFormat.Decode(damaged);
                return content.Signs.Count == 0 && content.Problems.Count == 1;
            });
            Check("absurd offsets are refused", refused);
        }

        /// <summary>Verideki tabelaların ham baytları.</summary>
        private static List<byte[]> SplitSigns(byte[] data)
        {
            var result = new List<byte[]>();
            for (var position = 8; position < data.Length;)
            {
                var length = BitConverter.ToInt32(data, position);
                result.Add(data.Skip(position + 4).Take(length).ToArray());
                position += 4 + length;
            }

            return result;
        }

        private static void CheckGolden()
        {
            Console.WriteLine("Stored samples:");
            foreach (var (version, text, expected) in new[] { (1, GoldenV1, CreateGolden()), (2, GoldenV2, CreateGoldenV2()), (3, GoldenV3, CreateGoldenV3()), (4, GoldenV4, CreateGoldenV4()) })
            {
                var stored = SignSaveFormat.Decode(Convert.FromBase64String(text));
                Check($"version {version} is still readable and its fields are unchanged", stored.Version == version && stored.Problems.Count == 0 && SameFields(expected, stored.Signs));
            }

            var written = Convert.ToBase64String(SignSaveFormat.Encode(CreateGoldenV4()));
            Check("the current version is still written the same way", SignSaveFormat.SchemaVersion == 4 && written == GoldenV4);
            if (written != GoldenV4)
                Console.WriteLine("      " + written);

            // Eski sürümün başlığıyla gelen yeni tabela yanlış yorumlanmaz.
            foreach (var (text, header, signs) in new[] { (GoldenV2, 1, 1), (GoldenV3, 2, 2), (GoldenV3, 1, 2), (GoldenV4, 3, 1) })
            {
                var mislabeled = Convert.FromBase64String(text);
                mislabeled[0] = (byte)header;
                Check($"new fields under a version {header} header are refused", SignSaveFormat.Decode(mislabeled).Problems.Count == signs);
            }
        }

        private static bool SameMesh(SignRecord a, SignRecord b)
        {
            Vec3[] Positions(SignRecord r) => new SignModelData(SignLayout.BuildFace(r.Config), r.Placement.Structure).Mesh.Positions.ToArray();
            return Positions(a).SequenceEqual(Positions(b));
        }

        private static void Compare(string path, object a, object b, List<string> differences, Dictionary<string, HashSet<string>> covered)
        {
            if (a == null || b == null || a is string || a.GetType().IsPrimitive || a.GetType().IsEnum)
            {
                if (!Equals(a, b))
                    differences.Add($"{path}: {a ?? "null"} != {b ?? "null"}");
                return;
            }

            if (a is IEnumerable list)
            {
                object[] x = list.Cast<object>().ToArray(), y = ((IEnumerable)b).Cast<object>().ToArray();
                if (x.Length != y.Length)
                    differences.Add($"{path}: {x.Length} != {y.Length} items");
                for (var i = 0; i < Math.Min(x.Length, y.Length); i++)
                    Compare($"{path}[{i}]", x[i], y[i], differences, covered);
                return;
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
            var type = a.GetType();
            var members = type.GetProperties(flags).Where(p => p.GetIndexParameters().Length == 0).Select(p => (p.Name, Read: (Func<object, object>)p.GetValue))
                .Concat(type.GetFields(flags).Select(f => (f.Name, Read: (Func<object, object>)f.GetValue)));
            foreach (var (name, read) in members)
            {
                // Türetilmiş ve kendine dönen özellikler (Vec3.Normalized, RoadProfile.ForwardLanes) veri değildir.
                if (type == typeof(Vec3) && name.Length > 1 || type == typeof(RoadProfile) && name.StartsWith("Forward"))
                    continue;
                // Ses bariyeri ve parsel bilgisi yalnızca öneri anında okunur; yerleşime etkisi RoadSurface.IsConfined ile kayıttadır.
                if (type == typeof(RoadProfile) && name == nameof(RoadProfile.Sides))
                    continue;

                object x = read(a), y = read(b);
                var key = $"{type.Name}.{name}";
                if (!covered.TryGetValue(key, out var values))
                    covered[key] = values = new HashSet<string>();
                // İç nesnelerin alanları kendi adlarıyla sayılır.
                var isLeaf = x == null || x is string || x.GetType().IsPrimitive || x.GetType().IsEnum;
                if (isLeaf || x is IEnumerable)
                    values.Add(isLeaf ? x?.ToString() ?? "null" : string.Join("|", ((IEnumerable)x).Cast<object>()));
                else
                    values.UnionWith(new[] { "object", type.Name });
                Compare($"{path}.{name}", x, y, differences, covered);
            }
        }

        private static void CheckEmptyAndUnknown()
        {
            Console.WriteLine("Empty and unknown data:");
            var empty = SignSaveFormat.Decode(SignSaveFormat.Encode(new List<SignRecord>()));
            Check("save without signs", empty.Signs.Count == 0 && empty.Problems.Count == 0 && !empty.Unreadable);
            var none = SignSaveFormat.Decode(new byte[0]);
            Check("save without any data", none.Signs.Count == 0 && none.Problems.Count == 0 && !none.Unreadable);

            foreach (var version in new[] { 5, 99, 0, -1, int.MaxValue })
            {
                var data = SignSaveFormat.Encode(CreateGolden());
                BitConverter.GetBytes(version).CopyTo(data, 0);
                var content = SignSaveFormat.Decode(data);
                Check($"version {version} is skipped and kept: {string.Join(" ", content.Problems)}", content.Signs.Count == 0 && content.Unreadable && content.Problems.Count == 1);
            }
        }

        private static void CheckDamage()
        {
            Console.WriteLine("Damaged data:");
            var signs = CreateSigns().Where((_, i) => i % 13 == 0).ToList();
            var data = SignSaveFormat.Encode(signs);

            var middle = (byte[])data.Clone();
            var second = 8 + 4 + BitConverter.ToInt32(data, 8);
            middle[second + 4] = 200; // İkinci tabelanın taşıyıcı tipi.
            var content = SignSaveFormat.Decode(middle);
            Check($"one damaged sign loses only itself: {string.Join(" ", content.Problems)}", content.Signs.Count == signs.Count - 1 && content.Problems.Count == 1 && !content.Unreadable
                && content.Signs[0].Config.Equals(signs[0].Config) && content.Signs[1].Config.Equals(signs[2].Config));

            var partial = Enumerable.Range(0, data.Length).Select(length => SignSaveFormat.Decode(data.Take(length).ToArray())).ToList();
            Check($"truncation at each of {data.Length} bytes is survived and reported", partial.Skip(1).All(c => c.Problems.Count > 0 && c.Signs.Count < signs.Count));

            var random = new Random(1);
            int rejected = 0, built = 0;
            for (var i = 0; i < 20000; i++)
            {
                var damaged = (byte[])data.Clone();
                for (var j = 0; j <= i % 3; j++)
                    damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
                content = SignSaveFormat.Decode(damaged);
                rejected += content.Problems.Count > 0 ? 1 : 0;

                // Kabul edilen değerler oyunda mesh üretimini de kilitlememeli.
                if (i % 100 != 0)
                    continue;
                foreach (var sign in content.Signs)
                {
                    var vertices = new SignModelData(SignLayout.BuildFace(sign.Config), sign.Placement.Structure).Mesh.Positions.Count;
                    if (vertices > 200000)
                        Check($"damaged sign has {vertices} vertices", false);
                    built++;
                }
            }

            Check($"20000 random corruptions never throw ({rejected} rejected, {built} accepted signs built)", rejected > 0 && built > 0);
        }

        /// <summary>Oyunun okuyucu ve yazıcı arayüzleri üzerinden zarf.</summary>
        private static void CheckBlock()
        {
            Console.WriteLine("Game stream:");
            var data = SignSaveFormat.Encode(CreateGolden());
            var stream = FakeStream.CreateWriter();
            SignSaveBlock.Write(stream.Writer, data);
            Check($"{data.Length} bytes written with an 8 byte header", stream.Bytes.Count == data.Length + 8);

            var reader = FakeStream.CreateReader(stream.Bytes);
            Check("read back unchanged", SignSaveBlock.TryRead(reader.Reader, out var read) && read.SequenceEqual(data));
            Check("the whole block is consumed, as the game requires", reader.Position == reader.Bytes.Count);

            var empty = FakeStream.CreateWriter();
            SignSaveBlock.Write(empty.Writer, new byte[0]);
            Check("an empty block is not zero sized, as the game requires", empty.Bytes.Count > 0 && SignSaveBlock.TryRead(FakeStream.CreateReader(empty.Bytes).Reader, out read) && read.Length == 0);

            foreach (var index in new[] { 0, 3, 5 })
            {
                var damaged = stream.Bytes.ToArray();
                damaged[index] ^= 0x7F;
                reader = FakeStream.CreateReader(damaged);
                Check($"damaged length byte {index} is refused before reading the data", !SignSaveBlock.TryRead(reader.Reader, out _) && reader.Position == 8);
            }
        }

        /// <summary>Oyun, sistem tipini kayda adıyla yazar ve SystemSerializer.DeserializeType ile arar; aynı adımlar burada yinelenir.</summary>
        private static void CheckTypeLookup(string modPath)
        {
            Console.WriteLine("Type lookup:");
            var mod = Assembly.Load(File.ReadAllBytes(modPath)); // Oyun da modu dosyadan değil baytlardan yükler.
            var type = mod.GetType("TurkishSignBuilder.Systems.SignSaveSystem", true);
            Check("SignSaveSystem is serializable with defaults", typeof(IDefaultSerializable).IsAssignableFrom(type) && !typeof(IJobSerializable).IsAssignableFrom(type));

            var table = type.GetCustomAttributes(typeof(FormerlySerializedAsAttribute), false).Cast<FormerlySerializedAsAttribute>().ToDictionary(a => a.oldName, _ => type);
            Console.WriteLine($"      {type.AssemblyQualifiedName}: {(Type.GetType(type.AssemblyQualifiedName) == type ? "found directly" : "found through the name table")}");
            Check("found with the current name", Find(type.AssemblyQualifiedName, table) == type);
            Check("found after the mod version changes", Find("TurkishSignBuilder.Systems.SignSaveSystem, TurkishSignBuilder, Version=9.8.7.6, Culture=neutral, PublicKeyToken=null", table) == type);
            Check("without the mod the game finds nothing and skips the block", Find("Missing.System, MissingMod, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null", table) == null);

            Check("no entity component or buffer types in the mod", !mod.GetTypes().Any(t => t.GetInterfaces().Any(i => i.FullName != null
                && (i.FullName.StartsWith("Unity.Entities.IComponentData") || i.FullName.StartsWith("Unity.Entities.IBufferElementData") || i.FullName.StartsWith("Unity.Entities.ISharedComponentData")))));
        }

        private static Type Find(string name, Dictionary<string, Type> table)
        {
            var result = Type.GetType(name);
            while (result == null && !table.TryGetValue(name, out result) && name.LastIndexOf(',') >= 0)
                name = name.Substring(0, name.LastIndexOf(','));
            return result;
        }

        private static void Check(string title, bool passed)
        {
            s_Checks++;
            Console.WriteLine((passed ? "  ok   " : " FAIL  ") + title);
            if (!passed)
                s_Failures++;
        }
    }
}
