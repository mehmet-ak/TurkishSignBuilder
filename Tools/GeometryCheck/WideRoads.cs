using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Rendering;

namespace TurkishSignBuilder.Tools
{
    /// <summary>1-6 şeritli portallar: ok sayısı, okların ve levhaların şeritlere hizası, portal açıklığı ve harf boyu.</summary>
    internal static partial class Program
    {
        private static readonly Dictionary<string, SignConfig> s_WidePortals = new[] { "1", "2", "3", "4", "5", "6", "4+1", "3+2", "4+2", "5+1", "2+2+2", "3+1+1+1" }.ToDictionary(s => s, s => Portal(s.Split('+').Select(int.Parse)
            .Select(span => new SignPanelConfig { LaneSpan = span, Theme = RoadTheme.HighwayGreen, Blocks = { new SignContentBlock { Destinations = { span > 2 ? "Woburn | Hedley" : "Gebze" } } } }).ToArray()));

        private static void CheckWideRoads()
        {
            Console.WriteLine("One to six lanes:");
            foreach (var portal in s_WidePortals)
            {
                var config = portal.Value;
                var lanes = config.LaneCount;
                var road = OneWay(lanes);
                var face = SignLayout.BuildFace(config);
                foreach (var carrier in new[] { CarrierType.FullGantry, CarrierType.BridgeMount })
                {
                    var structure = SignStructure.ForRoad(carrier, face, road, false);
                    var plates = new SignModelData(face, structure).Plates;
                    var isSpanned = structure.Posts.Count == 0 || (structure.Posts[0] < road.LeftEdge && structure.Posts[1] > road.RightEdge && Near(structure.Posts[1] - structure.Posts[0], lanes * 3.5f + 4.8f));

                    // Ok merkezleri dokudan okunur ve plakanın dünyadaki yerine çevrilir.
                    var arrows = plates.SelectMany((p, i) => FindArrows(face.Plates[i]).Select(x => p.Left + (float)x * (p.Right - p.Left))).ToList();
                    var expected = road.ForwardLanes.Select(l => l.Center).ToList();
                    var isAligned = arrows.Count == lanes && arrows.Zip(expected, (a, e) => Math.Abs(a - e)).All(d => d < 0.12f);
                    var isInside = plates.Min(p => p.Left) >= road.LeftEdge && plates.Max(p => p.Right) <= road.RightEdge && plates.Zip(plates.Skip(1), (a, b) => b.Left - a.Right).All(gap => gap > 0.05f);
                    Report($"{portal.Key} on {carrier}: {arrows.Count} arrows over {lanes} lanes, letters {structure.Scale * 100:0} cm, plates {plates.Min(p => p.Left):0.0}..{plates.Max(p => p.Right):0.0} m",
                        isSpanned && isAligned && isInside && structure.Scale >= 0.3f);
                }
            }
        }

        /// <summary>Şerit oklarının merkezleri, levha genişliğinin payı olarak: okların gövdesinden geçen satırdaki beyaz parçalar, iki yan çerçeve hariç.</summary>
        private static List<double> FindArrows(SignPlate plate)
        {
            const double throughStem = 0.81 + 1.376 / 2;

            var bitmap = plate.Rasterize();
            var y = (int)((plate.Height - throughStem) / plate.Height * bitmap.Height);
            var runs = new List<double>();
            for (var x = 0; x < bitmap.Width; x++)
            {
                var start = x;
                while (x < bitmap.Width && bitmap.Rgba[(y * bitmap.Width + x) * 4] > 128)
                    x++;
                if (x > start)
                    runs.Add((start + x) / 2.0 / bitmap.Width);
            }

            return runs.Skip(1).Take(Math.Max(runs.Count - 2, 0)).ToList();
        }
    }
}
