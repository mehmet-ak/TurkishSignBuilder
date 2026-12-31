using System;
using System.Collections.Generic;
using System.Linq;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Rendering;

namespace TurkishSignBuilder.Geometry
{
    /// <summary>
    /// Taşıyıcının metre cinsinden ölçüleri. Model uzayında sürücü +Z yönüne bakar, sağı +X'tir ve yol yüzeyi Y = 0'dır.
    /// </summary>
    internal sealed class SignStructure : IEquatable<SignStructure>
    {
        /// <summary>Yol üstü levhaların altındaki temiz geçiş yüksekliği (gabari).</summary>
        public const float OverheadClearance = 5.5f;
        public const float MinFoundationDepth = 0.8f;
        private const float MaxFoundationDepth = 40;

        /// <summary>Hiçbir yol kesitinin ulaşamayacağı uzaklık (metre).</summary>
        public const float MaxExtent = 500;

        private const float OverheadLetter = 0.35f, MaxOverheadLetter = 0.4f;
        private const float TwinPostLetter = 0.3f, SinglePostLetter = 0.2f;
        private const float MaxTwinPostWidth = 8, MaxTwinPostHeight = 4.5f;
        private const float MaxSinglePostWidth = 2.6f, MaxSinglePostHeight = 3;
        private const float TwinPostClearance = 1.5f, SinglePostClearance = 2.2f;

        /// <summary>Yol kenarı ile ayak ekseni veya levha kenarı arasındaki boşluk.</summary>
        private const float RoadsideGap = 0.9f;

        /// <summary>Portal ayağının sığması için gereken en dar orta refüj.</summary>
        private const float MinMedian = 1.5f;

        /// <summary>Levha ile dikey ayak ekseni arasındaki en küçük boşluk.</summary>
        private const float PostClearance = 0.45f;

        private const float TwinPostInset = 0.22f;

        /// <summary>Levhanın kendi şeritlerinin dışına, karşı yöne doğru taşabileceği pay.</summary>
        private const float LaneOverhang = 0.25f;

        /// <summary>T konsolun iki kolunun toplam uzunluğu; tek direğin taşıyabileceği sınır.</summary>
        private const float MaxTeeWidth = 12;

        /// <summary>
        /// Yükseltilmiş yolda tabliyenin dış kenarı ile korkuluğun iç yüzü arası. Oyun korkuluğun kalınlığını veri olarak
        /// tutmaz; bu bir kabuldür ve kaideler buna yaslanır.
        /// </summary>
        public const float ParapetWidth = 0.4f;

        /// <summary>Tabliyedeki yol kenarı levhası dar kaldırıma sığmak için en çok bu orana kadar küçülür.</summary>
        private const float MinDeckScale = 0.6f;

        /// <summary>Kısa kaidenin bastığı yüzeye gömülen payı; rampada kenarı havada kalmaz, tabliyenin altına çıkmaz.</summary>
        public const float CompactEmbedment = 0.15f;

        /// <summary>Kısa kaidenin üst yüzünün yol eğrisinden yüksekliği.</summary>
        public const float CompactTop = 0.15f;

        /// <summary>Alçaltılan tabelada da kaideden kalan en az kalınlık 5 cm'dir.</summary>
        private const float MinCompactDepth = 0.05f - CompactTop;

        /// <summary>Arazideki kısa kaidenin kapatabileceği en büyük çukur.</summary>
        private const float MaxCompactGap = 0.5f;

        public CarrierType Carrier { get; private set; }

        /// <summary>Ayakların X konumları, soldan sağa: portal ve çift direkte 2, köprü montajında 0, diğerlerinde 1.</summary>
        public IReadOnlyList<float> Posts { get; private set; }
        public float FaceCenter { get; private set; }

        /// <summary>Taşıyıcının ortası; ince açı bu eksen etrafında döndürür.</summary>
        public float Center => Posts.Count > 0 ? Posts.Average() : FaceCenter;

        /// <summary>Bir H biriminin (büyük harf yüksekliği) metre karşılığı.</summary>
        public float Scale { get; private set; }

