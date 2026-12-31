using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using System.Text.RegularExpressions;
using Colossal.Logging;
using Colossal.UI.Binding;

namespace TurkishSignBuilder.Tools
{
    /// <summary>
    /// Derlenmiş mod DLL'indeki SignEditor'ı oyunun gerçek Colossal.UI.Binding.dll'iyle, oyunu açmadan çalıştırır.
    /// Kullanım: MonoCheck BindingCheck.exe TurkishSignBuilder.dll UI/src/bindings.ts
    /// Yalnızca cohtml'in yerel köprüsü (JsonReader/JsonWriter) sahtedir.
    /// </summary>
    internal static partial class Program
    {
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly List<string> s_Log = new List<string>();
        private static Dictionary<string, IBinding> s_Bindings;
        private static int s_Failures;

        private static int Main(string[] args)
        {
            try
            {
                Run(args[0], args[1]);
            }
            catch (Exception exception)
            {
                Console.WriteLine("FAILED: " + exception);
                return 1;
            }

            Console.WriteLine(s_Failures == 0 ? "ALL PASSED" : $"{s_Failures} FAILED");
            return s_Failures == 0 ? 0 : 1;
        }

        private static void Run(string modPath, string bindingsPath)
        {
            Console.WriteLine($"Binding library: {typeof(IBinding).Assembly.Location}");
            var log = (ILog)new LogProxy().GetTransparentProxy();
            // LogManager Unity'nin Application sınıfını çağırır; alan önceden doluysa BindingBase onu hiç kullanmaz.
            typeof(BindingBase).GetField("log", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, log);

            var mod = Assembly.Load(File.ReadAllBytes(modPath));
            CheckReferences(mod);

            var editorType = mod.GetType("TurkishSignBuilder.Systems.SignEditor", true);
            var editor = CreateEditor(editorType, log);
            s_Bindings = GetBindings(editorType, editor);
            Console.WriteLine($"{s_Bindings.Count} bindings constructed");

            CheckNames(File.ReadAllText(bindingsPath));
            CheckEnums(mod, File.ReadAllText(bindingsPath));
            CheckScenarios();
            CheckNameSigns();
            CheckFineTuning();
            CheckPresets(editorType, editor);
            CheckPlacement(editorType, editor);
            CheckLanguage(editorType, editor);
            CheckRoadReport(mod, editorType, editor, File.ReadAllText(bindingsPath));
            CheckAutoSign(mod, editorType, editor, bindingsPath);
            CheckReset(editorType, editor);
            CheckDictionaries(mod, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(bindingsPath)), "locale"));
            CheckSettings(mod);
        }

        private static Dictionary<string, IBinding> GetBindings(Type editorType, object editor)
        {
            return ((IEnumerable)editorType.GetProperty("Bindings").GetValue(editor)).Cast<BindingBase>().ToDictionary(b => b.name, b => (IBinding)b);
        }

        /// <summary>
        /// Modun başka DLL'lerden kullandığı her tip ve üye oyunun Managed klasöründe bulunmalı. Yalnızca referans tabloları
        /// çözülür, hiçbir kod çalışmaz; böylece Unity'ye bağlı sınıflar da oyunu açmadan denetlenir.
        /// </summary>
        private static void CheckReferences(Assembly mod)
        {
            const int typeRef = 0x01000000, memberRef = 0x0A000000;
            var errors = new List<string>();
            var count = 0;
            foreach (var table in new[] { typeRef, memberRef })
            {
                for (var row = 1; ; row++)
                {
                    try
                    {
                        mod.ManifestModule.ResolveMember(table | row);
                        count++;
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        break; // Tablonun sonu.
                    }
                    catch (Exception exception)
                    {
                        errors.Add($"      0x{table | row:X8}: {exception.GetType().Name} {exception.Message}");
                    }
                }
            }

            Check($"{count} external references exist in the game's assemblies", errors.Count == 0 && count > 100);
            errors.ForEach(Console.WriteLine);
        }

        /// <summary>UI'ın kullandığı her ad C# tarafında aynı argüman sayısıyla bulunmalı, fazlalık da kalmamalı.</summary>
        private static void CheckNames(string source)
        {
            var used = new HashSet<string>();
            foreach (Match match in Regex.Matches(source, @"bindValue<[^(]*>\(mod\.id, ""(\w+)"""))
            {
                used.Add(match.Groups[1].Value);
                Check($"value binding {match.Groups[1].Value}", s_Bindings.TryGetValue(match.Groups[1].Value, out var b) && b.GetType().Name == "ValueBinding`1");
            }

            foreach (Match match in Regex.Matches(source, @"trigger\(mod\.id, ""(\w+)""([^)]*)\)"))
            {
                var name = match.Groups[1].Value;
                var arity = match.Groups[2].Value.Count(c => c == ',');
                used.Add(name);
                Check($"trigger {name}/{arity}", s_Bindings.TryGetValue(name, out var b)
                    && b.GetType().Name.StartsWith("TriggerBinding") && b.GetType().GetGenericArguments().Length == arity);
            }

            Check("no unused C# bindings: " + string.Join(", ", s_Bindings.Keys.Except(used)), used.SetEquals(s_Bindings.Keys));
        }

        /// <summary>bindings.ts'teki birleşim tipleri, C# enum'larıyla aynı adları taşımalı.</summary>
        private static void CheckEnums(Assembly mod, string source)
        {
            foreach (var name in new[] { "CarrierType", "RoadTheme", "SignTemplate", "ArrowType", "PlaqueColor", "StructureFigure", "BuiltInPreset", "FootingMode" })
            {
                var text = Regex.Match(source, $"type {name} =([^;]*);").Groups[1].Value;
                var values = Regex.Matches(text, "\"(\\w+)\"").Cast<Match>().Select(m => m.Groups[1].Value);
                Check($"UI and C# agree on {name}", values.OrderBy(v => v).SequenceEqual(Enum.GetNames(mod.GetType("TurkishSignBuilder.Domain." + name, true)).OrderBy(v => v)));
            }
        }

        /// <summary>Meskûn mahal ve yapı şablonları ile turistik tema. Taslağı bulduğu gibi bırakır.</summary>
        private static void CheckNameSigns()
        {
            string Preview() => (string)Value("previewImage");
            var before = ConfigJson();
            var images = new HashSet<string> { Preview() };
            void ExpectNewPreview(string title) => Check(title + " redraws the preview", Preview().StartsWith("data:image/png;base64,") && images.Add(Preview()));

            Expect("the draft has sample names", "\"placeName\":\"Ankara\",\"population\":\"5864049\",\"elevation\":\"938\",\"isSettlementEnd\":false,\"structureFigure\":\"Tunnel\",\"structureName\":\"Hereke Tüneli\",\"structureLength\":\"1250\"");
            Trigger("setTemplate", "Settlement");
            ExpectNewPreview("settlement");
            Trigger("setSettlementEnd", true);
            ExpectNewPreview("the red stripe");
            Trigger("setPlaceName", "  Iğdır ");
            Trigger("setPopulation", "");
            ExpectNewPreview("an empty population");
            Trigger("setElevation", "850 m");
            Expect("settlement fields are trimmed and stored", "\"template\":\"Settlement\"");
            Expect("settlement fields reach the UI", "\"placeName\":\"Iğdır\",\"population\":\"\",\"elevation\":\"850 m\",\"isSettlementEnd\":true");
            Trigger("setPlaceName", new string('x', 60));
            Expect("long names are cut", "\"placeName\":\"" + new string('x', 40) + "\"");

            Trigger("setTemplate", "StructureInfo");
            ExpectNewPreview("structure");
            Trigger("setTheme", "TouristBrown");
            ExpectNewPreview("the tourist theme");
            foreach (var figure in new[] { "Bridge", "None" })
            {
                Trigger("setStructureFigure", figure);
                ExpectNewPreview($"figure {figure}");
            }

            Trigger("setStructureFigure", "Viaduct");
            Trigger("setStructureName", "Ortaköy Viyadüğü");
            Trigger("setStructureLength", "");
            ExpectNewPreview("an empty length");
            Expect("structure fields reach the UI", "\"structureFigure\":\"None\",\"structureName\":\"Ortaköy Viyadüğü\",\"structureLength\":\"\"");

            Trigger("setTemplate", "ExitDiverge");
            Trigger("setSubBoxTheme", "TouristBrown");
            Check("a tourist box cannot repeat the tourist ground", !ConfigJson().Contains("\"subBoxTheme\":\"TouristBrown\""));
            Trigger("setTheme", "HighwayGreen");
            Trigger("setSubBoxTheme", "TouristBrown");
            Expect("a tourist box fits a green sign", "\"subBoxTheme\":\"TouristBrown\"");

            foreach (var (name, text) in new[] { ("setSubBoxTheme", "UrbanWhite"), ("setTheme", "StateRoadBlue"), ("setTemplate", "LaneOverhead"), ("setPlaceName", "Ankara"), ("setPopulation", "5864049"),
                ("setElevation", "938"), ("setStructureFigure", "Tunnel"), ("setStructureName", "Hereke Tüneli"), ("setStructureLength", "1250") })
                Trigger(name, text);
            Trigger("setSettlementEnd", false);
            Trigger("setPanelTheme", 0, "HighwayGreen");
            Trigger("setBlockBoxTheme", 0, 0, "TouristBrown");
            Expect("a bay accepts a tourist box", "\"blocks\":[{\"boxTheme\":\"TouristBrown\"");
            Trigger("setPanelTheme", 0, "TouristBrown");
            Expect("a tourist bay turns it plain", "\"theme\":\"TouristBrown\",\"arrowType\":\"DownLane\",\"exitDistance\":\"\",\"junctionNo\":\"\",\"junctionColor\":\"Orange\",\"blocks\":[{\"boxTheme\":\"None\"");
            Trigger("setPanelTheme", 0, "StateRoadBlue");
            Check("the draft is restored", ConfigJson() == before);
        }

        private static void CheckScenarios()
        {
            Trigger("setPanelVisible", true);
            Trigger("setCarrier", "FullGantry");
            Trigger("setTemplate", "LaneOverhead");
            Expect("one resolved panel from the simple config", "\"panels\":[{\"laneSpan\":2,\"theme\":\"StateRoadBlue\",\"arrowType\":\"DownLane\",\"exitDistance\":\"\",\"junctionNo\":\"\",\"junctionColor\":\"Orange\",\"blocks\":[{\"boxTheme\":\"None\",\"roadCode\":\"D.100\"");

            Trigger("setPanelLaneSpan", 0, 4);
            Trigger("setBlockDestinations", 0, 0, new[] { "Kadıköy | Kartal", "", "  Pendik " });
            Expect("single panel shares its text with the other templates", "\"laneCount\":4,\"roadCode\":\"D.100\",\"destinations\":[\"Kadıköy | Kartal\",\"Pendik\"]");
            Trigger("setDestinations", (object)new[] { "Kadıköy" });
            Trigger("setTheme", "HighwayGreen");
            Expect("shared fields reach the single panel", "\"panels\":[{\"laneSpan\":4,\"theme\":\"HighwayGreen\",\"arrowType\":\"DownLane\",\"exitDistance\":\"\",\"junctionNo\":\"\",\"junctionColor\":\"Orange\",\"blocks\":[{\"boxTheme\":\"None\",\"roadCode\":\"D.100\",\"destinations\":[\"Kadıköy\"]");
            Trigger("setPanelTheme", 0, "StateRoadBlue");

            Trigger("setPanelLaneSpan", 0, 5);
            ExpectSpans("a single panel over 5 lanes", 5, 0, 5);
            Trigger("setPanelLaneSpan", 0, 7);
            ExpectSpans("7 lanes become 6", 6, 0, 6);
            Trigger("addPanel");
            ExpectSpans("add takes a lane from the widest panel at 6 lanes", 6, 1, 5, 1);
            Trigger("setLaneCount", 5);
            ExpectSpans("5 lanes: 4 + 1", 5, 1, 4, 1);
            Trigger("setPanelLaneSpan", 0, 3);
            ExpectSpans("each panel has its own share", 4, 1, 3, 1);
            Trigger("setPanelTheme", 1, "UrbanWhite");
            Trigger("setPanelArrowType", 1, "ExitRight");
            Trigger("setBlockRoadCode", 1, 0, "d.575");
            Trigger("setBlockDestinations", 1, 0, new[] { "Göztepe" });
            Trigger("setPanelExitDistance", 1, "500 m");
            Trigger("setPanelJunctionNo", 1, "k4");
            Trigger("setPanelJunctionColor", 1, "Green");
            Expect("second panel is independent", "{\"laneSpan\":1,\"theme\":\"UrbanWhite\",\"arrowType\":\"ExitRight\",\"exitDistance\":\"500 m\",\"junctionNo\":\"K4\",\"junctionColor\":\"Green\",\"blocks\":[{\"boxTheme\":\"None\",\"roadCode\":\"D.575\",\"destinations\":[\"Göztepe\"]}]}]");
            Expect("first panel is untouched", "\"panels\":[{\"laneSpan\":3,\"theme\":\"StateRoadBlue\",\"arrowType\":\"DownLane\",\"exitDistance\":\"\",\"junctionNo\":\"\",\"junctionColor\":\"Orange\",\"blocks\":[{\"boxTheme\":\"None\",\"roadCode\":\"D.100\",\"destinations\":[\"Kadıköy\"]}]}");

            CheckBlocks();

            Trigger("setPanelLaneSpan", 1, 3);
            ExpectSpans("3 + 3", 6, 1, 3, 3);
            Trigger("setPanelLaneSpan", 1, 4);
            ExpectSpans("widening takes lanes from the other panel", 6, 1, 2, 4);
            Trigger("setPanelLaneSpan", 1, 6);
            ExpectSpans("every other panel keeps one lane", 6, 1, 1, 5);
            Trigger("setPanelLaneSpan", 1, 1);
            ExpectSpans("total may drop below 6", 2, 1, 1, 1);
            Trigger("selectPanel", 0);
            Trigger("addPanel");
            ExpectSpans("add below 6 lanes adds a lane next to the selected panel", 3, 1, 1, 1, 1);
            Trigger("addPanel");
            Trigger("addPanel");
            ExpectSpans("fifth panel is refused", 4, 2, 1, 1, 1, 1);
            Trigger("setLaneCount", 2);
            ExpectSpans("lane count never drops panels", 4, 2, 1, 1, 1, 1);

            Trigger("removePanel", 1);
            ExpectSpans("removed panel leaves its lane to the left neighbour", 4, 0, 2, 1, 1);
            Trigger("removePanel", 0);
            ExpectSpans("first panel leaves its lanes to the right neighbour", 4, 0, 3, 1);
            Trigger("removePanel", 1);
            Trigger("removePanel", 0);
            ExpectSpans("last panel cannot be removed", 4, 0, 4);

            Trigger("setLaneCount", 6);
            ExpectSpans("the shared lane count goes up to 6", 6, 0, 6);
            Trigger("setLaneCount", 9);
            ExpectSpans("and no further", 6, 0, 6);
            Trigger("setLaneCount", 4);

            var before = ConfigJson();
            Trigger("setPanelTheme", 0, "7");
            Trigger("setPanelArrowType", 0, "Up");
            Trigger("setBlockRoadCode", 9, 0, "X");
            Trigger("setBlockRoadCode", 0, 5, "X");
            Trigger("setBlockBoxTheme", 0, 0, "Pink");
            Trigger("setPanelJunctionColor", 0, "Pink");
            Trigger("addBlock", 9);
            Trigger("selectBlock", 9);
            Trigger("selectPanel", 99);
            Check("invalid input is ignored", ConfigJson() == before && Value("activePanel").Equals(0) && Value("activeBlock").Equals(0));

            Check("preview image is produced", ((string)Value("previewImage")).StartsWith("data:image/png;base64,"));
            Check("changes are logged with the prefix", s_Log.Count > 0 && s_Log.All(l => l.Contains("[TRSign]")));
            Check("no errors logged", !s_Log.Any(l => l.StartsWith("Error")));
        }

        /// <summary>Araç çubuğu ve seçim: istekler oyun sistemlerine olay olarak gider, durum onlardan geri gelir.</summary>
        private static void CheckPlacement(Type editorType, object editor)
        {
            var requests = new List<string>();
            Trigger("undoPlacement");
            Check("requests without a listener are harmless", true);
            Trigger("setToolMode", "Place");
            Trigger("selectionAction", "Move");
            AddListener(editorType, editor, "ToolModeRequested", requests);
            AddListener(editorType, editor, "SelectionActionRequested", requests);
            editorType.GetEvent("UndoRequested").AddEventHandler(editor, (Action)(() => requests.Add("undo")));
            editorType.GetEvent("ClearRequested").AddEventHandler(editor, (Action)(() => requests.Add("clear")));

            Trigger("setToolMode", "Place");
            Trigger("undoPlacement");
            Trigger("clearPlacements");
            Trigger("setToolMode", "Edit");
            foreach (var action in new[] { "Move", "Clone", "Delete", "Release" })
                Trigger("selectionAction", action);
            Trigger("setToolMode", "None");
            Check("placement requests: " + string.Join(", ", requests), requests.SequenceEqual(
                new[] { "Place", "undo", "clear", "Edit", "Move", "Clone", "Delete", "Release", "None" }));
            requests.Clear();
            Trigger("setToolMode", "Move");
            Trigger("setToolMode", "7");
            Trigger("selectionAction", "Explode");
            Check("invalid modes and actions are not forwarded", requests.Count == 0);
            Check("the button does not light up before the game confirms", Value("toolMode").Equals("None"));

            SetState(editorType, editor, "Move", 3, true, true);
            Check("tool state, sign count and selection reach the UI", Value("toolMode").Equals("Move") && Value("placedCount").Equals(3)
                && Value("canUndo").Equals(true) && Value("hasSelection").Equals(true));
            SetState(editorType, editor, "None", 0, false, false);
            Check("tool closed by the game turns the button off", Value("toolMode").Equals("None") && Value("placedCount").Equals(0)
                && Value("canUndo").Equals(false) && Value("hasSelection").Equals(false));

            var current = editorType.GetProperty("CurrentConfig");
            var before = current.GetValue(editor);
            var text = before.ToString();
            Trigger("setCarrier", "SinglePost");
            Check("a change replaces the config object instead of mutating it", !ReferenceEquals(before, current.GetValue(editor)) && before.ToString() == text);

            // Seçim: haritadaki tabelanın config'i panele yüklenir ve düzenleme o nesneyi değiştirmez.
            Trigger("setTemplate", "LaneOverhead");
            Trigger("addPanel");
            Trigger("setPanelVisible", false);
            editorType.GetMethod("Load").Invoke(editor, new[] { before });
            Check("a selected sign fills the panel and opens it", current.GetValue(editor).Equals(before) && Value("panelVisible").Equals(true)
                && Value("activePanel").Equals(0) && Value("activeBlock").Equals(0));
            Trigger("setPanelJunctionNo", 0, "K99");
            Check("editing a selected sign leaves its stored config untouched until applied", before.ToString() == text && !current.GetValue(editor).Equals(before));
        }

        private static void AddListener(Type editorType, object editor, string name, List<string> requests)
        {
            // Enum tipleri mod DLL'inde tanımlı olduğu için olay yansımayla, genel bir yöntemden bağlanır.
            var target = editorType.GetEvent(name);
            var argument = target.EventHandlerType.GetGenericArguments()[0];
            var method = typeof(Program).GetMethod(nameof(Record), BindingFlags.Static | BindingFlags.NonPublic).MakeGenericMethod(argument);
            target.AddEventHandler(editor, Delegate.CreateDelegate(target.EventHandlerType, requests, method));
        }

        private static void Record<T>(List<string> requests, T value) => requests.Add(value.ToString());

        private static void SetState(Type editorType, object editor, string mode, int count, bool canUndo, bool hasSelection)
        {
            var method = editorType.GetMethod("SetPlacementState");
            method.Invoke(editor, new[] { Enum.Parse(method.GetParameters()[0].ParameterType, mode), count, canUndo, hasSelection });
        }

        /// <summary>İkinci (beyaz) bölmenin blokları; bölme seçili ve tek düz bloklu başlar, öyle bırakılır.</summary>
        private static void CheckBlocks()
        {
            const string first = "\"roadCode\":\"D.575\",\"destinations\":[\"Göztepe\"]}";
            Trigger("setBlockBoxTheme", 1, 0, "HighwayGreen");
            Expect("box theme changes without touching the text", "\"blocks\":[{\"boxTheme\":\"HighwayGreen\"," + first + "]");
            Trigger("setBlockBoxTheme", 1, 0, "UrbanWhite");
            Expect("box equal to the panel theme becomes plain", "\"blocks\":[{\"boxTheme\":\"None\"," + first + "]");
            Trigger("setBlockBoxTheme", 1, 0, "HighwayGreen");
            Trigger("setPanelTheme", 1, "HighwayGreen");
            Expect("panel recolored to the box theme makes the box plain", "\"blocks\":[{\"boxTheme\":\"None\"," + first + "]");
            Trigger("setPanelTheme", 1, "UrbanWhite");

            Trigger("addBlock", 1);
            Check("added block is selected", Value("activeBlock").Equals(1));
            Trigger("setBlockBoxTheme", 1, 1, "StateRoadBlue");
            Trigger("setBlockDestinations", 1, 1, new[] { "[hastane] Hastane" });
            Expect("second block is independent", first + ",{\"boxTheme\":\"StateRoadBlue\",\"roadCode\":\"\",\"destinations\":[\"[hastane] Hastane\"]}]");
            Trigger("selectPanel", 0);
            Check("selecting a panel selects its first block", Value("activeBlock").Equals(0));
            Trigger("selectPanel", 1);
            Trigger("addBlock", 1);
            Trigger("addBlock", 1);
            Check("fourth block is refused", Regex.Matches(ConfigJson(), "boxTheme").Count == 4 && Value("activeBlock").Equals(2));
            Trigger("removeBlock", 1, 2);
            Trigger("removeBlock", 1, 1);
            Trigger("removeBlock", 1, 0);
            Expect("last block cannot be removed", "\"blocks\":[{\"boxTheme\":\"None\"," + first + "]");
            Check("block selection follows removal", Value("activeBlock").Equals(0));
        }

        /// <summary>RawTriggerBindingBase.Callback'in yaptığını sahte okuyucuyla, hatayı yutmadan yapar.</summary>
        private static void Trigger(string name, params object[] args)
        {
            var binding = s_Bindings[name];
            var type = binding.GetType();
            var reader = new FakeReader(args);
            var values = new List<object>();
            foreach (var field in type.GetFields(AnyInstance).Where(f => f.Name.StartsWith("m_Reader")).OrderBy(f => f.Name))
            {
                var parameters = new object[] { reader, null };
                field.FieldType.GetMethod("Read").Invoke(field.GetValue(binding), parameters);
                values.Add(parameters[1]);
            }

            if (reader.Remaining != 0)
                throw new InvalidOperationException($"{name}: {reader.Remaining} unread arguments");
            ((Delegate)type.GetField("m_Callback", AnyInstance).GetValue(binding)).DynamicInvoke(values.ToArray());
        }

        private static object Value(string name) => s_Bindings[name].GetType().GetProperty("value").GetValue(s_Bindings[name]);

        private static string ConfigJson()
        {
            var writer = s_Bindings["config"].GetType().GetField("m_Writer", AnyInstance);
            var output = new FakeWriter();
            writer.FieldType.GetMethod("Write").Invoke(writer.GetValue(s_Bindings["config"]), new[] { output, Value("config") });
            return output.ToString();
        }

        private static void Expect(string title, string json)
        {
            var actual = ConfigJson();
            Check(title, actual.Contains(json));
            if (!actual.Contains(json))
                Console.WriteLine($"      expected {json}\n      in       {actual}");
        }

        private static void ExpectSpans(string title, int laneCount, int activePanel, params int[] spans)
        {
            var json = ConfigJson();
            var actual = Regex.Matches(json, "\"laneSpan\":(\\d)").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).ToArray();
            var total = int.Parse(Regex.Match(json, "\"laneCount\":(\\d)").Groups[1].Value);
            Check($"{title} -> [{string.Join(",", actual)}] of {total}, active {Value("activePanel")}",
                actual.SequenceEqual(spans) && total == laneCount && total == actual.Sum() && Value("activePanel").Equals(activePanel));
        }

        private static void Check(string title, bool passed)
        {
            Console.WriteLine((passed ? "  ok  " : " FAIL ") + title);
            if (!passed)
                s_Failures++;
        }

        /// <summary>ILog'un onlarca üyesini tek tek yazmamak için çağrıları listeye kaydeden vekil.</summary>
        private sealed class LogProxy : RealProxy
        {
            public LogProxy() : base(typeof(ILog)) { }

            public override IMessage Invoke(IMessage message)
            {
                var call = (IMethodCallMessage)message;
                if (call.MethodName == "Info" || call.MethodName == "Warn" || call.MethodName == "Error")
                    s_Log.Add(call.MethodName + " " + string.Join(" ", call.Args));
                return new ReturnMessage(null, null, 0, call.LogicalCallContext, call);
            }
        }
    }
}
