using Joseon.Core.Content;
using Joseon.Gameplay.Run;
using NUnit.Framework;

namespace Joseon.Core.Tests
{
    public sealed class RunContextTests
    {
        [Test]
        public void TryAddWeapon_EnforcesFiveUniqueSlots()
        {
            var run = CreateRun();

            Assert.That(run.TryAddWeapon(new ContentId("weapon.01")), Is.True);
            Assert.That(run.TryAddWeapon(new ContentId("weapon.02")), Is.True);
            Assert.That(run.TryAddWeapon(new ContentId("weapon.03")), Is.True);
            Assert.That(run.TryAddWeapon(new ContentId("weapon.04")), Is.True);
            Assert.That(run.TryAddWeapon(new ContentId("weapon.05")), Is.True);
            Assert.That(run.TryAddWeapon(new ContentId("weapon.06")), Is.False);
            Assert.That(run.TryAddWeapon(new ContentId("weapon.01")), Is.False);
        }

        [Test]
        public void TryUseRevive_AllowsOnlyOneRevive()
        {
            var run = CreateRun();

            Assert.That(run.TryUseRevive(), Is.True);
            Assert.That(run.TryUseRevive(), Is.False);
        }

        [Test]
        public void RunResult_CapturesImmutableClearSummary()
        {
            var result = new RunResult(RunOutcome.Cleared, 600f, 123, 17);

            Assert.That(result.IsClear, Is.True);
            Assert.That(result.ElapsedSeconds, Is.EqualTo(600f));
            Assert.That(result.Kills, Is.EqualTo(123));
            Assert.That(result.Level, Is.EqualTo(17));
        }

        private static RunContext CreateRun() => new RunContext(
            new ContentId("stage.prototype.01"),
            new ContentId("character.swordsman"),
            12345);
    }
}

