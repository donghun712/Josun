using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class InterfaceMotionRevisionTests
    {
        [Test] public void EveryWeaponEvolutionAndPassiveHasCachedIcon()
        {
            var definitions = AssetDatabase.FindAssets("t:WeaponData", new[] { "Assets/_Project/Data/Prototype" })
                .Select(g => (Joseon.Core.Content.ContentDefinition)AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                .Concat(AssetDatabase.FindAssets("t:PassiveData", new[] { "Assets/_Project/Data/Prototype" })
                    .Select(g => (Joseon.Core.Content.ContentDefinition)AssetDatabase.LoadAssetAtPath<PassiveData>(AssetDatabase.GUIDToAssetPath(g)))).ToArray();
            Assert.That(definitions.Length, Is.EqualTo(38));
            foreach (var definition in definitions)
            {
                var icon = PrototypeItemIcons.Get(definition.Id.Value);
                Assert.That(icon, Is.Not.Null, definition.Id.Value);
                Assert.That(PrototypeItemIcons.Get(definition.Id.Value), Is.SameAs(icon));
            }
            Assert.That(definitions.Select(d => PrototypeItemIcons.Get(d.Id.Value)).Distinct().Count(), Is.EqualTo(37), "Royal Decree still shares its base icon; Hwacha has its own cart icon.");
            Assert.That(PrototypeItemIcons.Get("weapon.coins.evolved"), Is.Not.SameAs(PrototypeItemIcons.Get("weapon.coins")));
        }
        [Test] public void RevisedPassiveImagesMatchCatalogAndLuckIsNotCurrency()
        {
            Assert.That(PrototypeItemIcons.Get("passive.attack_power"), Is.SameAs(Resources.Load<Texture2D>(HistoricalItemIconCatalog.ResourceRoot + "AttackPower")));
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Passive_AttackPower"), Is.Not.Null, "Legacy source remains recoverable.");
            Assert.That(PrototypeItemIcons.Get("passive.luck"), Is.Not.SameAs(PrototypeItemIcons.Get("passive.currency_gain")));
            Assert.That(PrototypeItemIcons.Get("passive.area"), Is.Not.SameAs(PrototypeItemIcons.Get("passive.magnetism")));
        }
        [Test] public void SuppliedWalkRowsUseActualAlphaGapsRatherThanEqualThirds()
        {
            for(var index=0;index<4;index++)
            {
                var frames=Resources.LoadAll<Sprite>(TemporaryCharacterCatalog.Get(index).WalkSheetResourcePath);
                var front=frames.Single(s=>s.name=="front_0"); var side=frames.Single(s=>s.name=="side_0"); var back=frames.Single(s=>s.name=="back_0");
                Assert.That(front.rect.yMin, Is.GreaterThan(side.rect.yMax));
                Assert.That(side.rect.yMin, Is.GreaterThan(back.rect.yMax));
                Assert.That(new[]{front.rect.height,side.rect.height,back.rect.height}.Distinct().Count(), Is.GreaterThan(1));
                foreach(var frame in frames) Assert.That(frame.pivot.x/frame.rect.width, Is.InRange(.3f,.85f));
            }
        }
        [Test] public void AccountUpgradeIconsMatchStats()
        {
            Assert.That(PrototypeItemIcons.AccountId((int)AccountUpgradeType.MaxHealth), Is.EqualTo("passive.vitality"));
            Assert.That(PrototypeItemIcons.AccountId((int)AccountUpgradeType.PickupRadius), Is.EqualTo("passive.magnetism"));
            foreach (var i in Enumerable.Range(0, 8)) Assert.That(PrototypeItemIcons.Get(PrototypeItemIcons.AccountId(i)), Is.Not.Null);
        }
        [TestCase(1280,720)] [TestCase(1600,900)] [TestCase(1920,1080)]
        public void UpgradeCardsKeepIconsAndTextInsideScreen(int width, int height)
        {
            var screen = new Rect(0,0,width,height); var previous = new Rect();
            for (var i = 0; i < 3; i++)
            {
                var rect = CombatPrototypeHud.UpgradeCardRect(new Vector2(width,height), i);
                Assert.That(screen.Contains(rect.min) && screen.Contains(rect.max), Is.True);
                Assert.That(rect.height, Is.GreaterThanOrEqualTo(205));
                Assert.That(rect.width, Is.GreaterThan(240));
                if (i > 0) Assert.That(rect.Overlaps(previous), Is.False);
                previous = rect;
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void SuppliedCharacterUsesContinuousGaitWithoutTextureGhosting(int index)
        {
            var actor = CreatePlayer(index);
            try
            {
                var visual = actor.GetComponent<PlayerSpriteFacingVisual>(); var renderer = actor.GetComponent<SpriteRenderer>();
                var original = renderer.sprite; visual.AdvanceGait(.25f, .1f); visual.ApplyFacing();
                Assert.That(renderer.sprite, Is.SameAs(original));
                Assert.That(renderer.sprite.vertices.Length, Is.EqualTo(4));
                var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
                Assert.That(block.GetFloat("_FrameBlend"), Is.EqualTo(1));
                Assert.That(block.GetVector("_Gait").y, Is.GreaterThan(0));
                Assert.That(block.GetVector("_GaitRect").z,
                    Is.EqualTo(renderer.sprite.rect.width / renderer.sprite.texture.width).Within(.0001f));
                Assert.That(renderer.bounds.size.y, Is.EqualTo(1.15f).Within(.001f));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test] public void GaitDistancePartitionIsIndependentOfFrameRate()
        {
            var a = CreatePlayer(0); var b = CreatePlayer(0);
            try
            {
                var va = a.GetComponent<PlayerSpriteFacingVisual>(); var vb = b.GetComponent<PlayerSpriteFacingVisual>();
                for (var i=0;i<60;i++) va.AdvanceGait(3f/60,1f/60);
                for (var i=0;i<120;i++) vb.AdvanceGait(3f/120,1f/120);
                Assert.That(va.GaitPhase, Is.EqualTo(vb.GaitPhase).Within(.0001f));
            }
            finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
        }
        [Test] public void BlockedMovementStopsAndPauseFreezesGait()
        {
            var actor = CreatePlayer(0);
            try
            {
                var v = actor.GetComponent<PlayerSpriteFacingVisual>(); v.AdvanceGait(.25f,.1f); var phase=v.GaitPhase; var weight=v.GaitWeight;
                v.AdvanceGait(1f,0f); Assert.That(v.GaitPhase, Is.EqualTo(phase)); Assert.That(v.GaitWeight, Is.EqualTo(weight));
                v.AdvanceGait(0f,.2f); Assert.That(v.GaitWeight, Is.Zero); Assert.That(v.GaitPhase, Is.EqualTo(phase));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test] public void DiagonalReversalAndRestartUseTheNewTravelDirection()
        {
            var actor=CreatePlayer(0);
            try
            {
                var facing=actor.GetComponent<PlayerFacing>();
                var visual=actor.GetComponent<PlayerSpriteFacingVisual>();
                facing.SetFromMovement(Vector2.down); visual.ApplyFacing();
                facing.SetFromMovement(new Vector2(1,1)); visual.ApplyFacing();
                Assert.That(visual.CurrentDirection, Is.EqualTo(PlayerVisualDirection.Back));
                facing.SetFromMovement(new Vector2(-1,-1)); visual.ApplyFacing();
                Assert.That(visual.CurrentDirection, Is.EqualTo(PlayerVisualDirection.Front));
                visual.AdvanceGait(.25f,.1f);
                visual.AdvanceGait(0,.3f);
                visual.AdvanceGait(.001f,.016f);
                Assert.That(visual.GaitPhase, Is.LessThan(.01f));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test] public void DiagonalHysteresisPreservesDirectionAndCorrectFlip()
        {
            var actor=CreatePlayer(0);
            try
            {
                var facing=actor.GetComponent<PlayerFacing>(); var visual=actor.GetComponent<PlayerSpriteFacingVisual>();
                facing.SetFromMovement(Vector2.right); visual.ApplyFacing();
                facing.SetFromMovement(new Vector2(.69f,.71f)); visual.ApplyFacing(); Assert.That(visual.CurrentDirection, Is.EqualTo(PlayerVisualDirection.Side));
                facing.SetFromMovement(new Vector2(-.71f,.69f)); visual.ApplyFacing(); Assert.That(visual.IsFacingLeft, Is.True);
                facing.SetFromMovement(Vector2.up); visual.ApplyFacing(); Assert.That(visual.CurrentDirection, Is.EqualTo(PlayerVisualDirection.Back));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test] public void QuitCancelRestoresPreviousPauseState()
        {
            var actor=new GameObject("Quit Test"); var dialog=actor.AddComponent<PrototypeExitDialog>(); var original=Time.timeScale;
            try { foreach(var scale in new[]{1f,0f}) { Time.timeScale=scale; dialog.Open(); Assert.That(PrototypeExitDialog.IsOpen, Is.True); Assert.That(Time.timeScale, Is.Zero); dialog.Cancel(); Assert.That(Time.timeScale, Is.EqualTo(scale)); } }
            finally { Object.DestroyImmediate(actor); Time.timeScale=original; }
        }
        [Test] public void FailedQuitSaveKeepsConfirmationOpenForRetry()
        {
            var actor=new GameObject("Quit Retry Test"); var dialog=actor.AddComponent<PrototypeExitDialog>(); var original=Time.timeScale; var saved=false;
            try { dialog.Open(()=>saved); Assert.That(dialog.TryPrepareQuit(), Is.False); Assert.That(PrototypeExitDialog.IsOpen, Is.True); saved=true; Assert.That(dialog.TryPrepareQuit(), Is.True); dialog.Cancel(); }
            finally { Object.DestroyImmediate(actor); Time.timeScale=original; }
        }
        private static GameObject CreatePlayer(int index)
        {
            var actor=new GameObject("Continuous Gait Test"); actor.AddComponent<SpriteRenderer>();
            actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(TemporaryCharacterCatalog.Get(index).SpriteResourcePath), Color.white,1.15f,10);
            actor.AddComponent<PlayerFacing>(); actor.AddComponent<PlayerSpriteFacingVisual>().Initialize(Resources.LoadAll<Sprite>(TemporaryCharacterCatalog.Get(index).WalkSheetResourcePath));
            return actor;
        }
    }
}
