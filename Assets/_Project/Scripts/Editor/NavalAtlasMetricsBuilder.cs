using System.IO;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Joseon.Editor
{
    // Recompute from imported pixels so same-size art replacements are included in builds.
    public sealed class NavalAtlasMetricsBuilder : IPreprocessBuildWithReport
    {
        private const string Path = "Assets/_Project/Resources/NavalArt/CellMetrics.json";
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) => Bake();

        [MenuItem("Tools/Joseon/Bake naval atlas metrics")]
        public static void Bake()
        {
            var file = new NavalArtCatalog.MetricsFile { atlases = new[] {
                NavalArtCatalog.BakeAtlas("Ships_v1", 4, 2, true),
                NavalArtCatalog.BakeAtlas("EnemyShips_v3", 4, 2, true),
                NavalArtCatalog.BakeAtlas("SeaTerrain_v2", 2, 2, false),
                NavalArtCatalog.BakeAtlas("Icons_v2", 4, 3, false)
            }};
            var content = JsonUtility.ToJson(file, true);
            if (File.Exists(Path) && File.ReadAllText(Path) == content) return;
            File.WriteAllText(Path, content);
            AssetDatabase.ImportAsset(Path, ImportAssetOptions.ForceSynchronousImport);
        }
    }
}
