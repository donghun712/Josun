using System;

namespace Joseon.Gameplay.Persistence
{
    [Serializable] public sealed class CosmeticSkinSelection
    {
        public string groupId, skinId;
        public CosmeticSkinSelection(string group, string skin) { groupId = group; skinId = skin; }
    }
}
