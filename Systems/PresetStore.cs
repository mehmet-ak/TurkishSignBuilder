using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Colossal.Json;
using Colossal.Logging;
using TurkishSignBuilder.Domain;

namespace TurkishSignBuilder.Systems
{
    /// <summary>
    /// Kullanıcının adlandırıp sakladığı tasarımlar. Şehir kaydından bağımsız tek bir JSON dosyasındadır ve tüm şehirlerde
    /// ortaktır. Hiçbir dosya hatası dışarı kaçmaz; kaçan bir hata oyunun arayüz sistemini yarıda bırakır.
    /// </summary>
    internal sealed class PresetStore
    {
        public const int MaxPresets = 100;
        private const int FileVersion = 1;

        private sealed class Entry
        {
            public string Name;

            /// <summary>Bu sürümün okuyamadığı tasarımda null; listede görünmez ama dosyada olduğu gibi kalır.</summary>
            public SignConfig Design;
            public Variant Data;
        }

        private readonly ILog m_Log;
        private readonly string m_Path;
        private List<Entry> m_Entries = new List<Entry>();

        /// <summary>Dosya bir bütün olarak okunamadı; üzerine yazmadan önce yedeklenir.</summary>
        private bool m_Unreadable;

        public string[] Names => m_Entries.Where(e => e.Design != null).Select(e => e.Name).ToArray();

        public PresetStore(ILog log, string path)
        {
            m_Log = log;
            m_Path = path;
            Load();
        }

        /// <summary>Kopyasını döndürür; bilinmeyen ad için null.</summary>
        public SignConfig Find(string name) => m_Entries.FirstOrDefault(e => e.Design != null && e.Name == name)?.Design.Clone();

        /// <summary>Tasarımı saklar; aynı adlı olanın yerine geçer. Dosyaya yazılamazsa liste değişmez.</summary>
        public bool Save(string name, SignConfig design)
        {
            name = SignConfig.NormalizeName(name);
            var next = m_Entries.ToList();
            var index = next.FindIndex(e => e.Design != null && e.Name == name);
            if (name.Length == 0 || index < 0 && Names.Length >= MaxPresets)
            {
                m_Log.Warn($"{Mod.LogPrefix} Ignored preset \"{name}\": the name is empty or there are already {MaxPresets} presets");
                return false;
            }

            var copy = design.WithPlacementOf(new SignConfig());
            var entry = new Entry { Name = name, Design = copy, Data = CreateData(name, copy) };
            if (index < 0)
                next.Add(entry);
            else
                next[index] = entry;
            return Write(next, $"Preset \"{name}\" saved");
        }

        public bool Delete(string name)
        {
            var next = m_Entries.Where(e => e.Design == null || e.Name != name).ToList();
            return next.Count < m_Entries.Count && Write(next, $"Preset \"{name}\" deleted");
        }

        private static Variant CreateData(string name, SignConfig design)
        {
            return new ProxyObject { { "name", new ProxyString(name) }, { "design", SignConfigJson.Write(design) } };
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(m_Path))
                    return;

                var root = JSON.Load(File.ReadAllText(m_Path));
                int version = SignConfigJson.Find(root, "version") ?? throw new InvalidDataException("the version is missing");
                if (version != FileVersion)
                    throw new InvalidDataException($"version {version} is not supported");
                foreach (var data in SignConfigJson.ReadList(root, "presets"))
                    m_Entries.Add(ReadEntry(data));
                m_Log.Info($"{Mod.LogPrefix} {Names.Length} presets loaded from {m_Path}");
            }
            catch (Exception exception)
            {
                m_Entries = new List<Entry>();
                m_Unreadable = true;
                m_Log.Warn(exception, $"{Mod.LogPrefix} Presets could not be read; the file is kept: {m_Path}");
            }
        }

        private Entry ReadEntry(Variant data)
        {
            try
            {
                var name = SignConfig.NormalizeName(SignConfigJson.ReadText(data, "name"));
                if (name.Length == 0 || m_Entries.Any(e => e.Design != null && e.Name == name))
                    throw new InvalidDataException("the name is empty or used twice");
                var design = SignConfigJson.Find(data, "design") ?? throw new InvalidDataException("the design is missing");
                return new Entry { Name = name, Design = SignConfigJson.Read(design), Data = data };
            }
            catch (Exception exception)
            {
                m_Log.Warn(exception, $"{Mod.LogPrefix} Skipped a preset");
                return new Entry { Data = data };
            }
        }

        private bool Write(List<Entry> entries, string message)
        {
            try
            {
                var list = new ProxyArray();
                entries.ForEach(e => list.Add(e.Data));
                var root = new ProxyObject { { "version", new ProxyNumber(FileVersion) }, { "presets", list } };

                // Önce yanına yazılır: yarıda kesilen bir yazma eldeki dosyayı bozmaz.
                Directory.CreateDirectory(Path.GetDirectoryName(m_Path));
                var temporary = m_Path + ".tmp";
                File.WriteAllText(temporary, JSON.Dump(root, EncodeOptions.PreserveUnicode));
                if (!File.Exists(m_Path))
                    File.Move(temporary, m_Path);
                else
                    File.Replace(temporary, m_Path, m_Unreadable ? FormattableString.Invariant($"{m_Path}.{DateTime.Now:yyyyMMdd-HHmmss}.bak") : null);

                m_Unreadable = false;
                m_Entries = entries;
                m_Log.Info($"{Mod.LogPrefix} {message}, {Names.Length} in total");
                return true;
            }
            catch (Exception exception)
            {
                m_Log.Error(exception, $"{Mod.LogPrefix} Presets could not be written to {m_Path}");
                return false;
            }
        }
    }
}
