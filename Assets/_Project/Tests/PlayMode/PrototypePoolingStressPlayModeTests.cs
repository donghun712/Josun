using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using Joseon.Gameplay.Pooling;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class PrototypePoolingStressPlayModeTests
    {
        [UnityTest]
        public IEnumerator PoolingStress_ReusesFiveHundredEnemiesAndOneThousandSupportingObjects()
        {
            const int enemyCount = 500;
            const int supportingObjectCount = 1000;
            var created = new List<GameObject>(enemyCount + supportingObjectCount);
            var activeEnemies = new List<GameObject>(enemyCount);
            var activeSupporting = new List<GameObject>(supportingObjectCount);

            GameObject CreateEnemy()
            {
                var item = new GameObject("Stress Enemy");
                item.AddComponent<SpriteRenderer>();
                item.AddComponent<CircleCollider2D>().radius = 0.3f;
                created.Add(item);
                return item;
            }
            GameObject CreateSupporting()
            {
                var item = new GameObject("Stress Supporting Object");
                item.AddComponent<SpriteRenderer>();
                created.Add(item);
                return item;
            }

            var enemies = new ReusablePool<GameObject>(CreateEnemy, item => item.SetActive(true), item => item.SetActive(false));
            var supporting = new ReusablePool<GameObject>(CreateSupporting, item => item.SetActive(true), item => item.SetActive(false));
            var stopwatch = Stopwatch.StartNew();
            for (var i = 0; i < enemyCount; i++) activeEnemies.Add(enemies.Get());
            for (var i = 0; i < supportingObjectCount; i++) activeSupporting.Add(supporting.Get());
            yield return null;
            var firstCycleMilliseconds = stopwatch.ElapsedMilliseconds;

            for (var i = 0; i < activeEnemies.Count; i++) enemies.Release(activeEnemies[i]);
            for (var i = 0; i < activeSupporting.Count; i++) supporting.Release(activeSupporting[i]);
            activeEnemies.Clear();
            activeSupporting.Clear();
            yield return null;

            stopwatch.Restart();
            for (var i = 0; i < enemyCount; i++) activeEnemies.Add(enemies.Get());
            for (var i = 0; i < supportingObjectCount; i++) activeSupporting.Add(supporting.Get());
            yield return null;
            var reuseCycleMilliseconds = stopwatch.ElapsedMilliseconds;

            Assert.That(enemies.TotalCreated, Is.EqualTo(enemyCount));
            Assert.That(supporting.TotalCreated, Is.EqualTo(supportingObjectCount));
            Assert.That(enemies.ActiveCount + supporting.ActiveCount, Is.EqualTo(1500));
            UnityEngine.Debug.Log($"[STRESS] first={firstCycleMilliseconds}ms reuse={reuseCycleMilliseconds}ms " +
                                  $"enemies={enemies.TotalCreated} supporting={supporting.TotalCreated}");

            for (var i = 0; i < created.Count; i++) Object.Destroy(created[i]);
            yield return null;
        }
    }
}
