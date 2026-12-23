using System;
using System.Collections.Generic;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using UnityEngine;

namespace Joseon.Gameplay.Enemies
{
    public static class EnemyAnimationCatalog
    {
        public const string Root = "EnemyMotion/";
        public static readonly string[] Names = { "Infantry", "Spearman", "Archer", "Commander", "Charger", "BurstArcher" };
        public sealed class Clip
        {
            public readonly Sprite[][] Frames = new Sprite[3][];
            public readonly Mesh[][] Meshes = new Mesh[3][];
            public readonly Sprite[][] WalkFrames = new Sprite[3][];
            public readonly Mesh[][] WalkMeshes = new Mesh[3][];
            public float BodyHeight;
            public bool HasWalk => WalkFrames[0] != null && WalkFrames[0].Length == 6;
            internal Mesh MeshFor(bool walking, int view, int frame)
            {
                var meshes = walking ? WalkMeshes : Meshes;
                var mesh = meshes[view][frame];
                if (mesh != null) return mesh;
                var pose = (walking ? WalkFrames : Frames)[view][frame];
                return meshes[view][frame] = PlayerAnimationCatalog.CreateSilhouetteMesh(pose, pose);
            }
            internal void CompleteGeometry()
            {
                for (var view = 0; view < 3; view++)
                    for (var frame = 0; frame < 6; frame++)
                    {
                        MeshFor(false, view, frame);
                        if (HasWalk) MeshFor(true, view, frame);
                    }
            }
        }
        private static readonly Dictionary<string, Clip> cache = new Dictionary<string, Clip>();
        public static string Path(EnemyBehaviourType type, bool boss = false) => Root + "Enemy_" + Names[boss ? 3 : (int)type] + "_Attack_v6";
        public static Sprite[] Sources(EnemyBehaviourType type, bool boss = false) => Resources.LoadAll<Sprite>(Path(type, boss));
        public static string WalkPath(string attackPath) => attackPath.EndsWith("_Attack_v6", StringComparison.Ordinal)
            ? attackPath.Substring(0, attackPath.Length - "_Attack_v6".Length) + "_Walk_v1"
            : attackPath.EndsWith("_v1", StringComparison.Ordinal) ? attackPath.Substring(0, attackPath.Length - 3) + "_Walk_v1" : null;
        internal static System.Collections.IEnumerator WarmInitialUnits(MonoBehaviour owner, PrototypeStageData stage, WaveSegmentData wave)
        {
            var paths = new HashSet<string>();
            var firstTypes = new List<EnemyData>();
            void Include(EnemyData enemy)
            {
                if (enemy == null) return;
                var path = string.IsNullOrEmpty(enemy.AnimationResource) ? Path(enemy.Behaviour) : enemy.AnimationResource;
                if (paths.Add(path)) firstTypes.Add(enemy);
                var walk = WalkPath(path);
                if (walk != null) paths.Add(walk);
            }
            if (stage.HistoricalScenario != null) Include(stage.HistoricalScenario.Pursuer);
            else if (wave.EnemyWeights != null && wave.EnemyWeights.Length > 0)
            {
                foreach (var weight in wave.EnemyWeights) if (weight.Weight > 0) Include(weight.Enemy);
            }
            else
                for (var i = 0; i < Mathf.Min(stage.Wave.InitialEnemyCount, stage.EnemyPool.Length); i++) Include(stage.EnemyPool[i]);

            var atlas = Resources.LoadAsync<Texture2D>(Prototype.ProductionArtCatalog.ResourceRoot + "Enemies_v1");
            var jobs = new List<Coroutine>(paths.Count);
            foreach (var path in paths) jobs.Add(owner.StartCoroutine(PlayerAnimationCatalog.WarmEnemySheet(path)));
            foreach (var job in jobs) if (job != null) yield return job;
            if (!atlas.isDone) yield return atlas;
            // Build the first silhouette for each actual opening type before
            // its actor is enabled. Other views and motion frames remain lazy.
            foreach (var enemy in firstTypes)
            {
                var fallback = Prototype.ProductionArtCatalog.Enemy(enemy.Behaviour, false);
                if (fallback == null) continue;
                yield return null;
                var clip = Get(enemy.Behaviour, false, fallback.bounds.size.y, enemy.AnimationResource, true);
                clip.MeshFor(false, 0, 0);
                if (clip.HasWalk) clip.MeshFor(true, 0, 0);
            }
        }
        public static Clip Get(EnemyBehaviourType type, bool boss, float localHeight, string resource = null, bool visiblePosesOnly = false)
        {
            var path = string.IsNullOrEmpty(resource) ? Path(type, boss) : resource;
            var key = path + ":" + localHeight.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            if (cache.TryGetValue(key, out var result))
            {
                if (!visiblePosesOnly) result.CompleteGeometry();
                return result;
            }
            var calibrate = path == Root + "Enemy_Spearman_Attack_v6" || path == Root + "Enemy_Charger_Attack_v6" ||
                            path == Root + "Enemy_WihwadoBlocker_v1";
            var sources = Resources.LoadAll<Sprite>(path);
            if (sources.Length != 18) throw new InvalidOperationException("Incomplete enemy attack atlas: " + path);
            result = new Clip { BodyHeight = localHeight };
            for (var view = 0; view < 3; view++)
            {
                result.Frames[view] = new Sprite[6]; result.Meshes[view] = new Mesh[6];
                var prefix = new[] { "attackfront_", "attackside_", "attackback_" }[view];
                for (var frame = 0; frame < 6; frame++)
                {
                    var source = sources.Single(s => s.name == prefix + frame);
                    var sprite = Sprite.Create(source.texture, source.rect, source.pivot / source.rect.size,
                        PlayerAnimationCatalog.BodyPixels(source) / localHeight, 0, SpriteMeshType.FullRect);
                    sprite.name = source.name; sprite.hideFlags = HideFlags.DontSave;
                    result.Frames[view][frame] = sprite;
                    if (calibrate || !visiblePosesOnly) result.MeshFor(false, view, frame);
                }
            }
            var walkPath = WalkPath(path);
            var walking = walkPath == null ? Array.Empty<Sprite>() : Resources.LoadAll<Sprite>(walkPath);
            if (walking.Length == 18)
            {
                for (var view = 0; view < 3; view++)
                {
                    result.WalkFrames[view] = new Sprite[6]; result.WalkMeshes[view] = new Mesh[6];
                    for (var frame = 0; frame < 6; frame++)
                    {
                        var name = new[] { "walkfront_", "walkside_", "walkback_" }[view] + frame;
                        var source = walking.Single(s => s.name == name);
                        var sprite = Sprite.Create(source.texture, source.rect, source.pivot / source.rect.size,
                            PlayerAnimationCatalog.BodyPixels(source) / localHeight, 0, SpriteMeshType.FullRect);
                        sprite.name = name; sprite.hideFlags = HideFlags.DontSave;
                        result.WalkFrames[view][frame] = sprite;
                        if (calibrate || !visiblePosesOnly) result.MeshFor(true, view, frame);
                    }
                    // These older attack sheets used a shorter body ruler than their walk
                    // sheets. Calibrate a whole sequence once, never resize individual poses.
                    if (calibrate)
                        MatchAttackBody(result, view, localHeight);
                }
            }
            cache[key] = result; return result;
        }