        /// <summary>Ana levhaların alt kenarının yüksekliği.</summary>
        public float FaceBottom { get; private set; }

        /// <summary>Beton pabucun yol yüzeyinin altında indiği derinlik.</summary>
        public float FoundationDepth { get; private set; } = MinFoundationDepth;

        /// <summary>Kısa kaide: zemine uzayan temel yerine ankraj plakalı alçak bir blok.</summary>
        public bool IsCompact { get; private set; }

        private SignStructure() { }

        /// <summary>Tek kaidenin yarı genişliği (X) ve yarı derinliği (Z).</summary>
        public static (float Width, float Depth) GetFooting(CarrierType carrier, bool compact)
        {
            switch (carrier)
            {
                case CarrierType.FullGantry: return compact ? (0.35f, 0.6f) : (0.45f, 0.8f);
                case CarrierType.CantileverL: return compact ? (0.45f, 0.45f) : (0.7f, 0.7f);
                case CarrierType.CantileverT: return compact ? (0.55f, 0.55f) : (0.8f, 0.8f);
                case CarrierType.TwinPost: return compact ? (0.3f, 0.3f) : (0.35f, 0.35f);
                default: return compact ? (0.22f, 0.22f) : (0.25f, 0.25f);
            }
        }

        /// <summary>Kayıttan okunan ölçüler. Bozuk değerle dev bir mesh üretilmesin diye sınır dışını reddeder.</summary>
        public static SignStructure Restore(CarrierType carrier, IReadOnlyList<float> posts, float faceCenter, float scale, float faceBottom, float foundationDepth, bool compact)
        {
            var valid = posts.Count == GetPostCount(carrier) && posts.All(p => Math.Abs(p) < MaxExtent) && (posts.Count == 0 || posts[0] <= posts[posts.Count - 1])
                && Math.Abs(faceCenter) < MaxExtent && scale > 0 && scale <= MaxOverheadLetter && faceBottom >= 0 && faceBottom < MaxExtent
                && foundationDepth >= (compact ? MinCompactDepth : MinFoundationDepth) && foundationDepth <= MaxFoundationDepth;
            if (!valid)
                throw new ArgumentException("Sign structure is out of range");

            return new SignStructure
            {
                Carrier = carrier, Posts = posts, FaceCenter = faceCenter, Scale = scale, FaceBottom = faceBottom, FoundationDepth = foundationDepth, IsCompact = compact,
            };
        }

        private static int GetPostCount(CarrierType carrier)
        {
            switch (carrier)
            {
                case CarrierType.FullGantry:
                case CarrierType.TwinPost:
                    return 2;
                case CarrierType.BridgeMount:
                    return 0;
                default:
                    return 1;
            }
        }

        /// <param name="road">Gidiş yönünden bakan kesit.</param>
        /// <param name="roadsideOnLeft">Soldan akan trafikte yol kenarı soldadır.</param>
        public static SignStructure ForRoad(CarrierType carrier, SignFace face, RoadProfile road, bool roadsideOnLeft)
        {
            // Yol kenarı taşıyıcıları sağdan akan trafiğe göre hesaplanır; diğer durum bunun aynasıdır.
            if (roadsideOnLeft && carrier != CarrierType.FullGantry)
                return ForRoad(carrier, face, road.Mirrored(), false).Mirrored();

            switch (carrier)
            {
                case CarrierType.FullGantry:
                    return CreateGantry(face, road);
                case CarrierType.CantileverL:
                    return CreateCantilever(face, road);
                case CarrierType.CantileverT:
                    return CreateTee(face, road);
                case CarrierType.BridgeMount:
                    return CreateBridgeMount(face, road);
                default:
                    return CreateRoadside(carrier, face, road);
            }
        }

        /// <summary>Boş arazideki tabela; ölçüler seçilen şerit sayısından gelir ve imleç taşıyıcının ortasındadır.</summary>
        public static SignStructure Freestanding(CarrierType carrier, SignFace face, int laneCount)
        {
            var result = ForRoad(carrier, face, RoadProfile.CreateDefault(laneCount), false);
            var center = result.Center;
            result.Posts = Round(result.Posts.Select(p => p - center));
            result.FaceCenter = Round(result.FaceCenter - center);
            return result;
        }

