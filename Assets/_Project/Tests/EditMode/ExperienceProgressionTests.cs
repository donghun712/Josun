using Joseon.Gameplay.Progression;
using Joseon.Core.Content;
using NUnit.Framework;

namespace Joseon.Core.Tests
{
    public sealed class ExperienceProgressionTests
    {
        [Test]
        public void AddExperience_QueuesEveryCrossedLevelAndKeepsRemainder()
        {
            var progression = new ExperienceProgression(new ExperienceCurve(new[] { 5, 10, 20 }));

            var gained = progression.AddExperience(37);

            Assert.That(gained, Is.EqualTo(3));
            Assert.That(progression.Level, Is.EqualTo(4));
            Assert.That(progression.CurrentExperience, Is.EqualTo(2));
            Assert.That(progression.PendingLevelUps, Is.EqualTo(3));
        }

        [Test]
        public void TryConsumePendingLevelUp_ConsumesExactlyOneSelection()
        {
            var progression = new ExperienceProgression(new ExperienceCurve(new[] { 5 }));
            progression.AddExperience(15);

            Assert.That(progression.TryConsumePendingLevelUp(), Is.True);
            Assert.That(progression.PendingLevelUps, Is.EqualTo(1));
            Assert.That(progression.TryConsumePendingLevelUp(), Is.True);
            Assert.That(progression.TryConsumePendingLevelUp(), Is.False);
        }

        [Test]
        public void UpgradeChoiceService_IsDeterministicAndHasNoDuplicates()
        {
            var service = new UpgradeChoiceService();
            var loadout = new LoadoutRuntime();
            var catalog = new[]
            {
                Definition("weapon.sword", LoadoutCategory.Weapon, UpgradeType.SwordDamage),
                Definition("passive.power", LoadoutCategory.Passive, UpgradeType.SwordDamage),
                Definition("passive.speed", LoadoutCategory.Passive, UpgradeType.SwordCooldown),
                Definition("passive.area", LoadoutCategory.Passive, UpgradeType.SwordRange)
            };

            var first = service.CreateChoices(1234, 3, loadout, catalog);
            var second = service.CreateChoices(1234, 3, loadout, catalog);

            Assert.That(first.Length, Is.EqualTo(3));
            Assert.That(second[0].Definition.Id, Is.EqualTo(first[0].Definition.Id));
            Assert.That(second[1].Definition.Id, Is.EqualTo(first[1].Definition.Id));
            Assert.That(second[2].Definition.Id, Is.EqualTo(first[2].Definition.Id));
            Assert.That(first[0].Definition.Id, Is.Not.EqualTo(first[1].Definition.Id));
            Assert.That(first[0].Definition.Id, Is.Not.EqualTo(first[2].Definition.Id));
            Assert.That(first[1].Definition.Id, Is.Not.EqualTo(first[2].Definition.Id));
        }

        private static UpgradeDefinition Definition(string id, LoadoutCategory category, UpgradeType effect)
        {
            return new UpgradeDefinition(new ContentId(id), category, 5, effect, 0.1f, id, id);
        }
    }
}
