using System;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace Joseon.Gameplay.Persistence
{
    public sealed class PrototypeSettingsService
    {
        private readonly ProfileSaveService saveService;

        public PrototypeSettingsService(ProfileSaveService saveService)
        {
            this.saveService = saveService ?? throw new ArgumentNullException(nameof(saveService));
        }

        public ProfileSaveData SetResolution(int index)
        {
            var profile = saveService.Load();
            profile.SetResolutionIndex(index);
            saveService.Save(profile);
            Apply(profile);
            return profile;
        }

        public ProfileSaveData SetFullScreen(bool value)
        {
            var profile = saveService.Load();
            profile.SetFullScreen(value);
            saveService.Save(profile);
            Apply(profile);
            return profile;
        }

        public ProfileSaveData SetMasterVolumeStep(int step)
        {
            var profile = saveService.Load();
            profile.SetMasterVolumeStep(step);
            saveService.Save(profile);
            Apply(profile);
            return profile;
        }

        public ProfileSaveData SetLanguage(int index)
        {
            var profile = saveService.Load();
            profile.SetLanguageIndex(index);
            saveService.Save(profile);
            Apply(profile);
            return profile;
        }

        public ProfileSaveData SetReducedEffects(bool value)
        {
            var profile = saveService.Load();
            profile.SetReducedEffects(value);
            saveService.Save(profile);
            Apply(profile);
            return profile;
        }

        public static void Apply(ProfileSaveData profile)
        {
            if (profile == null) return;
            PrototypeAccessibilitySettings.ReducedEffects = profile.ReducedEffects;
            PrototypeAccessibilitySettings.MinimapSize=profile.MinimapSize;
            PrototypeAccessibilitySettings.FieldOpacity = profile.FaintAlliedFields ? .45f : 1f;
            PrototypeAccessibilitySettings.SparseNumbers = profile.SparseDamageNumbers;
            var resolution = TemporaryDisplaySettings.GetResolution(profile.ResolutionIndex);
            var fullscreen = profile.FullScreen;
#if JOSEON_RELEASE_DIAGNOSTICS
            if (Joseon.Gameplay.Prototype.EntryRoundTripProbe.DenseRelease) fullscreen = false;
#endif
            if (!Application.isBatchMode) Screen.SetResolution(resolution.x, resolution.y, fullscreen);

            // Keep the gameplay assembly independent from the optional Audio module.
            // Unity projects that include it still receive the master-volume setting.
            var audioListenerType = Type.GetType("UnityEngine.AudioListener, UnityEngine.AudioModule");
            var volumeProperty = audioListenerType?.GetProperty("volume");
            volumeProperty?.SetValue(null, profile.MasterVolumeStep / 10f);

            try
            {
                var locale = LocalizationSettings.AvailableLocales.GetLocale(
                    new LocaleIdentifier(TemporaryLanguageSettings.GetLocaleCode(profile.LanguageIndex)));
                if (locale != null) LocalizationSettings.SelectedLocale = locale;
            }
            catch
            {
                // Localization can be unavailable while the editor is still importing its settings.
            }
        }
        public ProfileSaveData SetMinimapSize(int value)
        {
            var profile=saveService.Load();
            profile.SetMinimapSize(value);
            saveService.Save(profile);
            Apply(profile);
            return profile;
        }
        public ProfileSaveData SetCombatVisibility(bool faintFields, bool sparseNumbers)
        {
            var profile = saveService.Load();
            profile.SetCombatVisibility(faintFields, sparseNumbers);
            saveService.Save(profile);
            Apply(profile);
            return profile;
        }
    }

    public static class PrototypeAccessibilitySettings
    {
        public static bool ReducedEffects { get; internal set; }
        public static int MinimapSize { get; internal set; }
        public static float FieldOpacity { get; internal set; } = 1f;
        public static bool SparseNumbers { get; internal set; } = ProfileSaveData.DefaultSparseDamageNumbers;
    }
}
