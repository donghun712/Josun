#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class CampaignBossBenchmark
    {
        [Serializable] private sealed class Row
        { public string stage,weapon,passive; public float health,seconds; public int hits; public bool killed; }
        [Serializable] private sealed class Result { public List<Row> bosses=new List<Row>(); }
        private string previousPath;
        private int previousFrameRate;
        private float previousCapture;
        [SetUp] public void RememberSettings()
        {
            previousPath=ProfileSaveService.EditorTestSavePath;
            previousCapture=Time.captureDeltaTime;
            previousFrameRate=Application.targetFrameRate;
        }
        [UnityTearDown] public IEnumerator Restore()
        {
            Time.captureDeltaTime=previousCapture; Time.timeScale=1; Application.targetFrameRate=previousFrameRate;
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype");
            yield return null;
            ProfileSaveService.EditorTestSavePath=previousPath;
        }
        [UnityTest, Explicit("Controlled stationary target measurement for the balance report")]
        public IEnumerator MeasureStationaryCampaignBosses()
        {
            var dir=Path.Combine(Directory.GetCurrentDirectory(),"Reports","CampaignQA_20261122","boss");
            Directory.CreateDirectory(dir);
            ProfileSaveService.EditorTestSavePath=Path.Combine(dir,"profile.json");
            var result=new Result();
            for (var i=2;i<32;i++)
            {
                var prior=string.Join(",",Enumerable.Range(2,i-2).Select(x=>"\""+TemporaryStageCatalog.Id(x)+"\""));
                var seed="{\"schemaVersion\":11,\"selectedStageIndex\":"+i+",\"clearedStageIds\":["+prior+"]}";
                ProfileSaveService.CreateDefault().Save(JsonUtility.FromJson<ProfileSaveData>(seed));
                Time.timeScale=1;
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat");
                yield return null;
                var c=Object.FindFirstObjectByType<CombatPrototypeController>();
                c.DismissStageIntro();
                c.PlayerHealth.GetComponent<PlayerMotor>().enabled=false;
                c.PlayerHealth.GetComponent<PlayerFacing>().SetFromMovement(Vector2.right);
                if (c.ColdExposure!=null) c.ColdExposure.enabled=false;
                const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
                var stage=(PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData",flags).GetValue(c);
                var apply=c.PlayerProgression.GetType().GetMethod("ApplyPreviewItem",flags);
                var passive=stage.PassivePool.Single(p=>p.RawId==(c.IsNavalStage?"passive.naval.firepower":"passive.attack_power"));
                apply.Invoke(c.PlayerProgression,new object[]{stage.StartingWeapon.ToUpgradeDefinition(),5});
                apply.Invoke(c.PlayerProgression,new object[]{passive.ToUpgradeDefinition(),3});
                Assert.That(c.PlayerProgression.Loadout.GetLevel(stage.StartingWeapon.Id),Is.EqualTo(5));
                Assert.That(c.PlayerProgression.Loadout.GetLevel(passive.Id),Is.EqualTo(3));
                Assert.That(c.TryBeginMainBossPhase(),Is.True);
                var boss=Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Single(e=>e.IsMainBoss);
                boss.enabled=false;
                var point=(Vector2)c.PlayerHealth.transform.position+Vector2.right*(c.IsNavalStage?3.5f:1f);
                boss.GetComponent<Rigidbody2D>().position=point;
                boss.transform.position=point;
                Physics2D.SyncTransforms();
                var row=new Row {stage=c.StageId,health=boss.Health.MaxHealth,weapon=stage.StartingWeapon.RawId,passive=passive.RawId};
                Application.targetFrameRate=-1; Time.captureDeltaTime=1f/30f;
                var begun=Time.timeAsDouble;
                while (!c.HasRunResult && Time.timeAsDouble-begun<180) yield return null;
                row.seconds=(float)(Time.timeAsDouble-begun); row.killed=c.HasRunResult&&c.Result.IsClear;
                row.hits=c.GetComponent<PrototypeRunTelemetry>().CreateSnapshot().weaponMetrics.Sum(m=>m.hitCount);
                result.bosses.Add(row);
                File.WriteAllText(Path.Combine(dir,"stationary.json"),JsonUtility.ToJson(result,true));
                Assert.That(row.hits,Is.Positive,row.stage+" benchmark failed to land a hit");
            }
        }
    }
}
#endif
