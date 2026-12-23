using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class FrontendPresentationTests
    {
        [TestCase(960, 540)] [TestCase(1280, 720)] [TestCase(1920, 1080)]
        [TestCase(1280, 800)] [TestCase(2560, 1080)]
        public void LogicalMenuFitsSupportedAndNonWidescreenWindows(int width, int height)
        {
            var transform = FrontendTheme.CanvasMatrix(width, height);
            var left = transform.MultiplyPoint3x4(Vector3.zero);
            var right = transform.MultiplyPoint3x4(new Vector3(FrontendTheme.Width, FrontendTheme.Height));
            Assert.That(left.x, Is.GreaterThanOrEqualTo(0)); Assert.That(left.y, Is.GreaterThanOrEqualTo(0));
            Assert.That(right.x, Is.LessThanOrEqualTo(width + .01f)); Assert.That(right.y, Is.LessThanOrEqualTo(height + .01f));
            Assert.That(transform.m00, Is.EqualTo(transform.m11));
        }
        [Test] public void MainAndAllStagePreviewsAreAuthoredTextures()
        {
            Assert.That(Resources.Load<Texture2D>("Frontend/InkLandscape_v1"), Is.Not.Null);
            for (var i = 0; i < TemporaryStageCatalog.Count; i++)
            {
                var texture = Resources.Load<Texture2D>("Frontend/Stages/Stage_" + i.ToString("00"));
                Assert.That(texture, Is.Not.Null, "Stage preview " + i);
                Assert.That(texture.width / (float)texture.height, Is.EqualTo(16f / 9).Within(.01));
            }
        }
    }
}
