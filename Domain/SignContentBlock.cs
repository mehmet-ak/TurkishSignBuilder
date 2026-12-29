using System;
using System.Collections.Generic;
using System.Linq;

namespace TurkishSignBuilder.Domain
{
    /// <summary>Bölme içindeki tek içerik bloğu: yol kodları ve hedefler, istenirse kendi yol sınıfının kutusunda.</summary>
    public sealed class SignContentBlock : IEquatable<SignContentBlock>
    {
        /// <summary>null ise içerik doğrudan bölme zeminine, değilse bu temanın çerçeveli iç kutusuna çizilir.</summary>
        public RoadTheme? BoxTheme { get; set; }

        /// <summary>Boşluk, virgül veya / ile ayrılmış bir ya da daha çok yol kodu ("O-4 E80").</summary>
        public string RoadCode { get; set; } = string.Empty;

        /// <summary>Satırlar; "|" sütun ayırır, [ad] piktogramdır.</summary>
        public List<string> Destinations { get; set; } = new List<string>();

        public SignContentBlock Clone()
        {
            return new SignContentBlock
            {
                BoxTheme = BoxTheme,
                RoadCode = RoadCode,
                Destinations = new List<string>(Destinations),
            };
        }

        public bool Equals(SignContentBlock other)
        {
            return !(other is null)
                && BoxTheme == other.BoxTheme
                && RoadCode == other.RoadCode
                && Destinations.SequenceEqual(other.Destinations);
        }

        public override bool Equals(object obj) => Equals(obj as SignContentBlock);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = BoxTheme.HasValue ? (int)BoxTheme.Value + 1 : 0;
                hash = hash * 397 ^ (RoadCode?.GetHashCode() ?? 0);
                foreach (var destination in Destinations)
                    hash = hash * 397 ^ (destination?.GetHashCode() ?? 0);
                return hash;
            }
        }

        public override string ToString()
        {
            return $"{{Box={BoxTheme?.ToString() ?? "None"}, RoadCode=\"{RoadCode}\", Destinations=[{string.Join(", ", Destinations)}]}}";
        }
    }
}
