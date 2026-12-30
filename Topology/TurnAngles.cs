using System;
using TurkishSignBuilder.Geometry;

namespace TurkishSignBuilder.Topology
{
    /// <summary>Yatay düzlemde dönüş açıları. Unity eksenlerinde +Z'ye bakanın sağı +X'tir.</summary>
    internal static class TurnAngles
    {
        // Oyunun şerit oklarıyla aynı eşikler (Game.Net.NetUtils.IsTurn): cos -0,934, -0,485 ve 0,755.
        public const float Straight = 21;
        public const float Slight = 61;
        public const float UTurn = 139;

        /// <returns>-180 ile 180 arasında derece; sağa artı. Yönlerden biri belirsizse 0.</returns>
        public static float Between(Vec3 from, Vec3 to)
        {
            double ahead = from.X * to.X + from.Z * to.Z, right = from.Z * to.X - from.X * to.Z;
            return Math.Abs(ahead) + Math.Abs(right) < 1e-9 ? 0 : (float)(Math.Atan2(right, ahead) * 180 / Math.PI);
        }

        public static TurnDirection Classify(float angle)
        {
            var size = Math.Abs(angle);
            if (size <= Straight)
                return TurnDirection.Straight;
            if (size > UTurn)
                return TurnDirection.UTurn;
            if (size <= Slight)
                return angle > 0 ? TurnDirection.SlightRight : TurnDirection.SlightLeft;
            return angle > 0 ? TurnDirection.Right : TurnDirection.Left;
        }

        /// <summary>Yatay ve birim uzunlukta; uzunluğu yoksa sıfır.</summary>
        public static Vec3 Flatten(Vec3 direction)
        {
            var flat = new Vec3(direction.X, 0, direction.Z);
            return flat.Length < 1e-6f ? default : flat.Normalized;
        }
    }
}
