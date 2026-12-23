using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class CharacterCombatBundleTests
    {
        private GameObject player;
        private GameObject frontEnemy;
        private GameObject sideEnemy;

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(frontEnemy);
            Object.DestroyImmediate(sideEnemy);
            Time.timeScale = 1f;
        }

        [Test]
        public void TemporaryCharacters_MapToFourDistinctStartingWeapons()
        {
            Assert.That(TemporaryCharacterCatalog.Get(0).StartingWeaponId, Is.EqualTo("weapon.sword"));
            Assert.That(TemporaryCharacterCatalog.Get(1).StartingWeaponId, Is.EqualTo("weapon.spear"));
            Assert.That(TemporaryCharacterCatalog.Get(2).StartingWeaponId, Is.EqualTo("weapon.bow"));
            Assert.That(TemporaryCharacterCatalog.Get(3).StartingWeaponId, Is.EqualTo("weapon.matchlock"));
            for (var i = 0; i < TemporaryCharacterCatalog.Count; i++)
            {
                var path = TemporaryCharacterCatalog.Get(i).WalkSheetResourcePath;
                Assert.That(path, Does.EndWith(i == 0 ? "_WalkSheet_HandleTassel_v3" : "_WalkSheet_v1"));
                Assert.That(Resources.LoadAll<Sprite>(path).Length, Is.EqualTo(12));
            }
        }

        [Test]
        public void MatchlockShot_HitsNearestEnemyInsideNarrowForwardLane()
        {
            player = new GameObject("Matchlock Player");
            player.AddComponent<PlayerFacing>();
            var weapon = player.AddComponent<MatchlockWeapon>();
            weapon.Initialize(30f, 1f, 8f, 0.5f);
            frontEnemy = CreateEnemy("Front", new Vector2(4f, 0f));
            sideEnemy = CreateEnemy("Side", new Vector2(3f, 1f));
            Physics2D.SyncTransforms();

            var feedbackCount = 0;
            WeaponBehaviourType lastBehaviour = default;
            System.Action<GameObject, WeaponBehaviourType, Vector2> handler = (_, behaviour, _) =>
            {
                feedbackCount++;
                lastBehaviour = behaviour;
            };
            WeaponAttackFeedback.AnyPerformed += handler;
            var hit = weapon.FireImmediate();
            WeaponAttackFeedback.AnyPerformed -= handler;

            Assert.That(hit, Is.SameAs(frontEnemy.GetComponent<Health>()));
            Assert.That(hit.CurrentHealth, Is.EqualTo(20f));
            Assert.That(sideEnemy.GetComponent<Health>().CurrentHealth, Is.EqualTo(50f));
            Assert.That(feedbackCount, Is.EqualTo(1));
            Assert.That(lastBehaviour, Is.EqualTo(WeaponBehaviourType.MatchlockShot));
        }

        [Test]
        public void PlayerSpriteFacingVisual_FlipsLeftSideButKeepsFrontBackUnmirrored()
        {
            player = new GameObject("Visual Player");
            var renderer = player.AddComponent<SpriteRenderer>();
            var facing = player.AddComponent<PlayerFacing>();
            var visual = player.AddComponent<PlayerSpriteFacingVisual>();

            facing.SetFromMovement(Vector2.left);
            visual.ApplyFacing();
            Assert.That(renderer.flipX, Is.True);

            facing.SetFromMovement(Vector2.up);
            visual.ApplyFacing();
            Assert.That(renderer.flipX, Is.False);
            Assert.That(visual.CurrentDirection, Is.EqualTo(PlayerVisualDirection.Back));

            facing.SetFromMovement(Vector2.right);
            visual.ApplyFacing();
            Assert.That(renderer.flipX, Is.False);
            Assert.That(visual.CurrentDirection, Is.EqualTo(PlayerVisualDirection.Side));

            facing.SetFromMovement(Vector2.down);
            visual.ApplyFacing();
            Assert.That(renderer.flipX, Is.False);
            Assert.That(visual.CurrentDirection, Is.EqualTo(PlayerVisualDirection.Front));
        }

        private static GameObject CreateEnemy(string name, Vector2 position)
        {
            var enemy = new GameObject(name);
            enemy.transform.position = position;
            enemy.AddComponent<CircleCollider2D>().radius = 0.3f;
            var health = enemy.AddComponent<Health>();
            health.Initialize(CombatTeam.Enemy, 50f);
            return enemy;
        }
    }
}
