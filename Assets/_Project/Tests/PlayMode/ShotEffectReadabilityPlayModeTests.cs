using System.Collections;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Joseon.Core.Tests
{
    public sealed class ShotEffectReadabilityPlayModeTests
    {
        private GameObject owner;
        [UnityTearDown] public IEnumerator Cleanup() { Time.timeScale = 1f; if (owner != null) Object.Destroy(owner); yield return null; }
        [UnityTest] public IEnumerator SecondaryShotPausesAndWeaponRemovalHidesItsReusableVisual()
        {
            owner = new GameObject("Matchlock secondary visual test"); owner.transform.position = new Vector3(10000, 10000, 0);
            owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var weapon = owner.AddComponent<MatchlockWeapon>(); weapon.Initialize(10f, 100f, 9f, .4f); weapon.enabled = false;
            // No PlayerAttackVisual or body-animation subscription is required for the shot to appear.
            weapon.FireImmediate(); var shot = weapon.ShotVisual; Time.timeScale = 0f;
            yield return null; yield return null; Assert.That(shot.IsVisible, Is.True); var point = shot.BulletPosition;
            yield return null; Assert.That(shot.BulletPosition, Is.EqualTo(point));
            Time.timeScale = 1f; yield return new WaitForSeconds(.3f); Assert.That(shot.IsVisible, Is.False);
            weapon.enabled = true; weapon.FireImmediate(); weapon.enabled = false; Assert.That(shot.IsVisible, Is.False);
            weapon.enabled = true; weapon.FireImmediate(); Object.Destroy(weapon); yield return null;
            Assert.That(shot.IsVisible, Is.False);
        }
    }
}
