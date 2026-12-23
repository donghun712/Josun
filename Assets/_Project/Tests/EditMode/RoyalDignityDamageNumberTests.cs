using System.Linq;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Core.Tests
{
    public sealed class RoyalDignityDamageNumberTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        [Test] public void DamageGlyphPrefabHasAllDigitsWithoutRuntimeRasterization()
        {
            var prefab = Resources.Load<GameObject>("Presentation/DamageGlyph");
            Assert.That(prefab, Is.Not.Null);
            var mesh = prefab.GetComponent<TextMesh>();
            Assert.That(mesh.font.dynamic, Is.False);
            Assert.That(mesh.fontSize, Is.Zero);
            Assert.That(prefab.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(mesh.font.material));
            foreach (var symbol in "0123456789.")
                Assert.That(mesh.font.characterInfo.Any(c => c.index == symbol && c.advance > 0), Is.True, symbol.ToString());
        }
        [TestCase(1, "white")][TestCase(9.99f, "white")][TestCase(10, "yellow")]
        [TestCase(49.99f, "yellow")][TestCase(50, "red")][TestCase(99.99f, "red")]
        [TestCase(100, "purple")][TestCase(500, "purple")]
        public void DamageColorUsesRequestedInclusiveThresholds(float damage, string tier)
        {
            var expected = tier == "purple" ? FloatingDamageNumber.Purple : tier == "red" ? Color.red : tier == "yellow" ? Color.yellow : Color.white;
            Assert.That(FloatingDamageNumber.ColorForDamage(damage), Is.EqualTo(expected));
        }
        [TestCase(9.999f, "9")][TestCase(49.999f, "49")][TestCase(100.5f, "100")][TestCase(.25f, "0.25")]
        public void NumberRoundingNeverMakesALowerColorAppearToBelongToHigherTier(float damage, string text)
        { Assert.That(FloatingDamageNumber.FormatDamage(damage), Is.EqualTo(text)); }
        [Test] public void NumberPoolIsBoundedReusesExpiredViewsAndFreezesOnZeroDelta()
        {
            var actor = new GameObject("Numbers QA");
            var density = typeof(PrototypeAccessibilitySettings).GetProperty(nameof(PrototypeAccessibilitySettings.SparseNumbers));
            var previous = PrototypeAccessibilitySettings.SparseNumbers;
            try
            {
                density.SetValue(null, false);
                var numbers = actor.AddComponent<CombatDamageNumbers>();
                for (var i = 0; i < CombatDamageNumbers.MaximumNumbers + 25; i++) numbers.Show(Vector3.zero, i + 1);
                Assert.That(numbers.CreatedNumbers, Is.EqualTo(CombatDamageNumbers.MaximumNumbers));
                Assert.That(numbers.ActiveNumbers, Is.EqualTo(CombatDamageNumbers.MaximumNumbers));
                var position = numbers.LastNumber.transform.position; numbers.Advance(0);
                Assert.That(numbers.LastNumber.transform.position, Is.EqualTo(position));
                numbers.Advance(FloatingDamageNumber.Lifetime + .01f); Assert.That(numbers.ActiveNumbers, Is.Zero);
                numbers.Show(Vector3.zero, 100); Assert.That(numbers.CreatedNumbers, Is.EqualTo(CombatDamageNumbers.MaximumNumbers));
                Assert.That(numbers.ActiveNumbers, Is.EqualTo(1)); Assert.That(numbers.LastNumber.DisplayColor, Is.EqualTo(FloatingDamageNumber.Purple));
                Assert.That(numbers.Show(Vector3.zero, float.NaN), Is.Null); Assert.That(numbers.Show(Vector3.zero, 0), Is.Null);
                numbers.enabled = false;
                // Plain MonoBehaviour lifecycle callbacks are not automatic in EditMode.
                typeof(CombatDamageNumbers).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(numbers, null);
                Assert.That(numbers.ActiveNumbers, Is.Zero);
            }
            finally { density.SetValue(null, previous); Object.DestroyImmediate(actor); }
        }
        [TestCase(false)][TestCase(true)]
        public void BothFormsUseDragonMotifAndEvolvedMotifFillsActualWorldRange(bool evolved)
        {
            var actor = new GameObject("Aura motif QA");
            try
            {
                actor.transform.localScale = new Vector3(2.2f, .7f, 1); actor.AddComponent<Health>().Initialize(CombatTeam.Player, 100);
                var aura = actor.AddComponent<RoyalAuraWeapon>(); aura.Initialize(AssetDatabase.LoadAssetAtPath<WeaponData>(Root + (evolved ? "Weapon_KingsAura" : "Weapon_Gonryongpo") + ".asset"));
                Assert.That(aura.Emblem.sprite.texture.name, Is.EqualTo("KingsAura_v1"));
                var intensity = PrototypeAccessibilitySettings.ReducedEffects ? .65f : 1;
                Assert.That(aura.Emblem.color.a, Is.EqualTo((evolved ? RoyalAuraWeapon.EvolvedMotifOpacity : RoyalAuraWeapon.BaseMotifOpacity) * intensity).Within(.001f));
                aura.MultiplyRange(1.6f); aura.Advance(0);
                var diameter = Mathf.Max(aura.Emblem.bounds.size.x, aura.Emblem.bounds.size.y);
                Assert.That(diameter, Is.EqualTo(evolved ? aura.Range * 2 : Mathf.Min(aura.Range, 1.2f)).Within(.001f));
                Assert.That(aura.Emblem.sprite.rect.width, Is.LessThan(aura.Emblem.sprite.texture.width));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [TestCase(false)][TestCase(true)]
        public void OnlyEvolutionRepelsAtFourSecondsAndNeverDuplicatesMultiColliderTargets(bool evolved)
        {
            var owner = new GameObject("Aura owner QA"); owner.transform.position = new Vector3(10000, 10000); owner.AddComponent<Health>().Initialize(CombatTeam.Player, 100);
            var target = new GameObject("Aura enemy QA"); target.transform.position = owner.transform.position + Vector3.right * .8f;
            target.AddComponent<CircleCollider2D>().radius = .05f; target.AddComponent<BoxCollider2D>().size = Vector2.one * .05f;
            target.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic; var enemy = target.AddComponent<EnemyActor>();
            var outside = new GameObject("Outside QA"); outside.transform.position = owner.transform.position + Vector3.right * 10;
            outside.AddComponent<CircleCollider2D>(); var outsideEnemy = outside.AddComponent<EnemyActor>();
            try
            {
                var data = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(Root + "Stage_CombatSandbox.asset").Infantry;
                var awake = typeof(EnemyActor).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                awake.Invoke(enemy, null); awake.Invoke(outsideEnemy, null);
                enemy.Initialize(owner.transform, data, 100, 0, 0, 1, false, false, null);
                outsideEnemy.Initialize(owner.transform, data, 100, 0, 0, 1, false, false, null);
                var aura = owner.AddComponent<RoyalAuraWeapon>(); aura.Initialize(AssetDatabase.LoadAssetAtPath<WeaponData>(Root + (evolved ? "Weapon_KingsAura" : "Weapon_Gonryongpo") + ".asset"));
                Physics2D.SyncTransforms(); aura.Advance(3.99f); Assert.That(aura.RepulsionPulses, Is.Zero);
                aura.Advance(.01f); Assert.That(aura.RepulsionPulses, Is.EqualTo(evolved ? 1 : 0));
                Assert.That(aura.LastRepelledEnemyCount, Is.EqualTo(evolved ? 1 : 0));
                Assert.That(enemy.KnockbackRemaining, Is.EqualTo(evolved ? RoyalAuraWeapon.RepulsionDistance : 0));
                Assert.That(outsideEnemy.KnockbackRemaining, Is.Zero);
                aura.Advance(0); Assert.That(aura.RepulsionPulses, Is.EqualTo(evolved ? 1 : 0));
                aura.enabled = false; aura.Advance(4); Assert.That(aura.RepulsionPulses, Is.EqualTo(evolved ? 1 : 0));
            }
            finally { Object.DestroyImmediate(owner); Object.DestroyImmediate(target); Object.DestroyImmediate(outside); }
        }
        [Test] public void RenameKeepsStableIdsRecipeAndCollectionWhileUpdatingBothLocales()
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_KingsAura.asset");
            var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(Root + "Evolution_GonryongpoDefense.asset");
            Assert.That(weapon.RawId, Is.EqualTo("weapon.gonryongpo.evolved")); Assert.That(recipe.RequiredWeaponLevel, Is.EqualTo(5)); Assert.That(recipe.RequiredPassiveLevel, Is.EqualTo(3));
            Assert.That(recipe.RequiredPassive.RawId, Is.EqualTo("passive.defense"));
            foreach (var locale in new[] { "ko", "en" })
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_" + locale + ".asset");
                foreach (var key in new[] { "weapon.gonryongpo.evolved.name", "evolution.gonryongpo.defense.name" })
                    Assert.That(table.GetEntry(key).Value, Is.EqualTo(locale == "ko" ? "왕의 위엄" : "Royal Dignity"));
            }
            WeaponCollectionCatalog.ClearCache(); Assert.That(WeaponCollectionCatalog.TryGetIndex(weapon.RawId, out var index), Is.True);
            Assert.That(WeaponCollectionCatalog.Get(index).fallbackName, Is.EqualTo("왕의 위엄"));
        }
    }
}
