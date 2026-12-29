using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Rendering;
using TurkishSignBuilder.Systems;

namespace TurkishSignBuilder.Tools
{
    /// <summary>
    /// Yüzlerce tabelalı şehir: kayıt boyutu ve süresi, yüklemede doku ve mesh paylaşımı, her işlemden sonra sızıntı denetimi.
    /// Unity nesnelerinin yerini, oluşturulup yok edilişi sayılan sahte kaynaklar tutar; SharedCache modun kendisidir.
    /// </summary>
    internal static class CityChecks
    {
        private static Action<string, bool> s_Check;
        private static int s_Created, s_Destroyed;

        /// <summary>SignAppearance'ın karşılığı; dokuları gerçekten çizer, yalnızca GPU'ya göndermez.</summary>
        private sealed class FakeAppearance : SharedResource
        {
            public readonly SignFace Face;
            public readonly long TextureBytes;
            private bool m_Destroyed;

            public FakeAppearance(SignConfig config, bool rasterize)
            {
                s_Created++;
                Face = SignLayout.BuildFace(config);
                if (rasterize)
                    TextureBytes = Face.Plates.Select(p => p.Rasterize()).Sum(b => b.Rgba.LongLength * 4 / 3); // Mip zinciriyle.
            }

            protected override void Destroy()
            {
                if (m_Destroyed)
                    throw new InvalidOperationException("textures destroyed twice");
                m_Destroyed = true;
                s_Destroyed++;
            }
        }

        /// <summary>SignModel'in karşılığı.</summary>
        private sealed class FakeModel : SharedResource
        {
            public readonly FakeAppearance Appearance;
            public readonly SignStructure Structure;

            public FakeModel(FakeAppearance appearance, SignStructure structure, bool build)
            {
                s_Created++;
                Appearance = appearance;
                Structure = structure;
                if (build)
                    new SignModelData(appearance.Face, structure);
                appearance.Acquire();
            }

            protected override void Destroy()
            {
                s_Destroyed++;
                Appearance.Release();
            }
        }

        /// <summary>SignRenderSystem ile aracın kaynak kullanımı, aynı sırayla.</summary>
        private sealed class City
        {
            public sealed class Sign
            {
                public SignConfig Config;
                public SignPlacement Placement;
                public FakeModel Model;
            }

            public readonly SharedCache<SignConfig, FakeAppearance> Appearances = new SharedCache<SignConfig, FakeAppearance>();
            public readonly SharedCache<(FakeAppearance, SignStructure), FakeModel> Models = new SharedCache<(FakeAppearance, SignStructure), FakeModel>();
            public readonly List<Sign> Signs = new List<Sign>();
            private readonly bool m_Build;
            private Sign m_Ghost;

            public City(bool build) => m_Build = build;

            private FakeModel CreateModel(SignConfig config, SignStructure structure)
            {
                var appearance = Appearances.Acquire(config.CreateFaceKey(), () => new FakeAppearance(config, m_Build));
                var model = Models.Acquire((appearance, structure), () => new FakeModel(appearance, structure, m_Build));
                appearance.Release();
                return model;
            }

            public void Add(SignConfig config, SignPlacement placement) => Signs.Add(new Sign { Config = config, Placement = placement, Model = CreateModel(config, placement.Structure) });

            public void Hover(SignConfig config, SignPlacement placement)
            {
                var next = new Sign { Config = config, Placement = placement, Model = CreateModel(config, placement.Structure) };
                HideGhost();
                m_Ghost = next;
            }

            public void HideGhost()
            {
                m_Ghost?.Model.Release();
                m_Ghost = null;
            }

            public void PlaceGhost()
            {
                if (m_Ghost == null)
                    return;
                m_Ghost.Model.Acquire();
                Signs.Add(new Sign { Config = m_Ghost.Config, Placement = m_Ghost.Placement, Model = m_Ghost.Model });
            }

            public void Change(int index, SignConfig config, SignPlacement placement)
            {
                var model = CreateModel(config, placement.Structure);
                Signs[index].Model.Release();
                Signs[index] = new Sign { Config = config, Placement = placement, Model = model };
            }

            public void Remove(int index)
            {
                Signs[index].Model.Release();
                Signs.RemoveAt(index);
            }

            public void Clear()
            {
                HideGhost();
                Signs.ForEach(s => s.Model.Release());
                Signs.Clear();
            }

            /// <summary>Bellekteki kaynaklar tam olarak haritadakilerin kullandıkları mı?</summary>
            public bool IsExact()
            {
                var used = Signs.Concat(m_Ghost == null ? new Sign[0] : new[] { m_Ghost }).ToList();
                return Models.Count == used.Select(s => s.Model).Distinct().Count()
                    && Appearances.Count == used.Select(s => s.Model.Appearance).Distinct().Count()
                    && s_Created - s_Destroyed == Models.Count + Appearances.Count
                    && used.All(s => s.Model.Structure.Equals(s.Placement.Structure));
            }
        }

