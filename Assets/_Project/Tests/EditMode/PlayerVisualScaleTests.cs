using System.IO;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class PlayerVisualScaleTests
    {
        [Test] public void DesktopInputConfiguration_EnablesNewInputSystem()
        {
            StringAssert.Contains("activeInputHandler: 2", File.ReadAllText("ProjectSettings/ProjectSettings.asset"));
            Assert.That(Resources.Load<Shader>("ProductionArt/AttackMotion"), Is.Not.Null);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void SuppliedWalkFrames_AreNormalizedWithoutChangingSourceOrActorScale(int index)
        {
            var actor = new GameObject("Scale Test");
            try
            {
                actor.AddComponent<SpriteRenderer>();
                actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(TemporaryCharacterCatalog.Get(index).SpriteResourcePath), Color.white, 1.15f, 10);
                var renderer = actor.GetComponent<SpriteRenderer>(); var scale = actor.transform.localScale;
                actor.AddComponent<PlayerFacing>(); var visual = actor.AddComponent<PlayerSpriteFacingVisual>();
                var originalFrames = Resources.LoadAll<Sprite>(TemporaryCharacterCatalog.Get(index).WalkSheetResourcePath);
                var originalPpu = originalFrames[0].pixelsPerUnit;
                visual.Initialize(originalFrames);
                foreach (var direction in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
                {
                    actor.GetComponent<PlayerFacing>().SetFromMovement(direction); visual.ApplyFacing();
                    Assert.That(renderer.bounds.size.y, Is.EqualTo(1.15f).Within(.001f));
                    Assert.That(actor.transform.localScale, Is.EqualTo(scale));
                }
                Assert.That(originalFrames[0].pixelsPerUnit, Is.EqualTo(originalPpu));
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
