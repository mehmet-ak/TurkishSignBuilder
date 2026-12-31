using System;
using System.Globalization;
using Colossal.UI.Binding;
using TurkishSignBuilder.Suggestion;

namespace TurkishSignBuilder.Systems
{
    /// <summary>Akıllı Öneri şeridindeki düğmeler. Adlar UI/src/bindings.ts ile aynı olmalıdır.</summary>
    public enum AutoSignAction
    {
        /// <summary>Önizlemeyi kalıcı tabelaya çevirir.</summary>
        Confirm,

        /// <summary>Aynı noktada karşı yön için yeniden önerir.</summary>
        Flip,

        /// <summary>Öneriyi veya ret nedenini kapatır; mod açık kalır.</summary>
        Dismiss,

        /// <summary>Otoyol levhalarının rengini ayarda değiştirir; öneri yeni renkle yenilenir.</summary>
        SwitchColor,
    }

    /// <summary>Son tıklanan noktanın sonucu. Levhanın kendisi paneldeki config'tir; oyuncu onu onaydan önce değiştirebilir.</summary>
    internal sealed class AutoSignResult
    {
        public SignSuggestionResult Suggestion { get; }
        public bool CanFlip { get; }

        /// <summary>Önerilen zemin ve onu neyin belirlediği.</summary>
        public SignColours Colours { get; }

        public AutoSignResult(SignSuggestionResult suggestion, bool canFlip, SignColours colours)
        {
            Suggestion = suggestion;
            CanFlip = canFlip;
            Colours = colours;
        }

        /// <summary>Tıklama başına bir günlük satırı.</summary>
        public string Describe(double readMs, double suggestMs)
        {
            var config = Suggestion.SuggestedConfig;
            return string.Format(CultureInfo.InvariantCulture, "AutoSign: {0}, confidence={1:0.00}, template={2}, support={3}, reason={4} ({5}), read={6:0.0}ms, suggest={7:0.0}ms",
                Suggestion.HasSuggestion ? "accepted" : "skipped", Suggestion.Confidence, config?.Template.ToString() ?? "-", config?.Carrier.ToString() ?? "-",
                Suggestion.SkipReason, Suggestion.ReasonSummary, readMs, suggestMs);
        }
    }

    /// <summary>AutoSignResult'ı UI'a yazar. Alan adları UI/src/bindings.ts içindeki AutoSign ile aynı olmalıdır.</summary>
    internal sealed class AutoSignWriter : IWriter<AutoSignResult>
    {
        public void Write(IJsonWriter writer, AutoSignResult value)
        {
            if (value == null)
            {
                writer.WriteNull();
                return;
            }

            writer.TypeBegin(typeof(AutoSignResult).FullName);
            writer.PropertyName("skipReason");
            writer.Write(value.Suggestion.SkipReason.ToString());
            writer.PropertyName("confidence");
            writer.Write((int)Math.Round(value.Suggestion.Confidence * 100));
            writer.PropertyName("canFlip");
            writer.Write(value.CanFlip);
            writer.PropertyName("theme");
            writer.Write(value.Colours.Ground.ToString());
            writer.PropertyName("themeChoice");
            writer.Write(value.Colours.Choice.ToString());
            writer.TypeEnd();
        }
    }
}
