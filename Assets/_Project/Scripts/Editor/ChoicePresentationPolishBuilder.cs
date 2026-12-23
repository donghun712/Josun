using System;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class ChoicePresentationPolishBuilder
    {
        public static void ApplyFromCommandLine()
        {
            foreach (var file in new[] { "Matchlock_Joseon_v4", "LongMatchlock_Joseon_v4" })
            {
                var path = HistoricalItemIconRevisionBuilder.ArtRoot + file + ".png";
                if (!File.Exists(path)) throw new InvalidOperationException("Reviewed icon missing: " + path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Default; importer.alphaIsTransparency = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput; importer.sRGBTexture = true;
                importer.mipmapEnabled = false; importer.isReadable = false; importer.filterMode = FilterMode.Point;
                importer.wrapMode = TextureWrapMode.Clamp; importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 512; importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            PrototypeItemIcons.ClearCache(); AssetDatabase.SaveAssets(); ExportSnapshot();
            Debug.Log("Choice card polish ready; gameplay assets and user profile untouched by this apply method.");
        }
        public static void ExportSnapshot()
        {
            var weapons = AssetDatabase.FindAssets("t:WeaponData", new[] { "Assets/_Project/Data" })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g))).Select(w => w.ToUpgradeDefinition()).ToArray();
            var passives = AssetDatabase.FindAssets("t:PassiveData", new[] { "Assets/_Project/Data" })
                .Select(g => AssetDatabase.LoadAssetAtPath<PassiveData>(AssetDatabase.GUIDToAssetPath(g))).Select(p => p.ToUpgradeDefinition()).ToArray();
            var recipes = AssetDatabase.FindAssets("t:WeaponEvolutionData", new[] { "Assets/_Project/Data" })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(AssetDatabase.GUIDToAssetPath(g))).Where(e => e.IsConfigured).Select(e => e.ToEvolutionDefinition()).ToArray();
            var catalog = weapons.Concat(passives).ToArray();
            var rows = catalog.Select(d => {
                var allWeapons = AssetDatabase.FindAssets("t:WeaponData", new[] { "Assets/_Project/Data" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
                var card = UpgradeCardPresentation.Create(new Joseon.Gameplay.Progression.UpgradeChoice(d, 0), catalog, recipes,
                    weaponData: id => allWeapons.FirstOrDefault(w => w.Id == id));
                return new Row { id = d.Id.Value, name = d.Title, description = card.Description, numericOnly = card.NumericOnly,
                    hints = string.IsNullOrEmpty(card.RecommendedPassives) ? Array.Empty<string>() : new[] { card.RecommendedPassives } };
            }).ToArray();
            var clip = Resources.Load<AudioClip>(PrototypeAmbientAudio.CombatMusicResource);
            Directory.CreateDirectory("Reports");
            File.WriteAllText("Reports/Choice_Presentation_Snapshot_20261019.json", JsonUtility.ToJson(new Snapshot {
                rows = rows, combatTrack = clip == null ? "MISSING" : clip.name, combatTrackSeconds = clip == null ? 0 : clip.length,
                musicCoverage = "All combat stages currently share one user-provided BGM. Frontend uses a synthesized fallback. No new music was generated or substituted."
            }, true));
        }
        public static void BuildFromCommandLine() { ExportSnapshot(); PrototypeWindowsBuild.BuildFromCommandLine(); }
        [Serializable] private sealed class Snapshot { public string date = "2026-10-19"; public Row[] rows; public string combatTrack, musicCoverage; public float combatTrackSeconds; }
        [Serializable] private sealed class Row { public string id, name, description; public bool numericOnly; public string[] hints; }
    }
}
