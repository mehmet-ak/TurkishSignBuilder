using System;
using System.Collections.Generic;

namespace TurkishSignBuilder.Rendering
{
    /// <summary>
    /// Sabit Huffman tablolu ham deflate (RFC 1951) sıkıştırıcı. System.IO.Compression.DeflateStream kullanılmaz,
    /// çünkü Mono'da native MonoPosixHelper.dll'e bağımlıdır.
    /// </summary>
    internal static class Deflater
    {
        private const int WindowSize = 32768;
        private const int HashSize = 32768;
        private const int MinMatch = 4;
        private const int MaxMatch = 258;
        private const int MaxChain = 48;
        private const int EndOfBlock = 256;

        private static readonly int[] s_LengthBase =
        {
            3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258,
        };

        private static readonly int[] s_LengthExtra =
        {
            0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0,
        };

        private static readonly int[] s_DistanceBase =
        {
            1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193, 257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193,
            12289, 16385, 24577,
        };

        private static readonly int[] s_DistanceExtra =
        {
            0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13,
        };

        public static byte[] Compress(byte[] data)
        {
            var writer = new BitWriter(data.Length / 8 + 64);
            writer.Write(1, 1); // Son blok
            writer.Write(1, 2); // Sabit Huffman

            var head = new int[HashSize];
            for (var i = 0; i < head.Length; i++)
                head[i] = -1;
            var previous = new int[WindowSize];

            var position = 0;
            while (position < data.Length)
            {
                var length = FindMatch(data, position, head, previous, out var distance);
                if (length == 0)
                {
                    WriteSymbol(writer, data[position]);
                    length = 1;
                }
                else
                {
                    WriteMatch(writer, length, distance);
                }

                for (var end = position + length; position < end; position++)
                {
                    if (position + MinMatch > data.Length)
                        continue;
                    var hash = Hash(data, position);
                    previous[position % WindowSize] = head[hash];
                    head[hash] = position;
                }
            }

            WriteSymbol(writer, EndOfBlock);
            return writer.ToArray();
        }

        private static int Hash(byte[] data, int i)
        {
            var value = (uint)(data[i] | data[i + 1] << 8 | data[i + 2] << 16 | data[i + 3] << 24);
            return (int)(value * 2654435761u >> 17);
        }

        private static int FindMatch(byte[] data, int position, int[] head, int[] previous, out int distance)
        {
            distance = 0;
            var limit = Math.Min(MaxMatch, data.Length - position);
            if (limit < MinMatch)
                return 0;

            var best = MinMatch - 1;
            var candidate = head[Hash(data, position)];
            for (var chain = 0; chain < MaxChain && candidate >= 0 && position - candidate < WindowSize; chain++)
            {
                if (data[candidate + best] == data[position + best])
                {
                    var length = 0;
                    while (length < limit && data[candidate + length] == data[position + length])
                        length++;
                    if (length > best)
                    {
                        best = length;
                        distance = position - candidate;
                        if (length == limit)
                            break;
                    }
                }

                candidate = previous[candidate % WindowSize];
            }

            return distance == 0 ? 0 : best;
        }

        private static void WriteMatch(BitWriter writer, int length, int distance)
        {
            var code = FindCode(s_LengthBase, length);
            WriteSymbol(writer, 257 + code);
            writer.Write(length - s_LengthBase[code], s_LengthExtra[code]);

            code = FindCode(s_DistanceBase, distance);
            writer.WriteHuffman(code, 5);
            writer.Write(distance - s_DistanceBase[code], s_DistanceExtra[code]);
        }

        private static int FindCode(int[] bases, int value)
        {
            var index = Array.BinarySearch(bases, value);
            return index >= 0 ? index : ~index - 1;
        }

        private static void WriteSymbol(BitWriter writer, int symbol)
        {
            if (symbol < 144)
                writer.WriteHuffman(0x30 + symbol, 8);
            else if (symbol < 256)
                writer.WriteHuffman(0x190 + symbol - 144, 9);
            else if (symbol < 280)
                writer.WriteHuffman(symbol - 256, 7);
            else
                writer.WriteHuffman(0xC0 + symbol - 280, 8);
        }

        private sealed class BitWriter
        {
            private readonly List<byte> m_Bytes;
            private uint m_Buffer;
            private int m_Count;

            public BitWriter(int capacity)
            {
                m_Bytes = new List<byte>(capacity);
            }

            public void Write(int value, int bits)
            {
                m_Buffer |= (uint)value << m_Count;
                m_Count += bits;
                while (m_Count >= 8)
                {
                    m_Bytes.Add((byte)m_Buffer);
                    m_Buffer >>= 8;
                    m_Count -= 8;
                }
            }

            /// <summary>Huffman kodları, diğer alanların tersine en anlamlı bitten başlar.</summary>
            public void WriteHuffman(int code, int bits)
            {
                var reversed = 0;
                for (var i = 0; i < bits; i++)
                    reversed |= (code >> i & 1) << bits - 1 - i;
                Write(reversed, bits);
            }

            public byte[] ToArray()
            {
                if (m_Count > 0)
                    Write(0, 8 - m_Count);
                return m_Bytes.ToArray();
            }
        }
    }
}
