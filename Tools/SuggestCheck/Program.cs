using System;
using System.IO;
using System.Linq;
using System.Text;
using TurkishSignBuilder.Domain;
using TurkishSignBuilder.Rendering;
using TurkishSignBuilder.Suggestion;

namespace TurkishSignBuilder.Tools
{
    /// <summary>
    /// Akıllı levha önerisini oyunu açmadan doğrular. Kullanım: SuggestCheck [--print] [--render klasör]
    /// --print her önerinin özetini yazar, --render önerilen levhaları PNG çizer.
    /// </summary>
    internal static class Program
    {
        private static int s_Failures;
        private static int s_Checks;
        private static int s_Rendered;
        private static string s_Output;
        private static bool s_Print;
        private static string s_Last;

        private static int Main(string[] args)
        {
            s_Print = args.Contains("--print");
            var render = Array.IndexOf(args, "--render");
            if (render >= 0 && render + 1 < args.Length)
                Directory.CreateDirectory(s_Output = args[render + 1]);

            try
            {
                Console.OutputEncoding = new UTF8Encoding(false);
                Console.WriteLine("Runtime: " + (Type.GetType("Mono.Runtime") != null ? "Mono" : ".NET Framework"));
                Scenarios.Run();
                WidePanels.Run();
                NearbyRoadChecks.Run();
                GameScenarios.Run();
                RandomReports.Run();
            }
            catch (Exception exception)
            {
                Console.WriteLine("FAILED: " + exception);
                return 1;
            }

            Console.WriteLine($"Every suggested sign was laid out and built in 3D: {SignValidity.Count} signs, smallest letter {SignValidity.SmallestLetter * 100:0.0} cm ({SignValidity.SmallestSign})");
            Console.WriteLine(s_Failures == 0 ? $"ALL PASSED ({s_Checks} checks)" : $"{s_Failures} of {s_Checks} FAILED");
            return s_Failures == 0 ? 0 : 1;
        }

        /// <summary>Öneriyi ister; önerilen her levhayı 2D ve 3D üreticiden geçirir ve sonucun tekrarlanabildiğini denetler.</summary>
        public static SignSuggestionResult Suggest(SignSuggestionInput input, bool isScenario = true)
        {
            var result = SignSuggester.Suggest(input);
            Check("a result is either a sign or a reason", result.HasSuggestion ? result.SkipReason == SkipReason.None && result.Confidence >= SignConfidence.Threshold && result.Confidence <= 1
                : result.SkipReason != SkipReason.None && result.Confidence < SignConfidence.Threshold, result);
            Check("the summary is one line", !string.IsNullOrEmpty(result.ReasonSummary) && result.ReasonSummary.IndexOf('\n') < 0, result);
            var again = SignSuggester.Suggest(input);
            Check("the same input gives the same result", again.ToString() == result.ToString() && Equals(again.SuggestedConfig, result.SuggestedConfig), again);
            if (result.HasSuggestion)
                SignValidity.Check(input, result.SuggestedConfig);

            // Aynı soru ayrıntı yazdırmak için art arda sorulabilir; bir kez gösterilir.
            if (result.ToString() == s_Last)
                return result;
            s_Last = result.ToString();
            if (isScenario && s_Print)
                Console.WriteLine("       " + result + (result.HasSuggestion ? $" [{SignLegibility.GetLetterHeight(result.SuggestedConfig, input.RoadProfile) * 100:0} cm]" : ""));
            if (isScenario && s_Output != null && result.HasSuggestion)
                File.WriteAllBytes(Path.Combine(s_Output, $"{++s_Rendered:00}_{result.SuggestedConfig.Template}.png"), SignRenderer.RenderPng(result.SuggestedConfig, 1000, 500));
            return result;
        }

        /// <summary>Yalnızca başarısızsa yazar.</summary>
        public static void Check(string title, bool passed, object actual)
        {
            s_Checks++;
            if (passed)
                return;
            s_Failures++;
            Console.WriteLine($" FAIL  {title}{Environment.NewLine}       {actual}");
        }

        public static void Report(string title, bool passed, object actual)
        {
            if (passed)
                Console.WriteLine("  ok   " + title);
            Check(title, passed, actual);
        }
    }
}
