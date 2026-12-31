using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Rendering;

namespace TurkishSignBuilder.Tools
{
    /// <summary>
    /// 3D taşıyıcı ve plaka geometrisini oyunu açmadan doğrular. Kullanım: GeometryCheck [--render klasör [taşıyıcı]]
    /// --render verilirse her senaryo önden ve arkadan PNG olarak da çizilir. Taşıyıcı adı yalnızca çizimi daraltır;
    /// her taşıyıcı ayrı süreçte aynı anda çizdirilebilir.
    /// </summary>
    internal static partial class Program
    {
        private const float Tolerance = 0.011f; // Yerleşim ölçüleri santimetreye yuvarlanır.

        private static int s_Failures;
        private static int s_Checks;

        private static int Main(string[] args)
        {
            try
            {
                Console.WriteLine("Runtime: " + (Type.GetType("Mono.Runtime") != null ? "Mono" : ".NET Framework"));
                var output = args.Length > 1 && args[0] == "--render" ? args[1] : null;
                CheckPlacement();
                CheckWideRoads();
                CheckPicking();
                CheckGround();
                CheckFineTuning();
                CheckElevated();
                CheckStreets();
                CheckRoadMarker();
                var carrier = output != null && args.Length > 2 ? args[2] + "_" : string.Empty;
                foreach (var scenario in CreateScenarios())
                    CheckModel(scenario, scenario.Name.StartsWith(carrier) ? output : null);
                CheckTextureOrientation();
            }
            catch (Exception exception)
            {
                Console.WriteLine("FAILED: " + exception);
                return 1;
            }

            Console.WriteLine(s_Failures == 0 ? $"ALL PASSED ({s_Checks} checks)" : $"{s_Failures} of {s_Checks} FAILED");
            return s_Failures == 0 ? 0 : 1;
        }

        private sealed class Scenario
        {
            public string Name;
            public SignConfig Config;
            public SignFace Face;
            public SignStructure Structure;
        }

        // Kesitler: (sol kenar, sağ kenar, şeritler). Yol ekseni 0, gidiş yönü +Z.
        private static RoadProfile OneWay(int lanes) => RoadProfile.CreateDefault(lanes);

        /// <summary>Oyundaki iki şeritli yolun köprüsü: kaldırımlı 14 m tabliye (6B testindeki kayıttan).</summary>
        private static readonly RoadProfile s_Deck14 = new RoadProfile(-7, 7, new[] { new RoadLane(-1.5f, 3, false), new RoadLane(1.5f, 3, true) }, new RoadSurface(true, 0, 0, -0.2f));

        /// <summary>Oyundaki dört şeritli yolun köprüsü: 22 m.</summary>
        private static readonly RoadProfile s_Deck22 = new RoadProfile(-11, 11, new[]
        {
            new RoadLane(-5.5f, 3, false), new RoadLane(-2.5f, 3, false), new RoadLane(2.5f, 3, true), new RoadLane(5.5f, 3, true),
        }, new RoadSurface(true, 0, 0, -0.2f));

        /// <summary>Kaldırımsız, dar banketli tek yönlü otoyol köprüsü.</summary>
        private static readonly RoadProfile s_DeckHighway = new RoadProfile(-5.75f, 5.75f, Enumerable.Range(0, 3).Select(i => new RoadLane(-3.5f + i * 3.5f, 3.5f, true)), new RoadSurface(true, -0.2f, -0.2f, -0.2f));

        /// <summary>Refüjlü geniş köprü: 2 + 2 şerit, 4 m refüj.</summary>
        private static readonly RoadProfile s_DeckDivided = new RoadProfile(-12, 12, Divided(2, 4).Lanes, new RoadSurface(true, 0, 0, -0.2f));

        private static RoadProfile Divided(int lanes, float median)
        {
            float inner = median / 2, outer = inner + lanes * 3.5f + 1;
            return new RoadProfile(-outer, outer, Enumerable.Range(0, lanes).SelectMany(i => new[]
            {
                new RoadLane(inner + (i + 0.5f) * 3.5f, 3.5f, true),
                new RoadLane(-inner - (i + 0.5f) * 3.5f, 3.5f, false),
            }));
        }

        private static SignConfig Portal(params SignPanelConfig[] panels)
        {
            var config = new SignConfig { Template = SignTemplate.LaneOverhead };
            config.SetPanels(panels);
            return config;
        }

        private static SignPanelConfig Panel(int span, RoadTheme theme, ArrowType arrow, string code, string destination, string junction = "")
        {
            return new SignPanelConfig
            {
                LaneSpan = span, Theme = theme, ArrowType = arrow, JunctionNo = junction,
                Blocks = { new SignContentBlock { RoadCode = code, Destinations = { destination } } },
            };
        }

        private static readonly SignConfig s_FourPanels = Portal(
            Panel(1, RoadTheme.HighwayGreen, ArrowType.DownLane, "O-4 E80", "Ankara"),
            Panel(1, RoadTheme.StateRoadBlue, ArrowType.DownLane, "D.100", "Kartal"),
            Panel(1, RoadTheme.StateRoadBlue, ArrowType.ExitRight, "D.575", "Gebze", "K5"),
            Panel(1, RoadTheme.UrbanWhite, ArrowType.ExitRight, "", "Şişli", "K8"));

        private static readonly SignConfig s_TwoPanels = Portal(
            Panel(2, RoadTheme.StateRoadBlue, ArrowType.DownLane, "D.100", "Kadıköy | Kartal"),
            Panel(1, RoadTheme.HighwayGreen, ArrowType.ExitRight, "O-4", "Ankara", "K8"));

        /// <summary>Oyunda bozuk görünen hayaletin tasarımı: beyaz levhada mavi kutu.</summary>
        private static readonly SignConfig s_UrbanBox = Portal(new SignPanelConfig
        {
            LaneSpan = 1, Theme = RoadTheme.UrbanWhite, ArrowType = ArrowType.RightTurn,
            Blocks = { new SignContentBlock { BoxTheme = RoadTheme.StateRoadBlue, Destinations = { "Jamesport", "Barnegat Light", "Woburn" } } },
        });

        private static readonly SignConfig s_Single = Portal(Panel(2, RoadTheme.HighwayGreen, ArrowType.DownLane, "O-4 E80", "Ankara"));

        private static readonly SignConfig s_Exit = new SignConfig
        {
            Theme = RoadTheme.HighwayGreen, Template = SignTemplate.ExitDiverge, ExitNumber = "K4", RoadCode = "O-7", Destinations = { "Kınalı" },
            SubBoxTheme = RoadTheme.StateRoadBlue, SubPanelRoadCode = "D.100", SubPanelDestinations = { "Silivri" },
        };

        private static readonly SignConfig s_RoadsideExit = new SignConfig
        {
            Theme = RoadTheme.StateRoadBlue, Template = SignTemplate.ExitDiverge, ExitNumber = "K12", ExitDistance = "500 m", Destinations = { "Göztepe" },
        };

        private static readonly SignConfig s_Settlement = new SignConfig { Template = SignTemplate.Settlement, PlaceName = "Ankara", Population = "5864049", Elevation = "938" };
        private static readonly SignConfig s_SettlementEnd = new SignConfig { Template = SignTemplate.Settlement, PlaceName = "Nallıhan", IsSettlementEnd = true };

        private static readonly SignConfig s_Tunnel = new SignConfig
        {
            Theme = RoadTheme.HighwayGreen, Template = SignTemplate.StructureInfo, StructureName = "Hereke Tüneli", StructureLength = "1250",
        };

        private static readonly SignConfig s_Bridge = new SignConfig
        {
            Template = SignTemplate.StructureInfo, StructureFigure = StructureFigure.Bridge, StructureName = "15 Temmuz Şehitler Köprüsü", StructureLength = "1560",
        };

