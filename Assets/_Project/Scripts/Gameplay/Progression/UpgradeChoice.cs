namespace Joseon.Gameplay.Progression
{
    public enum UpgradeType
    {
        SwordDamage,
        SwordCooldown,
        SwordRange,
        MoveSpeed,
        MaxHealth,
        DamageReduction,
        ExperienceGain,
        Magnetism,
        CurrencyGain,
        Luck,
        ProjectileCount,
        Duration,
        ProjectileSpeed,
        Revival,
        Regeneration
    }

    public readonly struct UpgradeChoice
    {
        public UpgradeChoice(UpgradeDefinition definition, int currentLevel)
        {
            Definition = definition;
            CurrentLevel = currentLevel;
            Evolution = default;
            IsEvolution = false;
        }

        public UpgradeChoice(EvolutionDefinition evolution)
        {
            Definition = evolution.EvolvedWeapon;
            CurrentLevel = 0;
            Evolution = evolution;
            IsEvolution = true;
        }

        public UpgradeDefinition Definition { get; }
        public UpgradeType Type => Definition.Effect;
        public string Title => Definition.Title;
        public string Description => Definition.Description;
        public int CurrentLevel { get; }
        public int NextLevel => CurrentLevel + 1;
        public bool IsNew => CurrentLevel == 0;
        public EvolutionDefinition Evolution { get; }
        public bool IsEvolution { get; }
        public string DisplayTitle => IsEvolution ? Evolution.Title : Joseon.Gameplay.Prototype.ContentDisplayNames.Title(Definition.Id.Value, NextLevel, Title);
        public string IconId => Joseon.Gameplay.Prototype.ContentDisplayNames.Icon(Definition.Id.Value, NextLevel);
        public string DisplayDescription => IsEvolution ? Evolution.Description : Description;
    }
}
