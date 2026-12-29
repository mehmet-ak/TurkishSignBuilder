using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Geometry;

namespace TurkishSignBuilder.Systems
{
    /// <summary>Kayda yazılan tek tabela.</summary>
    internal sealed class SignRecord
    {
        public SignConfig Config { get; }
        public SignPlacement Placement { get; }

        public SignRecord(SignConfig config, SignPlacement placement)
        {
            Config = config;
            Placement = placement;
        }
    }

    internal sealed class SignSaveContent
    {
        public List<SignRecord> Signs { get; } = new List<SignRecord>();

        /// <summary>Verinin yazıldığı biçim sürümü; boş veya anlaşılamayan veride 0.</summary>
        public int Version { get; set; }

        /// <summary>Atlanan tabelaların nedenleri.</summary>
        public List<string> Problems { get; } = new List<string>();

        /// <summary>Veri bir bütün olarak anlaşılamadı (gelecek sürüm veya bozuk başlık); Signs boştur.</summary>
        public bool Unreadable { get; set; }
    }

    /// <summary>
    /// Tabelaların sürümlü ikili biçimi: [sürüm][adet] ve her tabela için [uzunluk][veri]. Bozuk bir tabela yalnızca
    /// kendisini kaybettirir. Oyuna ve Unity'ye bağımlı değildir; Tools/SaveCheck oyunu açmadan test eder.
    /// Yeni alanlar tabela verisinin sonuna eklenir ve SchemaVersion artırılır; eski sürümün baytları hep aynen başta kalır.
    /// Eski kayıtta bulunmayan alanlar SignConfig'teki boş değerlerini korur.
    /// </summary>
    internal static class SignSaveFormat
    {
        /// <summary>1: v1.0.0. 2: turistik tema, meskûn mahal ve yapı şablonları. 3: T konsol, köprü montajı ve ince yerleşim. 4: kaide modu ve yükseltilmiş yol.</summary>
        public const int SchemaVersion = 4;
        private const int OldestVersion = 1;

        // Bozuk bir sayının dev listeler ayırtmasını önleyen üst sınırlar; geçerli tabelalar bunlara yaklaşmaz.
        private const int MaxItems = 64;
        private const float MaxCoordinate = 1e6f;
        private const float MaxSurfaceLevel = 10;

        public static byte[] Encode(IReadOnlyCollection<SignRecord> signs)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(SchemaVersion);
                writer.Write(signs.Count);
                foreach (var sign in signs)
                {
                    var data = EncodeSign(sign);
                    writer.Write(data.Length);
                    writer.Write(data);
                }

                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Hiçbir girdide hata fırlatmaz; okunamayanlar Problems'a yazılır.</summary>
        public static SignSaveContent Decode(byte[] data)
        {
            var content = new SignSaveContent();
            if (data.Length == 0)
                return content;

            using (var stream = new MemoryStream(data))
            using (var reader = new BinaryReader(stream, Encoding.UTF8))
            {
                if (data.Length < 2 * sizeof(int))
                    return Reject(content, $"the header is truncated ({data.Length} bytes)");

                var version = reader.ReadInt32();
                if (version < OldestVersion || version > SchemaVersion)
                    return Reject(content, $"schema version {version} is not supported (this mod reads {OldestVersion}-{SchemaVersion})");
                content.Version = version;

                var count = reader.ReadInt32();
                if (count < 0)
                    return Reject(content, $"invalid sign count {count}");

                for (var i = 0; i < count; i++)
                {
                    var left = data.Length - stream.Position;
                    var length = left >= sizeof(int) ? reader.ReadInt32() : -1;
                    if (length < 0 || length > left - sizeof(int))
                    {
                        // Uzunluk bozuksa sonraki tabelaların yeri bilinemez.
                        content.Problems.Add($"signs #{i + 1}-{count}: data is truncated");
                        break;
                    }

                    try
                    {
                        content.Signs.Add(DecodeSign(reader.ReadBytes(length), version));
                    }
                    catch (Exception exception)
                    {
                        content.Problems.Add($"sign #{i + 1}: {exception.Message}");
                    }
                }
            }

            return content;
        }

