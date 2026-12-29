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
    /// Kullanım: MonoCheck SaveCheck.exe TurkishSignBuilder.dll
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

        private static int s_Failures;
        private static int s_Checks;

        private static int Main(string[] args)
        {
            try
            {
                Console.WriteLine("Runtime: " + (Type.GetType("Mono.Runtime") != null ? "Mono" : ".NET Framework"));
                CheckRoundTrip();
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

        private static List<SignConfig> CreateConfigs()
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
            return new List<SignConfig> { portal, exit, SignConfig.CreateDefault(), new SignConfig { RoadCode = "", LaneCount = 1 } };
        }

        private static List<SignRecord> CreateSigns()
        {
            var twoWay = new RoadProfile(-12.25f, 11.5f, new[] { new RoadLane(-5.2f, 3.5f, false), new RoadLane(1.75f, 3.5f, true), new RoadLane(5.25f, 3, true) });
            var oneWay = RoadProfile.CreateDefault(4);
            var signs = new List<SignRecord>();
            foreach (var config in CreateConfigs())
            {
                foreach (CarrierType carrier in Enum.GetValues(typeof(CarrierType)))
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
            var config = CreateConfigs()[0];
            config.Carrier = CarrierType.FullGantry;
            var road = new RoadProfile(-9, 9, new[] { new RoadLane(-3, 3.5f, false), new RoadLane(3, 3.5f, true) });
            var structure = SignStructure.Restore(CarrierType.FullGantry, new[] { -9.9f, 9.9f }, 1.25f, 0.35f, 5.5f, 2.3f);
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

            var golden = CreateGolden();
            differences.Clear();
            var stored = SignSaveFormat.Decode(Convert.FromBase64String(GoldenV1));
            Check("the stored version 1 sample is still readable", stored.Signs.Count == 1 && stored.Problems.Count == 0);
            if (stored.Signs.Count == 1)
            {
                Compare("Config", golden[0].Config, stored.Signs[0].Config, differences, covered);
                Compare("Placement", golden[0].Placement, stored.Signs[0].Placement, differences, covered);
            }

            differences.ForEach(d => Console.WriteLine("      " + d));
            Check("its fields are unchanged", differences.Count == 0);
            if (SignSaveFormat.SchemaVersion == 1)
                Check("version 1 is still written the same way", Convert.ToBase64String(SignSaveFormat.Encode(golden)) == GoldenV1);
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

            foreach (var version in new[] { 2, 99, 0, -1, int.MaxValue })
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
