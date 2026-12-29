using System;
using Colossal.Serialization.Entities;
using Game;

namespace TurkishSignBuilder.Systems
{
    /// <summary>
    /// Tabelaları kayıt dosyasına yazar ve okur. Oyun her sistemin verisini boyutu bilinen ayrı bir blokta tutar; mod
    /// yokken bu bloğu okumadan atlar. Hiçbir varlığa bileşen eklenmediği için kayıt modsuz da eksiksiz açılır.
    /// Tip adı kayda yazılır; sınıf taşınırsa eski ad FormerlySerializedAs ile korunmalıdır. Şimdiki adın da verilmesi,
    /// modun derleme sürümü değiştiğinde aramanın yine sonuç vermesini sağlar.
    /// </summary>
    [FormerlySerializedAs("TurkishSignBuilder.Systems.SignSaveSystem")]
    public partial class SignSaveSystem : GameSystemBase, IDefaultSerializable
    {
        private SignRenderSystem m_RenderSystem;

        /// <summary>Bu sürümün okuyamadığı veri. Üzerine yeni tabela konmadıkça kayda aynen geri yazılır, kaybolmaz.</summary>
        private byte[] m_Unreadable;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_RenderSystem = World.GetOrCreateSystemManaged<SignRenderSystem>();
        }

        protected override void OnUpdate() { }

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            var data = Array.Empty<byte>();
            try
            {
                var signs = m_RenderSystem.GetRecords();
                data = signs.Count == 0 && m_Unreadable != null ? m_Unreadable : SignSaveFormat.Encode(signs);
                Mod.log.Info($"{Mod.LogPrefix} {signs.Count} signs saved ({data.Length} bytes, schema {SignSaveFormat.SchemaVersion})");
            }
            catch (Exception exception)
            {
                Mod.log.Error(exception, $"{Mod.LogPrefix} Signs could not be saved");
            }

            SignSaveBlock.Write(writer, data);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            Reset();
            try
            {
                if (!SignSaveBlock.TryRead(reader, out var data))
                {
                    Mod.log.Warn($"{Mod.LogPrefix} Sign data in the save is damaged and was skipped");
                    return;
                }

                var content = SignSaveFormat.Decode(data);
                foreach (var problem in content.Problems)
                    Mod.log.Warn($"{Mod.LogPrefix} Skipped sign data: {problem}");
                if (content.Unreadable)
                    m_Unreadable = data;

                m_RenderSystem.Restore(content.Signs);
                Mod.log.Info($"{Mod.LogPrefix} {content.Signs.Count} signs read from the save ({data.Length} bytes, schema {content.Version})");
            }
            catch (Exception exception)
            {
                Mod.log.Error(exception, $"{Mod.LogPrefix} Signs could not be read from the save");
            }
        }

        /// <summary>Yeni şehirde ve modsuz kaydedilmiş kayıtlarda Deserialize yerine çağrılır.</summary>
        public void SetDefaults(Context context) => Reset();

        private void Reset()
        {
            try
            {
                m_Unreadable = null;
                m_RenderSystem.RemoveAll();
            }
            catch (Exception exception)
            {
                // Oyun SetDefaults'taki hataları yakalamaz; buradan kaçan bir hata yüklemeyi yarıda keser.
                Mod.log.Error(exception, $"{Mod.LogPrefix} Old signs could not be cleared");
            }
        }
    }
}
