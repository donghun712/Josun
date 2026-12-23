using System;
using System.Collections.Generic;
using Joseon.Core.Content;

namespace Joseon.Gameplay.Progression
{
    public enum LoadoutCategory
    {
        Weapon,
        Passive
    }

    public readonly struct UpgradeDefinition
    {
        public UpgradeDefinition(
            ContentId id,
            LoadoutCategory category,
            int maxLevel,
            UpgradeType effect,
            float effectValue,
            string title,
            string description)
        {
            if (id.IsEmpty) throw new ArgumentException("Upgrade ID is required.", nameof(id));
            if (maxLevel < 1) throw new ArgumentOutOfRangeException(nameof(maxLevel));

            Id = id;
            Category = category;
            MaxLevel = maxLevel;
            Effect = effect;
            EffectValue = effectValue;
            Title = title ?? string.Empty;
            Description = description ?? string.Empty;
        }

        public ContentId Id { get; }
        public LoadoutCategory Category { get; }
        public int MaxLevel { get; }
        public UpgradeType Effect { get; }
        public float EffectValue { get; }
        public string Title { get; }
        public string Description { get; }
    }

    public readonly struct EvolutionDefinition
    {
        public EvolutionDefinition(
            ContentId id,
            ContentId sourceWeaponId,
            int requiredWeaponLevel,
            ContentId requiredPassiveId,
            int requiredPassiveLevel,
            UpgradeDefinition evolvedWeapon,
            string title,
            string description,
            ContentId consumedWeaponId = default,
            int requiredConsumedWeaponLevel = 0,
            ContentId additionalRequiredPassiveId = default,
            int additionalRequiredPassiveLevel = 0)
        {
            var passiveEvolution = evolvedWeapon.Category == LoadoutCategory.Passive;
            if (id.IsEmpty || sourceWeaponId.IsEmpty || requiredPassiveId.IsEmpty && !passiveEvolution)
                throw new ArgumentException("Evolution IDs are required.");
            if (requiredWeaponLevel < 1 || (requiredPassiveId.IsEmpty ? requiredPassiveLevel != 0 : requiredPassiveLevel < 1))
                throw new ArgumentOutOfRangeException(nameof(requiredWeaponLevel));
            if (passiveEvolution && !consumedWeaponId.IsEmpty)
                throw new ArgumentException("Passive evolution cannot consume a weapon.");
            if (additionalRequiredPassiveId.IsEmpty ? additionalRequiredPassiveLevel != 0 : additionalRequiredPassiveLevel < 1)
                throw new ArgumentOutOfRangeException(nameof(additionalRequiredPassiveLevel));

            Id = id;
            SourceWeaponId = sourceWeaponId;
            RequiredWeaponLevel = requiredWeaponLevel;
            RequiredPassiveId = requiredPassiveId;
            RequiredPassiveLevel = requiredPassiveLevel;
            AdditionalRequiredPassiveId = additionalRequiredPassiveId;
            AdditionalRequiredPassiveLevel = additionalRequiredPassiveLevel;
            EvolvedWeapon = evolvedWeapon;
            Title = title ?? string.Empty;
            Description = description ?? string.Empty;
            if (!consumedWeaponId.IsEmpty && (consumedWeaponId == sourceWeaponId || requiredConsumedWeaponLevel < 1))
                throw new ArgumentException("Fusion must consume a different weapon at a positive level.");
            ConsumedWeaponId = consumedWeaponId;
            RequiredConsumedWeaponLevel = requiredConsumedWeaponLevel;
        }

        public ContentId Id { get; }
        public ContentId SourceWeaponId { get; }
        public int RequiredWeaponLevel { get; }
        public ContentId RequiredPassiveId { get; }
        public int RequiredPassiveLevel { get; }
        public ContentId AdditionalRequiredPassiveId { get; }
        public int AdditionalRequiredPassiveLevel { get; }
        public UpgradeDefinition EvolvedWeapon { get; }
        public bool IsPassiveEvolution => EvolvedWeapon.Category == LoadoutCategory.Passive;
        public ContentId ConsumedWeaponId { get; }
        public int RequiredConsumedWeaponLevel { get; }
        public string Title { get; }
        public string Description { get; }
    }

