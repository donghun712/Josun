using System;

namespace Joseon.Gameplay.Persistence
{
    public sealed class StageSelectionService
    {
        private readonly ProfileSaveService saveService;

        public StageSelectionService(ProfileSaveService saveService) =>
            this.saveService = saveService ?? throw new ArgumentNullException(nameof(saveService));

        public ProfileSaveData Select(int index)
        {
            if (index < 0 || index >= TemporaryStageCatalog.Count) throw new ArgumentOutOfRangeException(nameof(index));
            var profile = saveService.Load();
            profile.SelectStage(index);
            saveService.Save(profile);
            return profile;
        }
    }
}
