using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class ContentVisualAuditTests
    {
        [Test] public void EnemyDiagonalAttackKeepsApproachViewAndLeftMirror()
        {
            var go = new GameObject("Enemy diagonal transition"); go.AddComponent<SpriteRenderer>();
            try
            {
                var animation = go.AddComponent<EnemySpriteAnimation>();
                animation.Configure(EnemyBehaviourType.InfantryContact, false, ProductionArtCatalog.Enemy(EnemyBehaviourType.InfantryContact, false));
                animation.Face(Vector2.down); animation.Apply();
                animation.Prepare(new Vector2(1,-.99f), .3f); Assert.That(animation.CurrentView, Is.Zero);
                animation.Strike(new Vector2(1,-.99f)); Assert.That(animation.CurrentView, Is.Zero);
                animation.Cancel(); animation.Face(Vector2.left); animation.Face(new Vector2(-.99f,1)); animation.Apply();
                Assert.That(animation.CurrentView, Is.EqualTo(1)); Assert.That(animation.IsFacingLeft, Is.True);
                animation.Prepare(new Vector2(-.99f,1),.3f); Assert.That(animation.IsFacingLeft, Is.True);
                animation.Cancel(); animation.Face(Vector2.up); animation.Apply(); Assert.That(animation.CurrentView, Is.EqualTo(2));
                animation.Face(new Vector2(1,-1)); Assert.That(animation.CurrentView, Is.Zero);
                animation.Prepare(new Vector2(-1,1),.3f); Assert.That(animation.CurrentView, Is.EqualTo(2));
            }
            finally { Object.DestroyImmediate(go); }
        }
        [Test] public void ClearingIconsReleasesGeneratedCropsButKeepsAuthoredAssets()
        {
            var authored = PrototypeItemIcons.Get("weapon.sword");
            var generated = PrototypeItemIcons.Get("passive.naval.reload");
            PrototypeItemIcons.ClearCache();
            Assert.That(generated == null, Is.True);
            Assert.That(authored != null, Is.True);
            Assert.That(PrototypeItemIcons.Get("weapon.sword"), Is.SameAs(authored));
            Assert.That(PrototypeItemIcons.Get("passive.naval.reload") != null, Is.True);
        }

        [Test] public void WihwadoBlockerReadyPoseMatchesWalkingBodyAndGroundAtDifferentScales()
        {
            foreach (var height in new[] { .7f, 1f, 1.8f })
            {
                var clip = EnemyAnimationCatalog.Get(EnemyBehaviourType.InfantryContact, false, height,
                    "EnemyMotion/Enemy_WihwadoBlocker_v1");
                for (var view = 0; view < 3; view++)
                {
                    var walk = clip.WalkMeshes[view][0].bounds; var ready = clip.Meshes[view][0].bounds;
                    Assert.That(ready.size.y / walk.size.y, Is.InRange(.90f, 1.10f), "View " + view);
                    Assert.That(Mathf.Abs(ready.min.y - walk.min.y), Is.LessThan(height * .05f));
                    Assert.That(clip.BodyHeight, Is.EqualTo(height));
                }
            }
        }
    }
}
