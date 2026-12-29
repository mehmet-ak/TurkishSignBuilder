using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TurkishSignBuilder.Rendering
{
    /// <summary>
    /// Yalnızca kontur çizimi için gereken tabloları okuyan TrueType okuyucu. Ölçüler büyük harf yüksekliğine
    /// göre normalize edilir (H harfi = 1 birim) ve Y ekseni aşağı bakar; taban çizgisi y = 0'dır.
    /// </summary>
    internal sealed class TrueTypeFont
    {
        internal sealed class Glyph
        {
            public VectorPath Path;
            public double Advance;
            public Bounds Bounds;
        }

        private readonly byte[] m_Data;
        private readonly Dictionary<string, int> m_Tables = new Dictionary<string, int>();
        private readonly Dictionary<char, Glyph> m_Glyphs = new Dictionary<char, Glyph>();
        private readonly bool m_LongLoca;
        private readonly int m_MetricCount;
        private readonly int m_CmapSubtable;
        private readonly double m_Scale;

        public TrueTypeFont(byte[] data)
        {
            m_Data = data;
            var tableCount = U16(4);
            for (var i = 0; i < tableCount; i++)
            {
                var record = 12 + 16 * i;
                m_Tables[Encoding.ASCII.GetString(data, record, 4)] = (int)U32(record + 8);
            }

            m_LongLoca = U16(Table("head") + 50) != 0;
            m_MetricCount = U16(Table("hhea") + 34);
            m_CmapSubtable = FindCmapSubtable();
            m_Scale = 1;

            // OS/2.sCapHeight yerine gerçek "H" konturu ölçülür; tablo alanı eski sürümlerde bulunmaz.
            m_Scale = 1 / GetGlyph('H').Bounds.Height;
            m_Glyphs.Clear();
        }

        public Glyph GetGlyph(char character)
        {
            if (m_Glyphs.TryGetValue(character, out var glyph))
                return glyph;

            var index = GlyphIndex(character);
            var path = new VectorPath();
            AppendGlyph(path, index, Matrix2D.Scale(m_Scale, -m_Scale), 0);
            var metric = Table("hmtx") + 4 * Math.Min(index, m_MetricCount - 1);
            glyph = new Glyph { Path = path, Advance = U16(metric) * m_Scale, Bounds = path.GetBounds() };
            m_Glyphs[character] = glyph;
            return glyph;
        }

        private int FindCmapSubtable()
        {
            var cmap = Table("cmap");
            var count = U16(cmap + 2);
            for (var i = 0; i < count; i++)
            {
                var record = cmap + 4 + 8 * i;
                var subtable = cmap + (int)U32(record + 4);
                if (U16(record) == 3 && U16(record + 2) == 1 && U16(subtable) == 4)
                    return subtable;
            }

            throw new InvalidDataException("Font has no Unicode BMP (format 4) cmap");
        }

        private int GlyphIndex(char character)
        {
            var segments = U16(m_CmapSubtable + 6) / 2;
            var ends = m_CmapSubtable + 14;
            var starts = ends + 2 * segments + 2;
            var deltas = starts + 2 * segments;
            var offsets = deltas + 2 * segments;

            for (var i = 0; i < segments; i++)
            {
                if (character > U16(ends + 2 * i))
                    continue;

                var start = U16(starts + 2 * i);
                if (character < start)
                    return 0;

                var delta = U16(deltas + 2 * i);
                var offset = U16(offsets + 2 * i);
                if (offset == 0)
                    return character + delta & 0xFFFF;

                var index = U16(offsets + 2 * i + offset + 2 * (character - start));
                return index == 0 ? 0 : index + delta & 0xFFFF;
            }

            return 0;
        }

        private void AppendGlyph(VectorPath path, int index, Matrix2D matrix, int depth)
        {
            var loca = Table("loca");
            var start = m_LongLoca ? (int)U32(loca + 4 * index) : U16(loca + 2 * index) * 2;
            var end = m_LongLoca ? (int)U32(loca + 4 * index + 4) : U16(loca + 2 * index + 2) * 2;
            if (start == end || depth > 8)
                return;

            var offset = Table("glyf") + start;
            var contourCount = S16(offset);
            if (contourCount >= 0)
                AppendSimple(path, offset + 10, contourCount, matrix);
            else
                AppendComposite(path, offset + 10, matrix, depth);
        }

        private void AppendComposite(VectorPath path, int offset, Matrix2D matrix, int depth)
        {
            int flags;
            do
            {
                flags = U16(offset);
                var component = U16(offset + 2);
                offset += 4;

                double e = 0, f = 0;
                var words = (flags & 0x0001) != 0;
                if ((flags & 0x0002) != 0)
                {
                    e = words ? S16(offset) : (sbyte)m_Data[offset];
                    f = words ? S16(offset + 2) : (sbyte)m_Data[offset + 1];
                }

                offset += words ? 4 : 2;

                double a = 1, b = 0, c = 0, d = 1;
                if ((flags & 0x0008) != 0)
                {
                    a = d = F2Dot14(offset);
                    offset += 2;
                }
                else if ((flags & 0x0040) != 0)
                {
                    a = F2Dot14(offset);
                    d = F2Dot14(offset + 2);
                    offset += 4;
                }
                else if ((flags & 0x0080) != 0)
                {
                    a = F2Dot14(offset);
                    b = F2Dot14(offset + 2);
                    c = F2Dot14(offset + 4);
                    d = F2Dot14(offset + 6);
                    offset += 8;
                }

                AppendGlyph(path, component, matrix * new Matrix2D(a, b, c, d, e, f), depth + 1);
            }
            while ((flags & 0x0020) != 0);
        }

        private void AppendSimple(VectorPath path, int offset, int contourCount, Matrix2D matrix)
        {
            if (contourCount == 0)
                return;

            var ends = new int[contourCount];
            for (var i = 0; i < contourCount; i++)
                ends[i] = U16(offset + 2 * i);
            offset += 2 * contourCount;
            offset += 2 + U16(offset); // Hinting komutları

            var pointCount = ends[contourCount - 1] + 1;
            var flags = new byte[pointCount];
            for (var i = 0; i < pointCount;)
            {
                var flag = m_Data[offset++];
                var repeat = (flag & 0x08) != 0 ? m_Data[offset++] : 0;
                for (var r = 0; r <= repeat; r++)
                    flags[i++] = flag;
            }

            var xs = ReadCoordinates(ref offset, flags, 0x02, 0x10);
            var ys = ReadCoordinates(ref offset, flags, 0x04, 0x20);

            var first = 0;
            foreach (var last in ends)
            {
                AppendContour(path, flags, xs, ys, first, last, matrix);
                first = last + 1;
            }
        }

        private int[] ReadCoordinates(ref int offset, byte[] flags, int shortBit, int sameBit)
        {
            var result = new int[flags.Length];
            var value = 0;
            for (var i = 0; i < flags.Length; i++)
            {
                var same = (flags[i] & sameBit) != 0;
                if ((flags[i] & shortBit) != 0)
                {
                    value += same ? m_Data[offset] : -m_Data[offset];
                    offset++;
                }
                else if (!same)
                {
                    value += S16(offset);
                    offset += 2;
                }

                result[i] = value;
            }

            return result;
        }

        private static void AppendContour(VectorPath path, byte[] flags, int[] xs, int[] ys, int first, int last, Matrix2D matrix)
        {
            var count = last - first + 1;
            if (count < 2)
                return;

            Vec2 Point(int i) => matrix.Apply(new Vec2(xs[first + i % count], ys[first + i % count]));
            bool OnCurve(int i) => (flags[first + i % count] & 1) != 0;

            // Eğri üstü nokta yoksa başlangıç, ilk iki kontrol noktasının ortasıdır.
            var begin = 0;
            while (begin < count && !OnCurve(begin))
                begin++;
            var allOff = begin == count;
            if (allOff)
                begin = 0;

            var start = allOff ? (Point(0) + Point(1)) * 0.5 : Point(begin);
            path.MoveTo(start.X, start.Y);
            for (var i = begin + 1; i <= begin + count; i++)
            {
                var point = Point(i);
                if (OnCurve(i))
                {
                    path.LineTo(point.X, point.Y);
                    continue;
                }

                if (OnCurve(i + 1))
                {
                    path.QuadTo(point, Point(i + 1));
                    i++;
                }
                else
                {
                    path.QuadTo(point, (point + Point(i + 1)) * 0.5);
                }
            }

            path.Close();
        }

        private int Table(string tag)
        {
            return m_Tables.TryGetValue(tag, out var offset) ? offset : throw new InvalidDataException($"Font table '{tag}' is missing");
        }

        private int U16(int offset) => m_Data[offset] << 8 | m_Data[offset + 1];
        private int S16(int offset) => (short)U16(offset);
        private uint U32(int offset) => (uint)U16(offset) << 16 | (uint)U16(offset + 2);
        private double F2Dot14(int offset) => S16(offset) / 16384.0;
    }
}
