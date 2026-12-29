using System;
using System.Collections.Generic;

namespace TurkishSignBuilder.Domain
{
    /// <summary>Hazır KGM tasarımları. Adları ve sıraları arayüzdedir (UI/src/locale, UI/src/bindings.ts).</summary>
    public enum BuiltInPreset
    {
        HighwayGantry,
        StateRoadExit,
        TouristUrban,
        TownEntry,
        TunnelInfo,
    }

    public static class SignPresets
    {
        public static SignConfig Create(BuiltInPreset preset)
        {
            // Seçilen şablonun kullanmadığı alanlar da dolu kalır; şablon sonradan değiştirilince panel boş açılmaz.
            var config = SignConfig.CreateDefault();
            switch (preset)
            {
                case BuiltInPreset.HighwayGantry:
                    config.Carrier = CarrierType.FullGantry;
                    config.Template = SignTemplate.LaneOverhead;
                    config.SetPanels(new[]
                    {
                        new SignPanelConfig { LaneSpan = 2, Theme = RoadTheme.HighwayGreen, Blocks = { Block(null, "O-4 E80", "Ankara", "Bolu") } },
                        new SignPanelConfig
                        {
                            LaneSpan = 1, Theme = RoadTheme.HighwayGreen, ArrowType = ArrowType.ExitRight, JunctionNo = "K12",
                            Blocks = { Block(null, "", "İzmit"), Block(RoadTheme.StateRoadBlue, "D.100", "Gebze") },
                        },
                    });
                    break;
                case BuiltInPreset.StateRoadExit:
                    config.Carrier = CarrierType.TwinPost;
                    config.Template = SignTemplate.ExitDiverge;
                    config.SetTheme(RoadTheme.StateRoadBlue);
                    config.RoadCode = "D.575";
                    config.Destinations = new List<string> { "Bursa", "Yalova" };
                    config.ExitDistance = "500 m";
                    config.ExitNumber = "K4";
                    break;
                case BuiltInPreset.TouristUrban:
                    config.Carrier = CarrierType.CantileverL;
                    config.Template = SignTemplate.LaneOverhead;
                    config.SetPanels(new[]
                    {
                        new SignPanelConfig
                        {
                            LaneSpan = 2, Theme = RoadTheme.UrbanWhite, ArrowType = ArrowType.ExitRight,
                            Blocks = { Block(null, "", "Şehir Merkezi", "Otogar [otogar]"), Block(RoadTheme.TouristBrown, "", "Kale | Müze") },
                        },
                    });
                    break;
                case BuiltInPreset.TownEntry:
                    config.Carrier = CarrierType.TwinPost;
                    config.Template = SignTemplate.Settlement;
                    break;
                case BuiltInPreset.TunnelInfo:
                    config.Carrier = CarrierType.TwinPost;
                    config.Template = SignTemplate.StructureInfo;
                    config.SetTheme(RoadTheme.HighwayGreen);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(preset));
            }

            return config;
        }

        private static SignContentBlock Block(RoadTheme? box, string roadCode, params string[] destinations)
        {
            return new SignContentBlock { BoxTheme = box, RoadCode = roadCode, Destinations = new List<string>(destinations) };
        }
    }
}
