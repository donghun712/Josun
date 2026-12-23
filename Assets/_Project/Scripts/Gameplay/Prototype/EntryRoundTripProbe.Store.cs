#if JOSEON_RELEASE_DIAGNOSTICS
using System;
using System.Collections;
using System.IO;
using Joseon.Gameplay.Persistence;
using UnityEngine;
using Unity.Collections;

namespace Joseon.Gameplay.Prototype
{
    internal sealed partial class EntryRoundTripProbe
    {
        IEnumerator RecordStoreReview()
        {
            const int fps=18;
            var end=new WaitForEndOfFrame();
            var service=ProfileSaveService.CreateDefault();
            var exe=Path.GetFullPath("Build/ReviewTools/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe");
            var log=Path.Combine(DirectoryPath,"review.txt");
            var finale=Array.IndexOf(Environment.GetCommandLineArgs(),"--finale")>=0;
            var measure=Array.IndexOf(Environment.GetCommandLineArgs(),"--hardware-check")>=0;
            var markers=new System.Collections.Generic.List<BossMapMarker>();
            foreach(int stage in finale ? new[]{31} : new[]{2,21,31})
            {
                var prefix=Path.Combine(DirectoryPath,"stage"+stage);
                var profile=service.Load();
                for(int i=2;i<31;i++) profile.RecordStageClear(i);
                profile.SetResolutionIndex(0);
                profile.SetFullScreen(false);
                profile.SelectStage(stage);
                service.Save(profile);
                if(!PrototypeSceneTransition.TryLoad("Sandbox_Combat")) { Finish("load"); yield break; }
                while(PrototypeSceneTransition.IsBusy) yield return null;
                var combat=FindFirstObjectByType<CombatPrototypeController>();
                if(!combat || combat.SelectedStageIndex!=stage) { Finish("stage"); yield break; }
                QualitySettings.vSyncCount=0;
                Application.targetFrameRate=-1;
                Screen.SetResolution(1280,720,false);
                for(int i=0;i<10;i++) yield return null;
                if(finale || measure)
                {
                    combat.DismissStageIntro();
                    var clock=System.Diagnostics.Stopwatch.StartNew();
                    var samples=new System.Text.StringBuilder("seconds,ms,enemies,privateMiB,workingMiB\n");
                    using var proc=System.Diagnostics.Process.GetCurrentProcess();
                    long priv=0,work=0;
                    double last=clock.Elapsed.TotalSeconds;
                    int tick=0;
                    while(combat.StageElapsedSeconds < (measure?599f:578f))
                    {
                        var t=combat.StageElapsedSeconds;
                        if(combat.HasRunResult || clock.Elapsed.TotalSeconds>600) {Finish("warmup stalled");yield break;}
                        bool live=measure && (t<15 || t>=555);
                        Time.captureFramerate=live?0:10;
                        var heading=t*1.45f;
                        NaturalMovement=.65f*new Vector2(Mathf.Cos(heading),Mathf.Sin(heading));
                        if(combat.PlayerHealth.NormalizedHealth<.35f) combat.PlayerHealth.Heal(combat.PlayerHealth.MaxHealth);
                        if(combat.PlayerProgression.HasSelectableChoices) combat.PlayerProgression.Choose(0);
                        yield return end;
                        double now=clock.Elapsed.TotalSeconds;
                        if(live)
                        {
                            if(tick++%60==0){proc.Refresh();priv=proc.PrivateMemorySize64>>20;work=proc.WorkingSet64>>20;}
                            samples.Append(FormattableString.Invariant($"{t:F3},{1000*(now-last):F3},{combat.EnemyCount},{priv},{work}\n"));
                        }
                        last=now;
                    }
                    Time.captureFramerate=0;
                    File.AppendAllText(log,$"{stage} warmup {clock.Elapsed.TotalSeconds:F1}s {Screen.width}x{Screen.height} {SystemInfo.processorType} {SystemInfo.systemMemorySize}MB {SystemInfo.graphicsDeviceName} {SystemInfo.operatingSystem}\n");
                    if(measure)
                    {
                        File.WriteAllText(prefix+".csv",samples.ToString());
                        NaturalMovement=Vector2.zero;
                        combat.PrepareForQuit();
                        combat.ReturnToFrontend();
                        while(PrototypeSceneTransition.IsBusy)yield return null;
                        continue;
                    }
                }
                Time.captureFramerate=fps;
                var audio=AudioRenderer.Start();
                File.AppendAllText(log,$"{stage} {Screen.width}x{Screen.height} {audio} {AudioSettings.outputSampleRate} {AudioSettings.speakerMode}\n");
                using(var pcm=File.Create(prefix+".pcm"))
                using(var encoder=new System.Diagnostics.Process())
                using(var err=File.CreateText(prefix+".log"))
                {
                    var tex=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                    encoder.StartInfo=new System.Diagnostics.ProcessStartInfo(exe,
                        $"-loglevel error -y -f rawvideo -pixel_format rgb24 -video_size {tex.width}x{tex.height} -framerate {fps} -i pipe:0 -vf vflip -c:v libx264 -pix_fmt yuv420p -crf 19 -preset ultrafast -threads 4 \"{prefix}.mp4\"")
                        {UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true};
                    encoder.ErrorDataReceived+=(_,e)=>{if(e.Data!=null)err.WriteLine(e.Data);};
                    encoder.Start();
                    encoder.BeginErrorReadLine();
                    int choice=0,seen=0,resultFrames=0;
                    byte[] pixels=new byte[tex.width*tex.height*3];
                    for(int frame=0;frame<fps*370;frame++)
                    {
                        yield return end;
                        tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0,false);
                        tex.GetRawTextureData<byte>().CopyTo(pixels);
                        encoder.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
                        if(audio)
                        {
                            using var buf=new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame()*2,Allocator.Temp);
                            if(buf.Length>0 && AudioRenderer.Render(buf))
                            {
                                var bytes=new byte[buf.Length*4];
                                Buffer.BlockCopy(buf.ToArray(),0,bytes,0,bytes.Length);
                                pcm.Write(bytes,0,bytes.Length);
                            }
                        }
                        if(frame%(fps*30)==0) File.AppendAllText(log,$"{stage} {frame/fps}s sim={combat.StageElapsedSeconds:F1} result={combat.HasRunResult}\n");
                        if(frame%(fps*24)==fps*2 || (choice==12 && seen<3))
                            File.WriteAllBytes(prefix+"-"+frame+".png",tex.EncodeToPNG());
                        if(frame==fps*4 && combat.IsShowingStageIntro) combat.DismissStageIntro();
                        var heading=combat.StageElapsedSeconds*1.45f;
                        NaturalMovement=.65f*new Vector2(Mathf.Cos(heading),Mathf.Sin(heading));
                        if(finale)
                        {
                            if(frame%fps==0) File.AppendAllText(log,$"video={frame/fps} boss={combat.MainBossCurrentHealth} clear={combat.Result?.IsClear}\n");
                            if(combat.HasRunResult)
                            {
                                if(++resultFrames==fps*5)File.WriteAllBytes(prefix+"-result.png",tex.EncodeToPNG());
                                if(resultFrames>=fps*12)break;
                                continue;
                            }
                            combat.CopyBossMapMarkers(markers);
                            foreach(var m in markers)if(m.IsMainBoss)
                            {
                                var delta=m.Position-(Vector2)combat.PlayerHealth.transform.position;
                                NaturalMovement=Vector2.ClampMagnitude(delta,1);
                            }
                        }
                        if(combat.PlayerHealth.CurrentHealth<combat.PlayerHealth.MaxHealth*.25f)
                            combat.PlayerHealth.Heal(combat.PlayerHealth.MaxHealth);
                        if(combat.PlayerProgression.HasSelectableChoices)
                        {
                            if(++choice>=fps*2) {combat.PlayerProgression.Choose(0);choice=0;seen++;}
                        }
                        else choice=0;
                    }
                    encoder.StandardInput.Close();
                    encoder.WaitForExit();
                    Destroy(tex);
                    if(encoder.ExitCode!=0){ Finish("encoder"); yield break; }
                }
                if(audio) AudioRenderer.Stop();
                if(finale && combat.Result?.IsClear!=true){Finish("no clear");yield break;}
                Time.captureFramerate=0;
                NaturalMovement=Vector2.zero;
                combat.PrepareForQuit();
                combat.ReturnToFrontend();
                while(PrototypeSceneTransition.IsBusy) yield return null;
            }
            report.complete=true;
            Finish(null);
        }
    }
}
#endif
