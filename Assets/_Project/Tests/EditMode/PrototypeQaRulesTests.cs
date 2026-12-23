using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class PrototypeQaRulesTests
    {
        [Test]
        public void DigitalInput_NormalizesDiagonalAndCancelsOpposites()
        {
            Assert.That(PlayerInputReader.ComposeDigitalMove(true, true, false, false), Is.EqualTo(Vector2.zero));
            var diagonal = PlayerInputReader.ComposeDigitalMove(false, true, false, true);
            Assert.That(diagonal.magnitude, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(diagonal.x, Is.GreaterThan(0f));
            Assert.That(diagonal.y, Is.GreaterThan(0f));
        }

        [Test]
        public void DisplayCatalog_ContainsOnlySupportedSixteenByNineResolutions()
        {
            for (var i = 0; i < TemporaryDisplaySettings.ResolutionCount; i++)
                Assert.That(PrototypeQaRules.IsSupportedResolution(TemporaryDisplaySettings.GetResolution(i)), Is.True);
        }

        [Test]
        public void PerformanceBudget_RejectsEachExceededLimit()
        {
            Assert.That(PrototypeQaRules.MeetsPerformanceBudget(60f, 16f, 110, 32000), Is.True);
            Assert.That(PrototypeQaRules.MeetsPerformanceBudget(49f, 16f, 110, 32000), Is.False);
            Assert.That(PrototypeQaRules.MeetsPerformanceBudget(60f, 26f, 110, 32000), Is.False);
            Assert.That(PrototypeQaRules.MeetsPerformanceBudget(60f, 16f, 121, 32000), Is.False);
            Assert.That(PrototypeQaRules.MeetsPerformanceBudget(60f, 16f, 110, 70000), Is.False);
        }
    }
}