        /// <summary>Aynı yerde duran taşıyıcının 180° dönmüş tabelaya göre ölçüleri; ayaklar dünyada yer değiştirmez.</summary>
        public SignStructure Mirrored()
        {
            var result = (SignStructure)MemberwiseClone();
            result.Posts = Posts.Select(p => -p).Reverse().ToList();
            result.FaceCenter = -FaceCenter;
            return result;
        }

        /// <summary>Ayakları ve kaidesi aynı kalan taşıyıcının, verilen taşıyıcıdaki harf boyu ve levha yeriyle kopyası.</summary>
        public SignStructure WithFaceOf(SignStructure other)
        {
            var result = (SignStructure)MemberwiseClone();
            result.Scale = other.Scale;
            result.FaceCenter = other.FaceCenter;
            return result;
        }

        /// <param name="groundDrop">Ayakların bastığı en alçak zeminin yol yüzeyine göre derinliği.</param>
        public SignStructure WithGroundDrop(float groundDrop)
        {
            // Yarım metrelik adımlar, imleç eğimli arazide gezerken mesh'in her karede yenilenmesini önler.
            var steps = (float)Math.Ceiling(Math.Max(groundDrop, 0) * 2) / 2;
            var result = (SignStructure)MemberwiseClone();
            result.FoundationDepth = Math.Min(MinFoundationDepth + steps, MaxFoundationDepth);
            return result;
        }

        /// <param name="surfaceDrop">Kaidenin bastığı yüzeyin yol eğrisine göre derinliği.</param>
        /// <param name="onDeck">Tabliyede yüzey her zaman yakalanır; arazide yalnızca küçük çukurlar kapatılır, sütun oluşmaz.</param>
        public SignStructure WithCompactFooting(float surfaceDrop, bool onDeck)
        {
            var depth = CompactEmbedment + (onDeck ? surfaceDrop : Clamp(surfaceDrop, 0, MaxCompactGap));
            var result = (SignStructure)MemberwiseClone();
            // 5 cm'lik adımlar: ince yükseklik ayarı kadar hassastır, imleç gezerken de az sayıda mesh üretir.
            result.FoundationDepth = Clamp((float)Math.Round(Math.Ceiling(depth * 20 - 0.01) / 20, 2), MinCompactDepth, MaxFoundationDepth);
            result.IsCompact = true;
            return result;
        }

        /// <summary>
        /// Yol kenarındaki sağ ayağın ekseni: zeminde yolun dışında, yükseltilmiş yolda kaidesi korkuluğun iç yüzüne yaslı.
        /// Kaide zemine uzatılsa da ayak aynı yerde durur.
        /// </summary>
        private static float GetOuterPost(CarrierType carrier, RoadProfile road)
        {
            return road.Surface.IsConfined ? road.RightEdge - ParapetWidth - GetFooting(carrier, true).Width : road.RightEdge + RoadsideGap;
        }

        private static SignStructure CreateGantry(SignFace face, RoadProfile road)
        {
            var lanes = GetLaneBand(road);
            var (left, minFace) = GetLeftSupport(road);
            var (mirroredRight, mirroredMaxFace) = GetLeftSupport(road.Mirrored());
            var maxFace = -mirroredMaxFace;
            var scale = Math.Min(GetOverheadScale(face, lanes), (maxFace - minFace) / (float)face.Width);
            var half = (float)face.Width * scale / 2;
            return Create(CarrierType.FullGantry, OverheadClearance, scale, Clamp(lanes.Center, minFace + half, maxFace - half), left, -mirroredRight);
        }

        /// <summary>
        /// Sol ayak ve levhanın en çok uzanabileceği sol sınır. Karşı yön soldaysa ayak yeterince geniş refüjün ortasına,
        /// değilse yolun dış kenarına gelir; levha her iki durumda da karşı yönün üstüne taşmaz.
        /// </summary>
        private static (float Post, float FaceLimit) GetLeftSupport(RoadProfile road)
        {
            var first = GetLaneBand(road).Left;
            var outside = -GetOuterPost(CarrierType.FullGantry, road.Mirrored());
            if (!(GetOpposingEdge(road) is float opposing))
                return (outside, outside + PostClearance);

            var post = first - opposing >= MinMedian ? (first + opposing) / 2 : outside;
            return (post, Math.Max(post + PostClearance, first - LaneOverhang));
        }

