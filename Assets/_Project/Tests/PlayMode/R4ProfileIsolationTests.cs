#if UNITY_EDITOR
using NUnit.Framework;
using Joseon.Gameplay.Persistence;

namespace Joseon.Gameplay.PlayModeTests
{
    public class R4ProfileIsolationTests
    {
        [Test] public void UnconfiguredCommandLineTestNeverUsesPlayerFile()
        {
            if(!System.Array.Exists(System.Environment.GetCommandLineArgs(),s=>s=="-runTests"))
                Assert.Ignore("Check applies only to command-line Unity tests.");
            var prior=ProfileSaveService.EditorTestSavePath;
            try
            {
                ProfileSaveService.EditorTestSavePath=null;
                var isolated=ProfileSaveService.CreateDefault();
                StringAssert.StartsWith(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"JoseonAutomatedQA"),isolated.SavePath);
                Assert.AreEqual(isolated.SavePath,ProfileSaveService.DefaultSavePath);
                var profile=isolated.Load();
                isolated.Save(profile);
                Assert.IsTrue(System.IO.File.Exists(isolated.SavePath));
                Assert.AreEqual(profile.TotalRuns,ProfileSaveService.CreateDefault().Load().TotalRuns);
            }
            finally { ProfileSaveService.EditorTestSavePath=prior; }
        }
    }
}
#endif