        private static SignSaveContent Reject(SignSaveContent content, string problem)
        {
            content.Problems.Add(problem);
            content.Unreadable = true;
            return content;
        }

        private static byte[] EncodeSign(SignRecord sign)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                WriteConfig(writer, sign.Config);
                WritePlacement(writer, sign.Placement);
                WriteVersion2(writer, sign.Config);
                WriteVersion3(writer, sign.Config);
                WriteVersion4(writer, sign);
                writer.Flush();
                return stream.ToArray();
            }
        }

        private static SignRecord DecodeSign(byte[] data, int version)
        {
            using (var stream = new MemoryStream(data))
            using (var reader = new BinaryReader(stream, Encoding.UTF8))
            {
                var config = ReadConfig(reader);
                var createPlacement = ReadPlacement(reader, config.Carrier);
                if (version >= 2)
                    ReadVersion2(reader, config);
                if (version >= 3)
                    ReadVersion3(reader, config);

                // Yerin son parçaları sürüm 4'ün sonundadır; eski kayıtlarda kaide hep zemine uzar, yol yükseltilmiş sayılmaz.
                var compact = false;
                var surface = RoadSurface.Unknown;
                if (version >= 4)
                    (compact, surface) = ReadVersion4(reader, config);
                var placement = createPlacement(compact, surface);
                if (stream.Position != data.Length)
                    throw new InvalidDataException($"{data.Length - stream.Position} unexpected bytes at the end");
                return new SignRecord(config, placement);
            }
        }

        private static void WriteConfig(BinaryWriter writer, SignConfig config)
        {
            writer.Write((byte)config.Carrier);
            writer.Write((byte)config.Theme);
            writer.Write((byte)config.Template);
            writer.Write(config.LaneCount);
            writer.Write(config.RoadCode ?? string.Empty);
            WriteList(writer, config.Destinations, WriteText);
            writer.Write(config.ExitDistance ?? string.Empty);
            writer.Write(config.ExitNumber ?? string.Empty);
            writer.Write((byte)config.SubBoxTheme);
            writer.Write(config.SubPanelRoadCode ?? string.Empty);
            WriteList(writer, config.SubPanelDestinations, WriteText);
            WriteList(writer, config.Panels, WritePanel);
        }

        private static SignConfig ReadConfig(BinaryReader reader)
        {
            return new SignConfig
            {
                Carrier = ReadEnum<CarrierType>(reader),
                Theme = ReadEnum<RoadTheme>(reader),
                Template = ReadEnum<SignTemplate>(reader),
                LaneCount = ReadLaneCount(reader),
                RoadCode = reader.ReadString(),
                Destinations = ReadList(reader, r => r.ReadString()),
                ExitDistance = reader.ReadString(),
                ExitNumber = reader.ReadString(),
                SubBoxTheme = ReadEnum<RoadTheme>(reader),
                SubPanelRoadCode = reader.ReadString(),
                SubPanelDestinations = ReadList(reader, r => r.ReadString()),
                Panels = ReadList(reader, ReadPanel),
            };
        }

        private static void WriteVersion2(BinaryWriter writer, SignConfig config)
        {
            WriteText(writer, config.PlaceName);
            WriteText(writer, config.Population);
            WriteText(writer, config.Elevation);
            writer.Write(config.IsSettlementEnd);
            writer.Write((byte)config.StructureFigure);
            WriteText(writer, config.StructureName);
            WriteText(writer, config.StructureLength);
        }

        private static void ReadVersion2(BinaryReader reader, SignConfig config)
        {
            config.PlaceName = reader.ReadString();
            config.Population = reader.ReadString();
            config.Elevation = reader.ReadString();
            config.IsSettlementEnd = reader.ReadBoolean();
            config.StructureFigure = ReadEnum<StructureFigure>(reader);
            config.StructureName = reader.ReadString();
            config.StructureLength = reader.ReadString();
        }

        private static void WriteVersion3(BinaryWriter writer, SignConfig config)
        {
            writer.Write(config.HeightOffset);
            writer.Write(config.LateralOffset);
            writer.Write(config.AngleOffset);
        }

        private static void ReadVersion3(BinaryReader reader, SignConfig config)
        {
            int height = reader.ReadInt32(), lateral = reader.ReadInt32(), angle = reader.ReadInt32();
            config.SetOffsets(height, lateral, angle);
            if (config.HeightOffset != height || config.LateralOffset != lateral || config.AngleOffset != angle)
                throw new InvalidDataException($"placement offsets {height}, {lateral}, {angle} are out of range");
        }

        private static void WriteVersion4(BinaryWriter writer, SignRecord sign)
        {
            var surface = sign.Placement.Site.Road?.Surface ?? RoadSurface.Unknown;
            writer.Write((byte)sign.Config.FootingMode);
            writer.Write(sign.Placement.Structure.IsCompact);
            writer.Write(surface.IsElevated);
            writer.Write(surface.Left);
            writer.Write(surface.Right);
            writer.Write(surface.Lanes);
        }

        private static (bool Compact, RoadSurface Surface) ReadVersion4(BinaryReader reader, SignConfig config)
        {
            config.FootingMode = ReadEnum<FootingMode>(reader);
            var compact = reader.ReadBoolean();
            return (compact, new RoadSurface(reader.ReadBoolean(), ReadNumber(reader, MaxSurfaceLevel), ReadNumber(reader, MaxSurfaceLevel), ReadNumber(reader, MaxSurfaceLevel)));
        }

        private static void WritePanel(BinaryWriter writer, SignPanelConfig panel)
        {
            writer.Write(panel.LaneSpan);
            writer.Write((byte)panel.Theme);
            writer.Write((byte)panel.ArrowType);
            writer.Write(panel.ExitDistance ?? string.Empty);
            writer.Write(panel.JunctionNo ?? string.Empty);
            writer.Write((byte)panel.JunctionColor);
            WriteList(writer, panel.Blocks, WriteBlock);
        }

        private static SignPanelConfig ReadPanel(BinaryReader reader)
        {
            return new SignPanelConfig
            {
                LaneSpan = ReadLaneCount(reader),
                Theme = ReadEnum<RoadTheme>(reader),
                ArrowType = ReadEnum<ArrowType>(reader),
                ExitDistance = reader.ReadString(),
                JunctionNo = reader.ReadString(),
                JunctionColor = ReadEnum<PlaqueColor>(reader),
                Blocks = ReadList(reader, ReadBlock),
            };
        }

        private static void WriteBlock(BinaryWriter writer, SignContentBlock block)
        {
            writer.Write(block.BoxTheme.HasValue);
            if (block.BoxTheme.HasValue)
                writer.Write((byte)block.BoxTheme.Value);
            writer.Write(block.RoadCode ?? string.Empty);
            WriteList(writer, block.Destinations, WriteText);
        }

        private static SignContentBlock ReadBlock(BinaryReader reader)
        {
            return new SignContentBlock
            {
                BoxTheme = reader.ReadBoolean() ? ReadEnum<RoadTheme>(reader) : (RoadTheme?)null,
                RoadCode = reader.ReadString(),
                Destinations = ReadList(reader, r => r.ReadString()),
            };
        }

        private static void WritePlacement(BinaryWriter writer, SignPlacement placement)
        {
            var site = placement.Site;
            writer.Write(site.Road != null);
            if (site.Road != null)
            {
                writer.Write(site.RoadsideOnLeft);
                writer.Write(site.Flipped);
                writer.Write(site.Road.LeftEdge);
                writer.Write(site.Road.RightEdge);
                WriteList(writer, site.Road.Lanes, WriteLane);
            }

            WriteVector(writer, site.Position);
            writer.Write(site.Heading);

            // Taşıyıcı tipi config'dedir, yinelenmez.
            var structure = placement.Structure;
            WriteList(writer, structure.Posts, (w, post) => w.Write(post));
            writer.Write(structure.FaceCenter);
            writer.Write(structure.Scale);
            writer.Write(structure.FaceBottom);
            writer.Write(structure.FoundationDepth);
            WriteVector(writer, placement.Position);
            writer.Write(placement.Heading);
        }

        /// <returns>Kısa kaide ve yol yüzeyi okununca yeri oluşturan işlev.</returns>
        private static Func<bool, RoadSurface, SignPlacement> ReadPlacement(BinaryReader reader, CarrierType carrier)
        {
            Func<RoadSurface, SignSite> createSite;
            if (reader.ReadBoolean())
            {
                bool roadsideOnLeft = reader.ReadBoolean(), flipped = reader.ReadBoolean();
                float left = ReadNumber(reader, SignStructure.MaxExtent), right = ReadNumber(reader, SignStructure.MaxExtent);
                var lanes = ReadList(reader, ReadLane);
                var origin = ReadVector(reader);
                var direction = ReadNumber(reader, MaxCoordinate);
                createSite = surface => SignSite.OnRoad(new RoadProfile(left, right, lanes, surface), roadsideOnLeft, flipped, origin, direction);
            }
            else
            {
                var site = SignSite.OnTerrain(ReadVector(reader), ReadNumber(reader, MaxCoordinate));
                createSite = _ => site;
            }

            var posts = ReadList(reader, r => r.ReadSingle());
            float faceCenter = reader.ReadSingle(), scale = reader.ReadSingle(), faceBottom = reader.ReadSingle(), foundationDepth = reader.ReadSingle();
            var position = ReadVector(reader);
            var heading = ReadNumber(reader, MaxCoordinate);
            return (compact, surface) => new SignPlacement(createSite(surface),
                SignStructure.Restore(carrier, posts, faceCenter, scale, faceBottom, foundationDepth, compact), position, heading);
        }

        private static void WriteLane(BinaryWriter writer, RoadLane lane)
        {
            writer.Write(lane.Center);
            writer.Write(lane.Width);
            writer.Write(lane.Forward);
        }

        private static RoadLane ReadLane(BinaryReader reader)
        {
            return new RoadLane(ReadNumber(reader, SignStructure.MaxExtent), ReadNumber(reader, SignStructure.MaxExtent), reader.ReadBoolean());
        }

        private static void WriteVector(BinaryWriter writer, Vec3 value)
        {
            writer.Write(value.X);
            writer.Write(value.Y);
            writer.Write(value.Z);
        }

        private static Vec3 ReadVector(BinaryReader reader)
        {
            return new Vec3(ReadNumber(reader, MaxCoordinate), ReadNumber(reader, MaxCoordinate), ReadNumber(reader, MaxCoordinate));
        }

        private static void WriteText(BinaryWriter writer, string value) => writer.Write(value ?? string.Empty);

        private static void WriteList<T>(BinaryWriter writer, IReadOnlyCollection<T> items, Action<BinaryWriter, T> write)
        {
            writer.Write((byte)items.Count);
            foreach (var item in items)
                write(writer, item);
        }

        private static List<T> ReadList<T>(BinaryReader reader, Func<BinaryReader, T> read)
        {
            var count = reader.ReadByte();
            if (count > MaxItems)
                throw new InvalidDataException($"list of {count} items is too long");
            return Enumerable.Range(0, count).Select(_ => read(reader)).ToList();
        }

        private static T ReadEnum<T>(BinaryReader reader) where T : struct, Enum
        {
            var value = (T)Enum.ToObject(typeof(T), reader.ReadByte());
            if (!Enum.IsDefined(typeof(T), value))
                throw new InvalidDataException($"unknown {typeof(T).Name} {value}");
            return value;
        }

        private static int ReadLaneCount(BinaryReader reader)
        {
            var value = reader.ReadInt32();
            if (value != SignConfig.NormalizeLaneCount(value))
                throw new InvalidDataException($"invalid lane count {value}");
            return value;
        }

        /// <summary>Sonsuz, NaN ve akıl dışı büyük değerleri reddeder; bunlar mesh üretimini ve çizimi bozar.</summary>
        private static float ReadNumber(BinaryReader reader, float limit)
        {
            var value = reader.ReadSingle();
            if (!(Math.Abs(value) <= limit))
                throw new InvalidDataException($"number {value} is out of range");
            return value;
        }
    }
}
