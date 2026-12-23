using UnityEngine;
namespace Joseon.Gameplay.Player
{
    [DefaultExecutionOrder(1950)]
    public sealed class CosmeticWeaponVisualBinding : MonoBehaviour
    {
        private PlayerCosmeticsController owner;
        private string weaponId;
        private int revision = -1;
        private CosmeticSkinBinder binder;
        public string WeaponId => weaponId;
        public void Configure(PlayerCosmeticsController controller, string id)
        { if (owner == controller && weaponId == id && revision == (controller == null ? -1 : controller.Revision)) return; owner = controller; weaponId = id; Refresh(); }
        private void Refresh()
        {
            revision = owner == null ? -1 : owner.Revision;
            var profile = owner == null ? null : owner.WeaponProfile(weaponId);
            if (profile != null && profile.HasChanges)
            { if (binder == null) binder = gameObject.AddComponent<CosmeticSkinBinder>(); binder.BindLayers(null, profile); }
            else if (binder != null) binder.Clear();
            var ancestor = transform.parent == null ? null : transform.parent.GetComponentInParent<CosmeticSkinBinder>(); ancestor?.InvalidateHierarchy();
        }
        private void OnEnable() { revision = -1; if (owner != null) Refresh(); }
        private void LateUpdate() { if (owner != null && revision != owner.Revision) Refresh(); }
    }
}
