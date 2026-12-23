using Joseon.Core.Content;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using UnityEngine;

namespace Joseon.Gameplay.Data
{
    [CreateAssetMenu(menuName = "Joseon/Weapon Evolution", fileName = "Evolution_")]
    public sealed class WeaponEvolutionData : ContentDefinition
    {
        [SerializeField] private WeaponData sourceWeapon;
        public const int PrototypeRequiredWeaponLevel = 5;
        public const int PrototypeRequiredPassiveLevel = 3;
        [SerializeField, Min(1)] private int requiredWeaponLevel = PrototypeRequiredWeaponLevel;
        [SerializeField] private PassiveData requiredPassive;
        [SerializeField, Min(1)] private int requiredPassiveLevel = PrototypeRequiredPassiveLevel;
        [SerializeField] private PassiveData additionalRequiredPassive;
        [SerializeField, Min(1)] private int additionalRequiredPassiveLevel = PrototypeRequiredPassiveLevel;
        [SerializeField] private WeaponData evolvedWeapon;
        [SerializeField] private string debugDisplayName;
        [SerializeField] private string debugDescription;
        [SerializeField] private WeaponData consumedWeapon;
        [SerializeField, Min(1)] private int requiredConsumedWeaponLevel = 3;

        public WeaponData SourceWeapon => sourceWeapon;
        public int RequiredWeaponLevel => requiredWeaponLevel;
        public PassiveData RequiredPassive => requiredPassive;
        public int RequiredPassiveLevel => requiredPassiveLevel;
        public PassiveData AdditionalRequiredPassive => additionalRequiredPassive;
        public int AdditionalRequiredPassiveLevel => additionalRequiredPassive == null ? 0 : additionalRequiredPassiveLevel;
        public WeaponData EvolvedWeapon => evolvedWeapon;
        public WeaponData ConsumedWeapon => consumedWeapon;
        public int RequiredConsumedWeaponLevel => requiredConsumedWeaponLevel;

        public bool IsConfigured => sourceWeapon != null && requiredPassive != null && evolvedWeapon != null &&
            (additionalRequiredPassive == null || additionalRequiredPassiveLevel >= 1);

        public EvolutionDefinition ToEvolutionDefinition()
        {
            return new EvolutionDefinition(
                Id,
                sourceWeapon.Id,
                requiredWeaponLevel,
                requiredPassive.Id,
                requiredPassiveLevel,
                evolvedWeapon.ToUpgradeDefinition(),
                PrototypeLocalization.Get(NameLocalizationKey, debugDisplayName),
                PrototypeLocalization.Get(DescriptionLocalizationKey, debugDescription),
                consumedWeapon == null ? default : consumedWeapon.Id,
                consumedWeapon == null ? 0 : requiredConsumedWeaponLevel,
                additionalRequiredPassive == null ? default : additionalRequiredPassive.Id,
                AdditionalRequiredPassiveLevel);
        }
    }
}
