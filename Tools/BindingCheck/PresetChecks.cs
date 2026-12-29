using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace TurkishSignBuilder.Tools
{
    /// <summary>İnce yerleşim ile hazır ve kayıtlı şablonlar. Şablon dosyası geçici klasördedir; oyuncununkine dokunulmaz.</summary>
    internal static partial class Program
    {
        private static readonly string s_PresetFolder = Path.Combine(Path.GetTempPath(), "TurkishSignBuilder.BindingCheck." + Guid.NewGuid().ToString("N"));
        private static string s_PresetPath => Path.Combine(s_PresetFolder, "ModsData", "presets.json");

        private static object CreateEditor(Type editorType, object log) => Activator.CreateInstance(editorType, log, s_PresetPath);

        private static string[] Presets() => (string[])Value("userPresets");

        /// <summary>Config'in ince yerleşim dışındaki alanları.</summary>
        private static string DesignJson() => ConfigJson().Substring(0, ConfigJson().IndexOf(",\"heightOffset\"", StringComparison.Ordinal));

        private static void ExpectOffsets(string title, int height, int lateral, int angle)
        {
            Expect($"{title}: {height} cm, {lateral} cm, {angle}°", $"\"heightOffset\":{height},\"lateralOffset\":{lateral},\"angleOffset\":{angle},\"footingMode\"");
        }

        private static void CheckFineTuning()
        {
            Trigger("setPanelVisible", true);
            var design = DesignJson();
            var preview = Value("previewImage");
            var previews = s_Log.Count(l => l.Contains("Preview rendered"));
            ExpectOffsets("a draft starts without offsets", 0, 0, 0);
            Trigger("nudge", 25, 0, 0);
            Trigger("nudge", 5, -100, 0);
            Trigger("nudge", 0, 0, 5);
            Trigger("nudge", 0, 0, -1);
            ExpectOffsets("steps add up exactly", 30, -100, 4);
            for (var i = 0; i < 40; i++)
                Trigger("nudge", 100, -200, 15);
            ExpectOffsets("steps stop at the limits", 3000, -5000, 90);
            Trigger("nudge", -5, 5, -1);
            ExpectOffsets("and come back from there", 2995, -4995, 89);
            Check("the design and the preview do not change", DesignJson() == design && ReferenceEquals(preview, Value("previewImage"))
                && s_Log.Count(l => l.Contains("Preview rendered")) == previews);
            Trigger("setCarrier", "BridgeMount");
            Check("changing the support does not redraw the preview either", s_Log.Count(l => l.Contains("Preview rendered")) == previews);
            Trigger("setCarrier", "CantileverT");
            Expect("the new supports reach the UI", "\"carrier\":\"CantileverT\"");
            foreach (var mode in new[] { "Compact", "ExtendToGround", "Auto", "Compact" })
            {
                Trigger("setFootingMode", mode);
                Expect($"footing {mode} reaches the UI", $"\"footingMode\":\"{mode}\"}}");
            }

            Trigger("setFootingMode", "Deep");
            Expect("an unknown footing is ignored", "\"footingMode\":\"Compact\"}");
            Check("the footing does not redraw the preview", s_Log.Count(l => l.Contains("Preview rendered")) == previews);
            Trigger("resetOffsets");
            ExpectOffsets("one click resets all three", 0, 0, 0);
            Expect("and leaves the footing alone", "\"footingMode\":\"Compact\"}");
            Trigger("setFootingMode", "Auto");
        }

        private static void CheckPresets(Type editorType, object editor)
        {
            var log = editorType.GetField("m_Log", AnyInstance).GetValue(editor);
            Check("no preset file is created before the first save", Presets().Length == 0 && !File.Exists(s_PresetPath));

            // Hazır tasarımlar: her biri başka bir levha çizer, ince ayarı ve dili değiştirmez.
            Trigger("nudge", 25, 50, 5);
            Trigger("setFootingMode", "ExtendToGround");
            var images = new HashSet<object>();
            foreach (var name in Enum.GetNames(editorType.Assembly.GetType("TurkishSignBuilder.Domain.BuiltInPreset", true)))
            {
                Trigger("loadBuiltInPreset", name);
                Check($"{name} is drawn", images.Add(Value("previewImage")) && ((string)Value("previewImage")).StartsWith("data:image/png;base64,") && Value("activePanel").Equals(0));
                ExpectOffsets("  and stays where the sign is", 25, 50, 5);
                Expect("  on the same footing", "\"footingMode\":\"ExtendToGround\"}");
            }

            var before = ConfigJson();
            Trigger("loadBuiltInPreset", "Nothing");
            Trigger("loadPreset", "Yok");
            Trigger("deletePreset", "Yok");
            Trigger("savePreset", "   ");
            Check("unknown and empty names are ignored", ConfigJson() == before && Presets().Length == 0 && !File.Exists(s_PresetPath));

            // Kaydet, değiştir, geri yükle: tüm alan türleriyle.
            Trigger("loadBuiltInPreset", "HighwayGantry");
            Trigger("setPanelJunctionColor", 1, "Green");
            Trigger("setPanelExitDistance", 1, "500 m");
            Trigger("setBlockBoxTheme", 1, 1, "TouristBrown");
            Trigger("setPlaceName", "Iğdır \"ğüşiöç\" \\ /");
            Trigger("setSettlementEnd", true);
            Trigger("setStructureFigure", "Bridge");
            Trigger("setSubBoxTheme", "HighwayGreen");
            Trigger("setSubPanelDestinations", (object)new[] { "Truva" });
            Trigger("setCarrier", "BridgeMount");
            var gantry = DesignJson();
            Trigger("savePreset", "  Otoyol İkili  ");
            Trigger("loadBuiltInPreset", "TownEntry");
            Trigger("savePreset", "Kasaba | \"1\"");
            var town = DesignJson();
            Check("saved presets are listed: " + string.Join(", ", Presets()), Presets().SequenceEqual(new[] { "Otoyol İkili", "Kasaba | \"1\"" }));
            Trigger("resetOffsets");
            Trigger("setFootingMode", "Compact");
            Trigger("loadPreset", "Otoyol İkili");
            Check("a loaded preset has every field of the saved design", DesignJson() == gantry);
            ExpectOffsets("fine-tuning is not part of a preset", 0, 0, 0);
            Expect("nor is the footing", "\"footingMode\":\"Compact\"}");
            Check("neither is written to the preset file", !File.ReadAllText(s_PresetPath).Contains("Offset") && !File.ReadAllText(s_PresetPath).Contains("footing"));

            // Yüklenen tasarımı düzenlemek saklananı değiştirmez.
            Trigger("setPanelTheme", 0, "UrbanWhite");
            Trigger("loadPreset", "Otoyol İkili");
            Check("editing after loading leaves the preset alone", DesignJson() == gantry);

            var text = File.ReadAllText(s_PresetPath);
            Check("the file is plain JSON with readable Turkish text", text.Contains("\"name\": \"Otoyol İkili\"") || text.Contains("\"name\":\"Otoyol İkili\""));
            Check("no temporary file is left", Directory.GetFiles(Path.GetDirectoryName(s_PresetPath)).Length == 1);

            // Yeni oturum ve başka şehir.
            WithEditor(editorType, log, () =>
            {
                Check("presets survive a restart", Presets().Length == 2);
                Trigger("loadPreset", "Kasaba | \"1\"");
                Check("and still hold the same design", DesignJson() == town);
                Trigger("loadPreset", "Otoyol İkili");
                Check("with every field", DesignJson() == gantry);
                Trigger("savePreset", "Kasaba | \"1\"");
                Check("saving under an existing name replaces it", Presets().Length == 2);
                Trigger("deletePreset", "Otoyol İkili");
                Check("a preset can be deleted", Presets().Single() == "Kasaba | \"1\"");
            });
            WithEditor(editorType, log, () =>
            {
                Trigger("loadPreset", "Kasaba | \"1\"");
                Check("replacing and deleting are stored", Presets().Length == 1 && DesignJson() == gantry);
                Trigger("deletePreset", "Kasaba | \"1\"");
                for (var i = 0; i < 105; i++)
                    Trigger("savePreset", "Şablon " + i);
                Check("at most 100 presets are kept", Presets().Length == 100);
            });

            CheckPresetFiles(editorType, log);
            Trigger("resetOffsets");
            Directory.Delete(s_PresetFolder, true);
        }

        /// <summary>Elle bozulmuş veya yeni bir sürümden kalma dosyalar.</summary>
        private static void CheckPresetFiles(Type editorType, object log)
        {
            const string good = "{\"name\":\"İyi\",\"design\":{\"carrier\":\"TwinPost\",\"template\":\"DistanceKm\",\"destinations\":[\"Bolu 90\"]}}";
            const string future = "{\"name\":\"Yeni\",\"design\":{\"carrier\":\"Balloon\"}}";
            string Folder(string pattern) => string.Join(",", Directory.GetFiles(Path.GetDirectoryName(s_PresetPath), pattern));

            File.WriteAllText(s_PresetPath, "{\"version\":1,\"presets\":[" + future + "," + good + ",{\"name\":\"Boş\"},7]}");
            WithEditor(editorType, log, () =>
            {
                Check("only the presets this version understands are listed", Presets().SequenceEqual(new[] { "İyi" }));
                Trigger("loadPreset", "İyi");
                Expect("missing fields get their empty values", "\"laneCount\":2,\"roadCode\":\"\",\"destinations\":[\"Bolu 90\"]");
                Trigger("savePreset", "İkinci");
                Check("the others stay in the file", File.ReadAllText(s_PresetPath).Contains("Balloon") && File.ReadAllText(s_PresetPath).Contains("Boş"));
            });

            foreach (var broken in new[] { "", "{", "[]", "not json", "{\"version\":2,\"presets\":[]}", "{\"presets\":[]}", "{\"version\":1,\"presets\":{}}" })
            {
                File.WriteAllText(s_PresetPath, broken);
                WithEditor(editorType, log, () => Check($"unreadable file is survived and kept: {broken}", Presets().Length == 0 && File.ReadAllText(s_PresetPath) == broken));
            }

            WithEditor(editorType, log, () =>
            {
                Trigger("savePreset", "Yeni liste");
                Check("it is backed up before being replaced", Presets().Length == 1 && Folder("*.bak").Length > 0 && File.ReadAllText(Folder("*.bak")) == "{\"version\":1,\"presets\":{}}");
            });

            // Rastgele bozulmalar: hata kaçmaz, açılış takılmaz.
            File.WriteAllText(s_PresetPath, "{\"version\":1,\"presets\":[" + good + "]}");
            var text = File.ReadAllText(s_PresetPath);
            var random = new Random(3);
            var survived = true;
            for (var i = 0; i < 2000; i++)
            {
                var damaged = text.ToCharArray();
                for (var j = 0; j <= i % 3; j++)
                    damaged[random.Next(damaged.Length)] = "{}[]\",:x7\\ "[random.Next(11)];
                File.WriteAllText(s_PresetPath, new string(damaged));
                survived &= CreateEditor(editorType, log) != null;
            }

            Check("2000 randomly damaged files never stop the panel from opening", survived);

            // Yazılamayan yer: klasörün adında bir dosya duruyor.
            Directory.Delete(Path.GetDirectoryName(s_PresetPath), true);
            File.WriteAllText(Path.GetDirectoryName(s_PresetPath), "x");
            WithEditor(editorType, log, () =>
            {
                Trigger("savePreset", "Olmaz");
                Check("a preset that cannot be written is not listed", Presets().Length == 0 && s_Log.Last().StartsWith("Error"));
            });
        }

        /// <summary>Aynı dosyayla yeni bir oturum açar; bitince önceki editöre döner.</summary>
        private static void WithEditor(Type editorType, object log, Action action)
        {
            var previous = s_Bindings;
            s_Bindings = GetBindings(editorType, CreateEditor(editorType, log));
            Trigger("setPanelVisible", true);
            action();
            s_Bindings = previous;
        }
    }
}
