using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using Colossal.Core;
using Colossal.Json;
using Colossal.Localization;
using Game.Settings;
using Game.UI.Menu;
using UnityEngine;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Dil seçimi, panel sözlükleri, ayar sayfası ve kayıt değişiminde sıfırlama.</summary>
    internal static partial class Program
    {
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static void CheckLanguage(Type editorType, object editor)
        {
            var requests = new List<string>();
            Check("panel starts in English", Value("language").Equals("English"));
            Trigger("setLanguage", "Turkish");
            AddListener(editorType, editor, "LanguageRequested", requests);
            Trigger("setLanguage", "Turkish");
            Trigger("setLanguage", "English");
            Trigger("setLanguage", "German");
            Trigger("setLanguage", "7");
            Check("only the two languages are forwarded: " + string.Join(", ", requests), requests.SequenceEqual(new[] { "Turkish", "English" }));
            Check("the switch waits for the stored setting", Value("language").Equals("English"));

            var before = ConfigJson();
            var set = editorType.GetMethod("SetLanguage");
            set.Invoke(editor, new[] { Enum.Parse(set.GetParameters()[0].ParameterType, "Turkish") });
            Check("the stored language reaches the UI and leaves the sign alone", Value("language").Equals("Turkish") && ConfigJson() == before);
        }

        private static void CheckReset(Type editorType, object editor)
        {
            Trigger("setTemplate", "LaneOverhead");
            Trigger("addPanel");
            Trigger("addBlock", 1);
            Trigger("setPanelJunctionNo", 1, "K7");
            Trigger("nudge", 25, 25, 5);
            SetState(editorType, editor, "Edit", 5, true, true);
            Trigger("setPanelVisible", true);
            editorType.GetMethod("Reset").Invoke(editor, null);

            var fresh = CreateEditor(editorType, editorType.GetField("m_Log", AnyInstance).GetValue(editor));
            var current = editorType.GetProperty("CurrentConfig");
            Check($"another city starts with the default draft: {current.GetValue(editor)}", current.GetValue(editor).Equals(current.GetValue(fresh)));
            Expect("the default draft is a blue D.100 sign", "\"theme\":\"StateRoadBlue\",\"template\":\"DistanceKm\",\"laneCount\":2,\"roadCode\":\"D.100\",\"destinations\":[\"Ankara 190\",\"İstanbul 262\"]");
            Check("panel, tabs, tool and selection are reset", Value("panelVisible").Equals(false) && Value("activePanel").Equals(0) && Value("activeBlock").Equals(0)
                && Value("toolMode").Equals("None") && Value("placedCount").Equals(0) && Value("canUndo").Equals(false) && Value("hasSelection").Equals(false));
            Check("the road report of the old city is gone", s_Report != null && Value("roadReport") == null);
            Check("the language survives the reset", Value("language").Equals("Turkish"));
            Trigger("setPanelVisible", true);
            Check("the preview is drawn again", ((string)Value("previewImage")).StartsWith("data:image/png;base64,"));
        }

        /// <summary>Panelde gösterilen her piktogram etiketi çizim motorunda bulunmalı; iki dilde aynı sırayla aynı piktogramlar.</summary>
        private static void CheckDictionaries(Assembly mod, string folder)
        {
            var find = mod.GetType("TurkishSignBuilder.Rendering.SignResources", true).GetMethod("FindIcon");
            object[] Icons(string file)
            {
                var hint = Regex.Match(File.ReadAllText(Path.Combine(folder, file)), "pictogramHint:([^,]*),").Groups[1].Value;
                return Regex.Matches(hint, @"\[([^\]]+)\]").Cast<Match>().Select(m => find.Invoke(null, new object[] { m.Groups[1].Value })).ToArray();
            }

            var turkish = Icons("tr.ts");
            var english = Icons("en.ts");
            Check($"pictogram hints list the same {turkish.Length} known icons in both languages",
                turkish.Length == 17 && turkish.All(i => i != null) && turkish.Distinct().Count() == 17 && turkish.SequenceEqual(english));

            var names = Regex.Match(File.ReadAllText(Path.Combine(folder, "..", "bindings.ts")), "type Language = ([^;]*);").Groups[1].Value;
            var languages = Enum.GetNames(mod.GetType("TurkishSignBuilder.Systems.SignLanguage", true));
            Check("UI and C# agree on the languages", languages.All(l => names.Contains($"\"{l}\"")) && names.Count(c => c == '"') == 2 * languages.Length);
        }

        /// <summary>Gerçek ModSetting, LocalizationManager ve ayar sayfası üreticisiyle; yalnızca dosyaya yazma oyunda kalır.</summary>
        private static void CheckSettings(Assembly mod)
        {
            MainThreadDispatcher.Initialize();
            var manager = CreateLocalizationManager();
            var settingsType = mod.GetType("TurkishSignBuilder.Systems.TurkishSignBuilderSettings", true);
            var modObject = Activator.CreateInstance(mod.GetType("TurkishSignBuilder.Mod", true));
            var settings = (Setting)Activator.CreateInstance(settingsType, modObject);
            var preference = settingsType.GetProperty("Language");
            void Prefer(string name) => preference.SetValue(settings, Enum.Parse(preference.PropertyType, name));

            var events = 0;
            manager.onActiveDictionaryChanged += () => events++;
            var localizationType = mod.GetType("TurkishSignBuilder.Systems.ModLocalization", true);
            var localization = (IDisposable)Activator.CreateInstance(localizationType, manager, settings);
            string Language() => localizationType.GetProperty("Language").GetValue(localization).ToString();

            var id = (string)settingsType.GetProperty("id").GetValue(settings);
            var section = $"Options.SECTION[{id}]";
            var glow = settingsType.GetProperty("NightGlow");
            var color = settingsType.GetProperty("AutoSignColor");
            var ids = GetPageTextIds(settings, id, preference.PropertyType, glow.PropertyType, color.PropertyType);
            bool Shows(string language) => Language() == language && ids.All(i => manager.activeDictionary.TryGetValue(i, out var text) && text.Length > 0)
                && manager.activeDictionary.TryGetValue(section, out var title) && title == (language == "Turkish" ? "Türk Tabela Oluşturucu" : "Turkish Sign Builder");

            Check($"every text of the options page exists ({ids.Count} ids)", ids.Count >= 18 && Shows("English"));
            Check("texts are added once per change", events == 1);
            Prefer("Turkish");
            settings.Apply();
            Check("Turkish can be chosen while the game runs in English", Shows("Turkish"));
            Prefer("English");
            settings.Apply();
            Prefer("Turkish");
            settings.Apply();
            Check("switching back and forth keeps working", Shows("Turkish") && events == 4);
            settings.Apply();
            Check("applying an unchanged setting adds nothing", events == 4);

            manager.SetActiveLocale("de-DE");
            Check("the choice survives a change of the game language", Shows("Turkish"));
            Prefer("English");
            settings.Apply();
            Check("and can be changed there", Shows("English"));
            manager.SetActiveLocale("en-US");
            Check("returning to a game language used before shows no stale texts", Shows("English"));

            Prefer("Auto");
            settings.Apply();
            Check("Auto is English in an English game", Shows("English"));
            manager.SetActiveLocale("tr-TR");
            Check("Auto is Turkish in a Turkish game", Shows("Turkish"));
            manager.SetActiveLocale("de-DE");
            Check("Auto is English in any other game language", Shows("English"));

            CheckSettingsFile(settingsType, modObject, settings, preference);
            CheckSettingsFile(settingsType, modObject, settings, glow);
            CheckSettingsFile(settingsType, modObject, settings, color);
            CheckColor(mod, settingsType, modObject, color);
            CheckNightGlow(mod, settingsType, modObject, settings, glow);
            localization.Dispose();
            manager.SetActiveLocale("tr-TR");
            Prefer("English");
            settings.Apply();
            Check("nothing is updated after the mod is disposed", !Shows("English"));
        }

        /// <summary>Oyunun ayar dosyasını yazıp okuduğu JSON katmanı.</summary>
        private static void CheckSettingsFile(Type settingsType, object modObject, object settings, PropertyInfo preference)
        {
            foreach (var name in Enum.GetNames(preference.PropertyType))
            {
                preference.SetValue(settings, Enum.Parse(preference.PropertyType, name));
                var json = JSON.Dump(settings);
                var loaded = Activator.CreateInstance(settingsType, modObject);
                JSON.WriteInto(JSON.Load(json), ref loaded);
                Check($"stored preference {name} is read back", preference.GetValue(loaded).ToString() == name && json.Contains($"\"{name}\"")
                    && !json.Contains("Usage") && !json.Contains("SaveSafety"));
            }
        }

        /// <summary>Otoyol rengi: varsayılan mavi, eski dosyada da. Tanınmayan adı oyunun okuyucusu ilk değere düşürür; bunu Unity günlüğüne yazdığı için burada denenemez.</summary>
        private static void CheckColor(Assembly mod, Type settingsType, object modObject, PropertyInfo color)
        {
            var loaded = Activator.CreateInstance(settingsType, modObject);
            Check("motorway signs are blue by default", color.GetValue(loaded).ToString() == "Blue");
            JSON.WriteInto(JSON.Load("{\"Language\":\"Turkish\",\"NightGlow\":\"High\"}"), ref loaded);
            Check("and stay blue with a v1.2.0 settings file", color.GetValue(loaded).ToString() == "Blue");
            color.SetValue(loaded, Enum.Parse(color.PropertyType, "Green"));
            ((Setting)loaded).SetDefaults();
            Check("reset returns to blue", color.GetValue(loaded).ToString() == "Blue");

            foreach (var name in new[] { "Green", "Blue" })
            {
                color.SetValue(loaded, Enum.Parse(color.PropertyType, name));
                var json = JSON.Dump(loaded);
                var restarted = Activator.CreateInstance(settingsType, modObject);
                JSON.WriteInto(JSON.Load(json), ref restarted);
                Check($"motorway colour {name} is written to the settings file and read back", json.Contains($"\"{color.Name}\"") && json.Contains($"\"{name}\"") && color.GetValue(restarted).ToString() == name);
            }

            var colors = mod.GetType("TurkishSignBuilder.Systems.MotorwayColors", true);
            string Call(string method, string value) => colors.GetMethod(method).Invoke(null, new[] { Enum.Parse(color.PropertyType, value) }).ToString();
            Check("each colour is a road theme and the button switches between them", Call("ToTheme", "Blue") == "StateRoadBlue" && Call("ToTheme", "Green") == "HighwayGreen"
                && Call("GetOther", "Blue") == "Green" && Call("GetOther", "Green") == "Blue");
        }

        /// <summary>v1.0.0'dan kalan ayar dosyasında gece parlaklığı yoktur.</summary>
        private static void CheckNightGlow(Assembly mod, Type settingsType, object modObject, object settings, PropertyInfo glow)
        {
            var loaded = Activator.CreateInstance(settingsType, modObject);
            JSON.WriteInto(JSON.Load("{\"Language\":\"Turkish\"}"), ref loaded);
            Check("a v1.0.0 settings file keeps its language and gets the low brightness", glow.GetValue(loaded).ToString() == "Low"
                && settingsType.GetProperty("Language").GetValue(loaded).ToString() == "Turkish");
            foreach (var stored in new[] { "\"Normal\"", "\"xyz\"", "\"\"", "7", "true", "[]" })
            {
                glow.SetValue(loaded, Enum.Parse(glow.PropertyType, "High"));
                JSON.WriteInto(JSON.Load("{\"NightGlow\":" + stored + ",\"Language\":\"Turkish\"}"), ref loaded);
                Check($"stored brightness {stored} becomes Low, the rest of the file is still read", glow.GetValue(loaded).ToString() == "Low"
                    && settingsType.GetProperty("Language").GetValue(loaded).ToString() == "Turkish");
            }

            glow.SetValue(loaded, Enum.Parse(glow.PropertyType, "High"));
            ((Setting)loaded).SetDefaults();
            Check("reset returns to the low brightness", glow.GetValue(loaded).ToString() == "Low");

            var read = mod.GetType("TurkishSignBuilder.Systems.GlowLevels", true).GetMethod("GetLuminance");
            float Luminance(string level)
            {
                glow.SetValue(settings, Enum.Parse(glow.PropertyType, level));
                return (float)read.Invoke(null, new[] { settings });
            }

            float off = Luminance("Off"), low = Luminance("Low"), high = Luminance("High");
            Check($"brightness levels rise gently: {off} < {low} < {high} cd/m2", off == 0 && low == 0.5f && high == 0.95f && (float)read.Invoke(null, new object[] { null }) == 0);
        }

        /// <summary>LocalizationManager'ın kurucusu oyunun varlık veritabanını açar; aynı alanlar elle doldurulur.</summary>
        private static LocalizationManager CreateLocalizationManager()
        {
            var type = typeof(LocalizationManager);
            var manager = (LocalizationManager)FormatterServices.GetUninitializedObject(type);
            var fallback = new LocalizationDictionary("en-US");
            foreach (var field in type.GetFields(AnyInstance).Where(f => typeof(ICollection).IsAssignableFrom(f.FieldType)))
                field.SetValue(manager, Activator.CreateInstance(field.FieldType));
            type.GetField("m_FallbackDictionary", AnyInstance).SetValue(manager, fallback);
            type.GetProperty("activeDictionary").SetValue(manager, fallback);
            type.GetProperty("fallbackLocaleId").SetValue(manager, "en-US");
            manager.AddLocale("en-US", SystemLanguage.English, "English");
            manager.AddLocale("de-DE", SystemLanguage.German, "Deutsch");
            manager.AddLocale("tr-TR", SystemLanguage.Turkish, "Türkçe");
            return manager;
        }

        /// <summary>Oyunun bu ayar sınıfı için ürettiği sayfada görünen tüm metin kimlikleri.</summary>
        private static HashSet<string> GetPageTextIds(Setting settings, string id, params Type[] enumTypes)
        {
            var ids = new HashSet<string> { $"Options.SECTION[{id}]" };
            var page = settings.GetPageData(id, true);
            foreach (var tab in page.tabs)
            {
                ids.Add($"Options.TAB[{id}.{tab.id}]");
                foreach (var item in tab.items)
                {
                    ids.Add(item.displayName.id);
                    if (item.widgetType != AutomaticSettings.WidgetType.MultilineText)
                        ids.Add(item.description.id);
                }
            }

            foreach (var enumType in enumTypes)
            {
                // Oyun kimliği tip adını büyük harfe çevirerek kurar; "i" Türkçe Windows'ta İ olur.
                Check($"{enumType.Name} has the same id on a Turkish system", !enumType.Name.Contains("i"));
                foreach (var member in AutomaticSettings.GetEnumValues(enumType, "Options." + id))
                    ids.Add(member.displayName.id);
            }

            foreach (var textId in ids)
                Console.WriteLine("      " + textId);
            return ids;
        }
    }
}
