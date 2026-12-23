using System;
using UnityEngine;

namespace Joseon.Gameplay.Persistence
{
    public readonly struct TemporaryStageDefinition
    {
        public TemporaryStageDefinition(int index, string title, string description, int durationSeconds)
        {
            Index = index;
            Title = Joseon.Gameplay.Prototype.ContentDisplayNames.Clean(title);
            Description = Joseon.Gameplay.Prototype.ContentDisplayNames.Clean(description);
            DurationSeconds = durationSeconds;
        }

        public int Index { get; }
        public string Title { get; }
        public string Description { get; }
        public int DurationSeconds { get; }
    }

    public static class TemporaryStageCatalog
    {
        public const int ChapterCount = 6;
        public const int StagesPerChapter = 5;
        public const int Count = 2 + ChapterCount * StagesPerChapter;
        public const int GunnerUnlockClearIndex = 16; // Chapter 3-5: entry to chapter 4.

        public static bool IsCampaign(int index) => index >= 2 && index < Count;
        public static int Chapter(int index) => IsCampaign(index) ? (index - 2) / StagesPerChapter + 1 : 0;
        public static int StageNumber(int index) => IsCampaign(index) ? (index - 2) % StagesPerChapter + 1 : 0;
        public static string Id(int index) => index switch
        {
            0 => "stage.prototype.combat",
            1 => "stage.prototype.tutorial",
            _ when IsCampaign(index) => $"stage.chapter{Chapter(index):00}.{StageNumber(index):00}",
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };

        public static TemporaryStageDefinition Get(int index) => index switch
        {
            0 => new TemporaryStageDefinition(0, "임시 10분 전투", "10개 구간과 중간/최종 보스를 확인합니다.", 600),
            1 => new TemporaryStageDefinition(1, "위화도 회군 · 튜토리얼", "명나라 추격병 2분 버티기 후 고려 군사 100명을 처치합니다.", 120),
            _ when IsCampaign(index) => new TemporaryStageDefinition(index,
                Joseon.Gameplay.Stage.CampaignStageCatalog.Get(index).Title,
                Joseon.Gameplay.Stage.CampaignStageCatalog.Get(index).Description, 600),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }

    public readonly struct TemporaryCharacterDefinition
    {
        public TemporaryCharacterDefinition(int index, string spriteResourcePath, string walkSheetResourcePath, string startingWeaponId, int unlockCost, float healthBonus,
            float moveMultiplier, float attackMultiplier)
        {
            Index = index;
            SpriteResourcePath = spriteResourcePath;
            WalkSheetResourcePath = walkSheetResourcePath;
            StartingWeaponId = startingWeaponId;
            UnlockCost = unlockCost;
            HealthBonus = healthBonus;
            MoveMultiplier = moveMultiplier;
            AttackMultiplier = attackMultiplier;
        }

        public int Index { get; }
        public string SpriteResourcePath { get; }
        public string WalkSheetResourcePath { get; }
        // User-enabled test cycle; other characters retain their existing directional gait.
        public string SideWalkResourcePath => Index == 0 ? "PrototypeArt/Player_Sword_SideWalk_Test_v4"
            : "PlayerMotion/Player_" + new[] { "Sword", "Spear", "Bow", "Rifle" }[Index] + "_SideWalk_v6";
        public string StartingWeaponId { get; }
        public int UnlockCost { get; }
        public float HealthBonus { get; }
        public float MoveMultiplier { get; }
        public float AttackMultiplier { get; }
        public string StartingPassiveId => Index switch
        {
            0 => "passive.attack_power", 1 => "passive.area", 2 => "passive.attack_speed", _ => "passive.magnetism"
        };
    }

    public static class TemporaryCharacterCatalog
    {
        public const int Count = 4;

        public static TemporaryCharacterDefinition Get(int index) => index switch
        {
            0 => new TemporaryCharacterDefinition(0, "PrototypeArt/Player_Sword_HandleTassel_v2", "PrototypeArt/Player_Sword_WalkSheet_HandleTassel_v3", "weapon.sword", 0, 0f, 1f, 1f),
            1 => new TemporaryCharacterDefinition(1, "PrototypeArt/Player_Spear", "PrototypeArt/Player_Spear_WalkSheet_v1", "weapon.spear", 50, 20f, 0.95f, 1.05f),
            2 => new TemporaryCharacterDefinition(2, "PrototypeArt/Player_Bow", "PrototypeArt/Player_Bow_WalkSheet_v1", "weapon.bow", 75, -5f, 1.08f, 1.06f),
            3 => new TemporaryCharacterDefinition(3, "PrototypeArt/Player_Rifle", "PrototypeArt/Player_Rifle_WalkSheet_v1", "weapon.matchlock", 100, -10f, 1.04f, 1.12f),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }

    public static class TemporaryCollectibleCatalog
    {
        public static int Count => NationalTreasureCatalog.Count;

        public static float GetHealthMultiplier(ProfileSaveData profile) => 1f + CollectionBonusCatalog.GetBonus(profile, CollectibleBonusKind.Health);
        public static float GetMoveMultiplier(ProfileSaveData profile) => 1f + CollectionBonusCatalog.GetBonus(profile, CollectibleBonusKind.MoveSpeed);
        public static float GetAttackMultiplier(ProfileSaveData profile) => 1f + CollectionBonusCatalog.GetBonus(profile, CollectibleBonusKind.Attack);
        public static float GetDamageTakenMultiplier(ProfileSaveData profile) => 1f - CollectionBonusCatalog.GetBonus(profile, CollectibleBonusKind.Defense);
        public static float GetLuckMultiplier(ProfileSaveData profile) => 1f + CollectionBonusCatalog.GetBonus(profile, CollectibleBonusKind.Luck);
        public static float GetExperienceMultiplier(ProfileSaveData profile) => 1f + CollectionBonusCatalog.GetBonus(profile, CollectibleBonusKind.Experience);
    }

    public static class TemporaryDisplaySettings
    {
        public const int ResolutionCount = 3;

        public static Vector2Int GetResolution(int index) => index switch
        {
            0 => new Vector2Int(1280, 720),
            1 => new Vector2Int(1600, 900),
            2 => new Vector2Int(1920, 1080),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }

    public static class TemporaryLanguageSettings
    {
        public const int Count = 2;

        public static string GetLocaleCode(int index) => index switch
        {
            0 => "ko-KR",
            1 => "en",
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };

        public static string GetDisplayName(int index) => index switch
        {
            0 => "한국어",
            1 => "English",
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }
}
