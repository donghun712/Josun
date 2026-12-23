using System;

namespace Joseon.Gameplay.Persistence
{
    public enum AccountUpgradeType
    {
        MaxHealth,
        MoveSpeed,
        AttackPower,
        Defense,
        ExperienceGain,
        PickupRadius,
        CurrencyGain,
        Luck
    }

    public enum AccountUpgradePurchaseResult
    {
        Purchased,
        InsufficientCurrency,
        MaximumLevel,
        InvalidUpgrade
    }

    public readonly struct AccountUpgradePurchase
    {
        public AccountUpgradePurchase(AccountUpgradePurchaseResult result, ProfileSaveData profile, int cost)
        {
            Result = result;
            Profile = profile;
            Cost = cost;
        }

        public AccountUpgradePurchaseResult Result { get; }
        public ProfileSaveData Profile { get; }
        public int Cost { get; }
        public bool Succeeded => Result == AccountUpgradePurchaseResult.Purchased;
    }

    public static class AccountUpgradeCatalog
    {
        public const int MaximumLevel = 10;
        public const int Count = 8;
        public const float HealthPerLevel = 5f;
        public const float MoveSpeedPerLevel = 0.03f;
        public const float AttackPowerPerLevel = 0.04f;
        public const float DefensePerLevel = 0.02f;
        public const float ExperiencePerLevel = 0.03f;
        public const float PickupPerLevel = 0.05f;
        public const float CurrencyPerLevel = 0.04f;
        public const float LuckPerLevel = 0.03f;

        public static float GetCurrentBonus(AccountUpgradeType type, int level)
        {
            if (level < 0 || level > MaximumLevel) throw new ArgumentOutOfRangeException(nameof(level));
            return level * (type switch
            {
                AccountUpgradeType.MaxHealth => HealthPerLevel,
                AccountUpgradeType.MoveSpeed => MoveSpeedPerLevel,
                AccountUpgradeType.AttackPower => AttackPowerPerLevel,
                AccountUpgradeType.Defense => DefensePerLevel,
                AccountUpgradeType.ExperienceGain => ExperiencePerLevel,
                AccountUpgradeType.PickupRadius => PickupPerLevel,
                AccountUpgradeType.CurrencyGain => CurrencyPerLevel,
                AccountUpgradeType.Luck => LuckPerLevel,
                _ => throw new ArgumentOutOfRangeException(nameof(type))
            });
        }

        public static int GetCost(AccountUpgradeType type, int currentLevel)
        {
            if (!Enum.IsDefined(typeof(AccountUpgradeType), type)) throw new ArgumentOutOfRangeException(nameof(type));
            if (currentLevel < 0 || currentLevel >= MaximumLevel) throw new ArgumentOutOfRangeException(nameof(currentLevel));

            var baseCost = type switch
            {
                AccountUpgradeType.MaxHealth => 10,
                AccountUpgradeType.MoveSpeed => 12,
                AccountUpgradeType.AttackPower => 15,
                _ => 14 + (int)type * 2
            };
            return baseCost + currentLevel * 8;
        }
    }

    public sealed class AccountUpgradeService
    {
        private readonly ProfileSaveService saveService;

        public AccountUpgradeService(ProfileSaveService saveService)
        {
            this.saveService = saveService ?? throw new ArgumentNullException(nameof(saveService));
        }

        public AccountUpgradePurchase Purchase(AccountUpgradeType type)
        {
            var profile = saveService.Load();
            if (!Enum.IsDefined(typeof(AccountUpgradeType), type))
                return new AccountUpgradePurchase(AccountUpgradePurchaseResult.InvalidUpgrade, profile, 0);

            var level = profile.GetUpgradeLevel(type);
            if (level >= AccountUpgradeCatalog.MaximumLevel)
                return new AccountUpgradePurchase(AccountUpgradePurchaseResult.MaximumLevel, profile, 0);

            var cost = AccountUpgradeCatalog.GetCost(type, level);
            if (!profile.TryPurchaseUpgrade(type, cost))
                return new AccountUpgradePurchase(AccountUpgradePurchaseResult.InsufficientCurrency, profile, cost);

            saveService.Save(profile);
            return new AccountUpgradePurchase(AccountUpgradePurchaseResult.Purchased, profile, cost);
        }
    }
}
