using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Joseon.Editor
{
    // Batch entry point for the three engaged-combat samples. Windowed player
    // performance is measured separately by the standalone player.
    public static class CampaignQaComparison
    {
        private const string Started = "Joseon.CampaignQa.ComparisonStart";
        private static string Output => Path.Combine(Directory.GetCurrentDirectory(),"Reports","CampaignQA_20261122","engaged");

        public static void Run()
        {
            var args=Environment.GetCommandLineArgs();
            foreach (var flag in new[] { "--campaign-qa", "--stage-sweep", "--engage-enemies" })
                if (Array.IndexOf(args,flag)<0) throw new ArgumentException("Missing QA flag "+flag);
            if (Directory.Exists(Output)) throw new IOException("A comparison already exists at "+Output);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Frontend_Prototype.unity");
            SessionState.SetString(Started,DateTime.UtcNow.Ticks.ToString());
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Install()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"--engage-enemies")>=0)
                EditorApplication.update+=Check;
        }

        private static void Check()
        {
            if (!long.TryParse(SessionState.GetString(Started,""),out var ticks)) return;
            var ok=File.Exists(Path.Combine(Output,"complete.json"));
            var failed=File.Exists(Path.Combine(Output,"failed.json")) || File.Exists(Path.Combine(Output,"refused.json"));
            if (!ok && !failed && DateTime.UtcNow.Subtract(new DateTime(ticks,DateTimeKind.Utc)).TotalMinutes<20) return;
            SessionState.EraseString(Started);
            if (!ok) Debug.LogError("Campaign engagement comparison failed or timed out.");
            EditorApplication.Exit(ok && File.ReadAllText(Path.Combine(Output,"complete.json")).Contains("\"pass\"")?0:2);
        }
    }
}
