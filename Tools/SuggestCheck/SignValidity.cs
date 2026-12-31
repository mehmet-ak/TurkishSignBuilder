using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Rendering;
using TurkishSignBuilder.Suggestion;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Önerilen tasarımın, oyundaki yolun aynısından (2D düzen, taşıyıcı, yola oturma, mesh) hatasız geçtiği.</summary>
    internal static class SignValidity
    {
        public static int Count { get; private set; }
        public static float SmallestLetter { get; private set; } = float.MaxValue;
        public static string SmallestSign { get; private set; }

        public static void Check(SignSuggestionInput input, SignConfig config)
        {
            Count++;
            CheckFields(config);
            var face = SignLayout.BuildFace(config);
            var scene = face.Compose();
            Program.Check("the face has a real size", IsSize(scene.Width) && IsSize(scene.Height) && face.Plates.Count > 0 && face.Plates.All(p => IsSize(p.Width) && IsSize(p.Height)), $"{scene.Width} x {scene.Height}, {config}");
            Program.Check("the face renders", scene.Rasterize(64 / Math.Max(scene.Width, scene.Height)).Width > 0, config);

            // Aynı öneri köprüde, soldan akan trafikte ve boş arazide de kurulabilmelidir.
            foreach (var elevated in new[] { false, true })
            {
                foreach (var left in new[] { false, true })
                {
                    var site = SignSite.OnRoad(input.RoadProfile, left, false, new Vec3(100, 20, -50), 30);
                    var placement = SignPlacement.Create(site, config, face, _ => elevated ? 8 : 20);
                    CheckModel(face, placement.Structure, config);
                    if (!elevated && !left && placement.Structure.Scale < SmallestLetter)
                    {
                        SmallestLetter = placement.Structure.Scale;
                        SmallestSign = $"{config.Template} on {config.Carrier}, {face.Width:0} H wide";
                    }

                    if (!elevated)
                        Program.Check("the letters are readable", placement.Structure.Scale >= (input.Report.Road.Has(RoadEdgeFlags.Highway) ? SignLegibility.MinHighwayLetter : SignLegibility.MinStreetLetter), $"{placement}, {config}");
                    if (elevated && !input.RoadProfile.Surface.IsConfined)
                        Program.Check("an elevated road gets the compact footing by itself", placement.Structure.IsCompact, placement);
                }
            }

            CheckModel(face, SignStructure.Freestanding(config.Carrier, face, config.LaneCount), config);
        }

        /// <summary>Panelin ve kaydın kabul ettiği sınırlar: normalleştirme hiçbir alanı değiştirmemelidir.</summary>
        private static void CheckFields(SignConfig config)
        {
            var isNormal = config.StructureName == SignConfig.NormalizeName(config.StructureName) && config.PlaceName == SignConfig.NormalizeName(config.PlaceName)
                && config.StructureLength == SignConfig.NormalizeMetres(config.StructureLength) && config.ExitDistance == SignConfig.NormalizeExitDistance(config.ExitDistance)
                && config.RoadCode == SignConfig.NormalizeRoadCode(config.RoadCode) && config.SubPanelRoadCode == SignConfig.NormalizeRoadCode(config.SubPanelRoadCode)
                && config.Destinations.SequenceEqual(SignConfig.NormalizeDestinations(config.Destinations))
                && config.SubPanelDestinations.SequenceEqual(SignConfig.NormalizeDestinations(config.SubPanelDestinations, SignConfig.MaxSubPanelDestinations));
            Program.Check("every field is within the limits of the panel", isNormal && config.LaneCount >= SignConfig.MinLaneCount && config.LaneCount <= SignConfig.MaxLaneCount, config);
            Program.Check("the placement is left to the defaults", config.FootingMode == FootingMode.Auto && config.HeightOffset == 0 && config.LateralOffset == 0 && config.AngleOffset == 0, config);
            Program.Check("a clone is equal and draws the same face", config.Clone().Equals(config) && config.Clone().CreateFaceKey().Equals(config.CreateFaceKey()), config);
            Program.Check("the box differs from the ground", config.SubBoxTheme != config.Theme && config.Panels.All(p => p.Blocks.All(b => b.BoxTheme != p.Theme)), config);
            if (config.Template != SignTemplate.LaneOverhead)
                return;

            var panels = config.GetLanePanels();
            Program.Check("the panels are stored as they are drawn", panels.SequenceEqual(config.Panels) && panels.Sum(p => p.LaneSpan) == config.LaneCount, config);
            Program.Check("no panel is empty", panels.All(p => p.Blocks.All(b => b.RoadCode.Length > 0 || b.Destinations.Count > 0)), config);
            Program.Check("at most three destinations per panel", panels.All(p => p.Blocks.Sum(b => SignColumns.Split(b.Destinations).Count()) <= 3), config);
            Program.Check("no two panels have the same arrow", panels.Select(p => p.ArrowType).Distinct().Count() == panels.Count, config);
        }

        private static void CheckModel(SignFace face, SignStructure structure, SignConfig config)
        {
            var mesh = new SignModelData(face, structure).Mesh;
            var isValid = mesh.Positions.Count > 0 && mesh.Positions.Concat(mesh.Normals).All(v => IsFinite(v.X) && IsFinite(v.Y) && IsFinite(v.Z))
                && mesh.Submeshes.Count == SignModelData.FirstPlateSubmesh + face.Plates.Count && mesh.Submeshes.All(s => s.Count > 0 && s.Count % 3 == 0 && s.All(i => i >= 0 && i < mesh.Positions.Count));
            Program.Check("the 3D model is valid", isValid && structure.Scale > 0, $"{structure}, {config}");

            // Kayıttan okunurken uygulanan sınırlar.
            var restored = SignStructure.Restore(structure.Carrier, structure.Posts, structure.FaceCenter, structure.Scale, structure.FaceBottom, structure.FoundationDepth, structure.IsCompact);
            Program.Check("the structure can be saved and loaded", restored.Equals(structure), structure);
        }

        private static bool IsSize(double value) => value > 0 && value < 1000;
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && Math.Abs(value) < SignStructure.MaxExtent;
    }
}
