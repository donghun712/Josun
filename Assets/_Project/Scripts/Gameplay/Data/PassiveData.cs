using Joseon.Core.Content;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using UnityEngine;

namespace Joseon.Gameplay.Data
{
    [CreateAssetMenu(menuName = "Joseon/Passive", fileName = "Passive_")]
    public sealed class PassiveData : ContentDefinition
    {
        [SerializeField, Min(1)] private int maxLevel = 5;
        [SerializeField] private UpgradeType effect;
        [SerializeField] private float effectValue = 0.1f;
        [SerializeField] private string debugDisplayName;
        [SerializeField] private string debugDescription;

        public int MaxLevel => maxLevel;
        public UpgradeType Effect => effect;
        public float EffectValue => effectValue;
        public string DebugDisplayName => debugDisplayName;
        public string DebugDescription => debugDescription;

        public UpgradeDefinition ToUpgradeDefinition()
        {
            return new UpgradeDefinition(
                Id,
                LoadoutCategory.Passive,
                maxLevel,
                effect,
                effectValue,
                PrototypeLocalization.Get(NameLocalizationKey, debugDisplayName),
                PrototypeLocalization.Get(DescriptionLocalizationKey, debugDescription));
        }
    }
}
