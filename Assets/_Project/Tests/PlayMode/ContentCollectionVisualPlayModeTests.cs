using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class ContentCollectionVisualPlayModeTests
    {
        private string previousPath;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        [SetUp] public void Isolate()
        {
            previousPath=ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath=Path.Combine(Path.GetTempPath(),"JoseonContentQA",System.Guid.NewGuid().ToString("N"),"profile.json");
            ProfileSaveService.CreateDefault().Save(JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":11,\"fullScreen\":false,\"masterVolumeStep\":0}"));
        }
        [UnityTearDown] public IEnumerator Cleanup()
        { Time.timeScale=1; yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null; ProfileSaveService.EditorTestSavePath=previousPath; }
        [UnityTest] public IEnumerator NativeCollectionPagesFitAndPreserveProgress()
        {
            if(Application.isBatchMode) Assert.Ignore("Native collection layout capture is run separately.");
            var original=File.ReadAllBytes(ProfileSaveService.EditorTestSavePath);
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            var frontend=Object.FindFirstObjectByType<PrototypeFrontendController>();
            foreach(var width in new[]{960,1280})
            {
                typeof(UpgradeCardPresentationPlayModeTests).GetMethod("SetCaptureResolution",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{width,width*9/16});
                for(var i=0;i<8;i++) yield return null;
                frontend.ShowCollection(CollectionCategory.NationalTreasures); yield return null;
                yield return new WaitForEndOfFrame(); Capture("Treasures_"+width);
                var longest=Enumerable.Range(0,NationalTreasureCatalog.Count).OrderByDescending(i=>NationalTreasureCatalog.Get(i).DisplayName.Length+(NationalTreasureArtCatalog.Get(NationalTreasureCatalog.Get(i).id)?.photoDescription?.Length??0)).First();
                typeof(PrototypeFrontendController).GetField("selectedCollectibleIndex",Private).SetValue(frontend,longest);
                yield return null; yield return new WaitForEndOfFrame(); Capture("Treasure_LongDescription_"+width);
                typeof(PrototypeFrontendController).GetField("collectionScroll",Private).SetValue(frontend,new Vector2(0,10000));
                yield return null; yield return new WaitForEndOfFrame(); Capture("Treasure_DetailBottom_"+width);
                frontend.ShowCollection(CollectionCategory.Weapons); yield return null;
                yield return new WaitForEndOfFrame(); Capture("Weapons_"+width);
            }
            Assert.That(File.ReadAllBytes(ProfileSaveService.EditorTestSavePath),Is.EqualTo(original));
            LogAssert.NoUnexpectedReceived();
        }
        private static void Capture(string name)
        {
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            try { Directory.CreateDirectory("Reports/ContentVisualAudit_20261023"); File.WriteAllBytes("Reports/ContentVisualAudit_20261023/Native_"+name+".png",image.EncodeToPNG()); }
            finally { Object.Destroy(image); }
        }
    }
}
