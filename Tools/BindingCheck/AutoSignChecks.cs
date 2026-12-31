using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Akıllı Öneri: istekler, sonucun UI'a yazılışı, adlar ve günlük satırı. Tıklama yalnızca oyunda denenebilir.</summary>
    internal static partial class Program
    {
        private static void CheckAutoSign(Assembly mod, Type editorType, object editor, string bindingsPath)
        {
            var source = File.ReadAllText(bindingsPath);
            var requests = new List<string>();
            Trigger("autoSignAction", "Confirm");
            AddListener(editorType, editor, "AutoSignActionRequested", requests);
            foreach (var action in new[] { "Confirm", "Flip", "Dismiss", "SwitchColor", "Delete", "7" })
                Trigger("autoSignAction", action);
            Check("auto sign requests: " + string.Join(", ", requests), requests.SequenceEqual(new[] { "Confirm", "Flip", "Dismiss", "SwitchColor" }));

            foreach (var (name, type) in new[] { ("SkipReason", "Suggestion"), ("AutoSignAction", "Systems"), ("ThemeChoice", "Suggestion") })
            {
                var values = Regex.Matches(Regex.Match(source, $"type {name} =([^;]*);").Groups[1].Value, "\"(\\w+)\"").Cast<Match>().Select(m => m.Groups[1].Value);
                Check($"UI and C# agree on {name}", values.OrderBy(v => v).SequenceEqual(Enum.GetNames(mod.GetType($"TurkishSignBuilder.{type}.{name}", true)).OrderBy(v => v)));
            }

            var limits = mod.GetType("TurkishSignBuilder.Domain.SignConfig", true);
            foreach (var (name, constant, value) in new[] { ("MAX_LANES", "MaxLaneCount", 6), ("MAX_PANELS", "MaxPanels", 4) })
                Check($"UI and C# agree on {name} = {value}", Regex.IsMatch(source, $"const {name} = {value};") && value.Equals(limits.GetField(constant).GetRawConstantValue()));

            // "None" dışındaki her neden iki dilde de yazılıdır.
            foreach (var language in new[] { "tr", "en" })
            {
                var body = Regex.Match(File.ReadAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(bindingsPath)), "locale", language + ".ts")), @"skipReasons: \{(.*?)\n    \}", RegexOptions.Singleline).Groups[1].Value;
                var texts = Regex.Matches(body, "(\\w+): \"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
                Check($"every reason has a text in {language}.ts", texts.OrderBy(t => t).SequenceEqual(Enum.GetNames(mod.GetType("TurkishSignBuilder.Suggestion.SkipReason", true)).Where(n => n != "None").OrderBy(n => n)));
            }

            var set = editorType.GetMethod("SetAutoSign");
            Check("no result before the first click", Value("autoSign") == null);
            var skipped = CreateResult(mod, null, "TooCloseToDecision", 0, true);
            set.Invoke(editor, new[] { skipped });
            Check("a refusal reaches the UI: " + AutoSignJson(), AutoSignJson().EndsWith("{\"skipReason\":\"TooCloseToDecision\",\"confidence\":0,\"canFlip\":true,\"theme\":\"StateRoadBlue\",\"themeChoice\":\"Setting\"}"));
            var current = editorType.GetProperty("CurrentConfig").GetValue(editor);
            var accepted = CreateResult(mod, current, "None", 0.864f, false);
            set.Invoke(editor, new[] { accepted });
            Check("a suggestion reaches the UI: " + AutoSignJson(), AutoSignJson().EndsWith("{\"skipReason\":\"None\",\"confidence\":86,\"canFlip\":false,\"theme\":\"StateRoadBlue\",\"themeChoice\":\"Setting\"}"));

            var fields = Regex.Matches(Regex.Match(source, @"interface AutoSign {(.*?)\n}", RegexOptions.Singleline).Groups[1].Value, @"^\s+(\w+): ", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value);
            Check("AutoSign has the same fields in both languages", TopLevelNames(AutoSignJson()).SequenceEqual(fields));

            string Describe(object result) => (string)result.GetType().GetMethod("Describe").Invoke(result, new object[] { 45.25, 3.14 });
            Check("log line of a refusal: " + Describe(skipped), Describe(skipped) == "AutoSign: skipped, confidence=0.00, template=-, support=-, reason=TooCloseToDecision (summary), read=45.3ms, suggest=3.1ms"
                || Describe(skipped) == "AutoSign: skipped, confidence=0.00, template=-, support=-, reason=TooCloseToDecision (summary), read=45.2ms, suggest=3.1ms");
            Check("log line of a suggestion: " + Describe(accepted), Describe(accepted).StartsWith("AutoSign: accepted, confidence=0.86, template=") && !Describe(accepted).Contains("\n"));
        }

        private static object CreateResult(Assembly mod, object config, string reason, float confidence, bool canFlip)
        {
            var type = mod.GetType("TurkishSignBuilder.Suggestion.SignSuggestionResult", true);
            var suggestion = config != null
                ? type.GetMethod("Suggest").Invoke(null, new[] { config, confidence, "summary" })
                : type.GetMethod("Skip").Invoke(null, new[] { Enum.Parse(mod.GetType("TurkishSignBuilder.Suggestion.SkipReason", true), reason), "summary", confidence });
            // Kodsuz bir otoyol, mavi ayarla.
            object New(string name, params object[] args) => Activator.CreateInstance(mod.GetType("TurkishSignBuilder." + name, true), args);
            var north = New("Geometry.Vec3", 0f, 0f, 1f);
            var edge = New("Topology.RoadEdge", 1, 1, 2, 100f, north, north);
            var flags = edge.GetType().GetProperty("Flags");
            flags.SetValue(edge, Enum.Parse(flags.PropertyType, "Highway"));
            var create = mod.GetType("TurkishSignBuilder.Suggestion.SignColours", true).GetMethod("Create");
            var colours = create.Invoke(null, new[] { New("Topology.RoadStep", edge, true), Enum.Parse(create.GetParameters()[1].ParameterType, "StateRoadBlue") });
            return New("Systems.AutoSignResult", suggestion, canFlip, colours);
        }

        private static string AutoSignJson()
        {
            var writer = s_Bindings["autoSign"].GetType().GetField("m_Writer", AnyInstance);
            var output = new FakeWriter();
            writer.FieldType.GetMethod("Write").Invoke(writer.GetValue(s_Bindings["autoSign"]), new[] { output, Value("autoSign") });
            return output.ToString();
        }
    }
}