        public static void Run(Action<string, bool> check)
        {
            s_Check = check;
            CheckFaceKeys();
            CheckLargeCity();
            CheckRandomEditing();
            CheckFailures();
        }

        private static List<SignConfig> CreateDesigns()
        {
            var designs = Enum.GetValues(typeof(BuiltInPreset)).Cast<BuiltInPreset>().Select(SignPresets.Create).ToList();
            designs.Add(SignConfig.CreateDefault());
            foreach (var name in new[] { "Kartal", "Pendik", "Tuzla", "Gebze" })
            {
                var exit = SignPresets.Create(BuiltInPreset.StateRoadExit);
                exit.Destinations = new List<string> { name };
                designs.Add(exit);
            }

            return designs;
        }

        private static SignPlacement Place(SignConfig config, int i)
        {
            // Düz bir ana yol: aynı kesit, değişen konum. Her beşinci tabela eğimde, yani daha derin pabuçludur.
            var site = SignSite.OnRoad(RoadProfile.CreateDefault(3), false, false, new Vec3(i * 80, 500, i * 3), 90);
            return SignPlacement.Create(site, config, SignLayout.BuildFace(config), _ => i % 5 == 0 ? 498.2f : 500);
        }

        /// <summary>
        /// Anahtar eşitse çizim de aynı olmalı: anahtardan ve asıl config'den çizilen görsel bayt bayt aynıdır, görseli
        /// değiştiren her alan anahtarı da değiştirir.
        /// </summary>
        private static void CheckFaceKeys()
        {
            Console.WriteLine("Face keys:");
            var designs = CreateDesigns().Take(6).ToList();
            designs.Add(new SignConfig { Template = SignTemplate.ExitDiverge, SubBoxTheme = RoadTheme.HighwayGreen, SubPanelRoadCode = "O-4", Destinations = { "Moda" } });
            byte[] Draw(SignConfig config) => SignRenderer.Render(config, 300, 130).Rgba;
            s_Check("the key alone draws the same picture", designs.All(d => Draw(d).SequenceEqual(Draw(d.CreateFaceKey()))));

            int changed = 0, shared = 0;
            var missed = new List<string>();
            foreach (var design in designs)
            {
                var picture = Draw(design);
                foreach (var property in typeof(SignConfig).GetProperties().Where(p => p.CanWrite))
                {
                    var next = design.Clone();
                    var value = property.GetValue(next);
                    property.SetValue(next, value is string text ? text + "7" : value is bool flag ? !flag
                        : value is List<string> list ? list.Concat(new[] { "Ek 7" }).ToList()
                        : value is List<SignPanelConfig> panels ? panels.Concat(new[] { new SignPanelConfig { JunctionNo = "K7" } }).ToList()
                        : value is int number ? (object)(number == 1 ? 2 : 1)
                        : Enum.ToObject(property.PropertyType, (Convert.ToInt32(value) + 1) % 3));
                    var sameKey = next.CreateFaceKey().Equals(design.CreateFaceKey());
                    var samePicture = Draw(next).SequenceEqual(picture);
                    changed += sameKey ? 0 : 1;
                    shared += sameKey ? 1 : 0;
                    if (sameKey && !samePicture)
                        missed.Add($"{design.Template}.{property.Name}");
                }
            }

            s_Check($"every visible change gets its own textures ({changed} changes), invisible ones share ({shared}) {string.Join(", ", missed)}", missed.Count == 0 && changed > 20 && shared > 20);
        }

