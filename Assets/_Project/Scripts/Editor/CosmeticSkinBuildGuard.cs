using UnityEditor.Build;
using UnityEditor.Build.Reporting;
namespace Joseon.Editor
{
    public sealed class CosmeticSkinBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;
        public void OnPreprocessBuild(BuildReport report)
        {
            try { CosmeticSkinLibraryBuilder.RefreshLibrary(); CosmeticSkinProfileValidator.ValidateAll(); }
            catch (System.Exception error) { throw new BuildFailedException("Skin validation failed before build: " + error.Message); }
        }
    }
}
