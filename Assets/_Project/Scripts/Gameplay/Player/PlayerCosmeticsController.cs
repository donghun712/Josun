using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Weapons;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    [DefaultExecutionOrder(1900)]
    public sealed class PlayerCosmeticsController : MonoBehaviour
    {
        private ProfileSaveData selections;
        private CosmeticSkinLibrary library;
        private CombatSkinIndex visualIndex;
        private CosmeticSkinBinder binder;
        private string group, context, primary;
        private PlayerSpriteFacingVisual human;
        private NavalShipVisual ship;
        private PlayerArsenal arsenal;
        public int Revision { get; private set; }
        public string ActiveContext => context;
        public void Initialize(ProfileSaveData profile, string appearanceGroup, CosmeticSkinLibrary libraryOverride = null)
        {
            selections = profile; group = appearanceGroup; library = libraryOverride;
            visualIndex = libraryOverride == null ? CombatSkinIndex.Load() : null;
            human = GetComponent<PlayerSpriteFacingVisual>(); ship = GetComponent<NavalShipVisual>(); arsenal = GetComponent<PlayerArsenal>();
            Refresh();
        }
        private CosmeticSkinProfile VisualProfile(string skinGroup, string template)
        {
            if (string.IsNullOrEmpty(skinGroup)) return null;
            if (visualIndex != null && !visualIndex.HasVisualChanges(skinGroup, selections?.GetSelectedSkin(skinGroup)))
                return null;
            if (library == null) library = CosmeticSkinLibrary.Load();
            return library?.Selected(selections, skinGroup)?.ForTemplate(template);
        }
        public CosmeticSkinProfile WeaponProfile(string id) => VisualProfile(id, id);
        public void Refresh()
        {
            if (arsenal == null) arsenal = GetComponent<PlayerArsenal>();
            context = ship != null ? "character.yisunsin." + (ship.IsTurtle ? "turtle" : "panok") : group + (human != null && human.IsMounted ? ".mounted" : "");
            primary = arsenal == null ? "" : arsenal.PrimaryWeaponCosmeticId;
            var body = VisualProfile(group, context); var weapon = WeaponProfile(primary);
            if ((body != null && body.HasChanges) || (weapon != null && weapon.HasChanges))
            { if (binder == null) binder = gameObject.AddComponent<CosmeticSkinBinder>(); binder.BindLayers(body, weapon); }
            else if (binder != null) binder.Clear();
            Revision++;
        }
        private void LateUpdate()
        {
            if (group == null) return;
            var next = ship != null ? "character.yisunsin." + (ship.IsTurtle ? "turtle" : "panok") : group + (human != null && human.IsMounted ? ".mounted" : "");
            if (next != context || (arsenal != null && arsenal.PrimaryWeaponCosmeticId != primary)) Refresh();
        }
        public static void BindWeapon(GameObject visual, GameObject owner, string weaponId)
        {
            var controller = owner == null ? null : owner.GetComponent<PlayerCosmeticsController>();
            if (visual == null) return;
            if (controller == null) { visual.GetComponent<CosmeticWeaponVisualBinding>()?.Configure(null, weaponId); return; }
            var binding = visual.GetComponent<CosmeticWeaponVisualBinding>() ?? visual.AddComponent<CosmeticWeaponVisualBinding>();
            binding.Configure(controller, weaponId);
        }
    }
}
