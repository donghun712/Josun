using System.Collections.Generic;
using Joseon.Gameplay.Data;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public static class ProductionArtCatalog
    {
        public const string ResourceRoot = "ProductionArt/";
        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        private static readonly HashSet<string> loaded = new HashSet<string>();
        public static Sprite Get(string atlas, string name)
        {
            if (loaded.Add(atlas))
                foreach (var sprite in Resources.LoadAll<Sprite>(ResourceRoot + atlas)) sprites[atlas + "/" + sprite.name] = sprite;
            return sprites.TryGetValue(atlas + "/" + name, out var result) ? result : null;
        }
        public static Sprite Environment(string name) => Get("Environment_Architecture_v1", name);
        public static Sprite Detail(string name) => Get("Environment_Details_v1", name);
        public static Sprite CampaignStructure(string name) => Get("Campaign_Structures_v2", name);
        public static Sprite Pickup(string name) => Get("Pickups_v1", name);
        public static Sprite Material(string name) => Get("Terrain_Materials_v1", name);
        public static Sprite Ground(TemporaryEnvironmentTheme theme) => theme == TemporaryEnvironmentTheme.NavalSea ? Material("Water") : Material(new[]
            { "Ground_Grass", "Ground_Paving", "Ground_Night", "Ground_Sand", "Ground_Ash", "Ground_Snow" }[(int)theme]);
        public static Sprite Enemy(EnemyBehaviourType behaviour, bool boss) => Get("Enemies_v1", boss ? "Enemy_Commander" : behaviour switch
        {
            EnemyBehaviourType.SpearThrust => "Enemy_Spearman",
            EnemyBehaviourType.ArcherProjectile => "Enemy_Archer",
            EnemyBehaviourType.Charger => "Enemy_Charger",
            EnemyBehaviourType.BurstArcher => "Enemy_BurstArcher",
            EnemyBehaviourType.BossCommander => "Enemy_Commander",
            _ => "Enemy_Infantry"
        });
    }
}