        private static readonly SignConfig s_Viaduct = new SignConfig
        {
            Theme = RoadTheme.TouristBrown, Template = SignTemplate.StructureInfo, StructureFigure = StructureFigure.None, StructureName = "Ortaköy Viyadüğü",
        };

        private static SignConfig Distance => SignConfig.CreateDefault();

        private static IEnumerable<Scenario> CreateScenarios()
        {
            var configs = new Dictionary<string, SignConfig>
            {
                ["UrbanBox"] = s_UrbanBox, ["FourPanels"] = s_FourPanels, ["TwoPanels"] = s_TwoPanels, ["Single"] = s_Single,
                ["Lanes41"] = s_WidePortals["4+1"], ["Lanes6"] = s_WidePortals["6"], ["Exit"] = s_Exit, ["RoadsideExit"] = s_RoadsideExit, ["Distance"] = Distance,
                ["Settlement"] = s_Settlement, ["SettlementEnd"] = s_SettlementEnd, ["Tunnel"] = s_Tunnel, ["Bridge"] = s_Bridge, ["Viaduct"] = s_Viaduct,
            };
            var roads = new Dictionary<string, RoadProfile>
            {
                ["OneWay4"] = OneWay(4), ["Divided3"] = Divided(3, 4), ["Undivided1"] = Divided(1, 0), ["OneWay5"] = OneWay(5), ["Wide6"] = OneWay(6),
                ["Deck14"] = s_Deck14, ["DeckHighway"] = s_DeckHighway,
            };

            foreach (CarrierType carrier in Enum.GetValues(typeof(CarrierType)))
            {
                foreach (var config in configs)
                {
                    var face = SignLayout.BuildFace(config.Value);
                    foreach (var road in roads)
                    {
                        var structure = SignStructure.ForRoad(carrier, face, road.Value, false);
                        if (road.Value.Surface.IsConfined && structure.Posts.Count > 0)
                            structure = structure.WithCompactFooting(-road.Value.Surface.Right, true);
                        yield return new Scenario { Name = $"{carrier}_{config.Key}_{road.Key}", Config = config.Value, Face = face, Structure = structure };
                    }

                    yield return new Scenario
                    {
                        Name = $"{carrier}_{config.Key}_Flipped", Config = config.Value, Face = face,
                        Structure = SignStructure.ForRoad(carrier, face, roads["Divided3"], false).Mirrored().WithGroundDrop(2.3f),
                    };
                    yield return new Scenario
                    {
                        Name = $"{carrier}_{config.Key}_Free", Config = config.Value, Face = face,
                        Structure = SignStructure.Freestanding(carrier, face, config.Value.LaneCount),
                    };
                }
            }
        }

        private static void CheckModel(Scenario scenario, string output)
        {
            var name = scenario.Name;
            var structure = scenario.Structure;
            var model = new SignModelData(scenario.Face, structure);
            var mesh = model.Mesh;
            var before = s_Failures;

            // Köşe, normal ve UV geçerliliği.
            Check(name, "arrays have equal length", mesh.Positions.Count == mesh.Normals.Count && mesh.Positions.Count == mesh.Uvs.Count);
            Check(name, "all numbers are finite", mesh.Positions.Concat(mesh.Normals).All(IsFinite));
            Check(name, "normals are unit length", mesh.Normals.All(n => Math.Abs(n.Length - 1) < 1e-3f));
            Check(name, "uvs are inside [0, 1]", mesh.Uvs.All(uv => uv.U >= 0 && uv.U <= 1 && uv.V >= 0 && uv.V <= 1));
            Check(name, "one submesh per plate plus steel and concrete", mesh.Submeshes.Count == SignModelData.FirstPlateSubmesh + scenario.Face.Plates.Count);

            var triangles = mesh.Submeshes.SelectMany(t => t).ToList();
            Check(name, "triangle indices are valid", triangles.Count % 3 == 0 && triangles.All(i => i >= 0 && i < mesh.Positions.Count));
            var hasConcrete = structure.Carrier != CarrierType.BridgeMount;
            Check(name, "every submesh has triangles, concrete only under posts", mesh.Submeshes.Select((t, i) => t.Count > 0 == (i != SignModelData.ConcreteSubmesh || hasConcrete)).All(ok => ok));
            var degenerate = 0;
            var inverted = 0;
            for (var i = 0; i < triangles.Count; i += 3)
            {
                Vec3 a = mesh.Positions[triangles[i]], b = mesh.Positions[triangles[i + 1]], c = mesh.Positions[triangles[i + 2]];
                var cross = Vec3.Cross(b - a, c - a);
                if (cross.Length < 1e-7f)
                    degenerate++;
                else if (Vec3.Dot(cross, mesh.Normals[triangles[i]]) <= 0 || Vec3.Dot(cross, mesh.Normals[triangles[i + 2]]) <= 0)
                    inverted++;
            }

            Check(name, $"no degenerate triangles ({degenerate})", degenerate == 0);
            Check(name, $"clockwise winding matches the normals ({inverted})", inverted == 0);

            CheckPlates(name, scenario, model);
            CheckBounds(name, scenario, model);
            CheckHitBoxes(name, model);

            if (s_Failures == before)
                Console.WriteLine($"  ok   {name}: {mesh.Positions.Count} vertices, {structure}");
            if (output != null)
                Render(scenario, model, output);
        }

        private static void CheckPlates(string name, Scenario scenario, SignModelData model)
        {
            var mesh = model.Mesh;
            var structure = scenario.Structure;
            for (var i = 0; i < model.Plates.Count; i++)
            {
                var plate = model.Plates[i];
                var source = scenario.Face.Plates[i];
                var corners = mesh.Submeshes[SignModelData.FirstPlateSubmesh + i].Distinct().ToList();

                Check(name, $"plate {i} faces the driver", corners.All(c => mesh.Normals[c].Z < -0.999f));
                // Sürücü +Z'ye bakar: sağı +X. Yazı aynalanmamalı ve baş aşağı durmamalı.
                Check(name, $"plate {i} texture is upright and not mirrored", corners.All(c =>
                    Near(mesh.Positions[c].X, plate.Left + mesh.Uvs[c].U * plate.Width) && Near(mesh.Positions[c].Y, plate.Bottom + mesh.Uvs[c].V * plate.Height)));
                Check(name, $"plate {i} keeps the texture aspect ratio", Math.Abs(plate.Width / plate.Height - source.Width / source.Height) < 0.01);
                Check(name, $"plate {i} is 6-8 cm thick", plate.Back - plate.Front >= 0.06f && plate.Back - plate.Front <= 0.08f);

                // Plakanın arkası ile kiriş arasını bağlantı profili doldurur.
                var gap = model.BeamFront - plate.Back;
                Check(name, $"plate {i} sits {gap:0.00} m in front of the beam", gap > 0.02f && gap < 0.15f);
            }

            var panels = model.Plates.Where(p => !p.IsJunctionPlaque).ToList();
            var isStructure = scenario.Config.Template == SignTemplate.StructureInfo;
            if (isStructure)
            {
                CheckLengthPanel(name, model, panels, structure);
            }
            else
            {
                for (var i = 1; i < panels.Count; i++)
                    Check(name, $"gap between panels {i - 1} and {i}", Math.Abs(panels[i].Left - panels[i - 1].Right - KgmStandard.PortalGap * structure.Scale) < 1e-3);
                Check(name, "panels share the bottom edge", panels.All(p => Near(p.Bottom, structure.FaceBottom)));
            }

            foreach (var plaque in model.Plates.Where(p => p.IsJunctionPlaque))
            {
                var owner = panels.Single(p => Near(p.Left, plaque.Left));
                Check(name, "junction plaque stands just above its panel", plaque.Bottom > owner.Top && plaque.Bottom - owner.Top < 0.1f && plaque.Right <= owner.Right);
            }

            var expected = scenario.Config.Template == SignTemplate.LaneOverhead
                ? scenario.Config.GetLanePanels().Count + scenario.Config.GetLanePanels().Count(p => p.JunctionNo.Length > 0)
                : isStructure ? 1 + (scenario.Config.StructureLength.Length > 0 ? 1 : 0)
                : 1 + (scenario.Config.Template == SignTemplate.ExitDiverge && scenario.Config.ExitNumber.Length > 0 ? 1 : 0);
            Check(name, $"{expected} separate plates", model.Plates.Count == expected);
        }

