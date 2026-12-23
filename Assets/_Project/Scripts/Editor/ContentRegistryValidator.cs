using Joseon.Core.Content;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class ContentRegistryValidator
    {
        [MenuItem("Joseon/Validate Content Registries")]
        public static void ValidateAll()
        {
            var guids = AssetDatabase.FindAssets("t:ContentRegistry");
            var validCount = 0;

            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(path);
                registry.Rebuild();
                validCount++;
            }

            Debug.Log($"Validated {validCount} content registries successfully.");
        }
    }
}

