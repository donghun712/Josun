using Joseon.Gameplay.Data;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class CombatFeedbackRevisionTests
    {
        [TestCase(1280, 720)] [TestCase(1920, 1080)] [TestCase(2560, 1440)]
        public void EquipmentHud_IsBottomCenteredAndInsideSupportedScreens(int width, int height)
        {
            var panel = CombatPrototypeHud.LoadoutPanelRect(new Vector2(width, height));
            Assert.That(panel.xMin, Is.EqualTo(18f));
            Assert.That(panel.xMax, Is.LessThan(width * .5f), "Keep the central escape lane clear");
            Assert.That(panel.yMin, Is.GreaterThan(height * .5f));
            Assert.That(panel.xMin, Is.GreaterThan(0f)); Assert.That(panel.xMax, Is.LessThan(width));
            Assert.That(panel.yMax, Is.LessThan(height));
        }
        [Test]
        public void ExperienceTail_GrowsAndPreservesEarlyValues()
        {
            var data = AssetDatabase.LoadAssetAtPath<ExperienceCurveData>("Assets/_Project/Data/Prototype/ExperienceCurve_Prototype.asset");
            var curve = data.CreateRuntimeCurve();
            Assert.That(curve.GetRequiredExperience(1), Is.EqualTo(6));
            Assert.That(curve.GetRequiredExperience(10), Is.EqualTo(78));
            Assert.That(curve.GetRequiredExperience(20), Is.EqualTo(223));
            Assert.That(curve.GetRequiredExperience(30), Is.EqualTo(418));
            for (var level = 11; level <= 100; level++) Assert.That(curve.GetRequiredExperience(level), Is.GreaterThan(curve.GetRequiredExperience(level-1)));
            Assert.That(curve.GetRequiredExperience(int.MaxValue), Is.EqualTo(int.MaxValue));
        }
        [Test]
        public void LateExperienceBurst_IsLosslessButNotConstantCost()
        {
            var curve = new ExperienceCurve(new[] { 6, 10, 15, 21, 28, 36, 45, 55, 66, 78 });
            var progression = new ExperienceProgression(curve); var spent = 0;
            for (var level = 1; level < 20; level++) { var needed = progression.RequiredExperience; spent += needed; progression.AddExperience(needed); }
            Assert.That(progression.AddExperience(600), Is.EqualTo(1));
            Assert.That(progression.CurrentExperience, Is.EqualTo(2));
            Assert.That(progression.Level, Is.EqualTo(21));
        }
        [TestCase(0f)] [TestCase(45f)] [TestCase(90f)] [TestCase(180f)]
        public void LinearWarning_MatchesDamageRectangleAtAnyScale(float angle)
        {
            var owner = new GameObject("Scaled Enemy"); owner.transform.localScale = Vector3.one * .07f;
            try
            {
                var direction = (Vector2)(Quaternion.Euler(0,0,angle) * Vector3.right);
                var telegraph = PrototypeAttackTelegraph.Create(owner.transform, "Warning", Color.red);
                telegraph.Show(direction, 1.35f, .55f);
                Assert.That(telegraph.WorldLength, Is.EqualTo(1.35f)); Assert.That(telegraph.WorldWidth, Is.EqualTo(.55f));
                Assert.That(telegraph.transform.lossyScale.x, Is.EqualTo(1.35f).Within(.001f));
                var side = new Vector2(-direction.y, direction.x);
                Assert.That(LinearAttackArea.Contains(direction * 1.34f + side * .27f, direction, 1.35f, .55f), Is.True);
                Assert.That(LinearAttackArea.Contains(direction * 1.36f, direction, 1.35f, .55f), Is.False);
                Assert.That(LinearAttackArea.Contains(direction * .7f + side * .28f, direction, 1.35f, .55f), Is.False);
                Assert.That(LinearAttackArea.Contains(-direction * .1f, direction, 1.35f, .55f), Is.False);
                telegraph.Hide(); Assert.That(telegraph.GetComponentInChildren<LineRenderer>().enabled, Is.False);
            }
            finally { Object.DestroyImmediate(owner); }
        }
        [Test]
        public void AttackMotion_IsSmallSmoothAndNotRestartedByAnotherWeapon()
        {
            var actor = new GameObject("Attack Pose"); actor.AddComponent<SpriteRenderer>();
            try
            {
                var motion = actor.AddComponent<SpriteAttackMotion>(); motion.Perform(WeaponBehaviourType.SwordArc, Vector2.right);
                motion.Advance(.1f); var pose = motion.CurrentPose;
                Assert.That(motion.IsTrailVisible, Is.False);
                Assert.That(actor.GetComponentsInChildren<LineRenderer>().Length, Is.Zero, "Player body motion must not allocate a second cosmetic weapon trail.");
                motion.Perform(WeaponBehaviourType.BowProjectile, Vector2.up);
                Assert.That(motion.CurrentPose, Is.EqualTo(pose)); Assert.That(motion.AttackCount, Is.EqualTo(1));
                for (var i = 0; i < 24; i++) { motion.Advance(.01f); Assert.That(Mathf.Abs(motion.CurrentPose.x), Is.LessThanOrEqualTo(.036f)); Assert.That(Mathf.Abs(motion.CurrentPose.z), Is.LessThanOrEqualTo(2.01f * Mathf.Deg2Rad)); }
                Assert.That(motion.IsAnimating, Is.False); Assert.That(motion.CurrentPose, Is.EqualTo(Vector4.zero));
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
