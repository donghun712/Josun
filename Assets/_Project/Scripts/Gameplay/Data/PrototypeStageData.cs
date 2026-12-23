using Joseon.Core.Content;
using UnityEngine;

namespace Joseon.Gameplay.Data
{
    [CreateAssetMenu(menuName = "Joseon/Prototype Stage", fileName = "Stage_")]
    public sealed class PrototypeStageData : ContentDefinition
    {
        [Header("Content")]
        [SerializeField] private CharacterData character;
        [SerializeField] private WeaponData startingWeapon;
        [SerializeField] private WeaponData[] weaponPool;
        [SerializeField] private EnemyData infantry;
        [SerializeField] private EnemyData[] enemyPool;
        [SerializeField] private ExperienceCurveData experienceCurve;
        [SerializeField] private PassiveData[] passivePool;
        [SerializeField] private WeaponEvolutionData[] evolutionPool;
        [SerializeField] private WaveData wave;
        [SerializeField] private StageEnvironmentData environment;
        [SerializeField] private bool chapterBossReward;
        [SerializeField] private string representativeCollectibleId;
        [SerializeField] private HistoricalScenarioData historicalScenario;
        [SerializeField] private bool navalStage;
        [SerializeField] private WeaponData shipInnateWeapon;
        [SerializeField] private bool balanceTestStage;
        [SerializeField, Min(1)] private int startingLevel = 1;

        public CharacterData Character => character;
        public WeaponData StartingWeapon => startingWeapon;
        public WeaponData[] WeaponPool => weaponPool;
        public EnemyData Infantry => infantry;
        public EnemyData[] EnemyPool => enemyPool;
        public ExperienceCurveData ExperienceCurve => experienceCurve;
        public PassiveData[] PassivePool => passivePool;
        public WeaponEvolutionData[] EvolutionPool => evolutionPool;
        public WaveData Wave => wave;
        public StageEnvironmentData Environment => environment;
        public bool ChapterBossReward => chapterBossReward;
        public string RepresentativeCollectibleId => representativeCollectibleId;
        public HistoricalScenarioData HistoricalScenario => historicalScenario;
        public bool IsNavalStage => navalStage;
        public WeaponData ShipInnateWeapon => shipInnateWeapon;
        public bool IsBalanceTestStage => balanceTestStage;
        public int StartingLevel => Mathf.Max(1, startingLevel);

        public bool IsConfigured => character != null && startingWeapon != null && infantry != null &&
                                    experienceCurve != null && weaponPool != null && weaponPool.Length > 0 &&
                                    enemyPool != null && enemyPool.Length >= 3 &&
                                    passivePool != null && passivePool.Length > 0 &&
                                    evolutionPool != null && (evolutionPool.Length > 0 || navalStage && shipInnateWeapon != null) &&
                                    wave != null && wave.IsConfigured;
    }
}