        /// <summary>Uzunluk paneli isim levhasının hemen altında, aynı genişliktedir ve onun profillerine asılıdır.</summary>
        private static void CheckLengthPanel(string name, SignModelData model, List<PlateBox> panels, SignStructure structure)
        {
            var lowest = panels[panels.Count - 1];
            Check(name, "the lowest plate defines the clearance", Near(lowest.Bottom, structure.FaceBottom));
            if (panels.Count == 1)
                return;

            var main = panels[0];
            Check(name, "length panel is just below the name plate and as wide", Near(lowest.Left, main.Left) && Near(lowest.Right, main.Right)
                && main.Bottom > lowest.Top && main.Bottom - lowest.Top < 0.05f);
            foreach (var side in new[] { -0.3f, 0.3f })
            {
                var x = (main.Left + main.Right) / 2 + side * main.Width;
                var bracket = model.Mesh.Positions.Where(p => Math.Abs(p.X - x) < 0.05f && Math.Abs(p.Z - main.Back) < 1e-4).ToList();
                Check(name, "one bracket carries both plates", bracket.Min(p => p.Y) < lowest.Bottom + 0.11f && bracket.Max(p => p.Y) > main.Top - 0.11f);
            }
        }

        private static void CheckBounds(string name, Scenario scenario, SignModelData model)
        {
            var structure = scenario.Structure;
            var positions = model.Mesh.Positions;
            float minX = positions.Min(p => p.X), maxX = positions.Max(p => p.X), minY = positions.Min(p => p.Y), maxY = positions.Max(p => p.Y);
            float left = model.Plates.Min(p => p.Left), right = model.Plates.Max(p => p.Right), top = model.Plates.Max(p => p.Top);
            var panels = model.Plates.Where(p => !p.IsJunctionPlaque).ToList();

            if (structure.Posts.Count > 0)
                Check(name, $"foundation reaches {structure.FoundationDepth} m below the road", Near(minY, -structure.FoundationDepth)
                    && (structure.IsCompact ? structure.FoundationDepth <= 0.36f : structure.FoundationDepth >= 0.8f));
            Check(name, "depth stays below 2 m", positions.Max(p => p.Z) - positions.Min(p => p.Z) < 2);

            // Dar tabliyede yol kenarı levhası direğine göre dışa kayabilir; ayrıntısı CheckElevated'dadır.
            var onDeck = scenario.Name.Contains("_Deck");
            var overhead = structure.Carrier != CarrierType.TwinPost && structure.Carrier != CarrierType.SinglePost;
            if (overhead)
            {
                Check(name, "5.5 m clearance", Near(panels.Min(p => p.Bottom), 5.5f));
                // Kirişin tamamı da gabarinin üstünde olmalı: ayaklardan uzaktaki en alçak nokta.
                var beam = positions.Where(p => structure.Posts.All(x => Math.Abs(p.X - x) > 1)).Min(p => p.Y);
                Check(name, $"nothing hangs below the clearance ({beam:0.00})", beam >= 5.5f - Tolerance);
                // Tek şeritli yolun üstüne asılan 5-6 şeritlik levha, karşı yöne taşmamak için oranıyla birlikte küçülür.
                var minTop = scenario.Config.LaneCount > 4 && name.EndsWith("Undivided1") ? 5.9f : 6.3f;
                Check(name, $"height {maxY:0.0} m is plausible", maxY > minTop && maxY < 13);
            }

            switch (structure.Carrier)
            {
                case CarrierType.FullGantry:
                    Check(name, "two legs outside the panels", structure.Posts.Count == 2 && structure.Posts[0] < left - 0.4f && structure.Posts[1] > right + 0.4f);
                    Check(name, "width equals span plus footings", Near(maxX - minX, structure.Posts[1] - structure.Posts[0] + (structure.IsCompact ? 0.7f : 0.9f)));
                    var beamY = positions.Where(p => structure.Posts.All(x => Math.Abs(p.X - x) > 1) && p.Z > -0.3f).ToList();
                    Check(name, "truss is behind the panels", beamY.Min(p => p.Y) < (panels.Min(p => p.Bottom) + panels.Max(p => p.Top)) / 2 && beamY.Max(p => p.Y) > (panels.Min(p => p.Bottom) + panels.Max(p => p.Top)) / 2);
                    break;
                case CarrierType.CantileverL:
                    Check(name, "one pole beside the panels", structure.Posts.Count == 1 && (structure.Posts[0] > right + 0.4f || structure.Posts[0] < left - 0.4f));
                    break;
                case CarrierType.CantileverT:
                    var arms = positions.Where(p => p.Y > 5.5f && p.Z > -0.3f).ToList();
                    float post = structure.Posts.Single(), leftArm = post - arms.Min(p => p.X), rightArm = arms.Max(p => p.X) - post;
                    Check(name, "one pole behind the middle of the panels", Near((left + right) / 2, post) || model.Plates.Any(p => p.IsJunctionPlaque));
                    Check(name, $"two equal arms of {leftArm:0.0} m", Near(leftArm, rightArm) && leftArm >= 1 && leftArm < 6.1f);
                    Check(name, "the pole does not touch the plates", positions.Where(p => p.Y < 5.4f && p.Y > 1).All(p => p.Z > model.Plates[0].Back + 0.1f));
                    Check(name, "the truss carries the panels", arms.Min(p => p.Y) < (panels.Min(p => p.Bottom) + panels.Max(p => p.Top)) / 2 + 0.01f);
                    break;
                case CarrierType.BridgeMount:
                    Check(name, "no posts, nothing below the sign", structure.Posts.Count == 0 && minY >= panels.Min(p => p.Bottom) - Tolerance);
                    var mounts = positions.Where(p => Near(p.Z, 0.7f)).ToList();
                    Check(name, "brackets reach back to the bridge and stay behind the panels", Near(positions.Max(p => p.Z), 0.7f) && mounts.Count >= 16
                        && mounts.All(p => p.X > panels.Min(q => q.Left) && p.X < panels.Max(q => q.Right) && p.Y < panels.Max(q => q.Top)));
                    break;
                case CarrierType.TwinPost:
                    Check(name, "two posts behind the panels", structure.Posts.Count == 2 && structure.Posts[0] > left && structure.Posts[1] < right);
                    Check(name, $"roadside sign size {right - left:0.0} x {top - panels[0].Bottom:0.0} m", right - left > (onDeck ? 1 : 1.5f) && right - left <= 8.01f && top < 8);
                    break;
                default:
                    Check(name, "one post at the center", structure.Posts.Count == 1 && (onDeck ? structure.Posts[0] > left && structure.Posts[0] < right : Near(structure.Posts[0], structure.FaceCenter)));
                    Check(name, $"small sign size {right - left:0.0} m", right - left <= 2.65f && top < 7);
                    break;
            }
        }

