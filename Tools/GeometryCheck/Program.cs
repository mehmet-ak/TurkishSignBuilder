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
    /// 3D taşıyıcı ve plaka geometrisini oyunu açmadan doğrular. Kullanım: GeometryCheck [--render klasör]
    /// --render verilirse her senaryo önden ve arkadan PNG olarak da çizilir.
    /// </summary>
    internal static class Program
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
                CheckPicking();
                CheckGround();
                foreach (var scenario in CreateScenarios())
                    CheckModel(scenario, output);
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

        private static SignConfig Distance => SignConfig.CreateDefault();

        private static IEnumerable<Scenario> CreateScenarios()
        {
            var configs = new Dictionary<string, SignConfig>
            {
                ["FourPanels"] = s_FourPanels, ["TwoPanels"] = s_TwoPanels, ["Single"] = s_Single,
                ["Exit"] = s_Exit, ["RoadsideExit"] = s_RoadsideExit, ["Distance"] = Distance,
            };
            var roads = new Dictionary<string, RoadProfile>
            {
                ["OneWay4"] = OneWay(4), ["Divided3"] = Divided(3, 4), ["Undivided1"] = Divided(1, 0), ["Wide6"] = OneWay(6),
            };

            foreach (CarrierType carrier in Enum.GetValues(typeof(CarrierType)))
            {
                foreach (var config in configs)
                {
                    var face = SignLayout.BuildFace(config.Value);
                    foreach (var road in roads)
                    {
                        var structure = SignStructure.ForRoad(carrier, face, road.Value, false);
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
            Check(name, "every submesh has triangles", mesh.Submeshes.All(t => t.Count > 0));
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
            for (var i = 1; i < panels.Count; i++)
                Check(name, $"gap between panels {i - 1} and {i}", Math.Abs(panels[i].Left - panels[i - 1].Right - KgmStandard.PortalGap * structure.Scale) < 1e-3);
            Check(name, "panels share the bottom edge", panels.All(p => Near(p.Bottom, structure.FaceBottom)));

            foreach (var plaque in model.Plates.Where(p => p.IsJunctionPlaque))
            {
                var owner = panels.Single(p => Near(p.Left, plaque.Left));
                Check(name, "junction plaque stands just above its panel", plaque.Bottom > owner.Top && plaque.Bottom - owner.Top < 0.1f && plaque.Right <= owner.Right);
            }

            var expected = scenario.Config.Template == SignTemplate.LaneOverhead
                ? scenario.Config.GetLanePanels().Count + scenario.Config.GetLanePanels().Count(p => p.JunctionNo.Length > 0)
                : 1 + (scenario.Config.Template == SignTemplate.ExitDiverge && scenario.Config.ExitNumber.Length > 0 ? 1 : 0);
            Check(name, $"{expected} separate plates", model.Plates.Count == expected);
        }

        private static void CheckBounds(string name, Scenario scenario, SignModelData model)
        {
            var structure = scenario.Structure;
            var positions = model.Mesh.Positions;
            float minX = positions.Min(p => p.X), maxX = positions.Max(p => p.X), minY = positions.Min(p => p.Y), maxY = positions.Max(p => p.Y);
            float left = model.Plates.Min(p => p.Left), right = model.Plates.Max(p => p.Right), top = model.Plates.Max(p => p.Top);
            var panels = model.Plates.Where(p => !p.IsJunctionPlaque).ToList();

            Check(name, $"foundation reaches {structure.FoundationDepth} m below the road", Near(minY, -structure.FoundationDepth) && structure.FoundationDepth >= 0.8f);
            Check(name, "depth stays below 2 m", positions.Max(p => p.Z) - positions.Min(p => p.Z) < 2);

            var overhead = structure.Carrier == CarrierType.FullGantry || structure.Carrier == CarrierType.CantileverL;
            if (overhead)
            {
                Check(name, "5.5 m clearance", Near(panels.Min(p => p.Bottom), 5.5f));
                // Kirişin tamamı da gabarinin üstünde olmalı: ayaklardan uzaktaki en alçak nokta.
                var beam = positions.Where(p => structure.Posts.All(x => Math.Abs(p.X - x) > 1)).Min(p => p.Y);
                Check(name, $"nothing hangs below the clearance ({beam:0.00})", beam >= 5.5f - Tolerance);
                Check(name, $"height {maxY:0.0} m is plausible", maxY > 6.5f && maxY < 13);
            }

            switch (structure.Carrier)
            {
                case CarrierType.FullGantry:
                    Check(name, "two legs outside the panels", structure.Posts.Count == 2 && structure.Posts[0] < left - 0.4f && structure.Posts[1] > right + 0.4f);
                    Check(name, "width equals span plus footings", Near(maxX - minX, structure.Posts[1] - structure.Posts[0] + 0.9f));
                    var beamY = positions.Where(p => structure.Posts.All(x => Math.Abs(p.X - x) > 1) && p.Z > -0.3f).ToList();
                    Check(name, "truss is behind the panels", beamY.Min(p => p.Y) < (panels[0].Bottom + panels[0].Top) / 2 && beamY.Max(p => p.Y) > (panels[0].Bottom + panels[0].Top) / 2);
                    break;
                case CarrierType.CantileverL:
                    Check(name, "one pole beside the panels", structure.Posts.Count == 1 && (structure.Posts[0] > right + 0.4f || structure.Posts[0] < left - 0.4f));
                    break;
                case CarrierType.TwinPost:
                    Check(name, "two posts behind the panels", structure.Posts.Count == 2 && structure.Posts[0] > left && structure.Posts[1] < right);
                    Check(name, $"roadside sign size {right - left:0.0} x {top - panels[0].Bottom:0.0} m", right - left > 1.5f && right - left <= 8.01f && top < 8);
                    break;
                default:
                    Check(name, "one post at the center", structure.Posts.Count == 1 && Near(structure.Posts[0], structure.FaceCenter));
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
            Report("terrain is sampled under each post", sampled.Count == 2 && sampled.All(p => Near(p.X, 100) && p.Z < 195)
                && Near(sampled[0].Z, 200 - flat.Structure.Posts[0]) && Near(sampled[1].Z, 200 - flat.Structure.Posts[1]));
            Report("flat ground keeps the standard foundation", Near(flat.Structure.FoundationDepth, 0.8f) && Near(flat.Position.Y, 50));
            var cut = SignPlacement.Create(site, config, face, p => p.Z < 200 - flat.Structure.Posts[0] - 0.1f ? 53 : 52);
            Report("roadside sign climbs a cutting slope and reaches down to the lower post", Near(cut.Position.Y, 53) && Near(cut.Structure.FoundationDepth, 1.8f));
            config.Carrier = CarrierType.FullGantry;
            var bridge = SignPlacement.Create(site, config, face, _ => 44);
            Report("gantry on a bridge keeps the road level and extends its foundation", Near(bridge.Position.Y, 50) && Near(bridge.Structure.FoundationDepth, 6.8f));
            var flipped = SignPlacement.Create(SignSite.OnRoad(OneWay(2), false, true, site.Position, 90), config, face, _ => 50);
            Report("flipped sign keeps its legs in place", Near(flipped.Heading, 270)
                && ((flipped.Position + flipped.Right * flipped.Structure.Posts[1]) - (bridge.Position + bridge.Right * bridge.Structure.Posts[0])).Length < 0.02f);
        }

        /// <summary>Gidiş yönü, ayak açıklığı ve şerit hizası.</summary>
        private static void CheckPlacement()
        {
            Console.WriteLine("Placement:");
            var four = SignLayout.BuildFace(s_FourPanels);
            var exit = SignLayout.BuildFace(s_Exit);
            var distance = SignLayout.BuildFace(Distance);

            foreach (var lanes in new[] { 1, 2, 3, 4, 6 })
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

            var arm = SignStructure.ForRoad(CarrierType.CantileverL, exit, divided, false);
            var armPlates = new SignModelData(exit, arm).Plates;
            Report("cantilever reaches over the outermost lanes only", arm.Posts[0] > divided.RightEdge && armPlates.Min(p => p.Left) >= divided.ForwardLanes.First().Left - 0.01f && armPlates.Max(p => p.Right) < divided.RightEdge);
            var flipped = arm.Mirrored();
            Report("flipping keeps the pole in place and turns the arm", Near(flipped.Posts[0], -arm.Posts[0]) && Near(flipped.FaceCenter, -arm.FaceCenter) && flipped.Mirrored().Equals(arm));
            Report("ground drop is stepped", arm.WithGroundDrop(1.1f).Equals(arm.WithGroundDrop(1.4f)) && Near(arm.WithGroundDrop(1.1f).FoundationDepth, 2.3f) && arm.WithGroundDrop(-3).Equals(arm));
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

            foreach (var config in new[] { s_FourPanels, s_TwoPanels, s_Single, s_Exit, s_RoadsideExit, Distance })
            {
                var plates = SignRenderer.RenderPlates(config);
                Report($"{config.Template}: {plates.Count} opaque plates, long side {string.Join("/", plates.Select(p => Math.Max(p.Width, p.Height)))} px",
                    plates.All(p => Math.Max(p.Width, p.Height) >= 1024 && Math.Max(p.Width, p.Height) <= 2048 && Enumerable.Range(0, p.Width * p.Height).All(i => p.Rgba[i * 4 + 3] == 255)));
            }
        }

        private static void Render(Scenario scenario, SignModelData model, string output)
        {
            if (!scenario.Name.EndsWith("OneWay4") && !scenario.Name.EndsWith("Divided3"))
                return;

            Directory.CreateDirectory(output);
            var plates = SignRenderer.RenderPlates(scenario.Config);
            float left = Math.Min(model.Plates.Min(p => p.Left), scenario.Structure.Posts[0]), right = Math.Max(model.Plates.Max(p => p.Right), scenario.Structure.Posts.Last());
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
