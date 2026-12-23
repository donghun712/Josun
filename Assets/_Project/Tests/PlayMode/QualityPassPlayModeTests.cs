using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class QualityPassPlayModeTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private const string Root="Reports/QualityPass_20261103/Native";
        private string previous;
        [SetUp] public void Isolate()
        {
            previous=ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath=Path.Combine(Path.GetTempPath(),"JoseonQualityPass",System.Guid.NewGuid().ToString("N"),"profile.json");
            ProfileSaveService.CreateDefault().Save(new ProfileSaveData());
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            BalanceTestSession.End(); Time.timeScale=1;
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            ProfileSaveService.EditorTestSavePath=previous;
        }
        [UnityTest] public IEnumerator CrowdedVisualBudgetLeavesAllDamagePulsesAndAttackWarningsIntact()
        {
            var objects=new List<GameObject>(); var fields=new List<TimedWeaponArea>();
            try
            {
                var owner=new GameObject("QA area owner"); objects.Add(owner);
                var target=new GameObject("QA field damage target"); objects.Add(target);
                target.AddComponent<CircleCollider2D>().radius=.2f; var hp=target.AddComponent<Health>(); hp.Initialize(CombatTeam.Enemy,10000);
                var warning=PrototypeAttackTelegraph.Create(owner.transform,"QA hostile warning",Color.red);
                warning.SetStyle(AttackTelegraphStyle.ThinAimLine,true); warning.Show(Vector2.right,4,.1f);
                for(var i=0;i<24;i++)
                {
                    var go=new GameObject("QA overlapping damage field"); objects.Add(go);
                    var field=go.AddComponent<TimedWeaponArea>(); fields.Add(field);
                    field.Launch(owner,Vector2.zero,Vector2.zero,2,10,4,.5f,0,false,Color.white,"weapon.fire.evolved",null);
                    field.enabled=false;
                }
                Physics2D.SyncTransforms();
                foreach(var field in fields) field.Advance(.01f);
                Assert.That(hp.CurrentHealth,Is.EqualTo(9760));
                yield return new WaitForSecondsRealtime(.16f);
                foreach(var field in fields) field.Advance(.1f);
                var visible=fields.SelectMany(f=>f.GetComponentsInChildren<SpriteRenderer>()).Count(r=>r.enabled && r.name.StartsWith("Flame "));
                Assert.That(visible,Is.LessThanOrEqualTo(QualityPresentationStyle.Current.maximumAreaParticles));
                Assert.That(fields.All(f=>f.GetComponent<SortingGroup>().sortingOrder<1000),Is.True);
                Assert.That(warning.IsVisible,Is.True); Assert.That(warning.GetComponent<SortingGroup>().sortingOrder,Is.GreaterThan(30000));
                foreach(var field in fields) field.Advance(.5f);
                Assert.That(hp.CurrentHealth,Is.EqualTo(9520),"Rendering limits do not drop any overlapping garlic damage pulse");
                foreach(var field in fields) field.Cancel();
                Assert.That(QualityVfxBudget.RegisteredEffects,Is.Zero);
            }
            finally { foreach(var go in objects) Object.Destroy(go); }
            yield return null;
        }
        [UnityTest] public IEnumerator AtmosphereAndSharedAudioPauseResumeAndCleanUpWithTheScene()
        {
            BalanceTestSession.Begin(0); yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var controller=Object.FindFirstObjectByType<CombatPrototypeController>();
            var atmosphere=controller.GetComponent<QualityWorldAtmosphere>(); Assert.That(atmosphere,Is.Not.Null);
            var clips=Object.FindFirstObjectByType<CombatSoundBus>(); var imported=clips.Clip(CombatSoundCue.Cannon);
            var health=controller.PlayerHealth; var shadow=health.GetComponent<GroundedActorVisual>();
            Assert.That(shadow.Shadow.enabled,Is.True); var radius=health.GetComponent<CircleCollider2D>().radius;
            foreach(var enemy in Object.FindObjectsByType<Joseon.Gameplay.Enemies.EnemyActor>(FindObjectsSortMode.None))
            {
                var pose=enemy.GetComponent<Joseon.Gameplay.Enemies.EnemySpriteAnimation>();
                var ground=enemy.GetComponent<GroundedActorVisual>();
                if(pose==null || !pose.HasFrames || ground==null)continue;
                Assert.That(ground.Shadow.transform.localScale.x,Is.EqualTo(pose.RenderedBodyHeight*.48f).Within(.001f),"Shadow fits the body, not transparent atlas margins");
                Assert.That(ground.Shadow.transform.position.y-enemy.transform.position.y,Is.EqualTo(-pose.RenderedBodyHeight*.43f).Within(.001f));
            }
            var marks=atmosphere.GetComponentsInChildren<SpriteRenderer>().Where(r=>r.name.StartsWith("Reusable ground mark ")).ToArray();
            Assert.That(marks.Length,Is.EqualTo(QualityWorldAtmosphere.MarkCapacity));
            Assert.That(marks.Any(r=>r.GetComponent<Collider2D>()!=null),Is.False);
            var count=atmosphere.EmittedMarks;
            Time.timeScale=0; yield return null; yield return new WaitForSecondsRealtime(.1f);
            Assert.That(atmosphere.EmittedMarks,Is.EqualTo(count));
            Assert.That(health.GetComponent<CircleCollider2D>().radius,Is.EqualTo(radius));
            BalanceTestSession.End(); Time.timeScale=1; yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            Assert.That(Object.FindObjectsByType<GroundedActorVisual>(FindObjectsSortMode.None),Is.Empty);
            Assert.That(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Any(r=>r.name=="Ground contact shadow"),Is.False);
            Assert.That(imported,Is.Not.Null,"Destroying a bus must not destroy a shared imported clip");
            Assert.That(QualityAudioCatalog.Load(CombatSoundCue.Cannon),Is.SameAs(imported));
        }
        [UnityTest] public IEnumerator NativeBilingualCardsFitAllThreeResolutionsAndAllAcquisitionEvolutionStates()
        {
            if(Application.isBatchMode) Assert.Ignore("Native OnGUI rendering is exercised separately with graphics.");
            Directory.CreateDirectory(Root);
            BalanceTestSession.Begin(0); yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var c=Object.FindFirstObjectByType<CombatPrototypeController>(); var p=c.PlayerProgression;
            var catalog=(UpgradeDefinition[])typeof(PlayerProgression).GetField("upgradeCatalog",Private).GetValue(p);
            var recipes=(EvolutionDefinition[])typeof(PlayerProgression).GetField("evolutionCatalog",Private).GetValue(p);
            var acquire=new[]{new UpgradeChoice(catalog.Single(x=>x.Id.Value=="weapon.fire"),0),new UpgradeChoice(catalog.Single(x=>x.Id.Value=="weapon.explosive"),0),new UpgradeChoice(catalog.Single(x=>x.Id.Value=="weapon.shield"),0)};
            var owned=new[]{new UpgradeChoice(catalog.Single(x=>x.Id.Value=="weapon.sword"),1),new UpgradeChoice(catalog.Single(x=>x.Id.Value=="weapon.bow"),2),new UpgradeChoice(catalog.Single(x=>x.Id.Value=="passive.attack_power"),1)};
            var evolutions=recipes.Where(x=>x.EvolvedWeapon.Category==LoadoutCategory.Weapon).Take(6).Select(x=>new UpgradeChoice(x)).ToArray();
            var setResolution=typeof(UpgradeCardPresentationPlayModeTests).GetMethod("SetCaptureResolution",BindingFlags.Static|BindingFlags.NonPublic);
            foreach(var english in new[]{false,true})
            {
                new PrototypeSettingsService(ProfileSaveService.CreateDefault()).SetLanguage(english?1:0);
                BalanceTestSession.Begin(0); yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
                c=Object.FindFirstObjectByType<CombatPrototypeController>(); p=c.PlayerProgression;
                catalog=(UpgradeDefinition[])typeof(PlayerProgression).GetField("upgradeCatalog",Private).GetValue(p);
                recipes=(EvolutionDefinition[])typeof(PlayerProgression).GetField("evolutionCatalog",Private).GetValue(p);
                acquire=new[]{new UpgradeChoice(catalog.Single(x=>x.Id.Value=="weapon.fire"),0),new UpgradeChoice(catalog.Single(x=>x.Id.Value=="weapon.explosive"),0),new UpgradeChoice(catalog.Single(x=>x.Id.Value=="weapon.shield"),0)};
                owned=new[]{new UpgradeChoice(catalog.Single(x=>x.Id.Value=="weapon.sword"),1),new UpgradeChoice(catalog.Single(x=>x.Id.Value=="weapon.bow"),2),new UpgradeChoice(catalog.Single(x=>x.Id.Value=="passive.attack_power"),1)};
                evolutions=recipes.Where(x=>x.EvolvedWeapon.Category==LoadoutCategory.Weapon).Take(6).Select(x=>new UpgradeChoice(x)).ToArray();
                foreach(var size in new[]{new Vector2Int(960,540),new Vector2Int(1280,720),new Vector2Int(1920,1080)})
                {
                    setResolution.Invoke(null,new object[]{size.x,size.y}); for(var i=0;i<8;i++)yield return null;
                    foreach(var state in new[]{("Acquisition",acquire),("Upgrade",owned),("SixEvolutions",evolutions)})
                    {
                        typeof(PlayerProgression).GetField("choices",Private).SetValue(p,state.Item2);
                        UpgradeCardView.ResetReviewMetrics(); yield return null; yield return new WaitForEndOfFrame();
                        Assert.That(UpgradeCardView.TextOverflowCount,Is.Zero,UpgradeCardView.LastOverflowText);
                        var texture=ScreenCapture.CaptureScreenshotAsTexture();
                        Assert.That(texture.width,Is.EqualTo(size.x));
                        File.WriteAllBytes(Root+"/Cards_"+(english?"EN":"KO")+"_"+state.Item1+"_"+size.x+".png",texture.EncodeToPNG());Object.Destroy(texture);
                    }
                }
            }
        }
    }
}