        /// <summary>Görünen her parça tıklanabilir olmalı; seçim çerçevesi levhanın üstüne binmemeli.</summary>
        private static void CheckHitBoxes(string name, SignModelData model)
        {
            const float p = SignPicker.Padding;
            Check(name, "every vertex is inside a hit box", model.Mesh.Positions.All(v => model.HitBoxes.Any(b =>
                v.X >= b.Min.X - p && v.X <= b.Max.X + p && v.Y >= b.Min.Y - p && v.Y <= b.Max.Y + p && v.Z >= b.Min.Z - p && v.Z <= b.Max.Z + p)));
            Check(name, "hit boxes are not inverted", model.HitBoxes.All(b => b.Min.X < b.Max.X && b.Min.Y < b.Max.Y && b.Min.Z < b.Max.Z));

            var frame = model.CreateHighlightFrame();
            var triangles = frame.Submeshes.Single();
            var outward = Enumerable.Range(0, triangles.Count / 3).All(i =>
            {
                Vec3 a = frame.Positions[triangles[i * 3]], b = frame.Positions[triangles[i * 3 + 1]], c = frame.Positions[triangles[i * 3 + 2]];
                return Vec3.Dot(Vec3.Cross(b - a, c - a), frame.Normals[triangles[i * 3]]) > 0;
            });
            float left = model.Plates.Min(q => q.Left), right = model.Plates.Max(q => q.Right), bottom = model.Plates.Min(q => q.Bottom), top = model.Plates.Max(q => q.Top);
            Check(name, "highlight frame surrounds the plates without covering them", outward
                && frame.Positions.All(v => v.X < left || v.X > right || v.Y < bottom || v.Y > top)
                && frame.Positions.Min(v => v.Z) < model.Plates[0].Front && frame.Positions.Max(v => v.Z) > model.Plates[0].Back);
        }

        private sealed class PickTarget : IPickable
        {
            public SignModelData Model;
            public SignPlacement Placement { get; set; }
            public IReadOnlyList<Box3> HitBoxes => Model.HitBoxes;

            public Vec3 ToWorld(float x, float y, float z) => Placement.Position + Placement.Right * x + new Vec3(0, y, 0) + Placement.Forward * z;
        }

        private static PickTarget CreateTarget(SignConfig config, CarrierType carrier, SignSite site)
        {
            var copy = config.Clone();
            copy.Carrier = carrier;
            var face = SignLayout.BuildFace(copy);
            var placement = SignPlacement.Create(site, copy, face, null);
            return new PickTarget { Placement = placement, Model = new SignModelData(face, placement.Structure) };
        }

        private static PickTarget Pick(Vec3 from, Vec3 through, float maxDistance, params PickTarget[] signs)
        {
            return SignPicker.FindNearest(signs, from, (through - from).Normalized, maxDistance);
        }

        /// <summary>Döndürülmüş tabelalara gelen imleç ışınları.</summary>
        private static void CheckPicking()
        {
            Console.WriteLine("Picking:");
            const float far = 5000;
            var origin = new Vec3(2918.8f, 514.1f, -4002.4f);
            foreach (var heading in new[] { 0f, 37, 90, -85, 180, 225.5f })
            {
                foreach (CarrierType carrier in Enum.GetValues(typeof(CarrierType)))
                {
                    foreach (var flipped in new[] { false, true })
                    {
                        var sign = CreateTarget(s_TwoPanels, carrier, SignSite.OnRoad(Divided(3, 4), false, flipped, origin, heading));
                        var plate = sign.Model.Plates[0];
                        float x = (plate.Left + plate.Right) / 2, y = (plate.Bottom + plate.Top) / 2;
                        var center = sign.ToWorld(x, y, plate.Front);
                        bool Hits(Vec3 from, Vec3 through) => Pick(from, through, far, sign) == sign;

                        var front = sign.ToWorld(x, y + 3, -40);
                        var hit = SignPicker.TryHit(sign, front, (center - front).Normalized, out var distance);
                        var ok = hit && Math.Abs(distance - (center - front).Length) < 2 * SignPicker.Padding;
                        ok &= Hits(sign.ToWorld(x + 4, y + 2, 60), sign.ToWorld(x, y, 0)); // Arkadan.
                        ok &= Hits(sign.ToWorld(x - 80, y, plate.Front), center) && Hits(sign.ToWorld(x + 80, y, plate.Front), center); // Yandan.
                        ok &= Hits(sign.ToWorld(x, y + 50, plate.Front), center); // Tepeden.
                        ok &= sign.Model.HitBoxes.All(b => Hits(sign.ToWorld(3, 30, -50), sign.ToWorld((b.Min.X + b.Max.X) / 2, (b.Min.Y + b.Max.Y) / 2, (b.Min.Z + b.Max.Z) / 2)));

                        // Isabet etmemesi gerekenler: kenarın dışı, üstü, ters yön ve görüş sınırının ötesi.
                        float right = sign.Model.HitBoxes.Max(b => b.Max.X), top = sign.Model.HitBoxes.Max(b => b.Max.Y);
                        ok &= !Hits(sign.ToWorld(right + 0.3f, y, -40), sign.ToWorld(right + 0.3f, y, 0));
                        ok &= !Hits(sign.ToWorld(x, top + 0.3f, -40), sign.ToWorld(x, top + 0.3f, 0));
                        ok &= !Hits(front, front + (front - center));
                        ok &= Pick(front, center, (center - front).Length - 1, sign) == null;
                        Report($"{carrier} heading {heading}{(flipped ? " flipped" : "")}", ok);
                    }
                }
            }

            var gantry = CreateTarget(s_TwoPanels, CarrierType.FullGantry, SignSite.OnRoad(OneWay(4), false, false, origin, 37));
            Report("ray between the gantry legs passes under the beam", Pick(gantry.ToWorld(0, 2, -40), gantry.ToWorld(0, 2, 0), far, gantry) == null);
            Report("gantry legs are clickable", Pick(gantry.ToWorld(0, 2, -40), gantry.ToWorld(gantry.Placement.Structure.Posts[0], 2, 0), far, gantry) == gantry);

            // Yolda arka arkaya iki portal: ışın ikisinin de levhasından geçer.
            var near = CreateTarget(s_TwoPanels, CarrierType.FullGantry, SignSite.OnRoad(OneWay(4), false, false, gantry.ToWorld(0, 0, -20), 37));
            var level = (gantry.Model.Plates[0].Bottom + gantry.Model.Plates[0].Top) / 2;
            Vec3 front2 = gantry.ToWorld(-1, level, -60), back2 = gantry.ToWorld(-1, level, 40);
            Report("nearest of two overlapping signs is picked, in either list order",
                Pick(front2, back2, far, near, gantry) == near && Pick(front2, back2, far, gantry, near) == near);
            Report("from behind the other one is nearest", Pick(back2, front2, far, near, gantry) == gantry && Pick(back2, front2, far, gantry, near) == gantry);
            Report("no signs, no selection", Pick(front2, back2, far) == null);
        }

        /// <summary>Düzenleme ve taşımada yeniden kullanılan yere oturtma.</summary>
        private static void CheckGround()
        {
            Console.WriteLine("Ground:");
            var config = Distance;
            config.Carrier = CarrierType.TwinPost;
            var face = SignLayout.BuildFace(config);
            // Doğuya giderken sağ taraf güneydir (-Z).
            var site = SignSite.OnRoad(OneWay(2), false, false, new Vec3(100, 50, 200), 90);
            var sampled = new List<Vec3>();
            var flat = SignPlacement.Create(site, config, face, p => { sampled.Add(p); return 50; });
            sampled.RemoveRange(0, sampled.Count - 2); // Öncekiler yolun altındaki boşluğu ölçer.
            Report("terrain is sampled under each post", sampled.Count == 2 && sampled.All(p => Near(p.X, 100) && p.Z < 195)
                && Near(sampled[0].Z, 200 - flat.Structure.Posts[0]) && Near(sampled[1].Z, 200 - flat.Structure.Posts[1]));
            Report("flat ground keeps the standard foundation", Near(flat.Structure.FoundationDepth, 0.8f) && Near(flat.Position.Y, 50));
            var cut = SignPlacement.Create(site, config, face, p => p.Z < 200 - flat.Structure.Posts[0] - 0.1f ? 53 : 52);
            Report("roadside sign climbs a cutting slope and reaches down to the lower post", Near(cut.Position.Y, 53) && Near(cut.Structure.FoundationDepth, 1.8f));
            config.Carrier = CarrierType.FullGantry;
            config.FootingMode = FootingMode.ExtendToGround;
            var bridge = SignPlacement.Create(site, config, face, _ => 44);
            Report("gantry on a bridge keeps the road level and extends its foundation", Near(bridge.Position.Y, 50) && Near(bridge.Structure.FoundationDepth, 6.8f));
            var flipped = SignPlacement.Create(SignSite.OnRoad(OneWay(2), false, true, site.Position, 90), config, face, _ => 44);
            Report("flipped sign keeps its legs in place", Near(flipped.Heading, 270)
                && ((flipped.Position + flipped.Right * flipped.Structure.Posts[1]) - (bridge.Position + bridge.Right * bridge.Structure.Posts[0])).Length < 0.02f);
        }

