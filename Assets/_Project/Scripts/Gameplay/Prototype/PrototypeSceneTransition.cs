using System;
using System.Collections;
using Joseon.Gameplay.Persistence;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Joseon.Gameplay.Prototype
{
    // Owns the cover across both scenes, including the first frame of the destination.
    public sealed class PrototypeSceneTransition : MonoBehaviour
    {
        private static PrototypeSceneTransition active;
        private FrontendTheme theme;
        private float opacity, incomingScale = 1f;
        private bool loaded, incomingFrozen, english, returning;
        private string destinationName;

        public static bool IsBusy => active != null;
        internal static bool IsEnteringCombat => active != null && active.loaded && active.destinationName == "Sandbox_Combat";

        public static bool TryLoad(string scene, Action beforeLoad = null)
        {
            if (IsBusy || !Application.CanStreamedLevelBeLoaded(scene)) return false;
            var owner = new GameObject("Scene transition");
            DontDestroyOnLoad(owner);
            active = owner.AddComponent<PrototypeSceneTransition>();
            active.english = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code == "en";
            active.destinationName = scene;
            active.returning = scene == "Frontend_Prototype";
            active.StartCoroutine(active.Load(scene, beforeLoad));
            return true;
        }

        public static void FreezeIncomingCombat()
        {
            if (active == null || !active.loaded || active.incomingFrozen) return;
            active.FreezeIncoming();
        }

        private void FreezeIncoming()
        {
            incomingScale = Time.timeScale;
            incomingFrozen = true;
            Time.timeScale = 0f;
        }

        private IEnumerator Load(string scene, Action beforeLoad)
        {
            var previousScale = Time.timeScale;
            Time.timeScale = 0f;
            yield return FadeTo(1f, .14f);
            // Present the cover before Unity begins loading resources.
            yield return null;

            AsyncOperation operation = null;
            SceneManager.sceneLoaded += OnSceneLoaded;
            try
            {
                beforeLoad?.Invoke();
                EntryTiming.Mark("async-load.request");
                operation = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Could not load " + scene + ": " + exception.Message);
            }

            if (operation != null)
            {
                yield return operation;
                yield return null;
                if (IsEnteringCombat)
                {
                    var combat = FindFirstObjectByType<CombatPrototypeController>();
                    while (combat != null && combat.IsPreparingCombat) yield return null;
                }
                if (!incomingFrozen) FreezeIncoming();
            }
            else incomingScale = previousScale;

            SceneManager.sceneLoaded -= OnSceneLoaded;
            yield return FadeTo(0f, .20f);
            Time.timeScale = incomingScale;
            active = null;
            Destroy(gameObject);
        }

        private void OnSceneLoaded(Scene destination, LoadSceneMode mode)
        {
            if (destination.name != destinationName) return;
            EntryTiming.Mark("scene.activated");
            loaded = true;
            Time.timeScale = 1f; // Start may pause for the briefing or upgrades.
        }

        private IEnumerator FadeTo(float target, float duration)
        {
            if (PrototypeAccessibilitySettings.ReducedEffects) { opacity = target; yield break; }
            var start = opacity;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                opacity = Mathf.SmoothStep(start, target, elapsed / duration);
                yield return null;
            }
            opacity = target;
        }

        // Draw after the current screen's own controls so its background cannot cover the fade.
        internal static void DrawOverlay()
        {
            if (active == null || active.opacity <= 0f || Event.current.type != EventType.Repaint) return;
            active.DrawCover();
        }

        private void DrawCover()
        {
            var color = GUI.color;
            var matrix = GUI.matrix;
            try
            {
                GUI.color = Color.white;
                FrontendTheme.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.022f, .047f, .05f, opacity));
                if ((loaded && incomingFrozen) || opacity < .75f) return;
                theme ??= new FrontendTheme(GUI.skin);
                GUI.matrix = FrontendTheme.CanvasMatrix(Screen.width, Screen.height);
                var label = returning ? (english ? "Returning to camp" : "메뉴로 돌아가는 중")
                    : (english ? "Preparing the battlefield" : "전장 준비 중");
                theme.Text(new Rect(390, 324, 500, 48), label, 28, FrontendTheme.Paper, true, TextAnchor.MiddleCenter);
                FrontendTheme.Fill(new Rect(617, 389, 46, 2), FrontendTheme.Brass);
            }
            finally { GUI.matrix = matrix; GUI.color = color; }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            theme?.Dispose();
            if (active == this) active = null;
        }
    }
}
