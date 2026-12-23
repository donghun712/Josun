using Joseon.Core.Content;
using NUnit.Framework;

namespace Joseon.Core.Tests
{
    public sealed class ContentIdTests
    {
        [TestCase("weapon.sword")]
        [TestCase("stage.chapter01.01")]
        [TestCase("passive.attack_power")]
        public void IsValid_AcceptsCanonicalIds(string value)
        {
            Assert.That(ContentId.IsValid(value), Is.True);
        }

        [TestCase("")]
        [TestCase("Weapon.Sword")]
        [TestCase("weapon..sword")]
        [TestCase(".weapon.sword")]
        [TestCase("weapon.sword.")]
        [TestCase("weapon sword")]
        public void IsValid_RejectsInvalidIds(string value)
        {
            Assert.That(ContentId.IsValid(value), Is.False);
        }
    }
}

