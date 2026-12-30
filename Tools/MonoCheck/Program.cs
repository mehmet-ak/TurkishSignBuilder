using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace TurkishSignBuilder.Tools
{
    /// <summary>
    /// Bir .NET Framework exe'sini CS2'nin kendi Mono'su (mono-2.0-bdwgc.dll) ve Managed klasörüyle, oyunu açmadan çalıştırır.
    /// Kullanım: MonoCheck SignPreview.exe [exe argümanları]
    /// </summary>
    internal static class Program
    {
        private const string Mono = "mono-2.0-bdwgc";

        [DllImport(Mono)] private static extern void mono_set_dirs(string assemblyDir, string configDir);
        [DllImport(Mono)] private static extern void mono_set_assemblies_path(string path);
        [DllImport(Mono)] private static extern void mono_config_parse(string file);
        [DllImport(Mono)] private static extern IntPtr mono_jit_init_version(string name, string version);
        [DllImport(Mono)] private static extern IntPtr mono_domain_assembly_open(IntPtr domain, string path);
        [DllImport(Mono)] private static extern unsafe void mono_add_internal_call(string name, void* method);
        [DllImport(Mono)] private static extern IntPtr mono_string_new_wrapper(string text);
        [DllImport(Mono)] private static extern int mono_jit_exec(IntPtr domain, IntPtr assembly, int argc, string[] argv);

        private static int Main(string[] args)
        {
            var game = Environment.GetEnvironmentVariable("CSII_INSTALLATIONPATH");
            var managed = Environment.GetEnvironmentVariable("CSII_MANAGEDPATH");
            if (args.Length == 0 || string.IsNullOrEmpty(game) || string.IsNullOrEmpty(managed))
            {
                Console.Error.WriteLine("Usage: MonoCheck <exe> [args]; CSII_INSTALLATIONPATH and CSII_MANAGEDPATH must be set");
                return 2;
            }

            var runtime = Path.Combine(game, "MonoBleedingEdge");
            NativeLibrary.SetDllImportResolver(typeof(Program).Assembly, (name, _, _) =>
                name == Mono ? NativeLibrary.Load(Path.Combine(runtime, "EmbedRuntime", Mono + ".dll")) : IntPtr.Zero);

            mono_set_dirs(managed, Path.Combine(runtime, "etc"));
            mono_set_assemblies_path(managed);
            mono_config_parse(null);
            var domain = mono_jit_init_version("MonoCheck", "v4.0.30319");
            AddUnityCalls();
            var exe = Path.GetFullPath(args[0]);
            var assembly = mono_domain_assembly_open(domain, exe);
            if (assembly == IntPtr.Zero)
            {
                Console.Error.WriteLine($"Mono could not open {exe}");
                return 1;
            }

            var argv = new[] { exe }.Concat(args.Skip(1)).ToArray();
            var exitCode = mono_jit_exec(domain, assembly, argv.Length, argv);

            // Mono kapatılmadan süreç sonlandırılır; çöp toplayıcı iş parçacıkları çıkışı bekletmesin.
            Environment.Exit(exitCode);
            return exitCode;
        }

        /// <summary>
        /// Unity motorunun yerel karşılıkları burada yoktur; oyunun günlük, ayar ve yerelleştirme sınıfları yalnızca bunları ister.
        /// Tüm yollar geçici klasörü gösterir; oyuncunun dosyalarına dokunulmaz.
        /// </summary>
        private static unsafe void AddUnityCalls()
        {
            foreach (var name in new[] { "persistentDataPath", "dataPath", "temporaryCachePath", "streamingAssetsPath", "consoleLogPath" })
                mono_add_internal_call("UnityEngine.Application::get_" + name, (delegate* unmanaged<IntPtr>)&GetPath);
            mono_add_internal_call("UnityEngine.Application::get_platform", (delegate* unmanaged<int>)&GetPlatform);
            // Unity'nin varlık fabrikası; nesne üretilmez. Karşılığı verilmezse Mono, kurulum bozukmuş gibi uyarı yazar.
            mono_add_internal_call("UnityEngine.ScriptableObject::CreateScriptableObjectInstanceFromType", (delegate* unmanaged<IntPtr, byte, IntPtr>)&CreateNothing);
        }

        [UnmanagedCallersOnly]
        private static IntPtr GetPath() => mono_string_new_wrapper(Path.Combine(Path.GetTempPath(), "TurkishSignBuilder.MonoCheck").Replace('\\', '/'));

        [UnmanagedCallersOnly]
        private static IntPtr CreateNothing(IntPtr type, byte applyDefaults) => IntPtr.Zero;

        /// <summary>RuntimePlatform.WindowsPlayer</summary>
        [UnmanagedCallersOnly]
        private static int GetPlatform() => 2;
    }
}
