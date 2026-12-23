using System;

namespace Joseon.Gameplay.Persistence
{
    public sealed class RevivalPurchaseService
    {
        public const int TemporaryCost = 50;
        private readonly ProfileSaveService saveService;
        public RevivalPurchaseService(ProfileSaveService service) => saveService = service ?? throw new ArgumentNullException(nameof(service));

        public bool TryPurchase(out ProfileSaveData profile)
        {
            profile = saveService.Load();
            if (!profile.TrySpendCurrency(TemporaryCost)) return false;
            saveService.Save(profile); // Pay durably before reviving; controller enforces one purchase per run.
            return true;
        }
    }
}
