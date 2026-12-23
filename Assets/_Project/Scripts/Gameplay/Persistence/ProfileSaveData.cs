using System;
using System.Collections.Generic;
using Joseon.Gameplay.Run;
using UnityEngine;

namespace Joseon.Gameplay.Persistence
{
    [Serializable]
    public sealed class ProfileSaveData
    {
        public const int CurrentSchemaVersion = 11;

        [SerializeField] private int schemaVersion = CurrentSchemaVersion;
        [SerializeField] private int temporaryCurrency;
        [SerializeField] private int totalRuns;
        [SerializeField] private int totalClears;
        [SerializeField] private int bestKills;
        [SerializeField] private int bestLevel = 1;
        [SerializeField] private float longestSurvivalSeconds;
        [SerializeField] private int maxHealthUpgradeLevel;
        [SerializeField] private int moveSpeedUpgradeLevel;
        [SerializeField] private int attackPowerUpgradeLevel;
        [SerializeField] private int[] additionalUpgradeLevels = new int[5];
        [SerializeField] private List<string> clearedStageIds = new List<string>();
        [SerializeField] private int selectedCharacterIndex;
        [SerializeField] private int selectedStageIndex;
        [SerializeField] private int unlockedCharacterMask = 1;
        [SerializeField] private int collectibleMask;
        [SerializeField] private List<string> collectibleIds = new List<string>();
        [SerializeField] private List<string> weaponCollectibleIds = new List<string>();
        [SerializeField] private List<WeaponCollectionProgress> weaponCollectionProgress = new List<WeaponCollectionProgress>();
        [SerializeField] private int resolutionIndex = 2;
        [SerializeField] private bool fullScreen = true;
        [SerializeField] private int masterVolumeStep = 10;
        [SerializeField] private int languageIndex;
        [SerializeField] private bool reducedEffects;
        [SerializeField] private int minimapSize;
        public int MinimapSize => Mathf.Clamp(minimapSize,0,2);
        internal void SetMinimapSize(int size) => minimapSize=Mathf.Clamp(size,0,2);
        [SerializeField] private bool faintAlliedFields;
        internal const bool DefaultSparseDamageNumbers = true;
        [SerializeField] private bool sparseDamageNumbers = DefaultSparseDamageNumbers;
        public bool FaintAlliedFields => faintAlliedFields;
        public bool SparseDamageNumbers => sparseDamageNumbers;
        internal void SetCombatVisibility(bool faintFields, bool sparseNumbers)
        { faintAlliedFields = faintFields; sparseDamageNumbers = sparseNumbers; }
        [SerializeField] private List<CosmeticSkinSelection> cosmeticSkins = new List<CosmeticSkinSelection>();

        public string GetSelectedSkin(string group)
        { if (cosmeticSkins != null) foreach (var selection in cosmeticSkins) if (selection != null && selection.groupId == group) return selection.skinId; return string.Empty; }
        public void SetSelectedSkin(string group, string skin)
        {
            if (string.IsNullOrWhiteSpace(group)) throw new ArgumentException("A cosmetic group is required.");
            if (cosmeticSkins == null) cosmeticSkins = new List<CosmeticSkinSelection>();
            cosmeticSkins.RemoveAll(s => s == null || s.groupId == group);
            if (!string.IsNullOrWhiteSpace(skin)) cosmeticSkins.Add(new CosmeticSkinSelection(group, skin));
        }

