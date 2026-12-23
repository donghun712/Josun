using UnityEngine;
namespace Joseon.Gameplay.Player
{
    [ExecuteAlways]
    public sealed class CosmeticHierarchyRelay : MonoBehaviour
    {
        public CosmeticSkinBinder Owner { private get; set; }
        private void OnTransformChildrenChanged() { if (Owner != null) Owner.InvalidateHierarchy(); }
    }
}