        /// <summary>Soldaki karşı yön şeritlerinin bize bakan kenarı; karşı yön yoksa null.</summary>
        private static float? GetOpposingEdge(RoadProfile road)
        {
            var first = GetLaneBand(road).Left;
            return road.Lanes.Where(l => !l.Forward && l.Center < first).Select(l => (float?)l.Right).Max();
        }

        private static SignStructure CreateCantilever(SignFace face, RoadProfile road)
        {
            var lanes = GetLaneBand(road);
            var post = GetOuterPost(CarrierType.CantileverL, road);

            // Levha en sağdaki şeritlerin üstüne gelir ve karşı yönün üstüne taşmaz.
            var right = Math.Min(lanes.Right, post - PostClearance);
            var scale = Math.Min(GetOverheadScale(face, lanes), (right - lanes.Left) / (float)face.Width);
            return Create(CarrierType.CantileverL, OverheadClearance, scale, right - (float)face.Width * scale / 2, post);
        }

        /// <summary>
        /// Direk iki yönün arasındadır ve levha onun ortasına gelir. Tek yönlü yolda refüj yolun solundadır: oyunda
        /// bölünmüş yollar çoğunlukla yan yana iki tek yönlü yoldur.
        /// </summary>
        private static SignStructure CreateTee(SignFace face, RoadProfile road)
        {
            var lanes = GetLaneBand(road);
            var post = GetOpposingEdge(road) is float opposing ? (lanes.Left + opposing) / 2 : -GetOuterPost(CarrierType.CantileverT, road.Mirrored());
            var scale = Math.Min(GetOverheadScale(face, lanes), MaxTeeWidth / (float)face.Width);
            return Create(CarrierType.CantileverT, OverheadClearance, scale, post, post);
        }

        /// <summary>Levha, altından geçen yolun gidiş yönü şeritlerini ortalar; yolun ve karşı yönün üstüne taşmaz.</summary>
        private static SignStructure CreateBridgeMount(SignFace face, RoadProfile road)
        {
            var lanes = GetLaneBand(road);
            float left = GetOpposingEdge(road).HasValue ? lanes.Left - LaneOverhang : road.LeftEdge, right = road.RightEdge;
            var scale = Math.Min(GetOverheadScale(face, lanes), (right - left) / (float)face.Width);
            var half = (float)face.Width * scale / 2;
            return Create(CarrierType.BridgeMount, OverheadClearance, scale, Clamp(lanes.Center, left + half, right - half));
        }

        private static SignStructure CreateRoadside(CarrierType carrier, SignFace face, RoadProfile road)
        {
            var twin = carrier == CarrierType.TwinPost;
            float width = (float)face.Width, height = (float)face.Height;
            var scale = Math.Min(twin ? TwinPostLetter : SinglePostLetter,
                Math.Min((twin ? MaxTwinPostWidth : MaxSinglePostWidth) / width, (twin ? MaxTwinPostHeight : MaxSinglePostHeight) / height));
            var clearance = twin ? TwinPostClearance : SinglePostClearance;
            if (road.Surface.IsConfined)
                return CreateOnDeck(carrier, clearance, scale, width, road);

            var half = width * scale / 2;
            var center = road.RightEdge + RoadsideGap + half;
            if (!twin)
                return Create(carrier, clearance, scale, center, center);

            var offset = half * (1 - 2 * TwinPostInset);
            return Create(carrier, clearance, scale, center, center - offset, center + offset);
        }

