using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Joseon.Gameplay.PlayModeTests
{
    // Component-only physics tests: no game scene, profile service or save writes.
    public sealed class NavalCombatRevisionPlayModeTests
    {
        private GameObject player, enemy;
        private EnemyData data;
        private readonly List<GameObject> shots = new List<GameObject>();
        private int spawned;
        private EnemyActor actor;
        private void Create(float distance)
        {
            Time.timeScale = 1; spawned = 0;
            player = new GameObject("Naval runtime player fixture");
            player.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            player.AddComponent<CircleCollider2D>().radius = .75f; player.AddComponent<Health>().Initialize(CombatTeam.Player, 250);
            enemy = new GameObject("Naval runtime shooter fixture"); enemy.transform.position = Vector2.right * distance;
            enemy.AddComponent<SpriteRenderer>(); var body = enemy.AddComponent<Rigidbody2D>(); body.gravityScale = 0; body.freezeRotation = true;
            enemy.AddComponent<CircleCollider2D>().radius = .6f; enemy.AddComponent<Health>();
            enemy.AddComponent<NavalShipVisual>().Configure(true, false, 2.2f);
            data = ScriptableObject.CreateInstance<EnemyData>();
            typeof(ContentDefinition).GetField("id", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(data, "enemy.naval.small");
            Set("behaviour", EnemyBehaviourType.ArcherProjectile); Set("maxHealth", 52f); Set("moveSpeed", 2.1f); Set("contactDamage", 8f);
            Set("attackRange", 11f); Set("attackCooldown", 2.2f); Set("attackWindup", .45f); Set("attackWidth", .24f);
            Set("projectileSpeed", 7f); Set("projectileLifetime", 3f);
            actor = enemy.AddComponent<EnemyActor>(); actor.Initialize(player.transform, data, 1, 1, 1, 1, false, false, null,
                (sender, origin, direction, damage, speed, lifetime, radius) =>
                {
                    Assert.That(sender, Is.EqualTo(actor)); Assert.That(Vector2.Distance(origin, actor.Position), Is.GreaterThan(.25f));
                    var g = new GameObject("Enemy arrow fixture"); shots.Add(g); g.AddComponent<SpriteRenderer>();
                    g.AddComponent<EnemyProjectile>().Launch(origin, direction, damage, speed, lifetime, radius, p => p.gameObject.SetActive(false)); spawned++;
                });
            Physics2D.SyncTransforms();
        }
        private void Set(string field, object value) => typeof(EnemyData).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(data, value);
        [UnityTearDown] public IEnumerator TearDown()
        {
            Time.timeScale = 1; foreach (var g in shots) if (g != null) Object.Destroy(g); shots.Clear();
            if (enemy != null) Object.Destroy(enemy); if (player != null) Object.Destroy(player); if (data != null) Object.Destroy(data);
            if (NavalCombatEffects.Current != null) Object.Destroy(NavalCombatEffects.Current.gameObject); yield return null;
        }
        [UnityTest] public IEnumerator EarlyShipFiresAtRangeAndItsArrowActuallyDamagesThePlayer()
        {
            Create(8); yield return new WaitForSeconds(1.9f);
            Assert.That(spawned, Is.GreaterThanOrEqualTo(1)); Assert.That(player.GetComponent<Health>().CurrentHealth, Is.LessThan(250));
        }
        [UnityTest] public IEnumerator CloseShooterFiresWhileRetreatingAndKeepsItsBowFacingTheTarget()
        {
            Create(2); yield return new WaitForFixedUpdate(); yield return null;
            Assert.That(actor.IsWindingUp, Is.True);
            Assert.That(Vector2.Dot(enemy.GetComponent<NavalShipVisual>().BowDirection, Vector2.left), Is.GreaterThan(.9f));
            yield return new WaitForSeconds(.85f);
            Assert.That(spawned, Is.GreaterThanOrEqualTo(1)); Assert.That(player.GetComponent<Health>().CurrentHealth, Is.LessThan(250));
        }
        [UnityTest] public IEnumerator PauseFreezesTheEnemyWindupThenResumingCompletesTheShot()
        {
            Create(4); yield return new WaitForFixedUpdate(); yield return null;
            Assert.That(actor.IsWindingUp, Is.True); Time.timeScale = 0;
            yield return new WaitForSecondsRealtime(.65f); Assert.That(spawned, Is.Zero); Assert.That(player.GetComponent<Health>().CurrentHealth, Is.EqualTo(250));
            Time.timeScale = 1; yield return new WaitForSeconds(1);
            Assert.That(spawned, Is.GreaterThanOrEqualTo(1)); Assert.That(player.GetComponent<Health>().CurrentHealth, Is.LessThan(250));
        }
    }
}
