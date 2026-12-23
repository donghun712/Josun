using System;
using UnityEngine;

namespace Joseon.Gameplay.Data
{
    [Serializable]
    public struct ScenarioEquipment
    {
        public WeaponData weapon;
        public PassiveData passive;
        [Min(1)] public int level;
    }

    // Stage-scoped historical heroes never overwrite the ordinary selected character/save.
    [CreateAssetMenu(menuName = "Joseon/Historical Scenario", fileName = "Scenario_")]
    public sealed class HistoricalScenarioData : ScriptableObject
    {
        [SerializeField] private string heroNameKey = "character.yi_seong_gye.name";
        [SerializeField] private string mountedAtlas = "MountedMotion/Mounted_YiSeongGye_v4";
        [SerializeField] private string narrationKey = "tutorial.wihwado.narration";
        [SerializeField] private ScenarioEquipment[] equipment;
        [SerializeField] private WeaponEvolutionData startingEvolution;
        [SerializeField, Min(1f)] private float survivalSeconds = 120f;
        [SerializeField, Min(1)] private int requiredBlockerKills = 100;
        [SerializeField] private EnemyData pursuer;
        [SerializeField] private EnemyData blocker;
        [SerializeField, Min(.1f)] private float mountedMoveMultiplier = 1.35f;
        public string HeroNameKey => heroNameKey;
        public string MountedAtlas => mountedAtlas;
        public string NarrationKey => narrationKey;
        public ScenarioEquipment[] Equipment => equipment;
        public WeaponEvolutionData StartingEvolution => startingEvolution;
        public float SurvivalSeconds => survivalSeconds;
        public int RequiredBlockerKills => requiredBlockerKills;
        public EnemyData Pursuer => pursuer;
        public EnemyData Blocker => blocker;
        public float MountedMoveMultiplier => mountedMoveMultiplier;
        public bool IsConfigured => !string.IsNullOrEmpty(heroNameKey) && !string.IsNullOrEmpty(mountedAtlas) &&
            equipment != null && equipment.Length > 0 && startingEvolution != null &&
            survivalSeconds > 0 && requiredBlockerKills > 0 && pursuer != null && blocker != null && pursuer.Id != blocker.Id;
    }
}
