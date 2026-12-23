using System;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class CollectionFrontendRevisionTests
    {
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void EveryCharacterUsesItsOwnFrontFrame(int index)
        {
            var sprite = PlayerAnimationCatalog.FrontPortrait(index);
            Assert.That(sprite, Is.Not.Null);
            Assert.That(sprite.name, Is.EqualTo("walkfront_0"));
            Assert.That(sprite.texture.name, Is.EqualTo("Player_" + PlayerAnimationCatalog.CharacterNames[index] + "_Walk_v5"));
            Assert.That(sprite.rect.height, Is.GreaterThan(0));
            Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void UpgradeSummaryMatchesActualLinearAccountStatRules()
        {
            var perLevel = new[] { 5f, .03f, .04f, .02f, .03f, .05f, .04f, .03f };
            for (var i = 0; i < AccountUpgradeCatalog.Count; i++)
                for (var level = 0; level <= AccountUpgradeCatalog.MaximumLevel; level++)
                    Assert.That(AccountUpgradeCatalog.GetCurrentBonus((AccountUpgradeType)i, level), Is.EqualTo(perLevel[i] * level).Within(.000001f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AccountUpgradeCatalog.GetCurrentBonus(AccountUpgradeType.Defense, 11));
        }
    }
}