        /// <summary>Yükseklik, yanal ve açı ayarı; her taşıyıcıda, iki yönde ve boş arazide.</summary>
        private static void CheckFineTuning()
        {
            Console.WriteLine("Fine-tuning:");
            var origin = new Vec3(100, 50, 200);
            float Ground(Vec3 p) => 48 + p.X * 0.02f - p.Z * 0.005f;
            foreach (CarrierType carrier in Enum.GetValues(typeof(CarrierType)))
            {
                var ok = true;
                foreach (var site in new[]
                {
                    SignSite.OnRoad(Divided(3, 4), false, false, origin, 37), SignSite.OnRoad(Divided(3, 4), false, true, origin, 37),
                    SignSite.OnRoad(OneWay(2), true, false, origin, -120), SignSite.OnTerrain(origin, 90),
                })
                {
                    var face = SignLayout.BuildFace(s_TwoPanels);
                    SignPlacement Place(int height, int lateral, int angle)
                    {
                        var config = s_TwoPanels.Clone();
                        config.Carrier = carrier;
                        config.SetOffsets(height, lateral, angle);
                        return SignPlacement.Create(site, config, face, Ground);
                    }

                    Vec3 Middle(SignPlacement p) => p.Position + p.Right * p.Structure.Center;
                    var plain = Place(0, 0, 0);
                    var raised = Place(235, 0, 0);
                    ok &= Near(raised.Position.Y - plain.Position.Y, 2.35f) && Near(raised.Position.X, plain.Position.X) && raised.Heading == plain.Heading;
                    ok &= Near(Place(-150, 0, 0).Position.Y - plain.Position.Y, -1.5f);

                    // Sağ, gidiş yönüne göredir; çevrilmiş levhada da aynı yöne kayar.
                    var travel = new SignPlacement(site, plain.Structure, origin, site.Heading);
                    var shift = Place(0, 125, 0).Position - plain.Position;
                    ok &= Near(shift.X, travel.Right.X * 1.25f) && Near(shift.Z, travel.Right.Z * 1.25f);

                    // Açı, taşıyıcıyı kendi ortasında döndürür: orta nokta yerinde kalır.
                    foreach (var angle in new[] { -90, -7, 1, 45 })
                    {
                        Vec3 a = Middle(Place(0, 0, 0)), b = Middle(Place(0, 0, angle));
                        ok &= Near(a.X, b.X) && Near(a.Z, b.Z) && Near(Place(0, 0, angle).Heading - plain.Heading, angle);
                    }

                    // Hiçbir ayak havada kalmaz.
                    foreach (var tuned in new[] { plain, raised, Place(1000, -300, 30), Place(-100, 700, -45) })
                        ok &= tuned.Structure.Posts.All(x => tuned.Position.Y - tuned.Structure.FoundationDepth <= Ground(tuned.Position + tuned.Right * x) + 0.01f);
                }

                Report($"{carrier}: height, sideways and angle move the sign as expected and no post floats", ok);
            }

            var limits = new SignConfig();
            limits.SetOffsets(int.MaxValue / 2, int.MinValue / 2, 400);
            Report("offsets are limited", limits.HeightOffset == 3000 && limits.LateralOffset == -5000 && limits.AngleOffset == 90);

            // Köprü montajı: köprünün korkuluğu 5 cm'lik adımlarla yakalanır, sonraki yükseklik başka hiçbir şeyi değiştirmez.
            var bridge = s_Single.Clone();
            bridge.Carrier = CarrierType.BridgeMount;
            var road = SignSite.OnRoad(OneWay(3), false, false, origin, 0);
            var standard = SignPlacement.Create(road, bridge, SignLayout.BuildFace(bridge), _ => 12);
            Report("bridge mount hangs at the standard clearance above the road, whatever the ground is", Near(standard.Position.Y + standard.Structure.FaceBottom, 55.5f) && Near(standard.Structure.FoundationDepth, 0.8f));
            bridge.SetOffsets(5, 0, 0);
            var fine = SignPlacement.Create(road, bridge, SignLayout.BuildFace(bridge), _ => 12);
            Report("a 5 cm step moves it by 5 cm with the same mesh", Near(fine.Position.Y - standard.Position.Y, 0.05f) && fine.Structure.Equals(standard.Structure));
        }

        /// <summary>Köprü ve viyadükteki yerleşim, kaide modları ve mesh anahtarı.</summary>
        /// <summary>
        /// Parselli cadde: parseller tam yol kenarında başladığı için hiçbir ayak veya kaide dışarı çıkmaz, elle yerleştirilende de.
        /// Kaldırımlar dardan genişe; zemindeki cadde, tabliyeyle aynı yerleşimi kullanır.
        /// </summary>
        private static void CheckStreets()
        {
            Console.WriteLine("Streets with building lots:");
            RoadProfile Street(int lanes, float width, bool confined) => new RoadProfile(-width / 2, width / 2,
                Enumerable.Range(0, lanes).SelectMany(i => new[] { new RoadLane(1.5f + 3 * i, 3, true), new RoadLane(-1.5f - 3 * i, 3, false) }), new RoadSurface(confined, 0, 0, -0.2f), new RoadSides(false, false, true));
            var configs = new[] { s_Single, s_TwoPanels, s_UrbanBox, s_Settlement, s_Tunnel, Distance };
            foreach (var (lanes, width) in new[] { (1, 16f), (2, 24f), (3, 24f), (4, 32f) })
            {
                var road = Street(lanes, width, true);
                foreach (CarrierType carrier in Enum.GetValues(typeof(CarrierType)))
                {
                    var worst = 0f;
                    var passed = true;
                    foreach (var source in configs)
                    {
                        var config = source.Clone();
                        config.Carrier = carrier;
                        var face = SignLayout.BuildFace(config);
                        foreach (var left in new[] { false, true })
                        {
                            // Yolun kotu 50 m, arazi de öyle: zemindeki sıradan cadde.
                            var placement = SignPlacement.Create(SignSite.OnRoad(road, left, false, new Vec3(0, 50, 0), 0), config, face, _ => 50);
                            var footing = SignStructure.GetFooting(carrier, true).Width;
                            worst = placement.Structure.Posts.Select(p => Math.Abs(p) + footing).Concat(new[] { worst }).Max();
                            passed &= placement.Position.Y == 50 && (placement.Structure.Posts.Count == 0 || placement.Structure.IsCompact);
                        }
                    }

                    Report($"{carrier} on a {width:0} m street with {lanes}+{lanes} lanes: footings reach {worst:0.0} m of {width / 2:0.0} m", passed && worst <= width / 2);
                }
            }

            // Bu sürümden önce konmuş tabela: kaydındaki kesit "sınırlı" değildir, düzenlenince de yolun dışında kalır.
            var old = SignPlacement.Create(SignSite.OnRoad(Street(2, 24, false), false, false, new Vec3(0, 50, 0), 0), s_Settlement, SignLayout.BuildFace(s_Settlement), _ => 50);
            Report("a sign saved outside the road stays there when it is edited", old.Structure.Posts.All(p => p > 12) && !old.Structure.IsCompact);
        }

