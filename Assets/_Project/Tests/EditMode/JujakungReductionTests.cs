using System.Collections.Generic;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Pickups;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class JujakungReductionTests
    {
        private readonly List<GameObject> actors = new List<GameObject>();
        private GameObject Actor() { var actor = new GameObject("Balance test"); actors.Add(actor); return actor; }
        private static T Data<T>(string name) where T : Object => AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/Data/Prototype/" + name + ".asset");
        [TearDown] public void Cleanup() { foreach (var actor in actors) if (actor != null) Object.DestroyImmediate(actor); actors.Clear(); }

        [Test] public void FiveArrowBowFusesIntoThreeArrowVolleyWithHalfDurationAndKeepsBonuses()
        {
            var source = Data<WeaponData>("Weapon_Bow"); var fusion = Data<WeaponEvolutionData>("Evolution_Jujakung");
            var actor = Actor(); actor.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right); var arsenal = actor.AddComponent<PlayerArsenal>();
            arsenal.Initialize(source, new[] { fusion.ConsumedWeapon }, new[] { fusion });
            for (var i = 0; i < 4; i++) Assert.That(arsenal.AcquireOrUpgrade(source.Id, false), Is.True);
            Assert.That(actor.GetComponent<BowProjectileWeapon>().ProjectileCount, Is.EqualTo(5));
            arsenal.AcquireOrUpgrade(fusion.ConsumedWeapon.Id, true); arsenal.MultiplyAllDuration(1.5f); arsenal.MultiplyAllDamage(1.4f);
            Assert.That(arsenal.Evolve(source.Id, fusion.EvolvedWeapon.Id, fusion.ConsumedWeapon.Id), Is.True);
            var bow = actor.GetComponent<BowProjectileWeapon>(); Assert.That(bow.ProjectileCount, Is.EqualTo(3));
            Assert.That(bow.FireTrailDuration, Is.EqualTo(2.25f).Within(.001f)); Assert.That(bow.Damage, Is.EqualTo(34f * 1.4f).Within(.001f));
            Assert.That(fusion.EvolvedWeapon.EffectDuration, Is.EqualTo(1.5f)); Assert.That(arsenal.HasWeapon(fusion.ConsumedWeapon.Id), Is.False);
            var first = bow.Fire(); var arrows = first.transform.parent.GetComponentsInChildren<ArrowProjectile>(); Assert.That(arrows.Length, Is.EqualTo(3));
            var angles = arrows.Select(a => Mathf.Atan2(a.transform.right.y, a.transform.right.x) * Mathf.Rad2Deg).OrderBy(a => a).ToArray();
            Assert.That(angles[0], Is.EqualTo(-10f).Within(.001f)); Assert.That(angles[1], Is.EqualTo(0f).Within(.001f)); Assert.That(angles[2], Is.EqualTo(10f).Within(.001f));
        }
        [Test] public void OrdinaryBowEvolutionBecomesThreePiercingGakgungArrows()
        {
            var source = Data<WeaponData>("Weapon_Bow"); var recipe = Data<WeaponEvolutionData>("Evolution_BowAttackSpeed");
            var actor = Actor(); actor.AddComponent<PlayerFacing>(); var arsenal = actor.AddComponent<PlayerArsenal>(); arsenal.Initialize(source, new WeaponData[0], new[] { recipe });
            for (var i = 0; i < 4; i++) arsenal.AcquireOrUpgrade(source.Id, false);
            Assert.That(arsenal.Evolve(source.Id, recipe.EvolvedWeapon.Id), Is.True);
            Assert.That(actor.GetComponent<BowProjectileWeapon>().ProjectileCount, Is.EqualTo(3));
            Assert.That(actor.GetComponent<BowProjectileWeapon>().PiercesToMaximumRange, Is.True);
        }
        [Test] public void FireTrailIsTransparentAndExpiresAfterNewDurationWithoutPauseProgress()
        {
            var owner = Actor(); var trail = Actor().AddComponent<FireTrailField>(); trail.Launch(owner, Vector2.zero, 12f, .22f, 1.5f, .5f, "weapon.jujakung", null);
            trail.ExtendTo(Vector2.right * 8f); trail.Finish();
            var lines = trail.GetComponentsInChildren<LineRenderer>(); Assert.That(lines.Single(l => l.name == "Fire path").startColor.a, Is.EqualTo(.55f * .35f).Within(.001f));
            // LineRenderer stores vertex colors at 8-bit precision.
            Assert.That(lines.Single(l => l.name == "Fire path core").startColor.a, Is.EqualTo(.9f * .35f).Within(1f / 255f));
            Assert.That(trail.GetComponentsInChildren<SpriteRenderer>().Where(r => r.enabled).All(r => r.color.a <= .3f), Is.True);
            trail.Advance(0f); Assert.That(trail.IsActiveEffect, Is.True); trail.Advance(1.49f); Assert.That(trail.IsActiveEffect, Is.True);
            trail.Advance(.02f); Assert.That(trail.IsActiveEffect, Is.False);
        }
        [Test] public void HealingAndMagnetAreHalfAsFrequentButCurrencyScheduleAndAmountsAreUnchanged()
        {
            var oldCounts = new int[3]; var newCounts = new int[3];
            for (var kills = 1; kills <= 2400; kills++)
            {
                var oldType = kills % 12 == 0 ? FieldPickupType.ExperienceMagnet : kills % 8 == 0 ? FieldPickupType.Healing : FieldPickupType.Currency;
                var oldDrop = kills % 12 == 0 || kills % 8 == 0 || kills % 5 == 0; if (oldDrop) oldCounts[(int)oldType]++;
                var dropped = TemporaryFieldDropSchedule.TryGet(kills, out var type, out var amount);
                if (dropped)
                {
                    newCounts[(int)type]++; Assert.That(amount, Is.EqualTo(type == FieldPickupType.Healing ? 20f : type == FieldPickupType.ExperienceMagnet ? 1f : 3f));
                }
                Assert.That(dropped && type == FieldPickupType.Currency, Is.EqualTo(oldDrop && oldType == FieldPickupType.Currency), "Currency changed at kill " + kills);
            }
            Assert.That(newCounts[(int)FieldPickupType.Healing], Is.EqualTo(oldCounts[(int)FieldPickupType.Healing] / 2));
            Assert.That(newCounts[(int)FieldPickupType.ExperienceMagnet], Is.EqualTo(oldCounts[(int)FieldPickupType.ExperienceMagnet] / 2));
            Assert.That(newCounts[(int)FieldPickupType.Currency], Is.EqualTo(oldCounts[(int)FieldPickupType.Currency]));
            Assert.That(TemporaryFieldDropSchedule.TryGet(0, out _, out _), Is.False); Assert.That(TemporaryFieldDropSchedule.TryGet(-1, out _, out _), Is.False);
            Assert.That(TemporaryFieldDropSchedule.TryGet(60, out _, out _), Is.False, "Skipped old magnet slot must not turn into currency.");
        }
    }
}
