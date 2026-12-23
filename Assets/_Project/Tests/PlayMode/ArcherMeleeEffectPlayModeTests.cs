using System.Collections;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Joseon.Core.Tests
{
    public sealed class ArcherMeleeEffectPlayModeTests
    {
        private GameObject owner;
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (owner != null) Object.Destroy(owner); Time.timeScale = 1f;
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Frontend_Prototype");
        }
        [UnityTest] public IEnumerator RealArcherKeepsBowAnimationAndRendersBothSecondaryMeleeWeaponsThroughPauseAndMovement()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Sandbox_Combat");
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            controller.SetPaused(true); controller.enabled = false;
            var stage = (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controller);
            owner = new GameObject("Archer secondary melee integration");
            owner.transform.position = new Vector3(10000, 10000, 0);
            owner.AddComponent<SpriteRenderer>().sprite = Resources.Load<Sprite>(TemporaryCharacterCatalog.Get(2).SpriteResourcePath);
            var facing = owner.AddComponent<PlayerFacing>(); facing.SetFromMovement(Vector2.right);
            var animation = owner.AddComponent<PlayerSpriteFacingVisual>(); animation.InitializeForCharacter(TemporaryCharacterCatalog.Get(2));
            var body = owner.AddComponent<PlayerAttackVisual>();
            var arsenal = owner.AddComponent<PlayerArsenal>();
            var weapons = stage.WeaponPool.Append(stage.StartingWeapon).Where(w => w != null).GroupBy(w => w.Id).Select(g => g.First()).ToArray();
            arsenal.Initialize(weapons.Single(w => w.Id.Value == "weapon.bow"), weapons, stage.EvolutionPool);
            Assert.That(arsenal.AcquireOrUpgrade(weapons.Single(w => w.Id.Value == "weapon.sword").Id, true), Is.True);
            Assert.That(arsenal.AcquireOrUpgrade(weapons.Single(w => w.Id.Value == "weapon.spear").Id, true), Is.True);
            owner.transform.localScale = Vector3.one * .35f;
            var sword = owner.GetComponent<MeleeArcWeapon>(); var spear = owner.GetComponent<LinearMeleeWeapon>();
            sword.enabled = spear.enabled = owner.GetComponent<BowProjectileWeapon>().enabled = false;
            sword.Attack(); spear.Attack();
            Assert.That(sword.EffectVisual.IsVisible && spear.EffectVisual.IsVisible, Is.True);
            Assert.That(body.FeedbackCount, Is.Zero); Assert.That(animation.IsSpriteAttacking, Is.False);
            var origin = sword.EffectVisual.Origin;
            yield return null; yield return null;
            Assert.That(sword.EffectVisual.IsVisible && spear.EffectVisual.IsVisible, Is.True, "Pause freezes independent effects.");
            owner.transform.position += Vector3.up * .5f;
            yield return null;
            Assert.That(Vector2.Distance(sword.EffectVisual.transform.position, origin), Is.LessThan(.002f));
            Assert.That(animation.PrimaryAttackStyle, Is.EqualTo(WeaponBehaviourType.BowProjectile));
            sword.enabled = true; sword.enabled = false;
            Assert.That(sword.EffectVisual.IsVisible, Is.False, "Unity disable callback cleans the secondary stroke.");
            Assert.That(spear.EffectVisual.IsVisible, Is.True);
            sword.Attack();
            Time.timeScale = 1f; yield return new WaitForSeconds(.3f);
            Assert.That(sword.EffectVisual.IsVisible || spear.EffectVisual.IsVisible, Is.False);
            Object.Destroy(sword); Object.Destroy(spear); yield return null; yield return null;
            Assert.That(owner.GetComponentsInChildren<MeleeWeaponEffectVisual>().Length, Is.Zero);
        }
    }
}
