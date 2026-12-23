using System;
using System.Collections.Generic;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Joseon.Gameplay.Progression
{
    public enum UpgradeSelectionSource
    {
        LevelUp,
        ChestReward
    }

    public sealed class PlayerProgression : MonoBehaviour
    {
        public event Action<UpgradeChoice> ChoiceApplied;
        private readonly UpgradeChoiceService choiceService = new UpgradeChoiceService();
        private ExperienceProgression progression;
        private PlayerMotor motor;
        private PlayerArsenal arsenal;
        private Health health;
        private UpgradeChoice[] choices;
        private UpgradeDefinition[] upgradeCatalog;
        private EvolutionDefinition[] evolutionCatalog;
        internal IReadOnlyList<EvolutionDefinition> Recipes => evolutionCatalog ?? Array.Empty<EvolutionDefinition>();
        internal string ItemName(ContentId id) => Prototype.UpgradeCardPresentation.Name(upgradeCatalog, id);
        private float previousTimeScale = 1f;
        private bool selecting;
        private int chestRewardIndex;
        private float experienceGainMultiplier = 1f;
        private float pickupRadiusMultiplier = 1f;
        private float currencyGainMultiplier = 1f;
        private float luckMultiplier = 1f;
        private readonly Dictionary<UpgradeType, float> passiveBonuses = new Dictionary<UpgradeType, float>();
        private readonly FractionalRewardAccumulator experienceRewards = new FractionalRewardAccumulator();
        public double FractionalExperience => experienceRewards.Remainder;
        private int chestRewardsRemaining;
        private int characterIndex = -1;
        public int CharacterGrowthBonuses { get; private set; }
        public string StartingPassiveId { get; private set; } = string.Empty;
        public bool IsTutorialPreview { get; private set; }
        public bool IsMounted { get; private set; }
        public NavalEvolutionRules NavalEvolution { get; private set; }
        private WeaponData shipInnateWeapon;
        private float navalBaseHullHealth;
        public bool IsNaval => NavalEvolution != null;
        public void ConfigureNaval(WeaponData[] startingWeapons, WeaponData innate)
        {
            if (NavalEvolution != null || characterIndex >= 0) throw new InvalidOperationException("Naval preset can only be configured once.");
            NavalEvolution = new NavalEvolutionRules(); shipInnateWeapon = innate; navalBaseHullHealth = health.MaxHealth;
            arsenal.RegisterDefinition(innate);
            foreach (var weapon in startingWeapons)
                if (Loadout.GetLevel(weapon.Id) == 0) ApplyPreviewItem(weapon.ToUpgradeDefinition(), 1);
        }

        public int Level => progression == null ? 1 : progression.Level;
        public int Experience => progression == null ? 0 : progression.CurrentExperience;
        public int RequiredExperience => progression == null ? 1 : progression.RequiredExperience;
        public float NormalizedExperience => progression == null ? 0f : progression.NormalizedExperience;
        public int PendingLevelUps => progression == null ? 0 : progression.PendingLevelUps;
        public bool IsSelecting => selecting;
        public bool IsNavalRefitting { get; private set; }
        public bool HasSelectableChoices => selecting && choices != null && choices.Length > 0;
        public bool IsChestRewardSelecting => selecting && SelectionSource == UpgradeSelectionSource.ChestReward;
        public UpgradeSelectionSource SelectionSource { get; private set; }
        public int SelectedChoiceIndex { get; private set; }
        public UpgradeChoice[] Choices => choices;
        public Joseon.Gameplay.Prototype.UpgradeCardPresentation DescribeChoice(UpgradeChoice choice, bool english = false) =>
            Joseon.Gameplay.Prototype.UpgradeCardPresentation.Create(choice, upgradeCatalog, evolutionCatalog, english,
                arsenal.DefinitionFor, NavalEvolution != null && NavalEvolution.Evolved);
        public LoadoutRuntime Loadout { get; private set; }
        public float ExperienceGainMultiplier => experienceGainMultiplier;
        public float PickupRadiusMultiplier => pickupRadiusMultiplier;
        public float CurrencyGainMultiplier => currencyGainMultiplier;
        public float LuckMultiplier => luckMultiplier;
        public int ChestRewardsRemaining => chestRewardsRemaining;

        public void Initialize(
            PlayerMotor playerMotor,
            PlayerArsenal playerArsenal,
            Health playerHealth,
            ExperienceCurve experienceCurve,
            WeaponData startingWeapon,
            WeaponData[] weaponPool,
            PassiveData[] passivePool,
            WeaponEvolutionData[] evolutionPool)
        {
            motor = playerMotor;
            arsenal = playerArsenal;
            health = playerHealth;
            progression = new ExperienceProgression(experienceCurve);
            experienceRewards.Clear();
            Loadout = new LoadoutRuntime();
            var startingDefinition = startingWeapon.ToUpgradeDefinition();
            Loadout.TryAddStartingItem(startingDefinition);
            upgradeCatalog = new UpgradeDefinition[weaponPool.Length + passivePool.Length + 1];
            upgradeCatalog[0] = startingDefinition;
            for (var i = 0; i < weaponPool.Length; i++)
            {
                upgradeCatalog[i + 1] = weaponPool[i].ToUpgradeDefinition();
            }

            for (var i = 0; i < passivePool.Length; i++)
            {
                upgradeCatalog[weaponPool.Length + i + 1] = passivePool[i].ToUpgradeDefinition();
            }
            UpgradeDefinition? movementEvolutionSource = null;
            foreach (var definition in upgradeCatalog)
                if (definition.Category == LoadoutCategory.Passive && definition.Id.Value == PassiveEvolutionCatalog.MovementId)
                    movementEvolutionSource = definition;
            evolutionCatalog = new EvolutionDefinition[evolutionPool.Length + (movementEvolutionSource.HasValue ? 1 : 0)];
            for (var i = 0; i < evolutionPool.Length; i++)
            {
                evolutionCatalog[i] = evolutionPool[i].ToEvolutionDefinition();
            }
            if (movementEvolutionSource.HasValue)
                evolutionCatalog[evolutionPool.Length] = PassiveEvolutionCatalog.Horse(movementEvolutionSource.Value);
        }

        public void ConfigureCharacter(int index, PassiveData[] passivePool)
        {
            if (characterIndex >= 0) throw new InvalidOperationException("Character is already configured.");
            var definition = TemporaryCharacterCatalog.Get(index);
            foreach (var passive in passivePool)
            {
                if (passive.Id.Value != definition.StartingPassiveId) continue;
                var upgrade = passive.ToUpgradeDefinition();
                if (!Loadout.TryApply(upgrade, out _)) throw new InvalidOperationException("Starting passive cannot fit.");
                Apply(new UpgradeChoice(upgrade, 0));
                StartingPassiveId = definition.StartingPassiveId;
                characterIndex = index;
                return;
            }
            throw new InvalidOperationException("Starting passive data is missing.");
        }

        public void ConfigureTutorialPreview(WeaponData startingWeapon, WeaponData[] weapons, PassiveData[] passives)
        {
            if (IsTutorialPreview) return;
            if (characterIndex < 0) throw new InvalidOperationException("Configure character before tutorial preview.");
            IsTutorialPreview = true;
            ApplyPreviewItem(startingWeapon.ToUpgradeDefinition(), 3);
            foreach (var weapon in weapons)
                if (weapon.Id.Value == "weapon.coins")
                    ApplyPreviewItem(weapon.ToUpgradeDefinition(), 2);
            foreach (var passive in passives)
                if (passive.Id.Value == "passive.attack_power" || passive.Id.Value == "passive.area" || passive.Id.Value == "passive.attack_speed")
                    ApplyPreviewItem(passive.ToUpgradeDefinition(), 2);
            health.IncreaseMaxHealth(150f, true);
        }

        private void ApplyPreviewItem(UpgradeDefinition definition, int targetLevel)
        {
            while (Loadout.GetLevel(definition.Id) < targetLevel)
            {
                var previousLevel = Loadout.GetLevel(definition.Id);
                if (!Loadout.TryApply(definition, out _)) break;
                Apply(new UpgradeChoice(definition, previousLevel));
            }
        }

        public void ConfigureHistoricalScenario(HistoricalScenarioData scenario)
        {
            if (IsTutorialPreview || characterIndex >= 0 || scenario == null || !scenario.IsConfigured)
                throw new InvalidOperationException("Historical preset must be configured once, before ordinary character growth.");
            IsTutorialPreview = true;
            foreach (var item in scenario.Equipment)
            {
                var definition = item.weapon != null ? item.weapon.ToUpgradeDefinition() : item.passive.ToUpgradeDefinition();
                ApplyPreviewItem(definition, item.level);
                if (item.passive != null && string.IsNullOrEmpty(StartingPassiveId)) StartingPassiveId = item.passive.Id.Value;
            }
            var evolution = scenario.StartingEvolution.ToEvolutionDefinition();
            if (!arsenal.CanEvolve(evolution.SourceWeaponId, evolution.EvolvedWeapon.Id) || !Loadout.TryEvolve(evolution) ||
                !arsenal.Evolve(evolution.SourceWeaponId, evolution.EvolvedWeapon.Id))
                throw new InvalidOperationException("Historical hero starting evolution requirements are not satisfied.");
            GetComponent<PlayerSpriteFacingVisual>()?.Mount(scenario.MountedAtlas);
            IsMounted = true;
            ExcludeMountedChoices();
            // Riding is this hero's stage-scoped starting state, not an extra movement passive/slot.
            motor.MultiplyMoveSpeed(scenario.MountedMoveMultiplier);
            health.IncreaseMaxHealth(150f, true); // Preserve the existing tutorial's forgiving health buffer.
        }

        private void ExcludeMountedChoices()
        {
            // Keep attained movement stats/recipe levels, but never offer another speed or mount item.
            Loadout.ExcludeUpgrade(new ContentId(PassiveEvolutionCatalog.MovementId));
            Loadout.ExcludeUpgrade(new ContentId(PassiveEvolutionCatalog.HorseId));
        }

        public void AddExperience(int amount)
        {
#if JOSEON_RELEASE_DIAGNOSTICS
            if (Prototype.EntryRoundTripProbe.FixedRoster) return;
#endif
            if (amount <= 0) return;
            var whole = experienceRewards.Consume(amount, experienceGainMultiplier);
            if (whole > 0) AwardExperience(whole);
        }

        // Test-stage startup grant is raw XP, not a pickup. Account/character XP
        // bonuses must not change the intended level or number of upgrade choices.
        public int GrantExperienceToLevel(int targetLevel)
        {
            var amount = progression.ExperienceToReachLevel(targetLevel);
            if (amount > 0) AwardExperience(amount);
            return amount;
        }

        private void AwardExperience(int amount)
        {
            var previousLevel = Level;
            progression.AddExperience(amount);
            if (characterIndex >= 0)
            {
                var count = CharacterGrowthSchedule.NewMilestones(previousLevel, Level);
                CharacterGrowthBonuses += count;
                var multiplier = Mathf.Pow(1f + CharacterGrowthSchedule.TemporaryBonus, count);
                if (characterIndex == 0) arsenal.MultiplyAllDamage(multiplier);
                else if (characterIndex == 1) arsenal.MultiplyAllRange(multiplier);
                else arsenal.MultiplyAllCooldown(1f / multiplier);
            }
            if (!selecting && progression.PendingLevelUps > 0)
            {
                BeginSelection();
            }
        }

        public void MultiplyExperienceGain(float multiplier) =>
            experienceGainMultiplier = Mathf.Max(0.1f, experienceGainMultiplier * multiplier);

        public void MultiplyPickupRadius(float multiplier) =>
            pickupRadiusMultiplier = Mathf.Max(0.1f, pickupRadiusMultiplier * multiplier);

        public void MultiplyCurrencyGain(float multiplier) =>
            currencyGainMultiplier = Mathf.Max(0.1f, currencyGainMultiplier * multiplier);

        public void MultiplyLuck(float multiplier) =>
            luckMultiplier = Mathf.Clamp(luckMultiplier * multiplier, 1f, CollectibleRewardRules.Active.maximumLuckMultiplier);

        public bool TryBeginChestReward() => TryBeginChestReward(UnityEngine.Random.value);

        public bool TryBeginChestReward(float roll)
        {
            if (selecting || Loadout == null) return false;

            chestRewardsRemaining = CollectibleRewardRules.Active.RollChestCount(luckMultiplier, roll);
            var rewardChoices = choiceService.CreateOwnedChoices(
                GetInstanceID(),
                ++chestRewardIndex,
                Loadout,
                upgradeCatalog,
                evolutionCatalog);
            if (rewardChoices.Length == 0)
            {
                health.IncreaseMaxHealth(10f * chestRewardsRemaining, true);
                chestRewardsRemaining = 0;
                return true;
            }

            BeginSelection(UpgradeSelectionSource.ChestReward, rewardChoices);
            return true;
        }

        private void Update()
        {
            if (Joseon.Gameplay.Prototype.PrototypeExitDialog.BlocksInput) return;
            if (!selecting || choices == null || choices.Length == 0)
            {
                return;
            }

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) Choose(0);
                else if (keyboard.digit2Key.wasPressedThisFrame) Choose(1);
                else if (keyboard.digit3Key.wasPressedThisFrame) Choose(2);
                else if (keyboard.digit4Key.wasPressedThisFrame) Choose(3);
                else if (keyboard.digit5Key.wasPressedThisFrame) Choose(4);
                else if (keyboard.digit6Key.wasPressedThisFrame) Choose(5);
                else if (keyboard.digit7Key.wasPressedThisFrame) Choose(6);
                else if (keyboard.digit8Key.wasPressedThisFrame) Choose(7);
                else if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) MoveSelection(-1);
                else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) MoveSelection(1);
                else if (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) Choose(SelectedChoiceIndex);
            }

            var gamepad = Gamepad.current;
            if (gamepad != null)
            {
                if (gamepad.dpad.left.wasPressedThisFrame || gamepad.leftStick.left.wasPressedThisFrame) MoveSelection(-1);
                else if (gamepad.dpad.right.wasPressedThisFrame || gamepad.leftStick.right.wasPressedThisFrame) MoveSelection(1);
                else if (gamepad.buttonSouth.wasPressedThisFrame) Choose(SelectedChoiceIndex);
            }
        }

        public void Choose(int index)
        {
            if (Joseon.Gameplay.Prototype.PrototypeExitDialog.BlocksInput) return;
            if (!selecting || choices == null || index < 0 || index >= choices.Length)
            {
                return;
            }

            var choice = choices[index];
            if (choice.IsEvolution && IsNaval && choice.Evolution.Id.Value == NavalEvolutionRules.EvolutionId)
            {
                if (!NavalEvolution.TryEvolve(Loadout)) return;
                GetComponent<NavalShipVisual>().SetTurtle();
                health.MultiplyDamageTaken(.85f);
                // Innate weapon bypasses ordinary loadout capacity and is never in an upgrade pool.
                if (!arsenal.HasWeapon(shipInnateWeapon.Id)) arsenal.AcquireOrUpgrade(shipInnateWeapon.Id, true);
            }
            else if (choice.IsEvolution)
            {
                if (choice.Evolution.IsPassiveEvolution)
                {
                    if (!Loadout.TryEvolve(choice.Evolution)) return;
                    if (choice.Evolution.Id.Value == PassiveEvolutionCatalog.HorseEvolutionId)
                    {
                        GetComponent<PlayerSpriteFacingVisual>()?.Mount();
                        IsMounted = true;
                        ExcludeMountedChoices();
                    }
                }
                else
                {
                    if (!arsenal.CanEvolve(choice.Evolution.SourceWeaponId, choice.Evolution.EvolvedWeapon.Id, choice.Evolution.ConsumedWeaponId)) return;
                    if (!Loadout.TryEvolve(choice.Evolution)) return;
                    if (!arsenal.Evolve(choice.Evolution.SourceWeaponId, choice.Evolution.EvolvedWeapon.Id, choice.Evolution.ConsumedWeaponId)) return;
                }
            }
            else
            {
                if (!Loadout.TryApply(choice.Definition, out _)) return;
                Apply(choice);
            }
#if JOSEON_RELEASE_DIAGNOSTICS
            Prototype.EntryTiming.ApplyEnd=Time.realtimeSinceStartupAsDouble;
#endif
            ChoiceApplied?.Invoke(choice);
#if JOSEON_RELEASE_DIAGNOSTICS
            Prototype.EntryTiming.EventsEnd=Time.realtimeSinceStartupAsDouble;
#endif
            if (Application.isPlaying && IsNaval && choice.IsEvolution && choice.Evolution.Id.Value == NavalEvolutionRules.EvolutionId)
            {
                progression.TryConsumePendingLevelUp(); choices = null; IsNavalRefitting = true;
                StartCoroutine(FinishNavalRefit()); return;
            }
            if (SelectionSource == UpgradeSelectionSource.ChestReward)
            {
                chestRewardsRemaining--;
                if (chestRewardsRemaining > 0)
                {
                    choices = choiceService.CreateOwnedChoices(GetInstanceID(), ++chestRewardIndex, Loadout, upgradeCatalog, evolutionCatalog);
                    SelectedChoiceIndex = 0;
                    if (choices.Length > 0) return;
                    health.IncreaseMaxHealth(10f * chestRewardsRemaining, true);
                    chestRewardsRemaining = 0;
                }
                FinishSelection();
                if (progression.PendingLevelUps > 0) BeginLevelUpSelection();
                return;
            }

            progression.TryConsumePendingLevelUp();
            if (progression.PendingLevelUps > 0)
            {
                PopulateChoicesOrApplyFallback();
                return;
            }

            FinishSelection();
        }

        private void BeginSelection()
        {
            BeginLevelUpSelection();
        }
        private System.Collections.IEnumerator FinishNavalRefit()
        {
            yield return new WaitForSecondsRealtime(.18f);
            while (Joseon.Gameplay.Prototype.PrototypeExitDialog.BlocksInput) yield return null;
            IsNavalRefitting = false;
            if (progression.PendingLevelUps > 0) PopulateChoicesOrApplyFallback(); else FinishSelection();
        }

        private void BeginLevelUpSelection()
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            selecting = true;
            SelectionSource = UpgradeSelectionSource.LevelUp;
            SelectedChoiceIndex = 0;
            PopulateChoicesOrApplyFallback();
        }

        private void BeginSelection(UpgradeSelectionSource source, UpgradeChoice[] initialChoices)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            selecting = true;
            SelectionSource = source;
            SelectedChoiceIndex = 0;
            choices = initialChoices;
        }

        private UpgradeChoice[] CreateChoices()
        {
            var ready = IsNaval && NavalEvolution.CanEvolve(Loadout);
            var guarantee = ready && !NavalEvolution.WasGuaranteed;
            var result = choiceService.CreateChoices(
                GetInstanceID(),
                progression.Level - progression.PendingLevelUps + 1,
                Loadout,
                upgradeCatalog,
                evolutionCatalog,
                ready ? (UpgradeChoice?)NavalEvolution.Choice : null,
                guarantee);
            if (guarantee && System.Array.Exists(result, item => item.IsEvolution && item.Evolution.Id.Value == NavalEvolutionRules.EvolutionId))
                NavalEvolution.MarkGuaranteed();
            return result;
        }

        private void PopulateChoicesOrApplyFallback()
        {
            while (progression.PendingLevelUps > 0)
            {
                choices = CreateChoices();
                SelectedChoiceIndex = 0;
                if (choices.Length > 0)
                {
                    return;
                }

                // Development fallback until the final maxed-loadout reward is designed.
                health.IncreaseMaxHealth(5f, true);
                progression.TryConsumePendingLevelUp();
            }

            FinishSelection();
        }

        private void FinishSelection()
        {
            IsNavalRefitting = false;
            selecting = false;
            choices = null;
            Time.timeScale = previousTimeScale;
        }

        private void MoveSelection(int amount)
        {
            SelectedChoiceIndex = (SelectedChoiceIndex + amount + choices.Length) % choices.Length;
        }

        private void Apply(UpgradeChoice choice)
        {
            if (choice.Definition.Category == LoadoutCategory.Weapon)
            {
                arsenal.AcquireOrUpgrade(choice.Definition.Id, choice.IsNew);
                return;
            }

            var type = choice.Definition.Effect;
            var value = choice.Definition.EffectValue;
            passiveBonuses.TryGetValue(type, out var previousBonus);
            var nextBonus = previousBonus + value;
            passiveBonuses[type] = nextBonus;
            var ratio = (1f + nextBonus) / (1f + previousBonus);
            switch (type)
            {
                case UpgradeType.SwordDamage:
                    arsenal.MultiplyAllDamage(ratio);
                    break;
                case UpgradeType.SwordCooldown:
                    // Legacy enum name; attack speed is now a rate bonus, not cooldown subtraction.
                    arsenal.MultiplyAllCooldown(1f / ratio);
                    break;
                case UpgradeType.SwordRange:
                    arsenal.MultiplyAllRange(ratio);
                    break;
                case UpgradeType.MoveSpeed:
                    motor.MultiplyMoveSpeed(ratio);
                    break;
                case UpgradeType.MaxHealth:
                    health.IncreaseMaxHealth(IsNaval ? navalBaseHullHealth * value : value, true);
                    break;
                case UpgradeType.DamageReduction:
                    health.MultiplyDamageTaken(Mathf.Max(.1f, 1f - nextBonus) / Mathf.Max(.1f, 1f - previousBonus));
                    break;
                case UpgradeType.ExperienceGain:
                    MultiplyExperienceGain(ratio);
                    break;
                case UpgradeType.Magnetism:
                    MultiplyPickupRadius(ratio);
                    break;
                case UpgradeType.CurrencyGain:
                    MultiplyCurrencyGain(ratio);
                    break;
                case UpgradeType.Luck:
                    MultiplyLuck(ratio);
                    break;
                case UpgradeType.Duration:
                    arsenal.MultiplyAllDuration(ratio);
                    break;
                case UpgradeType.ProjectileSpeed:
                    arsenal.MultiplyAllProjectileSpeed(ratio);
                    break;
                case UpgradeType.Revival:
                    health.AddRevivalCharges(Mathf.RoundToInt(value));
                    break;
                case UpgradeType.Regeneration:
                    health.AddRegeneration(value);
                    break;
            }
        }

        private void OnDestroy()
        {
            if (selecting)
            {
                Time.timeScale = previousTimeScale;
            }
        }
    }
}
