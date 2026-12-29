using System;
using System.Collections.Generic;
using System.Linq;

namespace TurkishSignBuilder.Domain
{
    /// <summary>
    /// Bir tabelanın 3 eksenli tanımı. Offline 2D çizim aracında da kullanılabilmesi için
    /// bilerek Unity/Colossal bağımlılığı içermez.
    /// </summary>
    public sealed class SignConfig : IEquatable<SignConfig>
    {
        public const int MinLaneCount = 1;
        public const int MaxLaneCount = 4;
        public const int MaxPanels = MaxLaneCount;
        public const int MaxRoadCodeLength = 24;
        public const int MaxDestinations = 6;
        public const int MaxDestinationLength = 40;
        public const int MaxSubPanelDestinations = 3;
        public const int MaxExitDistanceLength = 10;
        public const int MaxExitNumberLength = 6;

        public CarrierType Carrier { get; set; } = CarrierType.TwinPost;
        public RoadTheme Theme { get; set; } = RoadTheme.StateRoadBlue;
        public SignTemplate Template { get; set; } = SignTemplate.DistanceKm;
        public int LaneCount { get; set; } = 2;

        /// <summary>Boşluk, virgül veya / ile ayrılmış bir ya da daha çok yol kodu ("O-4 E80").</summary>
        public string RoadCode { get; set; } = string.Empty;

        /// <summary>Satırlar. "|" sütun ayırır; mesafe şablonunda sondaki sayı kilometredir ("Ankara 450").</summary>
        public List<string> Destinations { get; set; } = new List<string>();

        /// <summary>Çıkış şablonu: çıkışa kalan mesafe ("500 m"). Boşsa portal üstü ayrım levhası çizilir.</summary>
        public string ExitDistance { get; set; } = string.Empty;

        /// <summary>Çıkış şablonu: üstteki turuncu kavşak numarası ("K4").</summary>
        public string ExitNumber { get; set; } = string.Empty;

        /// <summary>Çıkış şablonu: başka yol sınıfına ait alt kutunun yol kodları ve hedefleri. İkisi de boşsa kutu yoktur.</summary>
        public string SubPanelRoadCode { get; set; } = string.Empty;
        public List<string> SubPanelDestinations { get; set; } = new List<string>();

        /// <summary>Alt kutunun yol sınıfı. Ana temadan farklı olmalıdır; tema <see cref="SetTheme"/> ile değiştirilir.</summary>
        public RoadTheme SubBoxTheme { get; set; } = GetFallbackSubBoxTheme(RoadTheme.StateRoadBlue);

        /// <summary>
        /// Şerit yönlendirme şablonunun soldan sağa bölmeleri. Boşsa levha tek parçadır ve üstteki ortak alanlardan
        /// çizilir. Okumak için <see cref="GetLanePanels"/>, değiştirmek için <see cref="SetPanels"/> kullanılır.
        /// </summary>
        public List<SignPanelConfig> Panels { get; set; } = new List<SignPanelConfig>();

        public static SignConfig CreateDefault()
        {
            return new SignConfig
            {
                RoadCode = "D.100",
                Destinations = new List<string> { "Ankara 190", "İstanbul 262" },
            };
        }

        /// <summary>Ana temayı değiştirir; alt kutu teması aynı kalırsa onu geçerli bir diğer temaya taşır.</summary>
        public void SetTheme(RoadTheme theme)
        {
            Theme = theme;
            if (SubBoxTheme == theme)
                SubBoxTheme = GetFallbackSubBoxTheme(theme);
        }

        /// <summary>Bölmelerin 1-4 adet ve toplam en fazla 4 şerit olacak şekilde düzeltilmiş kopyası.</summary>
        public List<SignPanelConfig> GetLanePanels()
        {
            if (Panels == null || Panels.Count == 0)
            {
                return new List<SignPanelConfig>
                {
                    new SignPanelConfig
                    {
                        LaneSpan = NormalizeLaneCount(LaneCount),
                        Theme = Theme,
                        Blocks = { new SignContentBlock { RoadCode = RoadCode, Destinations = new List<string>(Destinations) } },
                    },
                };
            }

            var panels = Panels.Take(MaxPanels).Select(p => p.Clone()).ToList();
            foreach (var panel in panels)
            {
                panel.LaneSpan = NormalizeLaneCount(panel.LaneSpan);
                panel.NormalizeBlocks();
            }

            ShrinkToFit(panels, MaxLaneCount, null);
            return panels;
        }

        /// <summary>Bölmeleri yazar ve LaneCount'u toplamlarına eşitler.</summary>
        public void SetPanels(IEnumerable<SignPanelConfig> panels)
        {
            Panels = panels.ToList();
            Panels = GetLanePanels();
            LaneCount = Panels.Sum(p => p.LaneSpan);

            // Tek bölmenin ilk bloğu, diğer şablonlarla ortak alanların kendisidir; şablon değişince yazılanlar kaybolmaz.
            if (Panels.Count == 1)
            {
                var block = Panels[0].Blocks[0];
                SetTheme(Panels[0].Theme);
                RoadCode = block.RoadCode;
                Destinations = new List<string>(block.Destinations);
            }
        }

