using System;
using System.Collections.Generic;
using System.Linq;

namespace TurkishSignBuilder.Domain
{
    /// <summary>
    /// Şerit yönlendirme portalında yan yana duran levhalardan biri. Teması, içeriği ve oku komşularından bağımsızdır.
    /// </summary>
    public sealed class SignPanelConfig : IEquatable<SignPanelConfig>
    {
        public const int MaxBlocks = 3;

        /// <summary>Levhanın üzerinde durduğu şerit sayısı; portaldaki genişlik payını belirler.</summary>
        public int LaneSpan { get; set; } = 1;

        /// <summary>Levhanın dış zemini.</summary>
        public RoadTheme Theme { get; set; } = RoadTheme.StateRoadBlue;
        public ArrowType ArrowType { get; set; } = ArrowType.DownLane;

        /// <summary>
        /// Üstten alta 1-3 içerik bloğu. Boş liste, tek boş blok sayılır; <see cref="SignConfig.GetLanePanels"/>
        /// her zaman en az bir blok döndürür.
        /// </summary>
        public List<SignContentBlock> Blocks { get; set; } = new List<SignContentBlock>();

        /// <summary>Opsiyonel çıkış mesafesi ("500 m").</summary>
        public string ExitDistance { get; set; } = string.Empty;

        /// <summary>Opsiyonel kavşak numarası ("K4"); levhanın üstüne ayrı plaka olarak çizilir.</summary>
        public string JunctionNo { get; set; } = string.Empty;
        public PlaqueColor JunctionColor { get; set; } = PlaqueColor.Orange;

        /// <summary>Blok sayısını 1-3'e, dış zeminle aynı temalı kutuları düz bloğa indirger.</summary>
        public void NormalizeBlocks()
        {
            Blocks = (Blocks ?? new List<SignContentBlock>()).Take(MaxBlocks).ToList();
            if (Blocks.Count == 0)
                Blocks.Add(new SignContentBlock());

            foreach (var block in Blocks)
            {
                if (block.BoxTheme == Theme)
                    block.BoxTheme = null;
            }
        }

        public SignPanelConfig Clone()
        {
            return new SignPanelConfig
            {
                LaneSpan = LaneSpan,
                Theme = Theme,
                ArrowType = ArrowType,
                Blocks = Blocks.Select(b => b.Clone()).ToList(),
                ExitDistance = ExitDistance,
                JunctionNo = JunctionNo,
                JunctionColor = JunctionColor,
            };
        }

        public bool Equals(SignPanelConfig other)
        {
            if (other is null)
                return false;

            return LaneSpan == other.LaneSpan
                && Theme == other.Theme
                && ArrowType == other.ArrowType
                && Blocks.SequenceEqual(other.Blocks)
                && ExitDistance == other.ExitDistance
                && JunctionNo == other.JunctionNo
                && JunctionColor == other.JunctionColor;
        }

        public override bool Equals(object obj) => Equals(obj as SignPanelConfig);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = LaneSpan;
                hash = hash * 397 ^ (int)Theme;
                hash = hash * 397 ^ (int)ArrowType;
                hash = hash * 397 ^ (ExitDistance?.GetHashCode() ?? 0);
                hash = hash * 397 ^ (JunctionNo?.GetHashCode() ?? 0);
                hash = hash * 397 ^ (int)JunctionColor;
                foreach (var block in Blocks)
                    hash = hash * 397 ^ block.GetHashCode();
                return hash;
            }
        }

        public override string ToString()
        {
            return $"{{LaneSpan={LaneSpan}, Theme={Theme}, Arrow={ArrowType}, Blocks=[{string.Join(", ", Blocks)}], "
                + $"ExitDistance=\"{ExitDistance}\", JunctionNo=\"{JunctionNo}\", JunctionColor={JunctionColor}}}";
        }
    }
}
