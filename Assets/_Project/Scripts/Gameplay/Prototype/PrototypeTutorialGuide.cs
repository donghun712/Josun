using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    [DefaultExecutionOrder(210)]
    [RequireComponent(typeof(CombatPrototypeController))]
    public sealed class PrototypeTutorialGuide : MonoBehaviour
    {
        private CombatPrototypeController controller;
        private Vector3 startingPosition;
        private bool initialized;
        private int chosenUpgrades;
        public int ChosenUpgrades => chosenUpgrades;

        public int CurrentStep { get; private set; }
        public bool IsActive => initialized && !controller.HasRunResult && (controller.IsHistoricalTutorial || controller.SelectedStageIndex == 1 && CurrentStep < 5);
        public string CurrentMessageKey => controller != null && controller.IsHistoricalTutorial
            ? controller.TutorialProgress.Phase == Joseon.Gameplay.Stage.TutorialBattlePhase.Pursuit
                ? "tutorial.wihwado.pursuit_hint" : "tutorial.wihwado.battle_hint" : CurrentStep switch
        {
            0 => "tutorial.move",
            1 => "tutorial.attack",
            2 => "tutorial.level",
            3 => "tutorial.miniboss",
            4 => "tutorial.survive",
            _ => string.Empty
        };

        private void Awake() => controller = GetComponent<CombatPrototypeController>();

        private System.Collections.IEnumerator Start()
        {
            while (controller.IsPreparingCombat) yield return null;
            if (!controller.IsHistoricalTutorial) yield break;
            controller.PlayerProgression.ChoiceApplied += OnChoice;
        }
        private void OnChoice(Joseon.Gameplay.Progression.UpgradeChoice choice) => chosenUpgrades++;

        private void Update()
        {
            if (controller == null || controller.PlayerProgression == null ||
                !controller.IsHistoricalTutorial && controller.SelectedStageIndex != 1) return;
            if (!initialized)
            {
                startingPosition = controller.PlayerProgression.transform.position;
                initialized = true;
            }

            if (controller.IsHistoricalTutorial)
            {
                CurrentStep = (int)controller.TutorialProgress.Phase;
                return;
            }

            CurrentStep = EvaluateNextStep(
                CurrentStep,
                Vector3.Distance(startingPosition, controller.PlayerProgression.transform.position),
                controller.Kills,
                controller.PlayerProgression.Experience,
                controller.PlayerProgression.Level,
                controller.HasMiniBossSpawned,
                controller.HasMainBossSpawned);
        }

        private void OnDestroy()
        {
            if (controller != null && controller.PlayerProgression != null) controller.PlayerProgression.ChoiceApplied -= OnChoice;
        }

        public static int EvaluateNextStep(
            int currentStep,
            float movedDistance,
            int kills,
            int experience,
            int level,
            bool miniBossSpawned,
            bool mainBossSpawned) => currentStep switch
        {
            0 when movedDistance >= 1.25f => 1,
            1 when kills > 0 && (experience > 0 || level > 1) => 2,
            2 when level > 1 => 3,
            3 when miniBossSpawned => 4,
            4 when mainBossSpawned => 5,
            _ => Mathf.Clamp(currentStep, 0, 5)
        };
    }
}
