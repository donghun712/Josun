using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class SkinIntegrationPlayModeTests
    {
        private string previousPath, path;
        private readonly List<Object> owned = new List<Object>();
        private CosmeticSkinLibrary library;
        private ProfileSaveData selections;
        [SetUp] public void Setup()
        {
            previousPath = ProfileSaveService.EditorTestSavePath; BalanceTestSession.End();
            path = Path.Combine(Path.GetTempPath(), "JoseonSkinIntegrationQA", System.Guid.NewGuid().ToString("N"), "profile.json");
            ProfileSaveService.EditorTestSavePath = path; ProfileSaveService.CreateDefault().Save(new ProfileSaveData());
            library = ScriptableObject.CreateInstance<CosmeticSkinLibrary>(); owned.Add(library); selections = new ProfileSaveData();
            library.Configure(CosmeticSkinLibrary.Load().Skins);
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = 1; BalanceTestSession.End(); yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            foreach (var value in owned) if (value != null) Object.Destroy(value); owned.Clear();
            ProfileSaveService.EditorTestSavePath = previousPath;
        }
        private void AddSkin(string group, string rendererPrefix)
        {
            var original = library.Skins.Single(s => s.GroupId == group && s.IsDefault); var skin = ScriptableObject.CreateInstance<CosmeticSkinDefinition>(); owned.Add(skin);
            var profiles = original.Profiles.Select(p => {
                var copy = ScriptableObject.CreateInstance<CosmeticSkinProfile>(); owned.Add(copy);
                var prefixes = p.Template.TintRendererPrefixes.Where(s => s.StartsWith(rendererPrefix)).ToArray();
                copy.Configure(p.Template, null, prefixes.Select(s => new CosmeticRendererTint { rendererPrefix = s, tint = new Color(.7f, .8f, 1, 1) }).ToArray()); return copy;
            }).ToArray();
            skin.Configure("qa.skin." + group, "QA", group, false, profiles); library.Configure(library.Skins.Concat(new[] { skin }).ToArray()); library.Validate();
            selections.SetSelectedSkin(group, skin.Id);
        }
        private IEnumerator Start(bool naval = false, int index = 0)
        { BalanceTestSession.Begin(index, naval); Time.timeScale = 1; yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null; }
        private PlayerCosmeticsController Attach(string group)
        {
            var actor = Object.FindFirstObjectByType<PlayerProgression>().gameObject; var cosmetics = actor.GetComponent<PlayerCosmeticsController>();
            cosmetics.Initialize(selections, group, library); return cosmetics;
        }
        [UnityTest] public IEnumerator MenuSelectionSavesCharacterAndWeaponSeparatelyAndPreservesCurrencyAndCollections()
        {
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":10,\"temporaryCurrency\":321}"); profile.TryAwardWeaponCollectible("weapon.bow");
            ProfileSaveService.CreateDefault().Save(profile);
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            var ui = Object.FindFirstObjectByType<PrototypeFrontendController>(); ui.ShowSkins();
            var body = CosmeticSkinLibrary.Load().Skins.Single(s => s.GroupId == "character.sword" && s.IsDefault);
            var weapon = CosmeticSkinLibrary.Load().Skins.Single(s => s.GroupId == "weapon.sword" && s.IsDefault);
            Assert.That(ui.TrySelectSkin(body.GroupId, body.Id), Is.True); Assert.That(ui.TrySelectSkin(weapon.GroupId, weapon.Id), Is.True);
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            var loaded = Object.FindFirstObjectByType<PrototypeFrontendController>().Profile;
            Assert.That(loaded.GetSelectedSkin(body.GroupId), Is.EqualTo(body.Id)); Assert.That(loaded.GetSelectedSkin(weapon.GroupId), Is.EqualTo(weapon.Id));
            Assert.That(loaded.TemporaryCurrency, Is.EqualTo(321)); Assert.That(loaded.HasWeaponCollectible("weapon.bow"), Is.True);
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest] public IEnumerator SelectedCostumeSurvivesMountedTransitionWithoutChangingHitboxOrStatistics()
        {
            AddSkin("character.sword", "Player Motion");
            // Mounted skins use independent authored poses of the same selected definition.
            var mountedProfile = library.Selected(selections, "character.sword").ForTemplate("character.sword.mounted");
            mountedProfile.Configure(mountedProfile.Template, null, new[] { new CosmeticRendererTint { rendererPrefix = "Mounted rider", tint = new Color(.7f, .8f, 1, 1) } });
            yield return Start(); var c = Attach("character.sword"); var actor = c.gameObject;
            var radius = actor.GetComponent<CircleCollider2D>().radius; var hp = actor.GetComponent<Health>().MaxHealth; var speed = actor.GetComponent<PlayerMotor>().MoveSpeed;
            yield return null; actor.GetComponent<PlayerSpriteFacingVisual>().Mount(); yield return null; yield return null;
            Assert.That(c.ActiveContext, Is.EqualTo("character.sword.mounted"));
            Assert.That(actor.GetComponent<CircleCollider2D>().radius, Is.EqualTo(radius)); Assert.That(actor.GetComponent<Health>().MaxHealth, Is.EqualTo(hp));
            Assert.That(actor.GetComponent<PlayerMotor>().MoveSpeed, Is.EqualTo(speed)); LogAssert.NoUnexpectedReceived();
        }
        [UnityTest] public IEnumerator PooledAreaAndBowProjectilesReceiveTheirOwnWeaponSkinsAgainAfterReuse()
        {
            AddSkin("weapon.fire", "Flame "); AddSkin("weapon.bow", "Melee");
            // A texture override is a real arrow skin, not a body attack override.
            var bowProfile = library.Selected(selections, "weapon.bow").ForTemplate("weapon.bow");
            var arrow = bowProfile.Template.TextureSlots.Single(s => s.role == "projectile.sprite");
            bowProfile.Configure(bowProfile.Template, new[] { new CosmeticTextureReplacement { source = arrow.source, replacement = arrow.source, runtimeTextureName = arrow.runtimeTextureName } });
            yield return Start(false, 2); var c = Attach("character.bow"); var actor = c.gameObject; var arsenal = actor.GetComponent<PlayerArsenal>();
            Assert.That(arsenal.AcquireOrUpgrade(new Joseon.Core.Content.ContentId("weapon.fire"), true), Is.True);
            var area = actor.GetComponent<AreaWeapon>(); var effect = area.FireImmediate(); yield return null;
            Assert.That(effect.GetComponent<CosmeticWeaponVisualBinding>().WeaponId, Is.EqualTo("weapon.fire"));
            Assert.That(effect.GetComponent<CosmeticSkinBinder>().Profile, Is.SameAs(c.WeaponProfile("weapon.fire")));
            area.CancelAllEffects(); var again = area.FireImmediate(); yield return null;
            Assert.That(again.GetComponent<CosmeticSkinBinder>().Profile, Is.SameAs(c.WeaponProfile("weapon.fire")));
            actor.GetComponent<BowProjectileWeapon>().Fire(); yield return null;
            var projectile = Object.FindObjectsByType<ArrowProjectile>(FindObjectsSortMode.None).First(p => p.IsActiveShot);
            Assert.That(projectile.GetComponent<CosmeticWeaponVisualBinding>().WeaponId, Is.EqualTo("weapon.bow"));
            Assert.That(projectile.GetComponent<CosmeticSkinBinder>().Profile, Is.SameAs(bowProfile)); LogAssert.NoUnexpectedReceived();
        }
        [UnityTest] public IEnumerator PanokToTurtleKeepsSelectedSkinFamilyAndDistinctFlameEffects()
        {
            AddSkin("character.yisunsin", "Ship hull"); AddSkin("weapon.naval.flame", "Mouth flame ");
            yield return Start(true); var c = Attach("character.yisunsin"); var actor = c.gameObject;
            var ship = actor.GetComponent<NavalShipVisual>(); var radius = actor.GetComponent<CircleCollider2D>().radius;
            ship.SetTurtle(); yield return new WaitForSecondsRealtime(.2f); yield return null;
            Assert.That(c.ActiveContext, Is.EqualTo("character.yisunsin.turtle"));
            var flame = actor.AddComponent<NavalWeapon>(); flame.Initialize(BalanceTestSession.Stage.ShipInnateWeapon);
            var tongue = actor.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == "Mouth flame 0");
            Assert.That(tongue.GetComponent<CosmeticWeaponVisualBinding>().WeaponId, Is.EqualTo("weapon.naval.flame"));
            Assert.That(actor.GetComponent<CircleCollider2D>().radius, Is.EqualTo(radius)); LogAssert.NoUnexpectedReceived();
        }
    }
}
