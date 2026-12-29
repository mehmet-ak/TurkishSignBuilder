using System;
using System.IO;
using System.Text;

namespace TurkishSignBuilder.Rendering
{
    /// <summary>8 bit RGBA PNG yazıcı.</summary>
    internal static class PngEncoder
    {
        private const int BytesPerPixel = 4;

        private static readonly byte[] s_Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        private static readonly uint[] s_CrcTable = CreateCrcTable();

        public static byte[] Encode(SignBitmap bitmap)
        {
            using (var output = new MemoryStream())
            {
                output.Write(s_Signature, 0, s_Signature.Length);

                var header = new byte[13];
                WriteBigEndian(header, 0, (uint)bitmap.Width);
                WriteBigEndian(header, 4, (uint)bitmap.Height);
                header[8] = 8; // Bit derinliği
                header[9] = 6; // RGBA
                WriteChunk(output, "IHDR", header);
                WriteChunk(output, "IDAT", Compress(FilterRows(bitmap)));
                WriteChunk(output, "IEND", new byte[0]);
                return output.ToArray();
            }
        }

        /// <summary>Her satır için None/Sub/Up/Paeth içinden mutlak toplamı en küçük olanı seçer.</summary>
        private static byte[] FilterRows(SignBitmap bitmap)
        {
            var stride = bitmap.Width * BytesPerPixel;
            var pixels = bitmap.Rgba;
            var result = new byte[(stride + 1) * bitmap.Height];
            var candidate = new byte[stride];

            for (var y = 0; y < bitmap.Height; y++)
            {
                var row = y * stride;
                var target = y * (stride + 1);
                var best = long.MaxValue;
                foreach (var filter in new byte[] { 0, 1, 2, 4 })
                {
                    long sum = 0;
                    for (var i = 0; i < stride; i++)
                    {
                        int left = i >= BytesPerPixel ? pixels[row + i - BytesPerPixel] : 0;
                        int up = y > 0 ? pixels[row + i - stride] : 0;
                        int upLeft = y > 0 && i >= BytesPerPixel ? pixels[row + i - stride - BytesPerPixel] : 0;
                        var predicted = filter == 0 ? 0 : filter == 1 ? left : filter == 2 ? up : Paeth(left, up, upLeft);
                        var value = (byte)(pixels[row + i] - predicted);
                        candidate[i] = value;
                        sum += value < 128 ? value : 256 - value;
                    }

                    if (sum >= best)
                        continue;

                    best = sum;
                    result[target] = filter;
                    Buffer.BlockCopy(candidate, 0, result, target + 1, stride);
                }
            }

            return result;
        }

        private static int Paeth(int left, int up, int upLeft)
        {
            var estimate = left + up - upLeft;
            int a = Math.Abs(estimate - left), b = Math.Abs(estimate - up), c = Math.Abs(estimate - upLeft);
            return a <= b && a <= c ? left : b <= c ? up : upLeft;
        }

        /// <summary>zlib kabı: başlık, deflate verisi ve Adler-32.</summary>
        private static byte[] Compress(byte[] data)
        {
            using (var output = new MemoryStream())
            {
                output.WriteByte(0x78);
                output.WriteByte(0x9C);
                var deflated = Deflater.Compress(data);
                output.Write(deflated, 0, deflated.Length);

                uint a = 1, b = 0;
                foreach (var value in data)
                {
                    a = (a + value) % 65521;
                    b = (b + a) % 65521;
                }

                var adler = new byte[4];
                WriteBigEndian(adler, 0, b << 16 | a);
                output.Write(adler, 0, 4);
                return output.ToArray();
            }
        }

        private static void WriteChunk(Stream output, string type, byte[] data)
        {
            var chunk = new byte[data.Length + 12];
            WriteBigEndian(chunk, 0, (uint)data.Length);
            Encoding.ASCII.GetBytes(type, 0, 4, chunk, 4);
            Buffer.BlockCopy(data, 0, chunk, 8, data.Length);

            var crc = 0xFFFFFFFFu;
            for (var i = 4; i < data.Length + 8; i++)
                crc = s_CrcTable[(crc ^ chunk[i]) & 0xFF] ^ crc >> 8;
            WriteBigEndian(chunk, data.Length + 8, ~crc);
            output.Write(chunk, 0, chunk.Length);
        }

        private static void WriteBigEndian(byte[] target, int offset, uint value)
        {
            target[offset] = (byte)(value >> 24);
            target[offset + 1] = (byte)(value >> 16);
            target[offset + 2] = (byte)(value >> 8);
            target[offset + 3] = (byte)value;
        }

        private static uint[] CreateCrcTable()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                var c = n;
                for (var k = 0; k < 8; k++)
                    c = (c & 1) != 0 ? 0xEDB88320u ^ c >> 1 : c >> 1;
                table[n] = c;
            }

            return table;
        }
    }
}
