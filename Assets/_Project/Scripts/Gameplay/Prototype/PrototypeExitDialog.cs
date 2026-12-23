using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Joseon.Gameplay.Prototype
{
    public sealed class PrototypeExitDialog : MonoBehaviour
    {
        private static PrototypeExitDialog active;
        private static int closedFrame = -1;
        private Func<bool> prepare;
        private Action returnToMenu;
        private float previousTimeScale;
        private int openedFrame;
        private bool endsRun;
        private string error = "";
        private FrontendTheme frontendTheme;
        public static bool IsOpen => active != null;
        public static bool BlocksInput => IsOpen || closedFrame == Time.frameCount || PrototypeSceneTransition.IsBusy;
        private static bool English => UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code == "en";
        public static string QuitLabel => English ? "Quit game" : "게임 종료";

        public void Open(Func<bool> beforeQuit = null, bool activeRun = false)
        {
            OpenConfirmation(beforeQuit, null, activeRun);
        }

        public void OpenReturnToMenu(Action action)
        {
            OpenConfirmation(null, action, true);
        }

        private void OpenConfirmation(Func<bool> beforeQuit, Action menuAction, bool activeRun)
        {
            if (IsOpen || PrototypeSceneTransition.IsBusy) return;
            active = this;
            prepare = beforeQuit;
            returnToMenu = menuAction;
            endsRun = activeRun;
            error = "";
            openedFrame = Time.frameCount;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }
        public void Cancel()
        {
            if (active != this) return;
            active = null; closedFrame = Time.frameCount;
            var combat = GetComponent<CombatPrototypeController>();
            Time.timeScale = combat != null && combat.HasRunResult ? 0f : previousTimeScale;
        }
        public bool TryPrepareQuit()
        {
            try
            {
                if (prepare == null || prepare()) return true;
            }
            catch (Exception exception) { Debug.LogWarning("Quit save failed: " + exception.Message, this); }
            error = English ? "Save failed. Retry or cancel; the game has not closed." : "저장에 실패했습니다. 다시 시도하거나 취소하세요. 게임은 종료되지 않았습니다.";
            return false;
        }
        private void Confirm()
        {
            if (returnToMenu != null)
            {
                var action = returnToMenu;
                Cancel();
                action();
                return;
            }
            if (!TryPrepareQuit()) return;
            active = null; Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        private void Update()
        {
            if (active != this || openedFrame == Time.frameCount) return;
            var key = Keyboard.current; var pad = Gamepad.current;
            if (key != null && key.escapeKey.wasPressedThisFrame || pad != null && pad.buttonEast.wasPressedThisFrame) Cancel();
            else if (key != null && key.enterKey.wasPressedThisFrame || pad != null && pad.buttonSouth.wasPressedThisFrame) Confirm();
        }
        private void OnGUI()
        {
            if (active != this) return;
            frontendTheme ??= new FrontendTheme(GUI.skin);
            var matrix = GUI.matrix; var skin = GUI.skin; var depth = GUI.depth;
            var returning = returnToMenu != null;
            var balanceTest = GetComponent<CombatPrototypeController>()?.IsBalanceTestStage == true;
            var title = returning ? (English ? "Return to menu?" : "메뉴로 돌아갈까요?") : (English ? "Quit game?" : "게임을 종료할까요?");
            var message = !endsRun ? string.Empty : balanceTest
                ? (English ? "The current training session will end." : "진행 중인 훈련을 종료합니다.")
                : returning
                    ? (English ? "The current battle ends here. Its result reward will be forfeited." : "현재 전투를 종료합니다. 전투 결과 보상은 받을 수 없습니다.")
                    : (English ? "The current battle ends in defeat and earned rewards are saved." : "현재 전투는 패배로 마무리하고 획득 보상을 저장합니다.");
            var action = returning ? (English ? "Return to menu" : "메뉴로 돌아가기") : QuitLabel;
            try
            {
                GUI.depth = -1000;
                FrontendTheme.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.015f, .025f, .03f, .78f));
                GUI.matrix = FrontendTheme.CanvasMatrix(Screen.width, Screen.height); GUI.skin = frontendTheme.Skin;
                var panel = new Rect(352, 214, 576, 292);
                FrontendTheme.OnPaper = true;
                FrontendTheme.ModalSurface(panel, FrontendTheme.Red);
                frontendTheme.Text(new Rect(384, 244, 512, 44), title, 30, null, true);
                frontendTheme.Text(new Rect(384, 302, 512, 58), message, 19, FrontendTheme.Muted);
                frontendTheme.Text(new Rect(384, 364, 512, 44), error, 16, new Color(1f, .65f, .56f));
                if (frontendTheme.Button(new Rect(384, 431, 248, 48), English ? "Cancel · Esc / B" : "취소 · Esc / B")) Cancel();
                else if (frontendTheme.Button(new Rect(648, 431, 248, 48), action + " · Enter / A", primary: true, size: 16)) Confirm();
            }
            finally { FrontendTheme.OnPaper = false; GUI.matrix = matrix; GUI.skin = skin; GUI.depth = depth; }
        }
        private void OnDestroy() { if (active == this) Cancel(); frontendTheme?.Dispose(); }
    }
}
