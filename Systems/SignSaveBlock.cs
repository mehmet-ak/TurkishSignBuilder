using Colossal.Serialization.Entities;

namespace TurkishSignBuilder.Systems
{
    /// <summary>
    /// SignSaveFormat verisini oyunun kendi okuyucu ve yazıcısından geçirir: [uzunluk][~uzunluk][baytlar].
    /// Oyunun BinaryReader'ı sınır denetimi yapmaz; bozuk bir uzunlukla okumak süreci çökerteceği için uzunluk iki kez yazılır.
    /// Bu zarf tüm sürümlerde aynı kalmalıdır; eski mod ancak böylece yeni sürümün verisini güvenle atlar.
    /// </summary>
    internal static class SignSaveBlock
    {
        public static void Write<TWriter>(TWriter writer, byte[] data) where TWriter : IWriter
        {
            writer.Write(data.Length);
            writer.Write(~data.Length);
            foreach (var value in data)
                writer.Write(value);
        }

        public static bool TryRead<TReader>(TReader reader, out byte[] data) where TReader : IReader
        {
            data = null;
            reader.Read(out int length);
            reader.Read(out int check);
            if (length < 0 || check != ~length)
                return false;

            data = new byte[length];
            for (var i = 0; i < length; i++)
                reader.Read(out data[i]);
            return true;
        }
    }
}