        public int SchemaVersion => schemaVersion;
        public int TemporaryCurrency => temporaryCurrency;
        [SerializeField] private int claimedHonours;
        public bool HonourClaimed(int index) => index >= 0 && index < CampaignHonours.Count && (claimedHonours & (1 << index)) != 0;
        internal int ClaimHonours()
        {
            int reward = 0, mask = claimedHonours;
            for (int i = 0; i < CampaignHonours.Count; i++)
                if (!HonourClaimed(i) && CampaignHonours.Progress(this,i) >= CampaignHonours.Goal(i))
                { mask |= 1 << i; reward += CampaignHonours.Reward(i); }
            temporaryCurrency = checked(temporaryCurrency + reward);
            claimedHonours = mask;
            return reward;
        }
        public int TotalRuns => totalRuns;
        public int TotalClears => totalClears;
        public int BestKills => bestKills;
        public int BestLevel => bestLevel;
        public float LongestSurvivalSeconds => longestSurvivalSeconds;
        public int MaxHealthUpgradeLevel => maxHealthUpgradeLevel;
        public int MoveSpeedUpgradeLevel => moveSpeedUpgradeLevel;
        public int AttackPowerUpgradeLevel => attackPowerUpgradeLevel;
        public int SelectedCharacterIndex => selectedCharacterIndex;
        public int SelectedStageIndex => selectedStageIndex;
        public int CollectibleCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < TemporaryCollectibleCatalog.Count; i++)
                    if (HasCollectible(i)) count++;
                return count;
            }
        }
        public int ResolutionIndex => resolutionIndex;
        public int WeaponCollectibleCount
        {
            get { var count = 0; for (var i = 0; i < WeaponCollectionCatalog.Count; i++) if (HasWeaponCollectible(i)) count++; return count; }
        }
        public int TotalCollectibleCount => CollectibleCount + WeaponCollectibleCount;
        public bool FullScreen => fullScreen;
        public int MasterVolumeStep => masterVolumeStep;
        public int LanguageIndex => languageIndex;
        public bool ReducedEffects => reducedEffects;

        public void RecordRun(RunResult result, int currencyReward)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (currencyReward < 0) throw new ArgumentOutOfRangeException(nameof(currencyReward));

            temporaryCurrency = checked(temporaryCurrency + currencyReward);
            totalRuns = checked(totalRuns + 1);
            if (result.IsClear) totalClears = checked(totalClears + 1);
            bestKills = Math.Max(bestKills, result.Kills);
            bestLevel = Math.Max(bestLevel, result.Level);
            longestSurvivalSeconds = Math.Max(longestSurvivalSeconds, result.ElapsedSeconds);
        }

        public bool Normalize()
        {
            if (schemaVersion > CurrentSchemaVersion) return false;
            var previousVersion = schemaVersion;
            schemaVersion = CurrentSchemaVersion;
            temporaryCurrency = Math.Max(0, temporaryCurrency);
            totalRuns = Math.Max(0, totalRuns);
            totalClears = Math.Clamp(totalClears, 0, totalRuns);
            bestKills = Math.Max(0, bestKills);
            bestLevel = Math.Max(1, bestLevel);
            longestSurvivalSeconds = Math.Max(0f, longestSurvivalSeconds);
            maxHealthUpgradeLevel = Math.Clamp(maxHealthUpgradeLevel, 0, AccountUpgradeCatalog.MaximumLevel);
            moveSpeedUpgradeLevel = Math.Clamp(moveSpeedUpgradeLevel, 0, AccountUpgradeCatalog.MaximumLevel);
            attackPowerUpgradeLevel = Math.Clamp(attackPowerUpgradeLevel, 0, AccountUpgradeCatalog.MaximumLevel);
            if (additionalUpgradeLevels == null) additionalUpgradeLevels = new int[5];
            if (additionalUpgradeLevels.Length != 5) Array.Resize(ref additionalUpgradeLevels, 5);
            for (var i = 0; i < additionalUpgradeLevels.Length; i++)
                additionalUpgradeLevels[i] = Math.Clamp(additionalUpgradeLevels[i], 0, AccountUpgradeCatalog.MaximumLevel);
            if (clearedStageIds == null) clearedStageIds = new List<string>();
            var uniqueStages = new HashSet<string>();
            clearedStageIds.RemoveAll(id => string.IsNullOrWhiteSpace(id) || !uniqueStages.Add(id));
            if (HasStageCleared(TemporaryStageCatalog.GunnerUnlockClearIndex)) unlockedCharacterMask |= 1 << 3;
            if (previousVersion < 3)
            {
                unlockedCharacterMask |= 1;
                resolutionIndex = 2;
                fullScreen = true;
                masterVolumeStep = 10;
            }
            if (previousVersion < 4) selectedStageIndex = 0;
            if (previousVersion < 5) languageIndex = 0;
            if (previousVersion < 6) reducedEffects = false;
            unlockedCharacterMask &= (1 << TemporaryCharacterCatalog.Count) - 1;
            unlockedCharacterMask |= 1;
            if (!IsCharacterUnlocked(selectedCharacterIndex)) selectedCharacterIndex = 0;
            selectedStageIndex = Math.Clamp(selectedStageIndex, 0, TemporaryStageCatalog.Count - 1);
            if (!IsStageUnlocked(selectedStageIndex)) selectedStageIndex = 2;
            if (collectibleIds == null) collectibleIds = new List<string>();
            if (previousVersion < 7)
            {
                // The old prototype had exactly three bit-mask collectibles.
                for (var i = 0; i < 3; i++)
                    if ((collectibleMask & (1 << i)) != 0) TryAwardCollectible(i);
            }
            collectibleMask = 0;
            var uniqueIds = new HashSet<string>();
            collectibleIds.RemoveAll(id => string.IsNullOrWhiteSpace(id) || !uniqueIds.Add(id));
            // Existing saves receive only the four weapons tied to already-unlocked characters.
            if (weaponCollectibleIds == null) weaponCollectibleIds = new List<string>();
            var uniqueWeaponIds = new HashSet<string>();
            weaponCollectibleIds.RemoveAll(id => string.IsNullOrWhiteSpace(id) || !uniqueWeaponIds.Add(id));
            AwardUnlockedCharacterWeapons();
            if (weaponCollectionProgress == null) weaponCollectionProgress = new List<WeaponCollectionProgress>();
            var mergedProgress = new Dictionary<string, WeaponCollectionProgress>(StringComparer.Ordinal);
            foreach (var entry in weaponCollectionProgress)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.weaponId)) continue;
                if (!mergedProgress.TryGetValue(entry.weaponId, out var combined))
                    mergedProgress.Add(entry.weaponId, combined = new WeaponCollectionProgress { weaponId = entry.weaponId });
                if (entry.runIds == null) continue;
                foreach (var runId in entry.runIds)
                    if (!string.IsNullOrWhiteSpace(runId) && combined.runIds.Count < WeaponCollectionRules.RequiredRuns && !combined.runIds.Contains(runId))
                        combined.runIds.Add(runId);
            }
            weaponCollectionProgress = new List<WeaponCollectionProgress>(mergedProgress.Values);
            foreach (var entry in weaponCollectionProgress)
                if (entry.runIds.Count >= WeaponCollectionRules.RequiredRuns) TryAwardWeaponCollectible(entry.weaponId);
            resolutionIndex = Math.Clamp(resolutionIndex, 0, TemporaryDisplaySettings.ResolutionCount - 1);
            masterVolumeStep = Math.Clamp(masterVolumeStep, 0, 10);
            languageIndex = Math.Clamp(languageIndex, 0, TemporaryLanguageSettings.Count - 1);
            if (cosmeticSkins == null) cosmeticSkins = new List<CosmeticSkinSelection>();
            var cosmeticGroups = new HashSet<string>();
            cosmeticSkins.RemoveAll(s => s == null || string.IsNullOrWhiteSpace(s.groupId) || string.IsNullOrWhiteSpace(s.skinId) || !cosmeticGroups.Add(s.groupId));
            return true;
        }

        public bool IsCharacterUnlocked(int index) =>
            index >= 0 && index < TemporaryCharacterCatalog.Count && (unlockedCharacterMask & (1 << index)) != 0;

        public bool HasCollectible(int index) =>
            index >= 0 && index < TemporaryCollectibleCatalog.Count && collectibleIds != null &&
            collectibleIds.Contains(NationalTreasureCatalog.Get(index).id);

        public bool TryAwardCollectible(int index)
        {
            if (index < 0 || index >= TemporaryCollectibleCatalog.Count || HasCollectible(index)) return false;
            if (collectibleIds == null) collectibleIds = new List<string>();
            collectibleIds.Add(NationalTreasureCatalog.Get(index).id);
            return true;
        }

        public bool HasWeaponCollectible(int index) => index >= 0 && index < WeaponCollectionCatalog.Count &&
            weaponCollectibleIds != null && weaponCollectibleIds.Contains(WeaponCollectionCatalog.Get(index).id);
        public bool HasWeaponCollectible(string id) => WeaponCollectionCatalog.TryGetIndex(id, out var index) && HasWeaponCollectible(index);
        public bool TryAwardWeaponCollectible(string id)
        {
            if (!WeaponCollectionCatalog.TryGetIndex(id, out var index) || HasWeaponCollectible(index)) return false;
            if (weaponCollectibleIds == null) weaponCollectibleIds = new List<string>();
            weaponCollectibleIds.Add(id); return true;
        }

        public int WeaponAcquisitionCount(string id)
        {
            if (weaponCollectionProgress != null) foreach (var entry in weaponCollectionProgress)
                if (entry != null && entry.weaponId == id) return Math.Min(WeaponCollectionRules.RequiredRuns, entry.runIds?.Count ?? 0);
            return 0;
        }

        public bool RecordWeaponAcquisition(string id, string runId)
        {
            if (string.IsNullOrWhiteSpace(runId) || WeaponCollectionRules.CharacterIndex(id) >= 0 ||
                !WeaponCollectionCatalog.TryGetIndex(id, out _) || HasWeaponCollectible(id)) return false;
            if (weaponCollectionProgress == null) weaponCollectionProgress = new List<WeaponCollectionProgress>();
            var entry = weaponCollectionProgress.Find(e => e != null && e.weaponId == id);
            if (entry == null) { entry = new WeaponCollectionProgress { weaponId = id }; weaponCollectionProgress.Add(entry); }
            if (entry.runIds.Contains(runId)) return false;
            entry.runIds.Add(runId);
            if (entry.runIds.Count >= WeaponCollectionRules.RequiredRuns) TryAwardWeaponCollectible(id);
            return true;
        }

        private void AwardUnlockedCharacterWeapons()
        {
            if (weaponCollectibleIds == null) weaponCollectibleIds = new List<string>();
            for (var i = 0; i < TemporaryCharacterCatalog.Count; i++)
                if (IsCharacterUnlocked(i))
                {
                    var id = TemporaryCharacterCatalog.Get(i).StartingWeaponId;
                    if (!weaponCollectibleIds.Contains(id)) weaponCollectibleIds.Add(id);
                }
        }

        internal void AddCurrency(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            temporaryCurrency = checked(temporaryCurrency + amount);
        }

        internal void SelectCharacter(int index)
        {
            if (!IsCharacterUnlocked(index)) throw new InvalidOperationException("Character is locked.");
            selectedCharacterIndex = index;
        }

        internal void SelectStage(int index)
        {
            if (index < 0 || index >= TemporaryStageCatalog.Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (!IsStageUnlocked(index)) throw new InvalidOperationException("Stage is locked.");
            selectedStageIndex = index;
        }

        public bool HasStageCleared(int index) => index >= 0 && index < TemporaryStageCatalog.Count &&
            clearedStageIds != null && clearedStageIds.Contains(TemporaryStageCatalog.Id(index));

        public bool IsStageUnlocked(int index) => index >= 0 && index < TemporaryStageCatalog.Count &&
            (index <= 2 || HasStageCleared(index - 1));

        internal void RecordStageClear(int index)
        {
            if (!IsStageUnlocked(index)) throw new InvalidOperationException("Cannot clear a locked stage.");
            if (!HasStageCleared(index)) clearedStageIds.Add(TemporaryStageCatalog.Id(index));
            if (index == TemporaryStageCatalog.GunnerUnlockClearIndex) unlockedCharacterMask |= 1 << 3;
            AwardUnlockedCharacterWeapons();
        }

        internal bool TrySpendCurrency(int amount)
        {
            if (amount < 0 || temporaryCurrency < amount) return false;
            temporaryCurrency -= amount;
            return true;
        }

        internal bool TryUnlockAndSelectCharacter(int index, int cost)
        {
            if (index < 0 || index >= TemporaryCharacterCatalog.Count || cost < 0 || temporaryCurrency < cost) return false;
            temporaryCurrency -= cost;
            unlockedCharacterMask |= 1 << index;
            AwardUnlockedCharacterWeapons();
            selectedCharacterIndex = index;
            return true;
        }

        internal void SetResolutionIndex(int index) =>
            resolutionIndex = Math.Clamp(index, 0, TemporaryDisplaySettings.ResolutionCount - 1);

        internal void SetFullScreen(bool value) => fullScreen = value;

        internal void SetMasterVolumeStep(int step) => masterVolumeStep = Math.Clamp(step, 0, 10);

        internal void SetLanguageIndex(int index) =>
            languageIndex = Math.Clamp(index, 0, TemporaryLanguageSettings.Count - 1);

        internal void SetReducedEffects(bool value) => reducedEffects = value;

        public int GetUpgradeLevel(AccountUpgradeType type) => type switch
        {
            AccountUpgradeType.MaxHealth => maxHealthUpgradeLevel,
            AccountUpgradeType.MoveSpeed => moveSpeedUpgradeLevel,
            AccountUpgradeType.AttackPower => attackPowerUpgradeLevel,
            _ when (int)type >= 3 && (int)type < AccountUpgradeCatalog.Count => additionalUpgradeLevels[(int)type - 3],
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

        internal bool TryPurchaseUpgrade(AccountUpgradeType type, int cost)
        {
            if (cost < 0 || temporaryCurrency < cost) return false;
            var currentLevel = GetUpgradeLevel(type);
            if (currentLevel >= AccountUpgradeCatalog.MaximumLevel) return false;

            temporaryCurrency -= cost;
            switch (type)
            {
                case AccountUpgradeType.MaxHealth:
                    maxHealthUpgradeLevel++;
                    break;
                case AccountUpgradeType.MoveSpeed:
                    moveSpeedUpgradeLevel++;
                    break;
                case AccountUpgradeType.AttackPower:
                    attackPowerUpgradeLevel++;
                    break;
                default:
                    additionalUpgradeLevels[(int)type - 3]++;
                    break;
            }
            return true;
        }
    }
}