        private static void CheckElevated()
        {
            Console.WriteLine("Elevated roads:");
            var origin = new Vec3(100, 50, 200);
            const float ground = 43; // Tabliyenin 7 m altı.
            var decks = new Dictionary<string, RoadProfile> { ["14 m"] = s_Deck14, ["22 m"] = s_Deck22, ["highway 11.5 m"] = s_DeckHighway, ["divided 24 m"] = s_DeckDivided };
            var configs = new[] { s_TwoPanels, s_Exit, Distance, s_Settlement, s_Tunnel };
            SignPlacement Place(SignConfig source, CarrierType carrier, SignSite site, FootingMode mode, int height = 0, float terrain = ground)
            {
                var config = source.Clone();
                config.Carrier = carrier;
                config.FootingMode = mode;
                config.HeightOffset = height;
                return SignPlacement.Create(site, config, SignLayout.BuildFace(config), _ => terrain);
            }

            foreach (var deck in decks)
            {
                foreach (CarrierType carrier in Enum.GetValues(typeof(CarrierType)))
                {
                    var ok = true;
                    foreach (var config in configs)
                    {
                        foreach (var flipped in new[] { false, true })
                        {
                            foreach (var leftHand in new[] { false, true })
                            {
                                // Soldan akan trafikte kesit aynalıdır.
                                var road = leftHand ? deck.Value.Mirrored() : deck.Value;
                                var site = SignSite.OnRoad(road, leftHand, flipped, origin, 37);
                                foreach (var mode in new[] { FootingMode.Auto, FootingMode.Compact, FootingMode.ExtendToGround })
                                {
                                    var structure = Place(config, carrier, site, mode).Structure;
                                    var model = new SignModelData(SignLayout.BuildFace(config), structure);
                                    var concrete = model.Mesh.Submeshes[SignModelData.ConcreteSubmesh].Select(i => model.Mesh.Positions[i]).ToList();
                                    if (carrier == CarrierType.BridgeMount)
                                    {
                                        ok &= concrete.Count == 0 && !structure.IsCompact;
                                        continue;
                                    }

                                    // Hiçbir beton tabliyenin dışında değildir; kısa kaide korkuluğun da içindedir.
                                    var reach = concrete.Max(p => Math.Abs(p.X));
                                    var compact = mode != FootingMode.ExtendToGround;
                                    ok &= structure.IsCompact == compact && reach <= road.RightEdge - (compact ? SignStructure.ParapetWidth : 0) + Tolerance;
                                    ok &= compact ? concrete.Min(p => p.Y) >= -0.36f && concrete.Max(p => p.Y) <= 0.16f : Near(concrete.Min(p => p.Y), -structure.FoundationDepth) && structure.FoundationDepth >= 7.5f;
                                    ok &= structure.Posts.SequenceEqual(Place(config, carrier, site, FootingMode.Auto).Structure.Posts); // Kaide modu ayağı oynatmaz.
                                }
                            }
                        }
                    }

                    var sample = Place(Distance, carrier, SignSite.OnRoad(deck.Value, false, false, origin, 37), FootingMode.Auto).Structure;
                    Report($"{carrier} on the {deck.Key} deck stays inside the parapets: {sample}", ok);
                }
            }

            foreach (var (name, road, left, right) in new[] { ("14 m", s_Deck14, -6.25f, 6.25f), ("22 m (left leg in the 2 m median)", s_Deck22, 0, 10.25f), ("highway", s_DeckHighway, -5, 5) })
            {
                var posts = Place(Distance, CarrierType.FullGantry, SignSite.OnRoad(road, false, false, origin, 0), FootingMode.Auto).Structure.Posts;
                Report($"gantry legs lean on both parapets of the {name} deck: {posts[0]:0.00} / {posts[1]:0.00} m", Near(posts[0], left) && Near(posts[1], right));
            }

            Report("a leg still uses a wide median", Near(Place(Distance, CarrierType.FullGantry, SignSite.OnRoad(s_DeckDivided, false, false, origin, 0), FootingMode.Auto).Structure.Posts[0], 0));
            Report("T-cantilever keeps the middle of the median", Near(Place(Distance, CarrierType.CantileverT, SignSite.OnRoad(s_DeckDivided, false, false, origin, 0), FootingMode.Auto).Structure.Posts[0], 0));
            foreach (var carrier in new[] { CarrierType.TwinPost, CarrierType.SinglePost })
            {
                foreach (var road in decks.Values)
                {
                    var structure = Place(Distance, carrier, SignSite.OnRoad(road, false, false, origin, 0), FootingMode.Auto).Structure;
                    var plates = new SignModelData(SignLayout.BuildFace(Distance), structure).Plates;
                    var lanes = road.ForwardLanes.Last().Right;
                    Report($"{carrier} beside {road.ForwardLaneCount} lanes: plate {plates.Min(p => p.Left):0.00}..{plates.Max(p => p.Right):0.00} m of deck {road.RightEdge:0.00} m, not above the lanes",
                        plates.Min(p => p.Left) >= lanes - (road == s_DeckHighway ? 0.7f : 0.02f) && structure.Posts.All(x => x > plates.Min(p => p.Left) && x < plates.Max(p => p.Right)));
                }
            }

            // Kısa kaidenin yüksekliği: kaldırımda 15 cm üstte, 15 cm gömülü; şerit kotundaki bankette gömülme aynıdır.
            var pavement = Place(Distance, CarrierType.CantileverL, SignSite.OnRoad(s_Deck14, false, false, origin, 0), FootingMode.Auto);
            var shoulder = Place(Distance, CarrierType.CantileverL, SignSite.OnRoad(s_DeckHighway, false, false, origin, 0), FootingMode.Auto);
            Report($"compact footing sinks 15 cm into the surface it stands on ({pavement.Structure.FoundationDepth:0.00} and {shoulder.Structure.FoundationDepth:0.00} m below the curve)",
                Near(pavement.Structure.FoundationDepth, 0.15f) && Near(shoulder.Structure.FoundationDepth, 0.35f));
            var onPavement = SignSite.OnRoad(s_Deck14, false, false, origin, 0);
            Report("raising the sign keeps the footing on the deck, lowering it never leaves a hole", Near(Place(Distance, CarrierType.CantileverL, onPavement, FootingMode.Auto, 25).Structure.FoundationDepth, 0.4f)
                && Near(Place(Distance, CarrierType.CantileverL, onPavement, FootingMode.Auto, -200).Structure.FoundationDepth, -0.1f));

            // Oyunun bayrağı olmadan da: kesitin tamamının altında 1 m'den fazla boşluk.
            var unmarked = new RoadProfile(-7, 7, s_Deck14.Lanes);
            SignPlacement Over(float terrain) => Place(Distance, CarrierType.FullGantry, SignSite.OnRoad(unmarked, false, false, origin, 0), FootingMode.Auto, 0, terrain);
            Report("a road more than 1 m above the terrain counts as elevated and is remembered", Over(48.9f).Site.IsConfined && Over(48.9f).Structure.IsCompact && Near(Over(48.9f).Structure.Posts[1], 6.25f));
            Report("a road up to 1 m above it does not", !Over(49.1f).Site.IsConfined && !Over(49.1f).Structure.IsCompact && Near(Over(49.1f).Structure.Posts[1], 7.9f));
            var slope = SignPlacement.Create(SignSite.OnRoad(unmarked, false, false, origin, 0), Distance, SignLayout.BuildFace(Distance), p => p.X > 103 ? 40 : 50);
            Report("a slope beside a ground road does not", !slope.Site.IsConfined && slope.Structure.FoundationDepth > 9);

            // Zemin: Oto önceki davranıştır, Kısa sütun oluşturmaz.
            var flat = SignSite.OnRoad(OneWay(2), false, false, origin, 0);
            Report("Auto on a ground road equals Ground", Place(Distance, CarrierType.TwinPost, flat, FootingMode.Auto, 0, 49.5f).Structure.Equals(Place(Distance, CarrierType.TwinPost, flat, FootingMode.ExtendToGround, 0, 49.5f).Structure));
            var free = SignSite.OnTerrain(origin, 0);
            Report("Deck mode on terrain fills only a small dip", Near(Place(Distance, CarrierType.TwinPost, free, FootingMode.Compact, 0, 49.8f).Structure.FoundationDepth, 0.35f)
                && Near(Place(Distance, CarrierType.TwinPost, free, FootingMode.Compact, 0, 30).Structure.FoundationDepth, 0.65f));

            // Mesh anahtarı: kaidesi veya açıklığı farklı olanlar asla aynı anahtarı vermez, aynı olanlar paylaşır.
            var keys = new Dictionary<SignStructure, string>();
            var clash = 0;
            var shared = 0;
            foreach (var road in decks.Values.Concat(new[] { unmarked, OneWay(2) }))
            {
                foreach (CarrierType carrier in Enum.GetValues(typeof(CarrierType)))
                {
                    foreach (FootingMode mode in Enum.GetValues(typeof(FootingMode)))
                    {
                        foreach (var height in new[] { 0, 5, 25 })
                        {
                            var structure = Place(Distance, carrier, SignSite.OnRoad(road, false, false, origin, 0), mode, height).Structure;
                            var mesh = string.Join(";", new SignModelData(SignLayout.BuildFace(Distance), structure).Mesh.Positions);
                            if (!keys.TryGetValue(structure, out var known))
                                keys[structure] = mesh;
                            else if (known == mesh)
                                shared++;
                            else
                                clash++;
                        }
                    }
                }
            }

            Report($"mesh key separates every footing and span ({keys.Count} meshes, {shared} shared, {clash} clashes)", clash == 0 && shared > 20 && keys.Values.Distinct().Count() == keys.Count);
        }

