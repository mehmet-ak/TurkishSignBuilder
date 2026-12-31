using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Rendering;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Suggestion
{
    /// <summary>
    /// Yol raporundan KGM kurallarına uygun tek bir levha önerir veya neden önermediğini söyler. Emin olunmayan yerde levha
    /// uydurmaz. Oyunu ve ağı görmez; aynı girdi her zaman aynı sonucu verir.
    /// </summary>
    internal static class SignSuggester
    {
        public const float HighwaySignSpacing = 80, StreetSignSpacing = 40;

        // Levha türlerinin karar noktasına uzaklıkları (metre).
        public const float MinDecisionDistance = TopologyAnalyzer.NearJunctionDistance;
        public const float MaxOverheadDistance = 250, MaxHighwayExitDistance = 600, MaxJunctionDistance = 250;
        public const float MaxStructureDistance = 250, MaxSettlementDistance = 150;

        public const float MinStructureLength = 50, MaxUnnamedBridgeLength = 1500;

        /// <summary>Bundan yakın yerin uzaklığı mesafe levhasına yazılmaz.</summary>
        private const float MinListedDistance = 500;
        private const int MaxListedTargets = 4;

        /// <summary>Harfleri okunmayan levha ne kadar iyi olursa olsun önerilmez.</summary>
        private const float MaxUnreadableConfidence = 0.3f;

        /// <summary>Tek direkli levhaya okunur boyda sığan ad.</summary>
        private const int MaxSinglePostName = 12;

        /// <summary>Bir kuralın önerisi; güveni henüz eşikten geçmemiştir.</summary>
        private sealed class Candidate
        {
            public SignConfig Config;
            public float Confidence;
            public string Summary;
        }

        public static SignSuggestionResult Suggest(SignSuggestionInput input)
        {
            var rejection = Reject(input);
            if (rejection != null)
                return rejection;

            // Kuralların önceliği bu sıradır; eşiği geçen ilk öneri kazanır.
            Candidate best = null;
            foreach (var rule in new Func<SignSuggestionInput, Candidate>[] { SuggestStructure, SuggestHighwayExit, SuggestJunction, SuggestSettlement, SuggestDistances })
            {
                var candidate = rule(input);
                if (candidate == null)
                    continue;
                if (!IsReadable(input, candidate.Config))
                {
                    candidate.Confidence = Math.Min(candidate.Confidence, MaxUnreadableConfidence);
                    candidate.Summary = "names are too long to read, " + candidate.Summary;
                }

                if (candidate.Confidence >= SignConfidence.Threshold)
                {
                    FillDrafts(candidate.Config);
                    return SignSuggestionResult.Suggest(candidate.Config, candidate.Confidence, candidate.Summary);
                }

                best = best == null || candidate.Confidence > best.Confidence ? candidate : best;
            }

            if (best != null)
                return SignSuggestionResult.Skip(SkipReason.LowConfidence, "too uncertain: " + best.Summary, best.Confidence);
            return HasMeaningfulTargets(input.Report)
                ? SignSuggestionResult.Skip(SkipReason.LowConfidence, Invariant($"no sign fits here: {Describe(input.Report)}"))
                : SignSuggestionResult.Skip(SkipReason.NoMeaningfulTargets, Invariant($"nothing worth writing: {Describe(input.Report)}"));
        }

        /// <summary>
        /// Seçili şablonun kullanmadığı alanlara da önerinin kendi adlarını yazar. Levhada görünmezler; oyuncu onaylamadan
        /// önce şablonu değiştirirse levha boş kalmaz.
        /// </summary>
        private static void FillDrafts(SignConfig config)
        {
            // Tek bölmenin metinleri ortak alanların kendisidir; onlara dokunmak levhayı değiştirirdi.
            if (config.Destinations.Count == 0 && config.Panels.Count > 1)
                config.Destinations = SignConfig.NormalizeDestinations(SignColumns.Split(config.Panels.SelectMany(p => p.Blocks).SelectMany(b => b.Destinations)));
            if (config.PlaceName.Length == 0 && config.Destinations.Count > 0)
                config.PlaceName = SignConfig.NormalizeName(config.Template == SignTemplate.DistanceKm ? SignLayout.SplitDistance(config.Destinations[0]).Name : SignColumns.Split(config.Destinations).First());
        }

        /// <summary>Hedeflere bakmadan verilen kesin retler.</summary>
        private static SignSuggestionResult Reject(SignSuggestionInput input)
        {
            var report = input.Report;
            if (report.Has(RoadAheadFlags.WrongWay) || input.RoadProfile.ForwardLaneCount == 0)
                return SignSuggestionResult.Skip(SkipReason.UnsupportedRoad, "no traffic in this direction");
            if (report.Road.Has(RoadEdgeFlags.Tunnel))
                return SignSuggestionResult.Skip(SkipReason.UnsupportedRoad, "inside a tunnel");
            if (report.Has(RoadAheadFlags.DeadEnd) || report.Decision == DecisionKind.DeadEnd)
                return SignSuggestionResult.Skip(SkipReason.DeadEnd, Invariant($"the road ends in {report.DecisionDistance:0} m"));
            if (report.Has(RoadAheadFlags.InsideRoundabout) || report.Has(RoadAheadFlags.NearJunction) || (IsJunction(report) && report.DecisionDistance < MinDecisionDistance))
                return SignSuggestionResult.Skip(SkipReason.TooCloseToDecision, Invariant($"{report.Decision} is only {report.DecisionDistance:0} m away"));

            var spacing = report.Road.Has(RoadEdgeFlags.Highway) ? HighwaySignSpacing : StreetSignSpacing;
            foreach (var sign in input.NearbySigns.Where(s => s.FacesSameTraffic).OrderBy(s => Math.Abs(s.Distance)).Take(1))
            {
                if (Math.Abs(sign.Distance) < spacing)
                    return SignSuggestionResult.Skip(SkipReason.DuplicateNearbySign, Invariant($"{sign.Template} sign {Math.Abs(sign.Distance):0} m away, closer than {spacing:0} m"));
            }

            return null;
        }

        /// <summary>Karar noktasından önceki ilk tünel veya köprünün isim levhası.</summary>
        private static Candidate SuggestStructure(SignSuggestionInput input)
        {
            // Uzaklığı 0 olan yapının içindeyiz; adı girişinde yazar, burada bilinen yalnızca kalan uzunluğudur.
            var structure = input.Report.Ahead.Where(d => d.Distance > 0 && d.Distance <= MaxStructureDistance && IsSignedStructure(d)).OrderBy(d => d.Distance).FirstOrDefault();
            if (structure == null)
                return null;

            var isTunnel = structure.Kind == DestinationKind.Tunnel;
            var isNamed = !string.IsNullOrWhiteSpace(structure.Name);
            var genericName = isTunnel ? (input.PreferTurkish ? "Tünel" : "Tunnel") : input.PreferTurkish ? "Köprü" : "Bridge";
            var config = CreateConfig(SignTemplate.StructureInfo, GetColours(input).Ground);
            config.StructureName = SignConfig.NormalizeName(isNamed ? RoadCodes.ToSignText(structure.Name) : genericName);
            config.StructureLength = SignDistances.ToStructureLength(structure.Length);
            config.StructureFigure = isTunnel ? StructureFigure.Tunnel : IsViaduct(structure.Name) ? StructureFigure.None : StructureFigure.Bridge;
            config.Carrier = GetRoadsideCarrier(input, config.StructureName);
            var quality = !isNamed ? (isTunnel ? 0.7f : 0.5f) : structure.IsCustomName ? 1 : 0.9f;
            return Create(config, SignConfidence.Combine(1, quality, 1), Invariant($"{structure.Kind} \"{config.StructureName}\", {structure.Length:0} m long, in {structure.Distance:0} m"));
        }

        /// <summary>
        /// Oyun yükseltilmiş yolun tamamını köprü sayar; adsız olanı ancak gerçek köprü nesnesiyse ve olağan uzunluktaysa bir
        /// yapıdır, değilse yolun kendisidir.
        /// </summary>
        private static bool IsSignedStructure(RoadDestination structure)
        {
            if (structure.Kind == DestinationKind.Tunnel)
                return structure.Length >= MinStructureLength;
            return structure.Kind == DestinationKind.Bridge && (!string.IsNullOrWhiteSpace(structure.Name)
                || (structure.IsBridgeAsset && structure.Length >= MinStructureLength && structure.Length <= MaxUnnamedBridgeLength));
        }

        private static bool IsViaduct(string name)
        {
            return name != null && (name.IndexOf("viyadü", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("viaduct", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>Otoyol çıkışı ve Y ayrımı: yakında şerit üstü levhalar, çıkışa 250 metreden uzakta mesafeli ön bilgi levhası.</summary>
        private static Candidate SuggestHighwayExit(SignSuggestionInput input)
        {
            var report = input.Report;
            if (report.Decision != DecisionKind.Diverge || !report.Road.Has(RoadEdgeFlags.Highway) || report.DecisionDistance > MaxHighwayExitDistance)
                return null;

            var arms = SignArm.CreateAll(report);
            var isFar = report.DecisionDistance > MaxOverheadDistance;
            var ramp = arms.Where(a => a.IsRamp).OrderByDescending(a => a.Quality).FirstOrDefault();
            if (ramp == null || !isFar)
            {
                // Nereye gittiği bilinmeyen rampa varken yalnızca ana hattı yazmak çıkışı gizler.
                return ramp != null && !ramp.HasContent ? null : SuggestPanels(input, arms, isFar ? SignDistances.ToAdvance(report.DecisionDistance) : string.Empty);
            }

            ramp.KeepBestTargets(3);
            if (!ramp.Targets.Any(t => t.IsMeaningful))
                return null;

            var config = CreateExitAdvance(input, ramp, SignDistances.ToAdvance(report.DecisionDistance));
            var decision = 1 - (ramp.IsTruncated ? SignConfidence.TruncatedPenalty : 0);
            var distance = SignConfidence.FitDistance(report.DecisionDistance, MaxOverheadDistance, MaxOverheadDistance, 500, MaxHighwayExitDistance);
            return Create(config, SignConfidence.Combine(decision, ramp.Quality, distance), Invariant($"exit in {report.DecisionDistance:0} m, {ramp}"));
        }

        private static SignConfig CreateExitAdvance(SignSuggestionInput input, SignArm ramp, string distance)
        {
            var colours = GetColours(input);
            var blocks = SignPanels.CreateBlocks(ramp, colours);
            if (ramp.Arrow != ArrowType.ExitRight || blocks.Count(b => b.BoxTheme.HasValue) > 1)
            {
                // Çıkış şablonunun oku hep sağa bakar ve tek kutusu vardır; ötekiler tek bölmeli levhayla gösterilir.
                var panels = SignPanels.Create(new List<SignArm> { ramp }, colours, input.RoadProfile.ForwardLaneCount);
                panels[0].ExitDistance = distance;
                return CreateOverhead(input, panels, colours.Ground);
            }

            var config = CreateConfig(SignTemplate.ExitDiverge, colours.Ground);
            config.ExitDistance = distance;
            config.LaneCount = SignConfig.NormalizeLaneCount(input.RoadProfile.ForwardLaneCount);
            var plain = blocks.FirstOrDefault(b => b.BoxTheme == null);
            if (plain != null)
            {
                config.RoadCode = plain.RoadCode;
                config.Destinations = plain.Destinations;
            }

            var box = blocks.FirstOrDefault(b => b.BoxTheme.HasValue);
            if (box != null)
            {
                config.SubBoxTheme = box.BoxTheme.Value;
                config.SubPanelRoadCode = box.RoadCode;
                config.SubPanelDestinations = box.Destinations;
            }

            // Mesafeli çıkış şablonu yol kenarı levhasıdır.
            config.Carrier = GetRoadsideCarrier(input);
            return config;
        }

        /// <summary>Kavşak ve dönel kavşak: hedefi bilinen her yön için bir bölme.</summary>
        private static Candidate SuggestJunction(SignSuggestionInput input)
        {
            var report = input.Report;
            var isHighwayDiverge = report.Decision == DecisionKind.Diverge && report.Road.Has(RoadEdgeFlags.Highway);
            if (!IsJunction(report) || isHighwayDiverge || report.DecisionDistance > MaxJunctionDistance)
                return null;
            return SuggestPanels(input, SignArm.CreateAll(report), string.Empty);
        }

        /// <param name="exitDistance">Her bölmeye yazılan mesafe; yakındaki kavşakta boş.</param>
        private static Candidate SuggestPanels(SignSuggestionInput input, List<SignArm> arms, string exitDistance)
        {
            var report = input.Report;
            var armCount = arms.Count;
            var shown = arms.Where(a => a.HasContent).ToList();
            // Yalnızca düz oku kalan levha, adı bilinmeyen dönüşü yok sayardı.
            if (shown.Count < armCount && shown.All(a => a.IsThrough))
                return null;
            // Beşinci bir yön levhaya sığmaz; en az şey söyleyen dönüş düşer.
            while (shown.Count > SignConfig.MaxPanels)
                shown.Remove(shown.Where(a => !a.IsThrough).OrderBy(a => a.Quality).First());
            shown.ForEach(a => a.KeepBestTargets(shown.Count <= 2 ? 3 : 2));
            bool IsWorthwhile() => shown.SelectMany(a => a.Targets).Any(t => t.IsMeaningful);
            if (!IsWorthwhile())
                return null;

            var config = CreateConfig();
            // Uzun bir ad bütün levhaların harflerini küçültür; yanında başka satır varsa o ad yazılmaz.
            while (!IsReadable(input, config))
            {
                var longest = shown.Select(a => (Arm: a, Target: a.LongestSpare)).Where(a => a.Target != null).OrderByDescending(a => a.Target.Text.Length).FirstOrDefault();
                if (longest.Target == null)
                    break;
                longest.Arm.Remove(longest.Target);
                config = CreateConfig();
            }

            if (!IsWorthwhile())
                return null;
            config = SignColumns.Arrange(config, shown, c => SignLegibility.GetLetterHeight(c, input.RoadProfile));

            var isDiverge = report.Decision == DecisionKind.Diverge;
            var decision = (isDiverge ? 1 : 0.9f) - (shown.Any(a => a.IsTruncated) ? SignConfidence.TruncatedPenalty : 0);
            var distance = report.Road.Has(RoadEdgeFlags.Highway) && isDiverge
                ? SignConfidence.FitDistance(report.DecisionDistance, MinDecisionDistance, 50, 500, MaxHighwayExitDistance)
                : SignConfidence.FitDistance(report.DecisionDistance, MinDecisionDistance, 30, 150, MaxJunctionDistance);
            // Levhada görünmeyen yönler de sayılır: dört koldan birini yazan levha sürücüye az şey söyler.
            var quality = shown.Sum(a => a.Quality) / armCount;
            return Create(config, SignConfidence.Combine(decision, quality, distance), Invariant($"{report.Decision} in {report.DecisionDistance:0} m, {string.Join(" | ", shown)}"));

            SignConfig CreateConfig()
            {
                var colours = GetColours(input);
                var panels = SignPanels.Create(shown, colours, input.RoadProfile.ForwardLaneCount);
                panels.ForEach(p => p.ExitDistance = exitDistance);
                return CreateOverhead(input, panels, colours.Ground);
            }
        }

        /// <summary>Meskûn mahal levhası (B-9): kavşaktan önce girilen ilçe.</summary>
        private static Candidate SuggestSettlement(SignSuggestionInput input)
        {
            if (input.Report.Road.Has(RoadEdgeFlags.Highway))
                return null;
            var district = SignTarget.CreateAll(input.Report.Ahead.Where(d => d.Kind == DestinationKind.District && d.Distance <= MaxSettlementDistance)).OrderBy(t => t.Distance).FirstOrDefault();
            if (district == null)
                return null;

            var config = CreateConfig(SignTemplate.Settlement, RoadTheme.StateRoadBlue);
            config.PlaceName = SignConfig.NormalizeName(district.Text);
            config.Carrier = GetRoadsideCarrier(input, config.PlaceName);
            var distance = SignConfidence.FitDistance(district.Distance, 0, 0, 100, MaxSettlementDistance);
            return Create(config, SignConfidence.Combine(1, district.Quality, distance), Invariant($"entering \"{config.PlaceName}\" in {district.Distance:0} m"));
        }

        /// <summary>Kavşak uzaktayken veya yokken, ana yolun ulaştığı yerler ve kilometreleri.</summary>
        private static Candidate SuggestDistances(SignSuggestionInput input)
        {
            var report = input.Report;
            if (!report.Road.IsBackbone || (IsJunction(report) && report.DecisionDistance <= MaxHighwayExitDistance))
                return null;

            var destinations = report.Ahead.Concat(report.Exits.Where(e => e.Direction != TurnDirection.UTurn).SelectMany(e => e.Destinations));
            var targets = SignTarget.Order(SignTarget.CreateAll(destinations))
                .Where(t => t.Rank <= TargetRank.District && t.Text.Length > 0 && t.Distance >= MinListedDistance)
                .GroupBy(t => t.Text, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).Take(MaxListedTargets).OrderBy(t => t.Distance).ToList();
            if (targets.Count == 0)
                return null;

            var config = CreateConfig(SignTemplate.DistanceKm, GetColours(input).Ground);
            config.LaneCount = SignConfig.NormalizeLaneCount(input.RoadProfile.ForwardLaneCount);
            config.RoadCode = string.Join(" ", RoadCodes.Parse(report.Road.Edge.RoadName).Codes);
            config.Destinations = targets.Select(t => SignDistances.ToRow(t.Text, t.Distance)).ToList();
            config.Carrier = GetRoadsideCarrier(input);
            var decision = report.Has(RoadAheadFlags.DecisionOutOfRange) || IsJunction(report) ? 1 : 0.8f;
            return Create(config, SignConfidence.Combine(decision, targets.Average(t => t.Quality), 1), Invariant($"no junction within {report.DecisionDistance:0} m, {string.Join(", ", config.Destinations)}"));
        }

        private static bool IsReadable(SignSuggestionInput input, SignConfig config)
        {
            return SignLegibility.IsReadable(config, input.RoadProfile, input.Report.Road.Has(RoadEdgeFlags.Highway));
        }

        private static bool IsJunction(RoadAheadReport report)
        {
            return report.Decision == DecisionKind.Junction || report.Decision == DecisionKind.Diverge || report.Decision == DecisionKind.Roundabout;
        }

        private static bool HasMeaningfulTargets(RoadAheadReport report)
        {
            return report.Ahead.Any(IsSignedStructure) || SignTarget.CreateAll(report.Ahead.Concat(report.Exits.SelectMany(e => e.Destinations))).Any(t => t.IsMeaningful);
        }

        private static SignColours GetColours(SignSuggestionInput input) => SignColours.Create(input.Report.Road, input.HighwayTheme);

        /// <summary>
        /// Çok bölmeli levha portaldadır, tek bölmeli olan iki şeritte L konsolda. Parselli caddede levhanın sığacağı tek yer
        /// kaldırımdır: orada çok bölmelinin harfleri okunmayacak kadar küçülür, tek bölmeli rahat sığar. Parselsiz dar yolda
        /// ise bölmelerin altında şerit yoktur; yolun dışında, çift direkte dururlar. T konsol önerilmez: levhasını refüje
        /// ortaladığı için yarısı karşı yönün üstüne gelir.
        /// </summary>
        private static CarrierType GetOverheadCarrier(SignSuggestionInput input, int panels)
        {
            var lanes = input.RoadProfile.ForwardLaneCount;
            if (input.RoadProfile.Sides.IsZoned || panels > lanes || lanes == 1)
                return panels > 1 && (input.RoadProfile.Sides.IsZoned || input.HasBarrier) ? CarrierType.FullGantry : GetRoadsideCarrier(input);
            return panels > 1 || (lanes > 2 && input.Report.Road.Has(RoadEdgeFlags.Highway)) ? CarrierType.FullGantry : CarrierType.CantileverL;
        }

        /// <summary>
        /// Yol kenarı levhası. Ses bariyerinin arkasında kalacaksa yolun üstüne asılır: levha 5,5 m'den yukarıdadır, bariyerin
        /// üstünden geçen kolu dar yolda konsol, geniş yolda portal taşır.
        /// </summary>
        /// <param name="name">İsim levhasının adı. Dar caddede tek direk yeter; uzun ad tek direğin levhasında okunmaz.</param>
        private static CarrierType GetRoadsideCarrier(SignSuggestionInput input, string name = null)
        {
            var lanes = input.RoadProfile.ForwardLaneCount;
            if (input.HasBarrier)
                return lanes > 2 ? CarrierType.FullGantry : CarrierType.CantileverL;
            var isNarrow = lanes == 1 && !input.Report.Road.Has(RoadEdgeFlags.Highway);
            return isNarrow && name != null && name.Length <= MaxSinglePostName ? CarrierType.SinglePost : CarrierType.TwinPost;
        }

        private static SignConfig CreateOverhead(SignSuggestionInput input, List<SignPanelConfig> panels, RoadTheme ground)
        {
            var config = CreateConfig(SignTemplate.LaneOverhead, ground);
            config.SetPanels(panels);
            config.Carrier = GetOverheadCarrier(input, panels.Count);
            return config;
        }

        private static SignConfig CreateConfig(SignTemplate template, RoadTheme theme)
        {
            var config = new SignConfig { Template = template, FootingMode = FootingMode.Auto };
            config.SetTheme(theme);
            return config;
        }

        private static Candidate Create(SignConfig config, float confidence, string summary)
        {
            return new Candidate { Config = config, Confidence = confidence, Summary = $"{config.Template}, {config.Theme}, {config.Carrier}: {summary}" };
        }

        private static string Describe(RoadAheadReport report) => Invariant($"{report.Decision} in {report.DecisionDistance:0} m, flags={report.Flags}");

        private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
    }
}
