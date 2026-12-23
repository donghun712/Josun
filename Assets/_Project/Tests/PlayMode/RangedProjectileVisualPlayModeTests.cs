using System.Collections;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Joseon.Core.Tests
{
    public sealed class RangedProjectileVisualPlayModeTests
    {
        private GameObject owner;
        [UnityTearDown] public IEnumerator Cleanup() { Time.timeScale = 1; if (owner != null) Object.Destroy(owner); yield return null; }
        [UnityTest] public IEnumerator BowArrowKeepsNaturalSpriteAcrossMotionPauseAndReuse()
        {
            // Earlier integration fixtures may leave a live traversal map. This visual
            // fixture needs an empty world, not an arbitrary point inside a repeated wall.
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Frontend_Prototype");
            yield return null;
            Assert.That(Joseon.Gameplay.Stage.StageWorld.Current, Is.Null);
            Time.timeScale = 1;
            owner = new GameObject("Historical arrow integration");
            var renderer = owner.AddComponent<SpriteRenderer>();
            var arrow = owner.AddComponent<ArrowProjectile>();
            var origin = new Vector2(10000, 10000);
            arrow.Launch(origin, Vector2.up, 10, 1, 10, .1f, "weapon.bow", null);
            Assert.That(renderer.sprite, Is.SameAs(RangedProjectileArt.Arrow(false)));
            Assert.That(renderer.color, Is.EqualTo(Color.white));
            Assert.That(Vector2.Dot(owner.transform.right, Vector2.up), Is.EqualTo(1).Within(.001f));
            Time.timeScale = 0;
            yield return null; yield return null;
            Assert.That((Vector2)owner.transform.position, Is.EqualTo(origin));
            Time.timeScale = 1;
            // Wait for a resumed Update, not an absolute delay that can finish before
            // the first projectile Update on a slow test-runner frame.
            var resumeDeadline = Time.realtimeSinceStartup + 1f;
            while (owner.transform.position.y <= origin.y && Time.realtimeSinceStartup < resumeDeadline) yield return null;
            Assert.That(owner.transform.position.y, Is.GreaterThan(origin.y));
            arrow.Cancel(); renderer.color = new Color(1f, .35f, .03f);
            arrow.Launch(origin, Vector2.left, 10, 1, 10, .1f, "weapon.bow", null);
            Assert.That(renderer.color, Is.EqualTo(Color.white), "Fire-arrow tint must not leak into reused normal arrows.");
            Assert.That(Vector2.Dot(owner.transform.right, Vector2.left), Is.EqualTo(1).Within(.001f));
            Assert.That(arrow.IsActiveShot, Is.True);
            arrow.Cancel();
        }

        [UnityTest] public IEnumerator GunWindupShowsLineThenOnlyShotAndPausesCorrectly()
        {
            owner = new GameObject("Ranged visual integration"); owner.transform.position = new Vector3(10000, 10000);
            owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var gun = owner.AddComponent<MatchlockWeapon>(); gun.Initialize(10, 100, 9, .4f);
            yield return null; yield return null;
            var warning = owner.GetComponentInChildren<PrototypeAttackTelegraph>();
            Assert.That(warning.Style, Is.EqualTo(AttackTelegraphStyle.ThinAimLine)); Assert.That(warning.IsVisible, Is.True);
            Assert.That(warning.GetComponent<SpriteRenderer>().enabled, Is.False);
            Assert.That(warning.GetComponentInChildren<LineRenderer>().positionCount, Is.EqualTo(2));
            Time.timeScale = 0; yield return null; yield return null;
            Assert.That(warning.IsVisible, Is.True); Assert.That(gun.ShotVisual == null || !gun.ShotVisual.IsVisible, Is.True);
            Time.timeScale = 1; yield return new WaitForSeconds(.34f);
            Assert.That(warning.IsVisible, Is.False); Assert.That(gun.ShotVisual.IsVisible, Is.True);
            gun.enabled = false; Assert.That(gun.ShotVisual.IsVisible, Is.False);
            Assert.That(warning.IsVisible, Is.False);
        }
    }
}