        /// <summary>
        /// Tabliyedeki yol kenarı levhası, taşıt şeritleri ile korkuluk arasındaki banda sığdırılır. Bant çok darsa ayaklar
        /// yine tabliyede kalır; levha şeritlerin üstüne değil, korkuluğun üstünden dışarı taşar.
        /// </summary>
        private static SignStructure CreateOnDeck(CarrierType carrier, float clearance, float scale, float width, RoadProfile road)
        {
            const float minOffset = 0.15f, plateMargin = 0.1f;

            var footing = GetFooting(carrier, true).Width;
            var parapet = road.RightEdge - ParapetWidth;
            var lanes = road.ForwardLanes.Any() ? GetLaneBand(road).Right : (road.LeftEdge + road.RightEdge) / 2;
            scale = Math.Min(scale, Math.Max((parapet - lanes) / width, scale * MinDeckScale));
            var half = width * scale / 2;

            // İki direk, bandın izin verdiği kadar aralıklıdır; dar bankette kaideleri tek bloğa dönüşür.
            var offset = carrier == CarrierType.SinglePost ? 0 : Math.Min(half * (1 - 2 * TwinPostInset), Math.Max((parapet - lanes) / 2 - footing, minOffset));
            var outermost = parapet - footing - offset;
            var middle = Math.Min(Math.Max(parapet - half, lanes + footing + offset), outermost);

            // Levha şeritlere taşmasın diye dışa kayar, ama direklerin önünden ayrılmaz.
            var center = Math.Max(parapet - half, Math.Min(lanes, middle - offset - plateMargin) + half);
            return carrier == CarrierType.SinglePost
                ? Create(carrier, clearance, scale, center, middle)
                : Create(carrier, clearance, scale, center, middle - offset, middle + offset);
        }

        private static SignStructure Create(CarrierType carrier, float faceBottom, float scale, float faceCenter, params float[] posts)
        {
            return new SignStructure
            {
                Carrier = carrier,
                FaceBottom = faceBottom,
                Scale = (float)Math.Round(scale, 4),
                FaceCenter = Round(faceCenter),
                Posts = Round(posts),
            };
        }

        /// <summary>Şerit okları şeritlerin tam ortasına gelsin diye ölçek şerit aralığından alınır.</summary>
        private static float GetOverheadScale(SignFace face, (float Left, float Right, float Center, float Pitch) lanes)
        {
            return face.LanePitch > 0 ? Math.Min(lanes.Pitch / (float)face.LanePitch, MaxOverheadLetter) : OverheadLetter;
        }

        /// <summary>Gidiş yönündeki şeritlerin kapladığı bant; yaya yolu gibi şeritsiz kesitte yolun tamamı.</summary>
        private static (float Left, float Right, float Center, float Pitch) GetLaneBand(RoadProfile road)
        {
            var lanes = road.ForwardLanes.ToList();
            float left = lanes.Count > 0 ? lanes[0].Left : road.LeftEdge, right = lanes.Count > 0 ? lanes[lanes.Count - 1].Right : road.RightEdge;
            return (left, right, (left + right) / 2, (right - left) / Math.Max(lanes.Count, 1));
        }

        private static float Clamp(float value, float min, float max) => min > max ? (min + max) / 2 : Math.Min(Math.Max(value, min), max);

        private static float Round(float value) => (float)Math.Round(value, 2);
        private static List<float> Round(IEnumerable<float> values) => values.Select(Round).ToList();

        public bool Equals(SignStructure other)
        {
            return !(other is null) && Carrier == other.Carrier && Posts.SequenceEqual(other.Posts) && FaceCenter == other.FaceCenter
                && Scale == other.Scale && FaceBottom == other.FaceBottom && FoundationDepth == other.FoundationDepth
                && IsCompact == other.IsCompact;
        }

        public override bool Equals(object obj) => Equals(obj as SignStructure);
        public override int GetHashCode() => (Carrier, FaceCenter, Scale, FoundationDepth, Center, IsCompact).GetHashCode();

        public override string ToString()
        {
            return FormattableString.Invariant($"{Carrier}, posts=[{string.Join("; ", Posts.Select(p => p.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)))}] m, ")
                + FormattableString.Invariant($"span={(Posts.Count > 0 ? Posts[Posts.Count - 1] - Posts[0] : 0):0.00} m, face={FaceCenter:0.00} m, letter={Scale:0.000} m, {(IsCompact ? "compact footing" : "foundation")}={FoundationDepth:0.0#} m");
        }
    }
}
