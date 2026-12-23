namespace Joseon.Gameplay.Persistence
{
    public static class WeaponUnlockRules
    {
        // Same campaign milestone as the gunner. Preserve earned legacy gunner unlocks.
        public static bool IsUnlocked(ProfileSaveData profile, string weaponId)
        {
            if (weaponId != "weapon.matchlock" && weaponId != "weapon.explosive" &&
                weaponId != "weapon.matchlock.evolved" && weaponId != "weapon.explosive.evolved") return true;
            return profile != null && (profile.HasStageCleared(TemporaryStageCatalog.GunnerUnlockClearIndex) || profile.IsCharacterUnlocked(3));
        }
    }
}