        private static void MatchAttackBody(Clip clip, int view, float height)
        {
            var walking = CoreVerticalBounds(clip.WalkMeshes[view][0], height * .24f);
            var attacking = CoreVerticalBounds(clip.Meshes[view][0], height * .24f);
            var ratio = (walking.y - walking.x) / Mathf.Max(.001f, attacking.y - attacking.x);
            if (Mathf.Abs(ratio - 1) < .08f) return;
            for (var frame = 0; frame < 6; frame++)
            {
                var mesh = clip.Meshes[view][frame]; var vertices = mesh.vertices;
                for (var i = 0; i < vertices.Length; i++)
                {
                    vertices[i].x *= ratio;
                    vertices[i].y = (vertices[i].y - attacking.x) * ratio + walking.x;
                }
                mesh.vertices = vertices; mesh.RecalculateBounds();
            }
        }

        private static Vector2 CoreVerticalBounds(Mesh mesh, float halfWidth)
        {
            var low = float.PositiveInfinity; var high = float.NegativeInfinity;
            var vertices = mesh.vertices;
            // Each silhouette row is a quad. Intersect the torso/legs strip, excluding
            // long spear tips and outstretched swords from the body-height measurement.
            for (var i = 0; i < vertices.Length; i += 4)
            {
                if (vertices[i].x > halfWidth || vertices[i + 2].x < -halfWidth) continue;
                low = Mathf.Min(low, vertices[i].y); high = Mathf.Max(high, vertices[i + 1].y);
            }
            return new Vector2(low, high);
        }

        public static void ClearCache()
        {
            foreach (var clip in cache.Values) for (var view = 0; view < 3; view++) for (var frame = 0; frame < 6; frame++)
            {
                Release(clip.Frames[view][frame]); Release(clip.Meshes[view][frame]);
                if (clip.HasWalk) { Release(clip.WalkFrames[view][frame]); Release(clip.WalkMeshes[view][frame]); }
            }
            cache.Clear();
        }
        private static void Release(UnityEngine.Object value)
        { if (value != null) { if (value is Mesh mesh) MotionContactAlignment.Forget(mesh); if (Application.isPlaying) UnityEngine.Object.Destroy(value); else UnityEngine.Object.DestroyImmediate(value); } }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => ClearCache();
    }
}
