using System;
using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Suggestion
{
    /// <summary>Neden levha önerilmediği.</summary>
    internal enum SkipReason
    {
        None,
        DeadEnd,

        /// <summary>Kavşağın içi veya çok yakını; sürücü levhayı okuyup karar veremez.</summary>
        TooCloseToDecision,

        /// <summary>Yakında aynı sürücüye bakan bir tabela var.</summary>
        DuplicateNearbySign,

        /// <summary>Levhaya yazmaya değer hiçbir hedef yok.</summary>
        NoMeaningfulTargets,

        /// <summary>Hedef var, ama bu yer hiçbir levhaya uygun değil veya güven eşiğin altında.</summary>
        LowConfidence,

        /// <summary>Tabela konamayan yol: ters yön, taşıt şeridi olmayan yol veya tünelin içi.</summary>
        UnsupportedRoad,
    }

    internal sealed class SignSuggestionResult
    {
        public bool HasSuggestion => SuggestedConfig != null;

        /// <summary>0 ile 1 arasında; kesin retlerde 0.</summary>
        public float Confidence { get; }
        public SkipReason SkipReason { get; }

        /// <summary>Doğrudan çizilip yerleştirilebilen tasarım; öneri yoksa null.</summary>
        public SignConfig SuggestedConfig { get; }

        /// <summary>Günlük için tek satırlık teknik özet; her zaman İngilizcedir.</summary>
        public string ReasonSummary { get; }

        private SignSuggestionResult(SignConfig config, SkipReason skipReason, float confidence, string summary)
        {
            SuggestedConfig = config;
            SkipReason = skipReason;
            Confidence = confidence;
            ReasonSummary = summary;
        }

        public static SignSuggestionResult Suggest(SignConfig config, float confidence, string summary)
        {
            return new SignSuggestionResult(config ?? throw new ArgumentNullException(nameof(config)), SkipReason.None, confidence, summary);
        }

        public static SignSuggestionResult Skip(SkipReason reason, string summary, float confidence = 0)
        {
            return new SignSuggestionResult(null, reason, confidence, summary);
        }

        public override string ToString()
        {
            return FormattableString.Invariant($"{(HasSuggestion ? "suggested" : "skipped, " + SkipReason)} ({Confidence:0.00}): {ReasonSummary}");
        }
    }
}
