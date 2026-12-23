using System.Collections.Generic;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class SpiritFlameRevisionTests
    {
        private readonly List<GameObject> actors = new List<GameObject>();
        private const string Root = "Assets/_Project/Data/Prototype/";
        private WeaponData Data(bool evolved = false) => AssetDatabase.LoadAssetAtPath<WeaponData>(Root + (evolved ? "Weapon_coinsEvolved.asset" : "Weapon_coins.asset"));
        private GameObject Actor(string name) { var actor = new GameObject(name); actors.Add(actor); return actor; }
        [TearDown] public void Cleanup() { foreach (var actor in actors) if (actor != null) Object.DestroyImmediate(actor); actors.Clear(); }

        [Test] public void NormalLevelsAddOneFlameWithoutDamageGrowthAndOnlyEvolutionUnlocksInterception()
        {
            var owner = Actor("Wisp Upgrade"); var arsenal = owner.AddComponent<PlayerArsenal>();
            var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(Root + "Evolution_coins.asset");
            arsenal.Initialize(Data(), new[] { Data() }, new[] { recipe });
            var wisps = owner.GetComponent<OrbitCoinWeapon>(); var damage = wisps.Damage;
            Assert.That(Data().ToUpgradeDefinition().Effect, Is.EqualTo(UpgradeType.ProjectileCount));
            for (var level = 1; level <= 5; level++)
            {
                if (level > 1) arsenal.AcquireOrUpgrade(Data().Id, false);
                Assert.That(wisps.WispCount, Is.EqualTo(level));
                Assert.That(wisps.Damage, Is.EqualTo(damage));
                Assert.That(wisps.CanCancelProjectiles, Is.False, "Normal Lv5 must not intercept projectiles.");
            }
            arsenal.AcquireOrUpgrade(Data().Id, false); Assert.That(wisps.WispCount, Is.EqualTo(5));
            Assert.That(arsenal.Evolve(Data().Id, Data(true).Id), Is.True);
            wisps = owner.GetComponent<OrbitCoinWeapon>();
            Assert.That(wisps.WispCount, Is.EqualTo(5)); Assert.That(wisps.CanCancelProjectiles, Is.True);
        }

        [Test] public void SpriteUsesWorldScaleVisibleOrbitAndReappearsWithoutAllocatingAfterPauseOrDisable()
        {
            var owner = Actor("Scaled Player"); owner.transform.localScale = Vector3.one * .08f;
            owner.transform.position = new Vector3(8f, 4f);
            var wisps = owner.AddComponent<OrbitCoinWeapon>(); wisps.Initialize(Data());
            var root = wisps.VisualRoot.gameObject;
            Assert.That(root.transform.parent, Is.Null); Assert.That(root.transform.localScale, Is.EqualTo(Vector3.one));
            var renderer = root.transform.GetChild(0).GetComponent<SpriteRenderer>();
            Assert.That(renderer.sprite, Is.EqualTo(Resources.Load<Sprite>("PrototypeArt/Weapon_SpiritFlame_v1")));
            Assert.That(renderer.bounds.size.y, Is.GreaterThan(.6f));
            Assert.That(Vector2.Distance(owner.transform.position, renderer.transform.position), Is.EqualTo(Data().Range).Within(.001f));
            var position = renderer.transform.position; wisps.Advance(0f);
            Assert.That(renderer.transform.position, Is.EqualTo(position));
            wisps.Advance(Data().EffectDuration + .01f); Assert.That(wisps.IsActiveEffect, Is.False);
            Assert.That(root.activeSelf, Is.False);
            wisps.Advance(Data().Cooldown - Data().EffectDuration); Assert.That(wisps.IsActiveEffect, Is.True);
            // EditMode does not dispatch lifecycle callbacks for a non-ExecuteAlways behaviour.
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            wisps.enabled = false;
            typeof(OrbitCoinWeapon).GetMethod("OnDisable", flags).Invoke(wisps, null);
            Assert.That(wisps.IsActiveEffect, Is.False);
            wisps.enabled = true;
            typeof(OrbitCoinWeapon).GetMethod("OnEnable", flags).Invoke(wisps, null);
            Assert.That(root.activeSelf, Is.True);
            Assert.That(root.transform.childCount, Is.EqualTo(1));
        }

        [TestCase(false, 4, false)] [TestCase(false, 5, false)] [TestCase(true, 5, true)]
        public void SweptHostileProjectileOnlyCancelsAfterEvolutionAndPoolReleaseIsExactlyOnce(bool evolved, int count, bool cancels)
        {
            var player = Actor("Player"); var health = player.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 100f);
            player.AddComponent<CircleCollider2D>().radius = .2f;
            var wisps = player.AddComponent<OrbitCoinWeapon>(); wisps.Initialize(Data(evolved)); wisps.SetWispCount(count);
            var bullet = Actor("Fast Enemy Bullet").AddComponent<EnemyProjectile>(); var releases = 0;
            bullet.Launch(Vector2.right * 4f, Vector2.left, 10f, 100f, 10f, .05f, _ => releases++);
            Physics2D.SyncTransforms(); bullet.Advance(0f); Assert.That(bullet.IsActiveShot, Is.True);
            bullet.Advance(.05f); bullet.Cancel();
            Assert.That(health.CurrentHealth, Is.EqualTo(cancels ? 100f : 90f));
            Assert.That(bullet.IsActiveShot, Is.False); Assert.That(releases, Is.EqualTo(1));
        }

        [Test] public void InactiveFlamesAndGapsBetweenFlamesDoNotMakeAnInvisibleShield()
        {
            var owner = Actor("Player"); var wisps = owner.AddComponent<OrbitCoinWeapon>(); wisps.Initialize(Data(true)); wisps.SetWispCount(5);
            Assert.That(OrbitCoinWeapon.TryIntercept(Vector2.right * 4f, Vector2.left, 5f, .05f, out _), Is.True);
            var angle = 36f * Mathf.Deg2Rad; var outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Assert.That(OrbitCoinWeapon.TryIntercept(outward * 4f, -outward, 4f, .05f, out _), Is.False);
            wisps.Advance(Data(true).EffectDuration + .01f);
            Assert.That(OrbitCoinWeapon.TryIntercept(Vector2.right * 4f, Vector2.left, 5f, .05f, out _), Is.False);
            wisps.enabled = false;
            Assert.That(OrbitCoinWeapon.TryIntercept(Vector2.right * 4f, Vector2.left, 5f, .05f, out _), Is.False);
        }

        [Test] public void InterceptionBeyondPlayerCannotPreventEarlierPlayerDamage()
        {
            var owner = Actor("Player"); var health = owner.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 100f);
            owner.AddComponent<CircleCollider2D>().radius = .2f;
            var wisps = owner.AddComponent<OrbitCoinWeapon>(); wisps.Initialize(Data(true)); wisps.SetWispCount(5);
            var bullet = Actor("Bullet Inside Orbit").AddComponent<EnemyProjectile>();
            bullet.Launch(Vector2.left * .8f, Vector2.right, 10f, 50f, 10f, .05f, _ => { });
            Physics2D.SyncTransforms(); bullet.Advance(.08f);
            Assert.That(health.CurrentHealth, Is.EqualTo(90f));
        }

        [Test] public void FriendlyBowArrowsRemainActiveAndUseFlameIconsInBothLocales()
        {
            var owner = Actor("Player"); owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var wisps = owner.AddComponent<OrbitCoinWeapon>(); wisps.Initialize(Data(true)); wisps.SetWispCount(5);
            var bow = owner.AddComponent<BowProjectileWeapon>(); bow.Initialize(10f, 1f, .1f, 8f, 2f);
            bow.SetProjectileCount(5); bow.Fire(); Assert.That(bow.ActiveProjectiles, Is.EqualTo(5));
            Assert.That(PrototypeItemIcons.Get("weapon.coins"), Is.SameAs(Resources.Load<Texture2D>(HistoricalItemIconCatalog.ResourceRoot + "SpiritFlame")));
            foreach (var locale in new[] { "ko", "en" })
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_" + locale + ".asset");
                Assert.That(table.GetEntry("weapon.coins.name").Value, Does.Contain(locale == "ko" ? "도깨비불" : "Spirit Flame"));
                Assert.That(table.GetEntry("weapon.bow.description").Value, Does.Contain(locale == "ko" ? "부채꼴" : "fan"));
            }
        }
    }
}