        /// <summary>Gidiş yönü, ayak açıklığı ve şerit hizası.</summary>
        private static void CheckPlacement()
        {
            Console.WriteLine("Placement:");
            var four = SignLayout.BuildFace(s_FourPanels);
            var exit = SignLayout.BuildFace(s_Exit);
            var distance = SignLayout.BuildFace(Distance);

            foreach (var lanes in new[] { 1, 2, 3, 4, 5, 6 })
            {
                var structure = SignStructure.ForRoad(CarrierType.FullGantry, SignLayout.BuildFace(Distance), OneWay(lanes), false);
                Report($"one-way {lanes} lanes: span {structure.Posts[1] - structure.Posts[0]:0.0} m", Near(structure.Posts[1] - structure.Posts[0], lanes * 3.5f + 3 + 1.8f));
            }

            var aligned = new SignModelData(four, SignStructure.ForRoad(CarrierType.FullGantry, four, OneWay(4), false)).Plates.Where(p => !p.IsJunctionPlaque).ToList();
            Report("each of 4 panels is centered on its own lane", Enumerable.Range(0, 4).All(i => Math.Abs((aligned[i].Left + aligned[i].Right) / 2 - (-5.25f + i * 3.5f)) < 0.05f));

            var divided = Divided(3, 4);
            var gantry = SignStructure.ForRoad(CarrierType.FullGantry, exit, divided, false);
            Report("divided road: left leg stands in the median", Near(gantry.Posts[0], 0) && gantry.Posts[1] > divided.RightEdge);
            var undivided = SignStructure.ForRoad(CarrierType.FullGantry, exit, Divided(1, 0), false);
            Report("undivided road: gantry spans both directions", undivided.Posts[0] < -4.5f && undivided.Posts[1] > 4.5f);
            Report("undivided road: panel stays on the driver's side", new SignModelData(exit, undivided).Plates.Min(p => p.Left) >= -0.3f);

            Report("cursor on the right half keeps the curve direction", divided.FacingTrafficAt(5, out var reversed).ForwardLaneCount == 3 && !reversed);
            var back = divided.FacingTrafficAt(-5, out reversed);
            Report("cursor on the left half reverses the direction", reversed && back.ForwardLaneCount == 3 && back.ForwardLanes.All(l => l.Center > 0));
            var asymmetric = new RoadProfile(-8, 5, new[] { new RoadLane(-6, 3, false), new RoadLane(-3, 3, false), new RoadLane(2, 3, true) });
            Report("asymmetric 2+1 road reads the lanes under the cursor", asymmetric.FacingTrafficAt(-6, out _).ForwardLaneCount == 2 && asymmetric.FacingTrafficAt(2, out _).ForwardLaneCount == 1);
            Report("reversed profile swaps the edges", Near(asymmetric.Reverse().RightEdge, 8) && Near(asymmetric.Reverse().LeftEdge, -5));

            foreach (var carrier in new[] { CarrierType.TwinPost, CarrierType.SinglePost })
            {
                var right = SignStructure.ForRoad(carrier, distance, divided, false);
                var left = SignStructure.ForRoad(carrier, distance, divided, true);
                Report($"{carrier} stands completely outside the road", new SignModelData(distance, right).Plates.Min(p => p.Left) > divided.RightEdge + 0.5f);
                Report($"{carrier} moves to the left with left-hand traffic", new SignModelData(distance, left).Plates.Max(p => p.Right) < divided.LeftEdge - 0.5f);
            }

            // Yol kenarındaki isim levhaları gerçek boyutlarında durur.
            foreach (var (title, config, minWidth, maxWidth, minHeight, maxHeight) in new[]
            {
                ("settlement", s_Settlement, 2f, 4f, 1f, 1.6f), ("settlement end", s_SettlementEnd, 2f, 4f, 0.7f, 1f), ("tunnel", s_Tunnel, 3f, 4.5f, 2f, 3f),
            })
            {
                var plates = new SignModelData(SignLayout.BuildFace(config), SignStructure.ForRoad(CarrierType.TwinPost, SignLayout.BuildFace(config), divided, false)).Plates;
                float width = plates.Max(p => p.Right) - plates.Min(p => p.Left), height = plates.Max(p => p.Top) - plates.Min(p => p.Bottom);
                Report($"{title} on twin posts is {width:0.0} x {height:0.0} m", width > minWidth && width < maxWidth && height > minHeight && height < maxHeight);
            }

            var leftHand = new RoadProfile(-5, 8, asymmetric.Lanes.Select(l => new RoadLane(-l.Center, l.Width, l.Forward))); // Soldan akan trafik.
            float TeePost(RoadProfile road, bool left) => SignStructure.ForRoad(CarrierType.CantileverT, exit, road, left).Posts.Single();
            Report("T-cantilever stands in the middle of the median", Near(TeePost(Divided(3, 4), false), 0) && Near(TeePost(asymmetric, false), -0.5f) && Near(TeePost(leftHand, true), 0.5f));
            Report("on a one-way road the median is on the left, or on the right with left-hand traffic", TeePost(OneWay(2), false) < OneWay(2).LeftEdge && TeePost(OneWay(2), true) > OneWay(2).RightEdge);
            var wide = SignLayout.BuildFace(s_FourPanels);
            Report("T-cantilever arms stay within 6 m", SignStructure.ForRoad(CarrierType.CantileverT, wide, Divided(4, 6), false).Scale * wide.Width <= 12.01);
            var mount = new SignModelData(four, SignStructure.ForRoad(CarrierType.BridgeMount, four, Divided(4, 2), false)).Plates.Where(p => !p.IsJunctionPlaque).ToList();
            Report("bridge mount centers each panel on its own lane", Enumerable.Range(0, 4).All(i => Math.Abs((mount[i].Left + mount[i].Right) / 2 - (1 + (i + 0.5f) * 3.5f)) < 0.05f));

            var arm = SignStructure.ForRoad(CarrierType.CantileverL, exit, divided, false);
            var armPlates = new SignModelData(exit, arm).Plates;
            Report("cantilever reaches over the outermost lanes only", arm.Posts[0] > divided.RightEdge && armPlates.Min(p => p.Left) >= divided.ForwardLanes.First().Left - 0.01f && armPlates.Max(p => p.Right) < divided.RightEdge);
            var flipped = arm.Mirrored();
            Report("flipping keeps the pole in place and turns the arm", Near(flipped.Posts[0], -arm.Posts[0]) && Near(flipped.FaceCenter, -arm.FaceCenter) && flipped.Mirrored().Equals(arm));
            Report("ground drop is stepped", arm.WithGroundDrop(1.1f).Equals(arm.WithGroundDrop(1.4f)) && Near(arm.WithGroundDrop(1.1f).FoundationDepth, 2.3f) && arm.WithGroundDrop(-3).Equals(arm));
        }

