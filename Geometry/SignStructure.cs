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

        public CarrierType Carrier { get; private set; }

        /// <summary>Ayakların X konumları, soldan sağa: portal ve çift direkte 2, diğerlerinde 1.</summary>
        public IReadOnlyList<float> Posts { get; private set; }
        public float FaceCenter { get; private set; }

        /// <summary>Bir H biriminin (büyük harf yüksekliği) metre karşılığı.</summary>
        public float Scale { get; private set; }

        /// <summary>Ana levhaların alt kenarının yüksekliği.</summary>
        public float FaceBottom { get; private set; }

        /// <summary>Beton pabucun yol yüzeyinin altında indiği derinlik.</summary>
        public float FoundationDepth { get; private set; } = MinFoundationDepth;

        private SignStructure() { }

        /// <summary>Kayıttan okunan ölçüler. Bozuk değerle dev bir mesh üretilmesin diye sınır dışını reddeder.</summary>
        public static SignStructure Restore(CarrierType carrier, IReadOnlyList<float> posts, float faceCenter, float scale, float faceBottom, float foundationDepth)
        {
            var expectedPosts = carrier == CarrierType.FullGantry || carrier == CarrierType.TwinPost ? 2 : 1;
            var valid = posts.Count == expectedPosts && posts.All(p => Math.Abs(p) < MaxExtent) && posts[0] <= posts[posts.Count - 1]
                && Math.Abs(faceCenter) < MaxExtent && scale > 0 && scale <= MaxOverheadLetter && faceBottom >= 0 && faceBottom < MaxExtent
                && foundationDepth >= MinFoundationDepth && foundationDepth <= MaxFoundationDepth;
            if (!valid)
                throw new ArgumentException("Sign structure is out of range");

            return new SignStructure
            {
                Carrier = carrier, Posts = posts, FaceCenter = faceCenter, Scale = scale, FaceBottom = faceBottom, FoundationDepth = foundationDepth,
            };
        }

        /// <param name="road">Gidiş yönünden bakan kesit.</param>
        /// <param name="roadsideOnLeft">Soldan akan trafikte yol kenarı soldadır.</param>
        public static SignStructure ForRoad(CarrierType carrier, SignFace face, RoadProfile road, bool roadsideOnLeft)
        {
            // Yol kenarı taşıyıcıları sağdan akan trafiğe göre hesaplanır; diğer durum bunun aynasıdır.
            if (roadsideOnLeft && carrier != CarrierType.FullGantry)
                return ForRoad(carrier, face, Mirror(road), false).Mirrored();

            switch (carrier)
            {
                case CarrierType.FullGantry:
                    return CreateGantry(face, road);
                case CarrierType.CantileverL:
                    return CreateCantilever(face, road);
                default:
                    return CreateRoadside(carrier, face, road);
            }
        }

        /// <summary>Boş arazideki tabela; ölçüler seçilen şerit sayısından gelir ve imleç taşıyıcının ortasındadır.</summary>
        public static SignStructure Freestanding(CarrierType carrier, SignFace face, int laneCount)
        {
            var result = ForRoad(carrier, face, RoadProfile.CreateDefault(laneCount), false);
            var center = result.Posts.Average();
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

        /// <param name="groundDrop">Ayakların bastığı en alçak zeminin yol yüzeyine göre derinliği.</param>
        public SignStructure WithGroundDrop(float groundDrop)
        {
            // Yarım metrelik adımlar, imleç eğimli arazide gezerken mesh'in her karede yenilenmesini önler.
            var steps = (float)Math.Ceiling(Math.Max(groundDrop, 0) * 2) / 2;
            var result = (SignStructure)MemberwiseClone();
            result.FoundationDepth = Math.Min(MinFoundationDepth + steps, MaxFoundationDepth);
            return result;
        }

        private static RoadProfile Mirror(RoadProfile road)
        {
            return new RoadProfile(-road.RightEdge, -road.LeftEdge, road.Lanes.Select(l => new RoadLane(-l.Center, l.Width, l.Forward)));
        }

        private static SignStructure CreateGantry(SignFace face, RoadProfile road)
        {
            var lanes = GetLaneBand(road);
            var (left, minFace) = GetLeftSupport(road);
            var (mirroredRight, mirroredMaxFace) = GetLeftSupport(Mirror(road));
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
            const float overhang = 0.25f;

            var first = GetLaneBand(road).Left;
            var opposing = road.Lanes.Where(l => !l.Forward && l.Center < first).Select(l => l.Right).ToList();
            var outside = road.LeftEdge - RoadsideGap;
            if (opposing.Count == 0)
                return (outside, outside + PostClearance);

            var post = first - opposing.Max() >= MinMedian ? (first + opposing.Max()) / 2 : outside;
            return (post, Math.Max(post + PostClearance, first - overhang));
        }

        private static SignStructure CreateCantilever(SignFace face, RoadProfile road)
        {
            var lanes = GetLaneBand(road);
            var post = road.RightEdge + RoadsideGap;

            // Levha en sağdaki şeritlerin üstüne gelir ve karşı yönün üstüne taşmaz.
            var right = Math.Min(lanes.Right, post - PostClearance);
            var scale = Math.Min(GetOverheadScale(face, lanes), (right - lanes.Left) / (float)face.Width);
            return Create(CarrierType.CantileverL, OverheadClearance, scale, right - (float)face.Width * scale / 2, post);
        }

        private static SignStructure CreateRoadside(CarrierType carrier, SignFace face, RoadProfile road)
        {
            var twin = carrier == CarrierType.TwinPost;
            float width = (float)face.Width, height = (float)face.Height;
            var scale = Math.Min(twin ? TwinPostLetter : SinglePostLetter,
                Math.Min((twin ? MaxTwinPostWidth : MaxSinglePostWidth) / width, (twin ? MaxTwinPostHeight : MaxSinglePostHeight) / height));
            var half = width * scale / 2;
            var center = road.RightEdge + RoadsideGap + half;
            var clearance = twin ? TwinPostClearance : SinglePostClearance;
            if (!twin)
                return Create(carrier, clearance, scale, center, center);

            var offset = half * (1 - 2 * TwinPostInset);
            return Create(carrier, clearance, scale, center, center - offset, center + offset);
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
                && Scale == other.Scale && FaceBottom == other.FaceBottom && FoundationDepth == other.FoundationDepth;
        }

        public override bool Equals(object obj) => Equals(obj as SignStructure);
        public override int GetHashCode() => (Carrier, FaceCenter, Scale, FoundationDepth, Posts[0]).GetHashCode();

        public override string ToString()
        {
            return FormattableString.Invariant($"{Carrier}, posts=[{string.Join("; ", Posts.Select(p => p.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)))}] m, ")
                + FormattableString.Invariant($"span={Posts[Posts.Count - 1] - Posts[0]:0.00} m, face={FaceCenter:0.00} m, letter={Scale:0.000} m, foundation={FoundationDepth:0.0} m");
        }
    }
}
