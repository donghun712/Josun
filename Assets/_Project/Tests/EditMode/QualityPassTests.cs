using System;
using System.Collections.Generic;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class QualityPassTests
    {
        [Serializable] private sealed class Metrics { public string[] names; public int[] runOffsets,runs; }
        [Test] public void EveryCombatCueHasTwoAuthoredFoleyClipsWithHeadroom()
        {
            foreach (CombatSoundCue cue in Enum.GetValues(typeof(CombatSoundCue)))
            for (var variant=0;variant<2;variant++)
            {
                var clip=QualityAudioCatalog.Load(cue,variant);
                Assert.That(clip,Is.Not.Null,cue+" variant "+variant);
                Assert.That(clip.channels,Is.EqualTo(1)); Assert.That(clip.frequency,Is.EqualTo(44100));
                var samples=new float[clip.samples]; Assert.That(clip.GetData(samples,0),Is.True);
                Assert.That(samples.Max(Mathf.Abs),Is.InRange(.20f,.81f),cue.ToString());
                Assert.That(clip.length,Is.InRange(.10f,1.5f));
            }
        }
        [Test] public void AmbientLoopsHaveNoHardSeamAndAllThemesResolve()
        {
            foreach (var name in new[]{"Sea","Rain","Wind","Fire"})
            {
                var clip=QualityAudioCatalog.Ambient(name); Assert.That(clip,Is.Not.Null);
                var values=new float[clip.samples]; clip.GetData(values,0);
                Assert.That(Mathf.Abs(values[0]-values[values.Length-1]),Is.LessThan(.003f),name);
                Assert.That(values.Max(Mathf.Abs),Is.LessThan(.55f));
            }
            foreach (var env in AssetDatabase.FindAssets("t:StageEnvironmentData",new[]{"Assets/_Project/Data"}).Select(g=>AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(AssetDatabase.GUIDToAssetPath(g))))
            {
                Assert.That(QualityAudioCatalog.Ambient(QualityWorldAtmosphere.Ambience(env,env.Theme==TemporaryEnvironmentTheme.NavalSea)),Is.Not.Null,env.name);
                if (env.Theme!=TemporaryEnvironmentTheme.NavalSea)
                    for(var i=0;i<3;i++) Assert.That(QualityAudioCatalog.Step(QualityWorldAtmosphere.Surface(env),i),Is.Not.Null,env.name);
            }
        }
        [Test] public void SharedQualityShadersCompileAndAllAuthoredIconsHaveSafeFraming()
        {
            foreach(var name in new[]{"WorldInk","AttackMotion","TerrainPolish"})
            {
                var shader=Resources.Load<Shader>("ProductionArt/"+name); Assert.That(shader,Is.Not.Null);
                Assert.That(ShaderUtil.GetShaderMessages(shader).Where(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error),Is.Empty,name);
            }
            foreach(var entry in HistoricalItemIconCatalog.Entries)
            {
                var source=QualityIconFraming.Source(entry.ResourcePath);
                Assert.That(source.width,Is.InRange(.01f,1)); Assert.That(source.height,Is.InRange(.01f,1));
                Assert.That(source.xMin,Is.GreaterThanOrEqualTo(0)); Assert.That(source.yMin,Is.GreaterThanOrEqualTo(0));
                Assert.That(source.xMax,Is.LessThanOrEqualTo(1.00001f)); Assert.That(source.yMax,Is.LessThanOrEqualTo(1.00001f));
            }
        }
        [Test] public void PlayerPositionCueSurvivesCrowdOcclusionWithoutChangingBodyDepthOrCollision()
        {
            var actor=new GameObject("QA player visibility");
            try
            {
                actor.AddComponent<SpriteRenderer>(); actor.AddComponent<PrototypeVisual>().Initialize(Color.white,Vector2.one,10);
                var collider=actor.AddComponent<CircleCollider2D>(); collider.radius=.45f;
                var depth=actor.GetComponent<UnityEngine.Rendering.SortingGroup>(); var order=depth.sortingOrder;
                PrototypeGroundMarker.ForPlayer(actor);
                var marker=actor.transform.Find("Cosmetic Ground Marker"); var markerOrder=marker.GetComponent<UnityEngine.Rendering.SortingGroup>();
                Assert.That(markerOrder.sortAtRoot,Is.True); Assert.That(markerOrder.sortingOrder,Is.EqualTo(30004));
                Assert.That(depth.sortingOrder,Is.EqualTo(order)); Assert.That(collider.radius,Is.EqualTo(.45f));
                Assert.That(marker.GetComponentsInChildren<Collider2D>(),Is.Empty);
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void MergedPlayerMeshesRetainEverySourcePixelAndBootTweenDoesNotChangeGameplayGeometry(int character)
        {
            var source=PlayerAnimationCatalog.Walk(character);
            foreach(var frame in source)
            {
                var mesh=PlayerAnimationCatalog.CreateSilhouetteMesh(frame,frame);
                try
                {
                    var uv=mesh.uv; var v=mesh.vertices; var covered=new HashSet<Vector2Int>();
                    for(var i=0;i<v.Length;i+=4)
                    {
                        var rect=new RectInt(Mathf.RoundToInt(uv[i].x*frame.texture.width-frame.rect.x),Mathf.RoundToInt(uv[i].y*frame.texture.height-frame.rect.y),
                            Mathf.RoundToInt((uv[i+2].x-uv[i].x)*frame.texture.width),Mathf.RoundToInt((uv[i+2].y-uv[i].y)*frame.texture.height));
                        foreach(var pixel in rect.allPositionsWithin) Assert.That(covered.Add(pixel),Is.True,"Overlapping source coverage");
                        for(var j=0;j<4;j++)
                        {
                            var pixel=new Vector2(uv[i+j].x*frame.texture.width-frame.rect.x,uv[i+j].y*frame.texture.height-frame.rect.y);
                            Assert.That(Vector2.Distance(v[i+j],(pixel-frame.pivot)/frame.pixelsPerUnit),Is.LessThan(.0001f));
                        }
                    }
                    var metrics=JsonUtility.FromJson<Metrics>(Resources.Load<TextAsset>("PlayerMotion/"+frame.texture.name+"_Metrics").text);
                    var index=Array.IndexOf(metrics.names,frame.name); var expected=new HashSet<Vector2Int>();
                    for(var offset=metrics.runOffsets[index];offset<metrics.runOffsets[index+1];offset+=3)
                        for(var x=metrics.runs[offset+1];x<metrics.runs[offset+2];x++) expected.Add(new Vector2Int(x,metrics.runs[offset]));
                    Assert.That(covered.SetEquals(expected),Is.True,"Every authored silhouette pixel is covered exactly once: "+frame.name);
                    var original=mesh.vertices; var tween=MotionContactAlignment.Tween(mesh,mesh,PlayerAnimationCatalog.BodyPixels(frame)/frame.pixelsPerUnit,.5f);
                    Assert.That(tween,Is.EqualTo(Vector4.zero)); Assert.That(mesh.vertices,Is.EqualTo(original));
                    Assert.That(mesh.vertexCount,Is.LessThan(covered.Count*4),"Merged runs reduce geometry");
                }
                finally { Object.DestroyImmediate(mesh); }
            }
        }
    }
}
