using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeWindowsBuild
    {
        private const string OutputPath = "Build/Windows/JoseonPrototype.exe";

        [MenuItem("Joseon/Build Windows Development Prototype")]
        public static void Build()
        {
            BuildPlayer(OutputPath, true);
        }

        [MenuItem("Joseon/Build Windows Release")]
        public static void BuildRelease()
        {
            var args = System.Environment.GetCommandLineArgs();
            if (args.Contains("-stove-release"))
            {
                BuildStove();
                return;
            }
            if (args.Contains("-local-playtest"))
            {
                BuildPlayer("Build/LocalTest/Joseon.exe", false, false, false);
                return;
            }
            var candidate = args.Contains("-qa-candidate");
            var shipping = args.Contains("-shipping") || (!candidate && !args.Contains("-diagnostics"));
            var folder = candidate ? "Build/Candidate" : "Build/Release";
            if (candidate && !shipping && args.Contains("-capture-store")) folder="Build/ReviewPlayer";
            BuildPlayer(folder + "/Joseon.exe", false, !shipping);
        }

        [MenuItem("Joseon/Build STOVE Windows x64")]
        public static void BuildStove()
        {
            const string reports = "Reports/STOVE";
            Directory.CreateDirectory(reports);
            foreach (var language in new[] {"ko","en"})
            {
                var table = AssetDatabase.LoadAssetAtPath<UnityEngine.Localization.Tables.StringTable>(
                    "Assets/_Project/Localization/Prototype UI_" + language + ".asset");
                if (table == null || table.Count == 0) throw new BuildFailedException("Missing UI table " + language);
                File.WriteAllLines($"{reports}/UI-{language}.txt", table.Values.Where(e=>!string.IsNullOrEmpty(e.Key)).OrderBy(e=>e.Key)
                    .Select(e=>e.Key + "\t" + (e.Value ?? "").Replace("\r","").Replace("\n","\\n")));
            }
            BuildPlayer("Build/STOVE/Raw-Joseon/Joseon.exe",false,stove:true);
        }

        private static void BuildPlayer(string output, bool development, bool diagnostics=false, bool exportPaths=true, bool stove=false)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = development ? BuildOptions.Development : BuildOptions.None,
                extraScriptingDefines = stove ? new[] { "JOSEON_STOVE" } :
                    diagnostics ? new[] { "JOSEON_RELEASE_DIAGNOSTICS" } : System.Array.Empty<string>()
            };
            if (stove && !options.scenes.SequenceEqual(new[] {"Assets/_Project/Scenes/Frontend_Prototype.unity",
                "Assets/_Project/Scenes/Sandbox_Combat.unity"}))
                throw new BuildFailedException("Unexpected STOVE scene list or entry scene");

            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Windows prototype build failed: " + report.summary.result);
            if (exportPaths && !development && !diagnostics)
            {
                var folder = stove ? "Reports/STOVE" : "Reports/R11";
                Directory.CreateDirectory(folder);
                File.WriteAllLines(folder + "/PackedPaths.txt",report.packedAssets
                    .SelectMany(pack=>pack.contents).Select(item=>item.sourceAssetPath)
                    .Where(p=>!string.IsNullOrEmpty(p)).Distinct().OrderBy(p=>p));
                if (stove)
                    File.WriteAllLines(folder + "/Build.txt", new[] {
                        "STOVE", report.summary.platform.ToString(), report.summary.options.ToString(),
                        PlayerSettings.companyName, PlayerSettings.productName, PlayerSettings.bundleVersion,
                        Application.unityVersion, report.summary.guid.ToString()
                    });
            }

            Debug.Log("Windows player created: " + Path.GetFullPath(output) + " options=" + report.summary.options);
        }

        public static void BuildFromCommandLine() => Build();
    }
}
