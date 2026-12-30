using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace TurkishSignBuilder.Tools
{
    /// <summary>Yoldan Oku: istekler, raporun UI'a yazılışı ve alan adları. ECS okuması yalnızca oyunda denenebilir.</summary>
    internal static partial class Program
    {
        private static object s_Report;

        private static void CheckRoadReport(Assembly mod, Type editorType, object editor, string source)
        {
            var requests = new List<string>();
            Trigger("readRoad", "Pick");
            AddListener(editorType, editor, "RoadReadRequested", requests);
            foreach (var action in new[] { "Pick", "FromSign", "Flip", "Close", "Delete", "7" })
                Trigger("readRoad", action);
            Check("road requests: " + string.Join(", ", requests), requests.SequenceEqual(new[] { "Pick", "FromSign", "Flip", "Close" }));
            requests.Clear();
            AddListener(editorType, editor, "ToolModeRequested", requests);
            Trigger("setToolMode", "Read");
            Check("the reading mode cannot be set directly", requests.Count == 0);

            foreach (var (name, type) in new[] { ("DecisionKind", "Topology"), ("TurnDirection", "Topology"), ("ExitRole", "Topology"), ("DestinationKind", "Topology"), ("RoadReadAction", "Systems"), ("ToolMode", "Systems") })
            {
                var values = Regex.Matches(Regex.Match(source, $"type {name} =([^;]*);").Groups[1].Value, "\"(\\w+)\"").Cast<Match>().Select(m => m.Groups[1].Value);
                var enumName = $"TurkishSignBuilder.{type}." + (name == "ToolMode" ? "SignToolMode" : name);
                Check($"UI and C# agree on {name}", values.OrderBy(v => v).SequenceEqual(Enum.GetNames(mod.GetType(enumName, true)).OrderBy(v => v)));
            }

            var set = editorType.GetMethod("SetRoadReading");
            Check("no report before the first reading", Value("roadReport") == null);
            s_Report = CreateReading(mod);
            set.Invoke(editor, new[] { s_Report });
            var json = RoadJson();
            void Has(string title, string part) => Check(title + (json.Contains(part) ? "" : $" (missing {part} in {json})"), json.Contains(part));
            Has("the current road reaches the UI", "{\"roadName\":\"O-4\",\"isCustomName\":true,\"isHighway\":true,\"isDivided\":false,\"lanes\":3,\"opposingLanes\":0,\"speedLimit\":120,\"district\":\"Pendik\",\"oppositeDistrict\":\"Kartal\"");
            Has("so does the decision point", "\"decision\":\"Diverge\",\"decisionDistance\":700,\"isNearJunction\":false,\"isInsideRoundabout\":false,\"isClosedLoop\":false,\"isWrongWay\":false");
            Has("the tunnel has a distance and a length", "\"ahead\":[{\"kind\":\"Tunnel\",\"name\":\"\",\"isCustomName\":false,\"distance\":200,\"length\":500,\"isShortest\":true}]");
            Has("the unnamed ramp comes first", "\"exits\":[{\"direction\":\"SlightRight\",\"role\":\"Ramp\",\"roadName\":\"\",\"isCustomName\":false,\"distance\":700,\"isTruncated\":false,\"destinations\":[{");
            Has("the mainline leaves the city", "\"direction\":\"Straight\",\"role\":\"Mainline\",\"roadName\":\"O-4\",\"isCustomName\":true,\"distance\":700,\"isTruncated\":false,\"destinations\":[{\"kind\":\"OutsideConnection\",\"name\":\"Ankara\",\"isCustomName\":false,\"distance\":1700,");

            // Arayüzün beklediği her alan yazılmış, fazlalık da kalmamış olmalı.
            foreach (var name in new[] { "RoadReport", "RoadExit", "RoadDestination" })
            {
                var body = Regex.Match(source, $"interface {name} {{(.*?)\n}}", RegexOptions.Singleline).Groups[1].Value;
                var fields = Regex.Matches(body, @"^\s+(\w+): ", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
                var start = name == "RoadReport" ? json : Regex.Match(json, name == "RoadExit" ? "\"exits\":\\[(.*)" : "\"ahead\":\\[(.*)", RegexOptions.Singleline).Groups[1].Value;
                Check($"{name} has the same {fields.Count} fields in both languages", fields.Count > 5 && TopLevelNames(start).SequenceEqual(fields));
            }
        }

        /// <summary>İlk nesnenin kendi alan adları, sırayla.</summary>
        private static List<string> TopLevelNames(string json)
        {
            var names = new List<string>();
            var depth = 0;
            foreach (Match token in Regex.Matches(json, "\"([^\"]*)\"(:)?|[{}\\[\\]]"))
            {
                if (token.Value == "{" || token.Value == "[")
                    depth++;
                else if ((token.Value == "}" || token.Value == "]") && --depth == 0)
                    break;
                else if (depth == 1 && token.Groups[2].Success)
                    names.Add(token.Groups[1].Value);
            }

            return names;
        }

        private static string RoadJson()
        {
            var writer = s_Bindings["roadReport"].GetType().GetField("m_Writer", AnyInstance);
            var output = new FakeWriter();
            writer.FieldType.GetMethod("Write").Invoke(writer.GetValue(s_Bindings["roadReport"]), new[] { output, Value("roadReport") });
            return output.ToString();
        }

        /// <summary>İlçe sınırında, tünelden sonra çıkış rampası olan otoyol; modun kendi graf ve analiz sınıflarıyla.</summary>
        private static object CreateReading(Assembly mod)
        {
            Type Find(string name) => mod.GetType("TurkishSignBuilder." + name, true);
            object New(string name, params object[] args) => Activator.CreateInstance(Find(name), args);
            var flags = Find("Topology.RoadEdgeFlags");
            var graph = New("Topology.RoadGraph");
            void Add(string method, object item) => graph.GetType().GetMethod(method).Invoke(graph, new[] { item });
            void Set(object target, string property, object value) => target.GetType().GetProperty(property).SetValue(target, value);

            foreach (var (id, x, z) in new[] { (1, 0f, 0f), (2, 0f, 200f), (3, 0f, 700f), (4, 0f, 1700f), (5, 100f, 900f) })
            {
                var node = New("Topology.RoadNode", id, New("Geometry.Vec3", x, 0f, z));
                if (id == 4)
                {
                    Set(node, "IsOutsideConnection", true);
                    Set(node, "OutsideName", "Ankara");
                }

                Add("AddNode", node);
            }

            foreach (var (id, start, end, x, length, name, type) in new[] { (1, 1, 2, 0f, 200f, "O-4", "Highway"), (2, 2, 3, 0f, 500f, "O-4", "Highway, Tunnel"), (3, 3, 4, 0f, 1000f, "O-4", "Highway"), (4, 3, 5, 0.3f, 224f, null, "Highway") })
            {
                var tangent = New("Geometry.Vec3", x, 0f, 1f);
                var edge = New("Topology.RoadEdge", id, start, end, length, tangent, tangent);
                Set(edge, "RoadName", name);
                Set(edge, "IsCustomName", name != null);
                Set(edge, "Flags", Enum.Parse(flags, type));
                Set(edge, "ForwardLanes", name == null ? 1 : 3);
                Set(edge, "BackwardLanes", 0);
                Set(edge, "SpeedLimit", 119.99f);
                Set(edge, "Districts", New("Topology.DistrictPair", id == 4 ? "Tuzla" : "Kartal", id == 4 ? "Tuzla" : "Pendik"));
                Add("AddEdge", edge);
            }

            var report = Find("Topology.TopologyAnalyzer").GetMethod("Analyze").Invoke(null, new[] { graph, New("Topology.GraphQuery", 1, 0f, true) });
            return New("Systems.RoadReading", report, false);
        }
    }
}