        public void EditPanel(int index, Action<SignPanelConfig> edit)
        {
            var panels = GetLanePanels();
            if (index < 0 || index >= panels.Count)
                return;

            edit(panels[index]);
            SetPanels(panels);
        }

        /// <summary>Ortak alanlar başka bir şablonda değiştiğinde tek bölmeyi günceller. <see cref="SetPanels"/>'ın tersidir.</summary>
        public void SyncSinglePanel()
        {
            if (Panels.Count != 1)
                return;

            var panel = Panels[0].Clone();
            panel.Theme = Theme;
            panel.NormalizeBlocks();
            panel.Blocks[0].RoadCode = RoadCode;
            panel.Blocks[0].Destinations = new List<string>(Destinations);
            Panels = new List<SignPanelConfig> { panel };
        }

        public void EditBlock(int panelIndex, int blockIndex, Action<SignContentBlock> edit)
        {
            EditPanel(panelIndex, panel =>
            {
                if (blockIndex >= 0 && blockIndex < panel.Blocks.Count)
                    edit(panel.Blocks[blockIndex]);
            });
        }

        /// <summary>Bölmenin altına boş bir blok ekler; sırasını, yer yoksa -1 döndürür.</summary>
        public int AddBlock(int panelIndex)
        {
            var index = -1;
            EditPanel(panelIndex, panel =>
            {
                if (panel.Blocks.Count >= SignPanelConfig.MaxBlocks)
                    return;
                index = panel.Blocks.Count;
                panel.Blocks.Add(new SignContentBlock());
            });
            return index;
        }

        /// <summary>Bloğu siler. Bölmenin son bloğu silinmez.</summary>
        public bool RemoveBlock(int panelIndex, int blockIndex)
        {
            var removed = false;
            EditPanel(panelIndex, panel =>
            {
                if (panel.Blocks.Count <= 1 || blockIndex < 0 || blockIndex >= panel.Blocks.Count)
                    return;
                panel.Blocks.RemoveAt(blockIndex);
                removed = true;
            });
            return removed;
        }

        /// <summary>Toplam şerit sayısını değiştirir; fark en geniş bölmeye yansır, hiçbir bölme silinmez.</summary>
        public void SetLaneCount(int value)
        {
            var panels = GetLanePanels();
            var target = Math.Max(NormalizeLaneCount(value), panels.Count);
            ShrinkToFit(panels, target, null);
            GetWidest(panels, null).LaneSpan += target - panels.Sum(p => p.LaneSpan);
            SetPanels(panels);
        }

        /// <summary>Bölmenin şerit sayısını değiştirir; toplam 4'ü aşarsa diğer bölmelerin en genişi daralır.</summary>
        public void SetPanelLaneSpan(int index, int value)
        {
            var panels = GetLanePanels();
            if (index < 0 || index >= panels.Count)
                return;

            var others = panels.Count - 1;
            panels[index].LaneSpan = Math.Min(NormalizeLaneCount(value), MaxLaneCount - others);
            ShrinkToFit(panels, MaxLaneCount, panels[index]);
            SetPanels(panels);
        }

        /// <summary>
        /// Bir şeritlik bölme ekler: toplam 4'ün altındaysa seçili bölmenin sağına yeni şeritle, değilse en geniş
        /// bölmenin sağına onun bir şeridini alarak. Yeni bölmenin sırasını, yer yoksa -1 döndürür.
        /// </summary>
        public int AddPanel(int selectedIndex)
        {
            var panels = GetLanePanels();
            if (panels.Count >= MaxPanels)
                return -1;

            var source = panels[Math.Min(Math.Max(selectedIndex, 0), panels.Count - 1)];
            if (panels.Sum(p => p.LaneSpan) >= MaxLaneCount)
            {
                source = GetWidest(panels, null);
                source.LaneSpan--;
            }

            // IndexOf içerik karşılaştırır; aynı içerikli iki bölme karışmasın.
            var index = panels.FindIndex(p => ReferenceEquals(p, source)) + 1;
            panels.Insert(index, new SignPanelConfig
            {
                Theme = source.Theme,
                ArrowType = index == panels.Count ? ArrowType.ExitRight : ArrowType.DownLane,
            });
            SetPanels(panels);
            return index;
        }

        /// <summary>Bölmeyi siler; yolun şerit sayısı değişmesin diye şeritleri komşusuna kalır. Son bölme silinmez.</summary>
        public bool RemovePanel(int index)
        {
            var panels = GetLanePanels();
            if (panels.Count <= 1 || index < 0 || index >= panels.Count)
                return false;

            var span = panels[index].LaneSpan;
            panels.RemoveAt(index);
            panels[Math.Max(index - 1, 0)].LaneSpan += span;
            SetPanels(panels);
            return true;
        }

