using Colossal.UI.Binding;
using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Systems
{
    /// <summary>SignConfig'i UI'a yazar. Alan adları UI/src/bindings.ts içindeki aynı adlı arayüzlerle aynı olmalıdır.</summary>
    internal sealed class SignConfigWriter : IWriter<SignConfig>
    {
        /// <summary>UI'da "Düz" seçeneğinin değeri; null yerine metin gider, böylece her iki yönde tek tip okunur.</summary>
        public const string NoBox = "None";

        public void Write(IJsonWriter writer, SignConfig value)
        {
            writer.TypeBegin(typeof(SignConfig).FullName);
            writer.PropertyName("carrier");
            writer.Write(value.Carrier.ToString());
            writer.PropertyName("theme");
            writer.Write(value.Theme.ToString());
            writer.PropertyName("template");
            writer.Write(value.Template.ToString());
            writer.PropertyName("laneCount");
            writer.Write(value.LaneCount);
            writer.PropertyName("roadCode");
            writer.Write(value.RoadCode);
            writer.PropertyName("destinations");
            writer.Write(value.Destinations);
            writer.PropertyName("exitDistance");
            writer.Write(value.ExitDistance);
            writer.PropertyName("exitNumber");
            writer.Write(value.ExitNumber);
            writer.PropertyName("subBoxTheme");
            writer.Write(value.SubBoxTheme.ToString());
            writer.PropertyName("subPanelRoadCode");
            writer.Write(value.SubPanelRoadCode);
            writer.PropertyName("subPanelDestinations");
            writer.Write(value.SubPanelDestinations);

            // UI'ın "bölme yok" durumunu ayrıca ele alması gerekmesin diye her zaman çözülmüş liste (1-4) yazılır.
            var panels = value.GetLanePanels();
            writer.PropertyName("panels");
            writer.ArrayBegin(panels.Count);
            foreach (var panel in panels)
                WritePanel(writer, panel);
            writer.ArrayEnd();

            writer.PropertyName("placeName");
            writer.Write(value.PlaceName);
            writer.PropertyName("population");
            writer.Write(value.Population);
            writer.PropertyName("elevation");
            writer.Write(value.Elevation);
            writer.PropertyName("isSettlementEnd");
            writer.Write(value.IsSettlementEnd);
            writer.PropertyName("structureFigure");
            writer.Write(value.StructureFigure.ToString());
            writer.PropertyName("structureName");
            writer.Write(value.StructureName);
            writer.PropertyName("structureLength");
            writer.Write(value.StructureLength);
            writer.PropertyName("heightOffset");
            writer.Write(value.HeightOffset);
            writer.PropertyName("lateralOffset");
            writer.Write(value.LateralOffset);
            writer.PropertyName("angleOffset");
            writer.Write(value.AngleOffset);
            writer.PropertyName("footingMode");
            writer.Write(value.FootingMode.ToString());
            writer.TypeEnd();
        }

        private static void WritePanel(IJsonWriter writer, SignPanelConfig panel)
        {
            writer.TypeBegin(typeof(SignPanelConfig).FullName);
            writer.PropertyName("laneSpan");
            writer.Write(panel.LaneSpan);
            writer.PropertyName("theme");
            writer.Write(panel.Theme.ToString());
            writer.PropertyName("arrowType");
            writer.Write(panel.ArrowType.ToString());
            writer.PropertyName("exitDistance");
            writer.Write(panel.ExitDistance);
            writer.PropertyName("junctionNo");
            writer.Write(panel.JunctionNo);
            writer.PropertyName("junctionColor");
            writer.Write(panel.JunctionColor.ToString());
            writer.PropertyName("blocks");
            writer.ArrayBegin(panel.Blocks.Count);
            foreach (var block in panel.Blocks)
                WriteBlock(writer, block);
            writer.ArrayEnd();
            writer.TypeEnd();
        }

        private static void WriteBlock(IJsonWriter writer, SignContentBlock block)
        {
            writer.TypeBegin(typeof(SignContentBlock).FullName);
            writer.PropertyName("boxTheme");
            writer.Write(block.BoxTheme?.ToString() ?? NoBox);
            writer.PropertyName("roadCode");
            writer.Write(block.RoadCode);
            writer.PropertyName("destinations");
            writer.Write(block.Destinations);
            writer.TypeEnd();
        }
    }
}
