using System;

namespace Joseon.Gameplay.Persistence
{
    public enum CharacterSelectionResult
    {
        Selected,
        UnlockedAndSelected,
        InsufficientCurrency,
        InvalidCharacter,
        ProgressionLocked
    }

    public readonly struct CharacterSelection
    {
        public CharacterSelection(CharacterSelectionResult result, ProfileSaveData profile)
        {
            Result = result;
            Profile = profile;
        }

        public CharacterSelectionResult Result { get; }
        public ProfileSaveData Profile { get; }
        public bool Succeeded => Result == CharacterSelectionResult.Selected ||
                                 Result == CharacterSelectionResult.UnlockedAndSelected;
    }

    public sealed class CharacterUnlockService
    {
        private readonly ProfileSaveService saveService;

        public CharacterUnlockService(ProfileSaveService saveService)
        {
            this.saveService = saveService ?? throw new ArgumentNullException(nameof(saveService));
        }

        public CharacterSelection UnlockOrSelect(int characterIndex)
        {
            var profile = saveService.Load();
            if (characterIndex < 0 || characterIndex >= TemporaryCharacterCatalog.Count)
                return new CharacterSelection(CharacterSelectionResult.InvalidCharacter, profile);

            if (profile.IsCharacterUnlocked(characterIndex))
            {
                profile.SelectCharacter(characterIndex);
                saveService.Save(profile);
                return new CharacterSelection(CharacterSelectionResult.Selected, profile);
            }

            if (characterIndex == 3)
                return new CharacterSelection(CharacterSelectionResult.ProgressionLocked, profile);
            var definition = TemporaryCharacterCatalog.Get(characterIndex);
            if (!profile.TryUnlockAndSelectCharacter(characterIndex, definition.UnlockCost))
                return new CharacterSelection(CharacterSelectionResult.InsufficientCurrency, profile);

            saveService.Save(profile);
            return new CharacterSelection(CharacterSelectionResult.UnlockedAndSelected, profile);
        }
    }
}
