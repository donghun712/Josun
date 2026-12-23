using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Joseon.Gameplay.Prototype;

namespace Joseon.Editor
{
    public sealed class DamageGlyphPrefabBuilder : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) => Bake();
        public static void Bake()
        {
            const string path = "Assets/_Project/Resources/Presentation/DamageGlyph.prefab";
            if (File.Exists(path)) return;
            var font = Resources.Load<Font>("Presentation/DamageDigits");
            if (font == null || font.dynamic) throw new BuildFailedException("Damage digits require a baked font.");
            var actor = new GameObject("Damage glyph");
            try
            {
                var mesh = actor.AddComponent<TextMesh>();
                mesh.font = font;
                mesh.text = "";
                // A static font uses its imported 48-pixel size. An override makes
                // Unity issue a warning every time a pooled number is updated.
                mesh.fontSize = 0;
                mesh.characterSize = FloatingDamageNumber.CharacterSize;
                mesh.anchor = TextAnchor.MiddleCenter;
                mesh.alignment = TextAlignment.Center;
                actor.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                PrefabUtility.SaveAsPrefabAsset(actor, path);
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