        private static SignPanelConfig GetWidest(List<SignPanelConfig> panels, SignPanelConfig except)
        {
            SignPanelConfig widest = null;
            foreach (var panel in panels)
            {
                if (!ReferenceEquals(panel, except) && (widest == null || panel.LaneSpan > widest.LaneSpan))
                    widest = panel;
            }

            return widest;
        }

        /// <summary>Toplam sınıra inene dek en geniş bölmeyi daraltır; bölme sayısı sınırı aşmamalıdır.</summary>
        private static void ShrinkToFit(List<SignPanelConfig> panels, int maxTotal, SignPanelConfig except)
        {
            while (panels.Sum(p => p.LaneSpan) > maxTotal)
                GetWidest(panels, except).LaneSpan--;
        }

        private static RoadTheme GetFallbackSubBoxTheme(RoadTheme theme)
        {
            return theme == RoadTheme.StateRoadBlue ? RoadTheme.UrbanWhite : RoadTheme.StateRoadBlue;
        }

        public static int NormalizeLaneCount(int value)
        {
            return Math.Min(Math.Max(value, MinLaneCount), MaxLaneCount);
        }

        public static string NormalizeRoadCode(string value) => NormalizeCode(value, MaxRoadCodeLength);

        public static string NormalizeExitNumber(string value) => NormalizeCode(value, MaxExitNumberLength);

        public static string NormalizeExitDistance(string value)
        {
            return Truncate((value ?? string.Empty).Trim(), MaxExitDistanceLength);
        }

        public static List<string> NormalizeDestinations(IEnumerable<string> values, int maxCount = MaxDestinations)
        {
            return (values ?? Enumerable.Empty<string>())
                .Select(v => Truncate((v ?? string.Empty).Trim(), MaxDestinationLength))
                .Where(v => v.Length > 0)
                .Take(maxCount)
                .ToList();
        }

        public SignConfig Clone()
        {
            return new SignConfig
            {
                Carrier = Carrier,
                Theme = Theme,
                Template = Template,
                LaneCount = LaneCount,
                RoadCode = RoadCode,
                Destinations = new List<string>(Destinations),
                ExitDistance = ExitDistance,
                ExitNumber = ExitNumber,
                SubBoxTheme = SubBoxTheme,
                SubPanelRoadCode = SubPanelRoadCode,
                SubPanelDestinations = new List<string>(SubPanelDestinations),
                Panels = Panels.Select(p => p.Clone()).ToList(),
            };
        }

        public bool Equals(SignConfig other)
        {
            if (other is null)
                return false;

            return Carrier == other.Carrier
                && Theme == other.Theme
                && Template == other.Template
                && LaneCount == other.LaneCount
                && RoadCode == other.RoadCode
                && Destinations.SequenceEqual(other.Destinations)
                && ExitDistance == other.ExitDistance
                && ExitNumber == other.ExitNumber
                && SubBoxTheme == other.SubBoxTheme
                && SubPanelRoadCode == other.SubPanelRoadCode
                && SubPanelDestinations.SequenceEqual(other.SubPanelDestinations)
                && Panels.SequenceEqual(other.Panels);
        }

        public override bool Equals(object obj) => Equals(obj as SignConfig);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = (int)Carrier;
                hash = hash * 397 ^ (int)Theme;
                hash = hash * 397 ^ (int)Template;
                hash = hash * 397 ^ LaneCount;
                hash = hash * 397 ^ (RoadCode?.GetHashCode() ?? 0);
                hash = hash * 397 ^ (ExitDistance?.GetHashCode() ?? 0);
                hash = hash * 397 ^ (ExitNumber?.GetHashCode() ?? 0);
                hash = hash * 397 ^ (int)SubBoxTheme;
                hash = hash * 397 ^ (SubPanelRoadCode?.GetHashCode() ?? 0);
                foreach (var destination in Destinations.Concat(SubPanelDestinations))
                    hash = hash * 397 ^ (destination?.GetHashCode() ?? 0);
                foreach (var panel in Panels)
                    hash = hash * 397 ^ panel.GetHashCode();
                return hash;
            }
        }

        public override string ToString()
        {
            return $"Carrier={Carrier}, Theme={Theme}, Template={Template}, LaneCount={LaneCount}, "
                + $"RoadCode=\"{RoadCode}\", Destinations=[{string.Join(", ", Destinations)}], "
                + $"ExitDistance=\"{ExitDistance}\", ExitNumber=\"{ExitNumber}\", SubBoxTheme={SubBoxTheme}, SubPanelRoadCode=\"{SubPanelRoadCode}\", "
                + $"SubPanelDestinations=[{string.Join(", ", SubPanelDestinations)}], Panels=[{string.Join(", ", Panels)}]";
        }

        private static string NormalizeCode(string value, int maxLength)
        {
            return Truncate((value ?? string.Empty).Trim().ToUpperInvariant(), maxLength);
        }

        private static string Truncate(string value, int maxLength)
        {
            return value.Length <= maxLength ? value : value.Substring(0, maxLength).TrimEnd();
        }
    }
}
