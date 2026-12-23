using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // Static, pooled, cosmetic-only. No Update, collider, animation clock or gameplay state.
    public sealed class PrototypeGroundMarker : MonoBehaviour
    {
        private static Material material;
        private GameObject marker;
        public Color MarkerColor { get; private set; }
        public Vector2 WorldSize { get; private set; }
        public int ConfigureCount { get; private set; }

        public void SetVisible(bool visible) { if (marker != null) marker.GetComponent<SpriteRenderer>().enabled = visible; }
        public static void ForPlayer(GameObject actor)
        {
            Configure(actor, PlayerColor, new Vector2(.68f, .25f), -.48f, 9);
            if (QualityPresentationStyle.Baseline) return;
            // Keep a small position cue visible when a late-game crowd physically
            // occludes the player. The body still obeys building/actor depth sorting.
            var marker = actor.GetComponent<PrototypeGroundMarker>().marker;
            var group = marker.GetComponent<UnityEngine.Rendering.SortingGroup>();
            if (group == null) group = marker.AddComponent<UnityEngine.Rendering.SortingGroup>();
            group.sortAtRoot = true; group.sortingOrder = 30004;
        }
        public static void ForBoss(GameObject actor) => Configure(actor, BossColor, new Vector2(1.05f, .36f), -actor.GetComponent<SpriteRenderer>().bounds.size.y * .42f, 4);
        public static void ForPickup(GameObject actor, string name, int sortingOrder)
        {
            if (name == "Pickup_Currency")
            {
                Configure(actor, PickupColor(name), new Vector2(.28f, .15f), -.04f, sortingOrder - 1);
                return;
            }
            var large = name == "Pickup_Chest" || name == "Pickup_Collectible";
            Configure(actor, PickupColor(name), large ? new Vector2(.85f, .44f) : new Vector2(.72f, .38f), large ? -.14f : -.12f, sortingOrder - 1);
        }

        public static void Configure(GameObject actor, Color color, Vector2 size, float yOffset, int order)
        {
            var visual = actor.GetComponent<PrototypeGroundMarker>();
            if (visual == null) visual = actor.AddComponent<PrototypeGroundMarker>();
            visual.Set(color, size, yOffset, order);
        }

        private void Set(Color color, Vector2 size, float yOffset, int order)
        {
            if (marker == null)
            {
                marker = new GameObject("Cosmetic Ground Marker"); marker.transform.SetParent(transform, false);
                marker.AddComponent<SpriteRenderer>(); marker.AddComponent<PrototypeVisual>();
            }
            if (material == null)
            {
                var shader = Resources.Load<Shader>("ProductionArt/GroundMarker");
                if (shader == null) throw new System.InvalidOperationException("Ground marker shader missing.");
                material = new Material(shader) { name = "Shared Ground Marker", hideFlags = HideFlags.DontSave };
            }
            var scale = transform.lossyScale;
            marker.GetComponent<PrototypeVisual>().Initialize(color, new Vector2(size.x / Mathf.Max(.001f, Mathf.Abs(scale.x)), size.y / Mathf.Max(.001f, Mathf.Abs(scale.y))), order);
            marker.transform.localPosition = new Vector3(0f, yOffset / Mathf.Max(.001f, Mathf.Abs(scale.y)), 0f);
            marker.GetComponent<SpriteRenderer>().sharedMaterial = material;
            SetVisible(true);
            MarkerColor = color; WorldSize = size; ConfigureCount++;
        }

        public static Color PlayerColor => new Color(.95f, .78f, .38f, .72f);
        public static Color BossColor => new Color(.9f, .3f, .22f, .6f);
        public static Color PickupColor(string name) => name switch
        {
            "Pickup_Collectible" => new Color(.84f, .58f, .96f, .75f),
            "Pickup_Healing" => new Color(.38f, .95f, .68f, .7f),
            "Pickup_Magnet" => new Color(.4f, .75f, 1f, .7f),
            _ => new Color(1f, .8f, .36f, .7f)
        };
    }
}
