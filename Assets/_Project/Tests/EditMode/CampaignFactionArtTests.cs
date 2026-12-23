using System.Collections.Generic;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class CampaignFactionArtTests
    {
        public static IEnumerable<string> Atlases => CampaignEnemyArtCatalog.Factions.SelectMany(f => CampaignEnemyArtCatalog.Roles.Select(r => "EnemyMotion/Enemy_" + f + "_" + r + "_v1"));
        [TestCaseSource(nameof(Atlases))]
        public void EachFactionRoleHasEighteenCompleteNamedFramesMetricsAndSafeRuntimeMeshes(string resource)
        {
            var sprites = Resources.LoadAll<Sprite>(resource);
            Assert.That(sprites.Length, Is.EqualTo(18), resource);
            var texture = sprites[0].texture;
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point)); Assert.That(importer.alphaIsTransparency, Is.True);
            var clip = EnemyAnimationCatalog.Get(EnemyBehaviourType.InfantryContact, false, 1f, resource);
            foreach (var view in Enumerable.Range(0, 3)) foreach (var frame in Enumerable.Range(0, 6))
            {
                Assert.That(clip.Frames[view][frame], Is.Not.Null); Assert.That(clip.Meshes[view][frame].vertexCount, Is.GreaterThan(100));
                Assert.That(clip.Meshes[view][frame].bounds.size.y, Is.InRange(.7f, 1.6f), resource);
                Assert.That(PlayerAnimationCatalog.BodyPixels(sprites[view * 6 + frame]), Is.GreaterThan(100));
            }
            foreach (var view in Enumerable.Range(0, 3))
                Assert.That(clip.Meshes[view][0].bounds.size.y, Is.InRange(.95f, 1.06f), "Neutral pose must preserve the same body scale for all factions and directions: " + resource);
        }

        [TestCase(1, "Goryeo")] [TestCase(2, "Joseon")] [TestCase(3, "Joseon")]
        [TestCase(4, "Japanese")] [TestCase(5, "Japanese")] [TestCase(6, "Qing")]
        public void AllFiveOrdinaryRolesUseTheirPeriodFactionWithoutChangingGameplayDefinitions(int chapter, string faction)
        {
            var types = new[] { EnemyBehaviourType.InfantryContact, EnemyBehaviourType.SpearThrust, EnemyBehaviourType.ArcherProjectile, EnemyBehaviourType.Charger, EnemyBehaviourType.BurstArcher };
            var files = new[] { "Infantry", "Spearman", "Archer", "Charger", "BurstArcher" };
            for (var i = 0; i < types.Length; i++)
            {
                var data = AssetDatabase.LoadAssetAtPath<EnemyData>($"Assets/_Project/Data/Prototype/Enemy_Campaign{chapter:00}_{files[i]}.asset");
                Assert.That(data.Behaviour, Is.EqualTo(types[i])); Assert.That(data.AnimationResource, Is.EqualTo(CampaignEnemyArtCatalog.Path(chapter, types[i])));
                Assert.That(data.AnimationResource, Does.Contain(faction)); Assert.That(data.SpriteTint, Is.EqualTo(Color.white));
                Assert.That(data.AttackRange, Is.GreaterThan(0)); Assert.That(data.MaxHealth, Is.GreaterThan(0));
            }
        }

        [TestCase(1),TestCase(2),TestCase(3),TestCase(5),TestCase(6)]
        public void FinaleUsesOwnThreeViewsAndBothSixPoseClips(int chapter)
        {
            var data = AssetDatabase.LoadAssetAtPath<EnemyData>($"Assets/_Project/Data/Prototype/Enemy_Campaign{chapter:00}_05_Boss.asset");
            var path = CampaignEnemyArtCatalog.FinalePath(chapter);
            Assert.That(data.AnimationResource,Is.EqualTo(path));
            Assert.That(path,Does.Not.Contain("Archer"));
            var clip = EnemyAnimationCatalog.Get(data.Behaviour,true,1.5f,path);
            Assert.IsTrue(clip.HasWalk);
            for (int v=0;v<3;v++)
            {
                Assert.AreNotSame(clip.Frames[v][0].texture,clip.WalkFrames[v][0].texture);
                for (int f=0;f<6;f++)
                {
                    foreach (var mesh in new[] {clip.Meshes[v][f],clip.WalkMeshes[v][f]})
                    {
                        Assert.That(mesh.vertexCount,Is.GreaterThan(100));
                        Assert.That(mesh.bounds.size.y,Is.InRange(1.1f,1.72f));
                        Assert.That(mesh.bounds.min.y,Is.InRange(-.78f,-.56f));
                    }
                }
                CollectionAssert.AreNotEqual(clip.Meshes[v][2].vertices,clip.Meshes[v][0].vertices);
            }
        }

        [Test] public void TutorialAndNavalSpecialArtRemainSeparate()
        {
            foreach (var resource in new[] { "EnemyMotion/Enemy_WihwadoPursuer_v1", "EnemyMotion/Enemy_WihwadoBlocker_v1" })
                Assert.That(Resources.LoadAll<Sprite>(resource).Length, Is.EqualTo(18));
            var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>("Assets/_Project/Data/Prototype/Stage_Chapter04_05.asset");
            Assert.That(stage.IsNavalStage, Is.True);
            Assert.That(stage.EnemyPool.All(e => e.RawId.StartsWith("enemy.naval.")), Is.True);
        }
    }
}