    public sealed class LoadoutItemState
    {
        public LoadoutItemState(UpgradeDefinition definition)
        {
            Definition = definition;
            Level = 1;
        }

        public UpgradeDefinition Definition { get; }
        public UpgradeDefinition? EvolvedPassive { get; private set; }
        public bool IsEvolved => EvolvedPassive.HasValue;
        public ContentId Id => Definition.Id;
        public int Level { get; private set; }
        public string DisplayTitle => Joseon.Gameplay.Prototype.ContentDisplayNames.Title(
            (EvolvedPassive ?? Definition).Id.Value, Level, (EvolvedPassive ?? Definition).Title);
        public string IconId => Joseon.Gameplay.Prototype.ContentDisplayNames.Icon((EvolvedPassive ?? Definition).Id.Value, Level);
        public bool IsMaximumLevel => IsEvolved || Level >= Definition.MaxLevel;
        internal void EvolvePassive(UpgradeDefinition target) => EvolvedPassive = target;

        public bool TryLevelUp()
        {
            if (IsMaximumLevel) return false;
            Level++;
            return true;
        }
    }

    public sealed class LoadoutRuntime
    {
        public const int MaximumWeaponSlots = 5;
        public const int MaximumPassiveSlots = 5;

        private readonly List<LoadoutItemState> weapons = new List<LoadoutItemState>(MaximumWeaponSlots);
        private readonly List<LoadoutItemState> passives = new List<LoadoutItemState>(MaximumPassiveSlots);
        private readonly HashSet<ContentId> completedEvolutions = new HashSet<ContentId>();
        private readonly HashSet<ContentId> guaranteedEvolutionOffers = new HashSet<ContentId>();
        // All replaced weapons stay retired for this run, not only fusion ingredients.
        private readonly HashSet<ContentId> retiredFusionWeapons = new HashSet<ContentId>();
        private readonly HashSet<ContentId> excludedUpgrades = new HashSet<ContentId>();
        public void ExcludeUpgrade(ContentId id) => excludedUpgrades.Add(id);
        public bool WasEvolutionGuaranteed(ContentId id) => guaranteedEvolutionOffers.Contains(id);
        internal void MarkEvolutionGuaranteed(ContentId id) => guaranteedEvolutionOffers.Add(id);

        public IReadOnlyList<LoadoutItemState> Weapons => weapons;
        public IReadOnlyList<LoadoutItemState> Passives => passives;

        public bool CanApply(UpgradeDefinition definition)
        {
            if (retiredFusionWeapons.Contains(definition.Id) || excludedUpgrades.Contains(definition.Id)) return false;
            var existing = Find(definition.Id);
            if (existing != null) return !existing.IsMaximumLevel;
            return definition.Category == LoadoutCategory.Weapon
                ? weapons.Count < MaximumWeaponSlots
                : passives.Count < MaximumPassiveSlots;
        }

        public bool TryAddStartingItem(UpgradeDefinition definition)
        {
            if (Find(definition.Id) != null) return false;
            return TryAddNew(definition);
        }

        public bool TryApply(UpgradeDefinition definition, out int appliedLevel)
        {
            if (retiredFusionWeapons.Contains(definition.Id) || excludedUpgrades.Contains(definition.Id)) { appliedLevel = 0; return false; }
            var existing = Find(definition.Id);
            if (existing != null)
            {
                if (!existing.TryLevelUp())
                {
                    appliedLevel = existing.Level;
                    return false;
                }

                appliedLevel = existing.Level;
                return true;
            }

            if (!TryAddNew(definition))
            {
                appliedLevel = 0;
                return false;
            }

            appliedLevel = 1;
            return true;
        }

