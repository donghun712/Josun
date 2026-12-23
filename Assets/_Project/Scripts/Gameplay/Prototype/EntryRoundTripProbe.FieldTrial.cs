#if JOSEON_RELEASE_DIAGNOSTICS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Pickups;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Persistence;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    internal sealed partial class EntryRoundTripProbe
    {
        [Serializable] private sealed class FieldResult
        {
            public int stage, seed, kills, level, hitsTaken, shotsHitLate, samplesLate, openLate, underFireLate, openUnderFire, peakShots;
            public int peakCannonballs, lateCannonSamples;
            public float firstHit = -1, firstDamage, firstUpgrade = -1, seconds, finalHp;
            public bool firstHitLethal;
            public string firstVictim, outcome;
            public List<string> choices = new List<string>();
        }

        private IEnumerator RunFieldTrial()
        {
            var args = Environment.GetCommandLineArgs();
            var sea = Array.IndexOf(args, "--trial-Sea") >= 0;
            var entry = Array.IndexOf(args, "--trial-Entry") >= 0;
            var stage = sea ? 21 : 2;
            var service = ProfileSaveService.CreateDefault();
            var profile = service.Load();
            for (var i = 2; i < stage; i++) profile.RecordStageClear(i);
            profile.SelectStage(stage);
            profile.SetFullScreen(false);
            profile.SetResolutionIndex(1);
            var cleanProfile = JsonUtility.ToJson(profile);
            service.Save(profile);
            PrototypeSettingsService.Apply(profile);
            // The first menu loaded before the isolated profile's previous chapter clears were written.
            if (sea) yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Frontend_Prototype");
            yield return null;
            var front = FindFirstObjectByType<PrototypeFrontendController>();
            if (front == null || !front.TrySelectStage(stage)) { Finish("stage selection failed"); yield break; }
            yield return new WaitForSecondsRealtime(3);
            var attempts = entry ? 1 : sea ? 1 : 3;
            for (var n = 0; n < attempts; n++)
            {
                service.Save(JsonUtility.FromJson<ProfileSaveData>(cleanProfile));
                var result = new FieldResult { stage = stage, seed = 641 + n };
                UnityEngine.Random.InitState(result.seed);
                visit = new Visit { sequence = n + 1, stage = stage };
                previousFrame = 0; playing = false; timer.Restart();
                EntryTiming.GuiPhase = MarkPhase;
                if (!PrototypeSceneTransition.TryLoad("Sandbox_Combat")) { Finish("transition rejected"); yield break; }
                while (PrototypeSceneTransition.IsBusy) yield return null;
                var c = FindFirstObjectByType<CombatPrototypeController>();
                if (c == null || c.SelectedStageIndex != stage || !c.IsShowingStageIntro) { Finish("briefing missing"); yield break; }
                yield return new WaitForSecondsRealtime(.75f);
                var body = c.PlayerHealth.GetComponent<Rigidbody2D>();
                var endFrame = new WaitForEndOfFrame();
                yield return endFrame;
                MarkPhase("briefing.last-presented");
                yield return null;
                var start = timer.Elapsed.TotalMilliseconds;
                void OnDamage(Health target, DamageRequest request, DamageResult hit)
                {
                    if (!hit.Applied) return;
                    if (target == c.PlayerHealth)
                    {
                        result.hitsTaken++;
                        if (c.StageElapsedSeconds >= 480 && request.SourceId == "enemy.projectile") result.shotsHitLate++;
                    }
                    else if (result.firstHit < 0 && target.Team == CombatTeam.Enemy && request.SourceTeam == CombatTeam.Player)
                    {
                        result.firstHit = c.StageElapsedSeconds; result.firstDamage = hit.Damage; result.firstHitLethal = hit.Killed;
                        result.firstVictim = target.GetComponent<EnemyActor>()?.Definition.Id.Value;
                    }
                }
                Health.AnyDamaged += OnDamage;
                try
                {
                    MarkPhase("confirm.begin");
                    c.DismissStageIntro();
                    MarkPhase("confirm.end");
                    yield return endFrame;
                    MarkPhase("hud.first-presented");
                    visit.readyMs = timer.Elapsed.TotalMilliseconds;
                    playing = true;

                    // Separate the click from movement, as when a player takes a moment to read the HUD.
                    yield return new WaitForSecondsRealtime(.35f);
                    yield return endFrame;
                    var origin = body.position;
                    MarkPhase("move.input");
                    NaturalMovement = Vector2.right;
                    while ((body.position-origin).sqrMagnitude < .00001f && timer.Elapsed.TotalMilliseconds-start < 3000) yield return null;
                    if ((body.position-origin).sqrMagnitude < .00001f) { Finish("input failed to move the character"); yield break; }
                    MarkPhase("move.physics");
                    yield return endFrame;
                    MarkPhase("move.first-presented");
                    NaturalMovement = Vector2.zero;
                    EntryTiming.GuiPhase = null;
                    var trace = visit; visit = null; report.visits.Add(trace);
                    Write();
                    float nextStep = 0, nextCapture = 480, nextMinute = 60;
                    while (!entry && !c.HasRunResult && c.StageElapsedSeconds < (sea ? 600 : 90) && !c.HasPendingRevive)
                    {
                        var prog = c.PlayerProgression;
                        if (prog.HasSelectableChoices)
                        {
                            if (result.firstUpgrade < 0) result.firstUpgrade = c.StageElapsedSeconds;
                            var best = 0; var high = -1;
                            for (var i = 0; i < prog.Choices.Length; i++)
                            {
                                var choice = prog.Choices[i];
                                var id = choice.IsEvolution ? "" : choice.Definition.Id.Value;
                                var rank = choice.IsEvolution ? 100 : id == c.StartingWeaponId ? 90 : id == "weapon.naval.archers" ? 80 : id == "passive.naval.oars" ? 75 : 10 + choice.CurrentLevel;
                                if (rank > high) { best = i; high = rank; }
                            }
                            var pick = prog.Choices[best];
                            result.choices.Add(pick.IsEvolution ? pick.Evolution.EvolvedWeapon.Id.Value : pick.Definition.Id.Value);
                            prog.Choose(best);
                        }
                        if (c.StageElapsedSeconds >= nextStep)
                        {
                            NaturalMovement = FieldDirection(c, result);
                            nextStep = c.StageElapsedSeconds + .15f;
                        }
                        if (c.StageElapsedSeconds >= nextMinute)
                        {
                            File.AppendAllText(Path.Combine(DirectoryPath,"field-minutes.tsv"),
                                FormattableString.Invariant($"{n+1}\t{c.StageElapsedSeconds:F1}\t{prog.Level}\t{c.Kills}\t{c.PlayerHealth.CurrentHealth:F1}\t{c.ActiveEnemyProjectiles}\n"));
                            nextMinute += 60;
                        }
                        if (sea && c.StageElapsedSeconds >= nextCapture)
                        {
                            yield return endFrame;
                            var shot = ScreenCapture.CaptureScreenshotAsTexture();
                            try { File.WriteAllBytes(Path.Combine(DirectoryPath, $"sea-{(int)nextCapture}.png"),shot.EncodeToPNG()); }
                            finally { Destroy(shot); }
                            nextCapture += 55;
                        }
                        yield return null;
                    }
                }
                finally { Health.AnyDamaged -= OnDamage; NaturalMovement = Vector2.zero; }
                result.seconds=c.StageElapsedSeconds; result.kills=c.Kills; result.level=c.PlayerProgression.Level;
                result.finalHp=c.PlayerHealth.CurrentHealth;
                result.outcome=c.HasRunResult ? c.Result.Outcome.ToString() : c.HasPendingRevive ? "Downed" : "Sample complete";
                File.WriteAllText(Path.Combine(DirectoryPath, $"field-{n+1}.json"),JsonUtility.ToJson(result,true));
                if (!c.PrepareForQuit()) { Finish("trial save failed"); yield break; }
                c.ReturnToFrontend();
                while (PrototypeSceneTransition.IsBusy) yield return null;
                if (service.Load().TotalRuns != profile.TotalRuns + 1) { Finish("trial result save mismatch"); yield break; }
                report.savedRuns++; report.expectedRuns++;
            }
            report.complete=true; Finish(null);
        }

        private static Vector2 FieldDirection(CombatPrototypeController c, FieldResult result)
        {
            var pos=(Vector2)c.PlayerHealth.transform.position;
            var enemies=FindObjectsByType<EnemyActor>(FindObjectsSortMode.None);
            var gems=FindObjectsByType<ExperienceGem>(FindObjectsSortMode.None);
            var desired=Vector2.right; var nearest=float.PositiveInfinity;
            foreach(var e in enemies)
            {
                if (!e.Health.IsAlive) continue;
                var delta=e.Position-pos;
                if(delta.sqrMagnitude<nearest){nearest=delta.sqrMagnitude;desired=delta.normalized;}
            }
            if(c.IsNavalStage)
                desired=nearest<18 ? (-desired*.8f+Vector2.Perpendicular(desired)).normalized :
                    nearest<65 ? Vector2.Perpendicular(desired) : desired;
            var gemDistance=c.IsNavalStage?50f:16f;
            foreach(var g in gems)
            {
                var delta=(Vector2)g.transform.position-pos;
                if(delta.sqrMagnitude<gemDistance && delta.sqrMagnitude>.03f){gemDistance=delta.sqrMagnitude;desired=delta.normalized;}
            }
            var shots = c.IsNavalStage ? FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None) : Array.Empty<EnemyProjectile>();
            var speed=c.PlayerHealth.GetComponent<PlayerMotor>().EffectiveMoveSpeed;
            var radius=c.PlayerHealth.GetComponent<CircleCollider2D>().bounds.extents.x;
            var bestScore=float.NegativeInfinity; var best=desired; var open=0; var nearShot=false;
            for(var i=0;i<16;i++)
            {
                var a=i*Mathf.PI/8; var dir=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                const float horizon=.55f;
                if(!c.World.Traversal.HasClearLine(pos,pos+dir*speed*horizon,radius)) continue;
                var score=Vector2.Dot(dir,desired);
                var clear=true;
                foreach(var shot in shots)
                {
                    if(!shot.IsActiveShot) continue;
                    var offset=(Vector2)shot.transform.position-pos;
                    var velocity=shot.TrialVelocity-dir*speed;
                    var t=Mathf.Clamp(-Vector2.Dot(offset,velocity)/Mathf.Max(.0001f,velocity.sqrMagnitude),0,Mathf.Min(horizon,shot.TrialLife));
                    var clearance=(offset+velocity*t).magnitude-radius-shot.TrialRadius;
                    if(clearance<0) clear=false;
                    var stationary=shot.TrialVelocity;
                    var when=Mathf.Clamp(-Vector2.Dot(offset,stationary)/stationary.sqrMagnitude,0,Mathf.Min(horizon,shot.TrialLife));
                    if((offset+when*stationary).magnitude<radius+shot.TrialRadius+.18f) nearShot=true;
                    score-=Mathf.Max(0,.55f-clearance)*6;
                }
                if(c.IsNavalStage)
                    foreach(var e in enemies)
                        score-=Mathf.Max(0,2.1f-Vector2.Distance(pos+dir*speed*horizon,e.Position))*.65f;
                if(clear) open++;
                if(score>bestScore){bestScore=score;best=dir;}
            }
            if(c.IsNavalStage && c.StageElapsedSeconds>=480)
            {
                result.samplesLate++; result.peakShots=Mathf.Max(result.peakShots,shots.Length);
                var balls=0;
                foreach(var shot in shots)
                {
                    var sprite=shot.GetComponent<SpriteRenderer>().sprite;
                    if(shot.IsActiveShot && sprite != null && sprite.texture == NavalProjectileArt.OriginalTexture) balls++;
                }
                if(balls>0) result.lateCannonSamples++;
                result.peakCannonballs=Mathf.Max(result.peakCannonballs,balls);
                if(open>0) result.openLate++;
                if(nearShot){result.underFireLate++;if(open>0)result.openUnderFire++;}
            }
            return best;
        }
    }
}
#endif
