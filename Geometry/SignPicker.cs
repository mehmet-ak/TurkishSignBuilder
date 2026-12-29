using System;
using System.Collections.Generic;

namespace TurkishSignBuilder.Geometry
{
    /// <summary>Model uzayında eksenlere paralel kutu; tabelayla birlikte döndüğü için dünyada yönlendirilmiş kutudur (OBB).</summary>
    internal readonly struct Box3
    {
        public readonly Vec3 Min, Max;

        public Box3(Vec3 min, Vec3 max)
        {
            Min = min;
            Max = max;
        }
    }

    internal interface IPickable
    {
        SignPlacement Placement { get; }

        /// <summary>Model uzayındaki kutular; çizilemeyen tabelada boş.</summary>
        IReadOnlyList<Box3> HitBoxes { get; }
    }

    /// <summary>İmleç ışınının değdiği tabelayı bulur.</summary>
    internal static class SignPicker
    {
        /// <summary>Kutulara eklenen pay (metre); ince direkler uzaktan da tıklanabilsin.</summary>
        public const float Padding = 0.15f;

        /// <param name="direction">Birim uzunlukta.</param>
        /// <param name="maxDistance">Arazinin ışını kestiği uzaklık; arkasındaki tabela seçilmez.</param>
        /// <returns>Kameraya en yakın tabela veya null.</returns>
        public static T FindNearest<T>(IEnumerable<T> signs, Vec3 origin, Vec3 direction, float maxDistance) where T : class, IPickable
        {
            T nearest = null;
            foreach (var sign in signs)
            {
                if (!TryHit(sign, origin, direction, out var distance) || distance > maxDistance)
                    continue;
                nearest = sign;
                maxDistance = distance;
            }

            return nearest;
        }

        public static bool TryHit(IPickable sign, Vec3 origin, Vec3 direction, out float distance)
        {
            // Kutuları dünyaya döndürmek yerine ışın model uzayına alınır; uzaklıklar değişmez.
            var placement = sign.Placement;
            var from = ToModel(placement, origin - placement.Position);
            var along = ToModel(placement, direction);
            distance = float.PositiveInfinity;
            foreach (var box in sign.HitBoxes)
            {
                float enter = 0, exit = distance;
                if (Clip(from.X, along.X, box.Min.X, box.Max.X, ref enter, ref exit)
                    && Clip(from.Y, along.Y, box.Min.Y, box.Max.Y, ref enter, ref exit)
                    && Clip(from.Z, along.Z, box.Min.Z, box.Max.Z, ref enter, ref exit))
                    distance = enter;
            }

            return !float.IsPositiveInfinity(distance);
        }

        private static Vec3 ToModel(SignPlacement placement, Vec3 v) => new Vec3(Vec3.Dot(v, placement.Right), v.Y, Vec3.Dot(v, placement.Forward));

        /// <summary>Işının [enter, exit] aralığını kutunun tek eksendeki iki yüzü arasına daraltır.</summary>
        private static bool Clip(float from, float along, float min, float max, ref float enter, ref float exit)
        {
            min -= Padding;
            max += Padding;
            if (Math.Abs(along) < 1e-7f)
                return from >= min && from <= max;

            float a = (min - from) / along, b = (max - from) / along;
            enter = Math.Max(enter, Math.Min(a, b));
            exit = Math.Min(exit, Math.Max(a, b));
            return enter <= exit;
        }
    }
}
