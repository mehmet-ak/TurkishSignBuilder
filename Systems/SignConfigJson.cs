using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Colossal.Json;
using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Systems
{
    /// <summary>
    /// Bir tasarımın, elle de okunabilen JSON karşılığı. İnce yerleşim tasarıma ait olmadığı için yazılmaz. Alanlar açıkça
    /// yazılır: oyunun yansımalı okuyucusu tanımadığı enum adını sessizce ilk değere düşürür ve RoadTheme? okuyamaz.
    /// </summary>
    internal static class SignConfigJson
    {
        public static Variant Write(SignConfig config)
        {
            return new ProxyObject
            {
                { "carrier", Text(config.Carrier) },
                { "theme", Text(config.Theme) },
                { "template", Text(config.Template) },
                { "laneCount", new ProxyNumber(config.LaneCount) },
                { "roadCode", Text(config.RoadCode) },
                { "destinations", List(config.Destinations, Text) },
                { "exitDistance", Text(config.ExitDistance) },
                { "exitNumber", Text(config.ExitNumber) },
                { "subBoxTheme", Text(config.SubBoxTheme) },
                { "subPanelRoadCode", Text(config.SubPanelRoadCode) },
                { "subPanelDestinations", List(config.SubPanelDestinations, Text) },
                { "panels", List(config.Panels, WritePanel) },
                { "placeName", Text(config.PlaceName) },
                { "population", Text(config.Population) },
                { "elevation", Text(config.Elevation) },
                { "isSettlementEnd", new ProxyBoolean(config.IsSettlementEnd) },
                { "structureFigure", Text(config.StructureFigure) },
                { "structureName", Text(config.StructureName) },
                { "structureLength", Text(config.StructureLength) },
            };
        }

        /// <summary>Eksik alan boş değerini korur, uzun yazılar kısaltılır; bilinmeyen bir enum adı veya yanlış tip hata verir.</summary>
        public static SignConfig Read(Variant data)
        {
            var empty = new SignConfig();
            var config = new SignConfig
            {
                Carrier = ReadEnum(data, "carrier", empty.Carrier),
                Template = ReadEnum(data, "template", empty.Template),
                LaneCount = SignConfig.NormalizeLaneCount(Find(data, "laneCount") is Variant lanes ? (int)lanes : empty.LaneCount),
                RoadCode = SignConfig.NormalizeRoadCode(ReadText(data, "roadCode")),
                Destinations = SignConfig.NormalizeDestinations(ReadTexts(data, "destinations")),
                ExitDistance = SignConfig.NormalizeExitDistance(ReadText(data, "exitDistance")),
                ExitNumber = SignConfig.NormalizeExitNumber(ReadText(data, "exitNumber")),
                SubBoxTheme = ReadEnum(data, "subBoxTheme", empty.SubBoxTheme),
                SubPanelRoadCode = SignConfig.NormalizeRoadCode(ReadText(data, "subPanelRoadCode")),
                SubPanelDestinations = SignConfig.NormalizeDestinations(ReadTexts(data, "subPanelDestinations"), SignConfig.MaxSubPanelDestinations),
                PlaceName = SignConfig.NormalizeName(ReadText(data, "placeName")),
                Population = SignConfig.NormalizePopulation(ReadText(data, "population")),
                Elevation = SignConfig.NormalizeMetres(ReadText(data, "elevation")),
                IsSettlementEnd = Find(data, "isSettlementEnd") is Variant end && (bool)end,
                StructureFigure = ReadEnum(data, "structureFigure", empty.StructureFigure),
                StructureName = SignConfig.NormalizeName(ReadText(data, "structureName")),
                StructureLength = SignConfig.NormalizeMetres(ReadText(data, "structureLength")),
            };
            config.SetTheme(ReadEnum(data, "theme", empty.Theme));
            var panels = ReadList(data, "panels").Select(ReadPanel).ToList();
            if (panels.Count > 0)
                config.SetPanels(panels);
            return config;
        }

        private static Variant WritePanel(SignPanelConfig panel)
        {
            return new ProxyObject
            {
                { "laneSpan", new ProxyNumber(panel.LaneSpan) },
                { "theme", Text(panel.Theme) },
                { "arrowType", Text(panel.ArrowType) },
                { "exitDistance", Text(panel.ExitDistance) },
                { "junctionNo", Text(panel.JunctionNo) },
                { "junctionColor", Text(panel.JunctionColor) },
                { "blocks", List(panel.Blocks, WriteBlock) },
            };
        }

        private static SignPanelConfig ReadPanel(Variant data)
        {
            var empty = new SignPanelConfig();
            return new SignPanelConfig
            {
                LaneSpan = Find(data, "laneSpan") is Variant span ? (int)span : empty.LaneSpan,
                Theme = ReadEnum(data, "theme", empty.Theme),
                ArrowType = ReadEnum(data, "arrowType", empty.ArrowType),
                ExitDistance = SignConfig.NormalizeExitDistance(ReadText(data, "exitDistance")),
                JunctionNo = SignConfig.NormalizeExitNumber(ReadText(data, "junctionNo")),
                JunctionColor = ReadEnum(data, "junctionColor", empty.JunctionColor),
                Blocks = ReadList(data, "blocks").Select(ReadBlock).ToList(),
            };
        }

        private static Variant WriteBlock(SignContentBlock block)
        {
            var result = new ProxyObject
            {
                { "roadCode", Text(block.RoadCode) },
                { "destinations", List(block.Destinations, Text) },
            };
            if (block.BoxTheme.HasValue)
                result.Add("boxTheme", Text(block.BoxTheme.Value));
            return result;
        }

        private static SignContentBlock ReadBlock(Variant data)
        {
            return new SignContentBlock
            {
                BoxTheme = Find(data, "boxTheme") is null ? (RoadTheme?)null : ReadEnum(data, "boxTheme", default(RoadTheme)),
                RoadCode = SignConfig.NormalizeRoadCode(ReadText(data, "roadCode")),
                Destinations = SignConfig.NormalizeDestinations(ReadTexts(data, "destinations")),
            };
        }

        private static Variant Text(string value) => new ProxyString(value ?? string.Empty);
        private static Variant Text<T>(T value) where T : struct, Enum => new ProxyString(value.ToString());

        private static Variant List<T>(IEnumerable<T> items, Func<T, Variant> write)
        {
            var result = new ProxyArray();
            foreach (var item in items)
                result.Add(write(item));
            return result;
        }

        /// <summary>Alan yoksa veya null ise null.</summary>
        internal static Variant Find(Variant data, string name)
        {
            if (!(data is ProxyObject))
                throw new InvalidDataException($"an object with \"{name}\" is expected");
            return data.TryGetValue(name, out var value) && !(value is ProxyNull) ? value : null;
        }

        internal static string ReadText(Variant data, string name) => Find(data, name)?.ToString() ?? string.Empty;

        internal static IEnumerable<Variant> ReadList(Variant data, string name)
        {
            var value = Find(data, name);
            if (value is null)
                return Enumerable.Empty<Variant>();
            return value as ProxyArray ?? throw new InvalidDataException($"\"{name}\" is not a list");
        }

        private static List<string> ReadTexts(Variant data, string name) => ReadList(data, name).Select(v => v.ToString()).ToList();

        private static T ReadEnum<T>(Variant data, string name, T fallback) where T : struct, Enum
        {
            var value = Find(data, name);
            if (value is null)
                return fallback;
            if (Enum.TryParse(value.ToString(), out T result) && Enum.IsDefined(typeof(T), result))
                return result;
            throw new InvalidDataException($"unknown {name} \"{value}\"");
        }
    }
}