        private static void CheckLargeCity()
        {
            const int count = 500;

            Console.WriteLine($"City with {count} signs:");
            var designs = CreateDesigns();
            var records = new List<SignRecord>();
            for (var i = 0; i < count; i++)
            {
                // Kopyaların kullanılmayan taslak alanları ve ince ayarı farklı olabilir; görüntüleri aynıdır.
                var config = designs[i % designs.Count].Clone();
                config.SetOffsets(0, i % 7 * 5, i % 3);
                if (config.Template != SignTemplate.Settlement)
                    config.PlaceName = "Taslak " + i;
                records.Add(new SignRecord(config, Place(config, i)));
            }

            var watch = Stopwatch.StartNew();
            var data = SignSaveFormat.Encode(records);
            var saving = watch.ElapsedMilliseconds;
            watch.Restart();
            var content = SignSaveFormat.Decode(data);
            var reading = watch.ElapsedMilliseconds;
            s_Check($"saved in {saving} ms and read in {reading} ms, {data.Length / 1024} KB ({data.Length / count} bytes per sign)",
                content.Signs.Count == count && content.Problems.Count == 0 && saving + reading < 2000 && data.Length < count * 1000);
            s_Check("every sign comes back unchanged", records.Zip(content.Signs, (a, b) => a.Config.Equals(b.Config) && a.Placement.Structure.Equals(b.Placement.Structure)).All(e => e));

            s_Created = s_Destroyed = 0;
            var city = new City(build: true);
            watch.Restart();
            content.Signs.ForEach(s => city.Add(s.Config, s.Placement));
            var shared = city.Signs.Select(s => s.Model.Appearance).Distinct().Sum(a => a.TextureBytes) >> 20;
            var separate = city.Signs.Sum(s => s.Model.Appearance.TextureBytes) >> 20;
            s_Check($"{count} signs built in {watch.ElapsedMilliseconds} ms share {city.Appearances.Count} texture sets and {city.Models.Count} meshes: {shared} MB of textures instead of {separate} MB",
                city.Appearances.Count == designs.Count && city.Models.Count <= 2 * designs.Count && city.IsExact());

            // Tek tabela düzenlenince diğerleri eski dokusunda kalır; sonuncusu gidince doku da gider.
            var edited = designs[0].Clone();
            edited.EditPanel(0, p => p.ExitDistance = "900 m");
            var before = s_Created;
            city.Change(0, edited, Place(edited, 0));
            s_Check("editing one copy creates one texture set and one mesh", s_Created == before + 2 && city.IsExact());
            var tuned = edited.Clone();
            tuned.SetOffsets(0, 500, 5);
            city.Change(0, tuned, Place(tuned, 0));
            s_Check("moving it sideways and turning it creates nothing", s_Created == before + 2 && city.IsExact());
            city.Remove(0);
            s_Check("deleting it destroys them at once", s_Destroyed == 2 && city.IsExact());
            city.Clear();
            s_Check($"leaving the city destroys everything ({s_Created} created, {s_Destroyed} destroyed)", s_Created == s_Destroyed && city.Appearances.Count + city.Models.Count == 0);
            s_Check("the safety net finds nothing left", city.Models.DestroyAll() + city.Appearances.DestroyAll() == 0);
        }

        private static void CheckRandomEditing()
        {
            const int steps = 20000;

            var random = new Random(7);
            var designs = CreateDesigns();
            var placements = designs.Select(d => Enumerable.Range(0, 10).Select(i => Place(d, i)).ToList()).ToList();
            s_Created = s_Destroyed = 0;
            var city = new City(build: false);
            int most = 0, wrong = 0;
            for (var step = 0; step < steps; step++)
            {
                var design = random.Next(designs.Count);
                var config = designs[design];
                var placement = placements[design][random.Next(10)];
                var index = random.Next(Math.Max(city.Signs.Count, 1));
                switch (random.Next(9))
                {
                    case 0: case 1: city.Hover(config, placement); break;
                    case 2: case 3: city.PlaceGhost(); break;
                    case 4: city.Add(config, placement); break;
                    case 5: case 6: if (city.Signs.Count > 0) city.Change(index, config, placement); break;
                    case 7: if (city.Signs.Count > 0) city.Remove(index); break;
                    default: if (random.Next(100) == 0) city.Clear(); else city.HideGhost(); break;
                }

                most = Math.Max(most, city.Signs.Count);
                wrong += city.IsExact() ? 0 : 1;
            }

            city.Clear();
            s_Check($"{steps} random placements, edits, deletions and city changes (up to {most} signs) never leak or free too early", wrong == 0 && most > 100 && s_Created == s_Destroyed);
        }

        private static void CheckFailures()
        {
            s_Created = s_Destroyed = 0;
            var cache = new SharedCache<SignConfig, FakeAppearance>();
            var key = SignConfig.CreateDefault().CreateFaceKey();
            var failed = false;
            try
            {
                cache.Acquire(key, () => throw new InvalidOperationException());
            }
            catch (InvalidOperationException)
            {
                failed = true;
            }

            var first = cache.Acquire(key, () => new FakeAppearance(key, false));
            s_Check("a failed creation leaves nothing behind and can be retried", failed && cache.Count == 1 && s_Created == 1);
            cache.Acquire(key, () => throw new InvalidOperationException());
            var left = cache.DestroyAll();
            first.Release();
            first.Release();
            s_Check("resources that were never released are destroyed once by the safety net", left == 1 && cache.Count == 0 && s_Destroyed == 1);
            var second = cache.Acquire(key, () => new FakeAppearance(key, false));
            first.Release();
            s_Check("a late release does not touch the resource created afterwards", cache.Count == 1 && second != first && s_Destroyed == 1);
        }
    }
}
