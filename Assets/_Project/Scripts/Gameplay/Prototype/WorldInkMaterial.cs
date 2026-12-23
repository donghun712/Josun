using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public static class WorldInkMaterial
    {
        private static Material scenery, equipment;
        public static void Apply(SpriteRenderer renderer, bool actorEquipment = false)
        {
            if (renderer == null || QualityPresentationStyle.Baseline) return;
            var profile = QualityPresentationStyle.Current;
            if (actorEquipment && equipment == null)
            {
                equipment = Create("Shared actor equipment ink"); equipment.SetVector("_ArtStyle", QualityPresentationStyle.ActorParameters);
            }
            if (!actorEquipment && scenery == null)
            {
                scenery = Create("Shared world scenery ink");
                scenery.SetVector("_ArtStyle", new Vector4(profile.scenerySaturation,profile.sceneryContrast,profile.sceneryBrightness,0));
            }
            renderer.sharedMaterial = actorEquipment ? equipment : scenery;
        }
        private static Material Create(string name) => new Material(Resources.Load<Shader>("ProductionArt/WorldInk")) { name = name, hideFlags = HideFlags.DontSave };
    }
}