        public int GetLevel(ContentId id)
        {
            var item = Find(id);
            return item == null ? 0 : item.EvolvedPassive.HasValue && item.EvolvedPassive.Value.Id == id ? 1 : item.Level;
        }

        public bool CanEvolve(EvolutionDefinition evolution)
        {
            var source = Find(evolution.SourceWeaponId);
            return source != null && !source.IsEvolved && source.Definition.Category == evolution.EvolvedWeapon.Category &&
                   !excludedUpgrades.Contains(evolution.EvolvedWeapon.Id) &&
                   (!evolution.IsPassiveEvolution || !excludedUpgrades.Contains(evolution.SourceWeaponId)) &&
                   !completedEvolutions.Contains(evolution.Id) &&
                   GetLevel(evolution.SourceWeaponId) >= evolution.RequiredWeaponLevel &&
                   (evolution.RequiredPassiveId.IsEmpty || GetLevel(evolution.RequiredPassiveId) >= evolution.RequiredPassiveLevel) &&
                   (evolution.AdditionalRequiredPassiveId.IsEmpty || GetLevel(evolution.AdditionalRequiredPassiveId) >= evolution.AdditionalRequiredPassiveLevel) &&
                   (evolution.ConsumedWeaponId.IsEmpty || GetLevel(evolution.ConsumedWeaponId) >= evolution.RequiredConsumedWeaponLevel) &&
                   Find(evolution.EvolvedWeapon.Id) == null;
        }

        public bool TryEvolve(EvolutionDefinition evolution)
        {
            if (!CanEvolve(evolution)) return false;

            if (evolution.IsPassiveEvolution)
            {
                // Preserve the attained passive level/stat layer for weapon recipe requirements.
                // Its presentation evolves in the same slot, with no second stat application.
                Find(evolution.SourceWeaponId).EvolvePassive(evolution.EvolvedWeapon);
                completedEvolutions.Add(evolution.Id);
                return true;
            }

            for (var i = 0; i < weapons.Count; i++)
            {
                if (weapons[i].Id != evolution.SourceWeaponId) continue;
                weapons[i] = new LoadoutItemState(evolution.EvolvedWeapon);
                retiredFusionWeapons.Add(evolution.SourceWeaponId);
                if (!evolution.ConsumedWeaponId.IsEmpty)
                {
                    weapons.RemoveAll(item => item.Id == evolution.ConsumedWeaponId);
                    retiredFusionWeapons.Add(evolution.SourceWeaponId);
                    retiredFusionWeapons.Add(evolution.ConsumedWeaponId);
                }
                completedEvolutions.Add(evolution.Id);
                return true;
            }

            return false;
        }

        public bool HasCompletedEvolution(ContentId evolutionId)
        {
            return completedEvolutions.Contains(evolutionId);
        }

        private bool TryAddNew(UpgradeDefinition definition)
        {
            if (retiredFusionWeapons.Contains(definition.Id) || excludedUpgrades.Contains(definition.Id)) return false;
            var destination = definition.Category == LoadoutCategory.Weapon ? weapons : passives;
            var capacity = definition.Category == LoadoutCategory.Weapon
                ? MaximumWeaponSlots
                : MaximumPassiveSlots;
            if (destination.Count >= capacity) return false;
            destination.Add(new LoadoutItemState(definition));
            return true;
        }

        private LoadoutItemState Find(ContentId id)
        {
            for (var i = 0; i < weapons.Count; i++)
            {
                if (weapons[i].Id == id) return weapons[i];
            }

            for (var i = 0; i < passives.Count; i++)
            {
                if (passives[i].Id == id || passives[i].EvolvedPassive.HasValue && passives[i].EvolvedPassive.Value.Id == id) return passives[i];
            }

            return null;
        }
    }
}
