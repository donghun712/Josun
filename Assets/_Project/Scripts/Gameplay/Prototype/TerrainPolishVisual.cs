using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class TerrainPolishVisual : MonoBehaviour
    {
        private static Material material;
        public const float GroundContrast = 0.52f;
        public const float EdgeWidth = 0.35f;
        [SerializeField] private Vector2 configuredWorldSize;
        [SerializeField] private bool featherEdges;
        [SerializeField] private float organicBlend;
        public float ConfiguredEdgeWidth => EdgeWidth + organicBlend * 1.15f;

        private void OnEnable()
        {
            // MaterialPropertyBlock is not copied by Instantiate. Restore from serialized
            // configuration for every reusable terrain chunk, without per-frame work.
            if (configuredWorldSize.x > 0f && configuredWorldSize.y > 0f && GetComponent<SpriteRenderer>().sprite != null) ApplySettings();
        }

        public void RestoreSettings() => ApplySettings();

        public static void Apply(SpriteRenderer renderer, Vector2 worldSize, bool feather, float organic = 0f)
        {
            var visual = renderer.GetComponent<TerrainPolishVisual>();
            if (visual == null) visual = renderer.gameObject.AddComponent<TerrainPolishVisual>();
            visual.configuredWorldSize = worldSize; visual.featherEdges = feather; visual.organicBlend = organic; visual.ApplySettings();
        }

        private void ApplySettings()
        {
            var renderer = GetComponent<SpriteRenderer>(); var worldSize = configuredWorldSize; var feather = featherEdges;
            if (material == null)
            {
                var shader = Resources.Load<Shader>("ProductionArt/TerrainPolish");
                if (shader == null) throw new System.InvalidOperationException("Terrain polish shader missing.");
                material = new Material(shader) { name = "Shared Terrain Polish", hideFlags = HideFlags.DontSave };
            }
            renderer.sharedMaterial = material;
            var sprite = renderer.sprite; var rect = sprite.textureRect; var texture = sprite.texture;
            var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
            block.SetVector("_TextureRect", new Vector4(rect.x / texture.width, rect.y / texture.height, rect.width / texture.width, rect.height / texture.height));
            block.SetVector("_LocalSize", new Vector4(renderer.size.x, renderer.size.y, 0f, 0f));
            block.SetVector("_WorldSize", new Vector4(worldSize.x, worldSize.y, 0f, 0f));
            // Do not feather ends spanning a complete terrain chunk: neighbouring roads/water meet there.
            block.SetVector("_Feather", new Vector4(feather && worldSize.x < 48f ? ConfiguredEdgeWidth / worldSize.x : 0f,
                feather && worldSize.y < 48f ? ConfiguredEdgeWidth / worldSize.y : 0f, 0f, 0f));
            block.SetFloat("_OrganicEdge", organicBlend);
            block.SetFloat("_RegionalVariation", QualityPresentationStyle.Baseline ? 0 : .035f);
            block.SetColor("_QuietColor", QuietColor(sprite.name));
            block.SetFloat("_Contrast", feather ? 0.68f : GroundContrast);
            renderer.SetPropertyBlock(block);
        }

        private static Color QuietColor(string sprite) => sprite switch
        {
            "Ground_Grass" => new Color(.29f, .29f, .18f),
            "Ground_Paving" => new Color(.4f, .41f, .36f),
            "Ground_Night" => new Color(.13f, .2f, .25f),
            "Ground_Sand" => new Color(.6f, .53f, .36f),
            "Ground_Ash" => new Color(.24f, .22f, .18f),
            "Ground_Snow" => new Color(.7f, .77f, .8f),
            "Water" => new Color(.08f, .26f, .33f),
            _ => new Color(.42f, .32f, .19f)
        };
    }
}