        /// <summary>Yoldan Oku işareti: her köşe yolun üstünde, eğime paralel ve yukarı bakan yüzde olmalı.</summary>
        private static void CheckRoadMarker()
        {
            Console.WriteLine("Road marker:");
            Vec3 On(Vec3[] p, float t) => p[0] * ((1 - t) * (1 - t) * (1 - t)) + p[1] * (3 * (1 - t) * (1 - t) * t) + p[2] * (3 * (1 - t) * t * t) + p[3] * (t * t * t);
            foreach (var (name, p) in new[]
            {
                ("flat viaduct", new[] { new Vec3(0, 20, 0), new Vec3(0, 20, 30), new Vec3(0, 20, 60), new Vec3(0, 20, 90) }),
                ("12% ramp", new[] { new Vec3(5, 0, 5), new Vec3(25, 3.4f, 25), new Vec3(45, 6.8f, 45), new Vec3(65, 10.2f, 65) }),
                ("curved crest", new[] { new Vec3(0, 10, 0), new Vec3(0, 14, 35), new Vec3(20, 14, 60), new Vec3(55, 10, 70) }),
                ("short segment", new[] { new Vec3(0, 8, 0), new Vec3(0, 8.2f, 2), new Vec3(0, 8.4f, 4), new Vec3(0, 8.6f, 6) }),
            })
            {
                foreach (var t in new[] { 0f, 0.4f, 1f })
                {
                    foreach (var forward in new[] { true, false })
                    {
                        var mesh = RoadMarkerMesh.Create(p[0], p[1], p[2], p[3], t, forward);
                        var origin = On(p, t);
                        // Eğri iki ucunda düz uzatılır; her köşenin eğriye göre yüksekliği en yakın noktadan ölçülür.
                        var road = Enumerable.Range(0, 2001).Select(i => On(p, i / 2000f)).ToList();
                        Vec3 startSlope = (p[1] - p[0]).Normalized, endSlope = (p[3] - p[2]).Normalized;
                        for (var i = 1; i <= 200; i++)
                        {
                            road.Add(p[0] - startSlope * (i * 0.1f));
                            road.Add(p[3] + endSlope * (i * 0.1f));
                        }

                        float Height(Vec3 v)
                        {
                            var world = v + origin;
                            var nearest = road.OrderBy(r => (r.X - world.X) * (r.X - world.X) + (r.Z - world.Z) * (r.Z - world.Z)).First();
                            return world.Y - nearest.Y;
                        }

                        var heights = mesh.Positions.Select(Height).ToList();
                        Check(name, $"t={t} {(forward ? "forward" : "backward")}: stays {heights.Min():0.00}-{heights.Max():0.00} m above the road", heights.Min() > 0.1f && heights.Max() < 0.25f);
                        Check(name, "every face looks up", mesh.Normals.All(n => IsFinite(n) && n.Y > 0.95f) && mesh.Positions.All(IsFinite));
                        var tangent = t == 0 ? p[1] - p[0] : t == 1 ? p[3] - p[2] : On(p, t + 0.01f) - On(p, t - 0.01f);
                        var tip = mesh.Positions.OrderByDescending(v => v.X * v.X + v.Z * v.Z).First();
                        Check(name, "the arrow points in the driving direction", Vec3.Dot(tip, tangent * (forward ? 1 : -1)) > 0 && tip.Length > 12 && tip.Length < 17);
                    }
                }
            }

            Report("ring and arrow follow viaducts, ramps, crests and short segments", s_Failures == 0);
        }

        /// <summary>Baytlardan UV'ye uçtan uca: ekranda üstte görünen, 2D çizimin üst satırı olmalı.</summary>
        private static void CheckTextureOrientation()
        {
            Console.WriteLine("Textures:");
            var bitmap = new SignBitmap(2, 2);
            var colors = new byte[] { 10, 0, 0, 255, 20, 0, 0, 255, 30, 0, 0, 255, 40, 0, 0, 255 }; // Üst satır 10 20, alt satır 30 40.
            colors.CopyTo(bitmap.Rgba, 0);
            var pixels = bitmap.ToBottomUpRgba();
            Report("v = 1 is the top row, u = 0 the left column",
                ModelRenderer.Sample(pixels, 2, 2, 0.1f, 0.9f).R == 10 && ModelRenderer.Sample(pixels, 2, 2, 0.9f, 0.9f).R == 20
                && ModelRenderer.Sample(pixels, 2, 2, 0.1f, 0.1f).R == 30 && ModelRenderer.Sample(pixels, 2, 2, 0.9f, 0.1f).R == 40);

            foreach (var config in new[] { s_FourPanels, s_TwoPanels, s_Single, s_WidePortals["4+1"], s_WidePortals["6"], s_Exit, s_RoadsideExit, Distance, s_Settlement, s_SettlementEnd, s_Tunnel, s_Bridge, s_Viaduct })
            {
                var plates = SignRenderer.RenderPlates(config);
                Report($"{config.Template}: {plates.Count} opaque plates, long side {string.Join("/", plates.Select(p => Math.Max(p.Width, p.Height)))} px",
                    plates.All(p => Math.Max(p.Width, p.Height) >= 1024 && Math.Max(p.Width, p.Height) <= 2048 && Enumerable.Range(0, p.Width * p.Height).All(i => p.Rgba[i * 4 + 3] == 255)));
            }
        }

        private static void Render(Scenario scenario, SignModelData model, string output)
        {
            if (!scenario.Name.EndsWith("OneWay4") && !scenario.Name.EndsWith("Lanes41_OneWay5") && !scenario.Name.EndsWith("Lanes6_Wide6") && !scenario.Name.EndsWith("Divided3") && !scenario.Name.EndsWith("Deck14"))
                return;

            Directory.CreateDirectory(output);
            var plates = SignRenderer.RenderPlates(scenario.Config);
            float left = model.HitBoxes.Min(b => b.Min.X), right = model.HitBoxes.Max(b => b.Max.X);
            var target = new Vec3((left + right) / 2, model.Plates.Max(p => p.Top) / 2, 0);
            var distance = Math.Max(right - left, target.Y * 2.4f) * 0.95f;
            File.WriteAllBytes(Path.Combine(output, scenario.Name + "_front.png"),
                PngEncoder.Encode(ModelRenderer.Render(model, plates, new Vec3(target.X - distance * 0.35f, 2, -distance), target, 1100, 700)));
            File.WriteAllBytes(Path.Combine(output, scenario.Name + "_back.png"),
                PngEncoder.Encode(ModelRenderer.Render(model, plates, new Vec3(target.X + distance * 0.45f, 5, distance), target, 1100, 700)));
        }

        private static bool IsFinite(Vec3 v) => !float.IsNaN(v.X + v.Y + v.Z) && !float.IsInfinity(v.X + v.Y + v.Z);
        private static bool Near(float a, float b) => Math.Abs(a - b) <= Tolerance;

        private static void Check(string scenario, string title, bool passed)
        {
            s_Checks++;
            if (passed)
                return;
            s_Failures++;
            Console.WriteLine($" FAIL  {scenario}: {title}");
        }

        private static void Report(string title, bool passed)
        {
            s_Checks++;
            Console.WriteLine((passed ? "  ok   " : " FAIL  ") + title);
            if (!passed)
                s_Failures++;
        }
    }
}
