namespace Joseon.Gameplay.Persistence
{
    // Indices are persisted. Append new honours without reordering the existing rows.
    public static class CampaignHonours
    {
        private static readonly int[] targets = {1, 250, 30, 5, 10, 50, 1, 6, 30, 353};
        private static readonly int[] rewards = {25,35,40,60,70,80,100,150,200,300};
        public static int Count => targets.Length;
        public static int Goal(int i) => i==9 ? NationalTreasureCatalog.Count : targets[i];
        public static int Reward(int i) => rewards[i];
        public static int Progress(ProfileSaveData p, int i)
        {
            switch(i)
            {
                case 0: return p.TotalClears;
                case 1: return p.BestKills;
                case 2: return p.BestLevel;
                case 3: return p.TotalClears;
                case 4: return p.WeaponCollectibleCount;
                case 5: case 9: return p.CollectibleCount;
                case 6: return p.HasStageCleared(21) ? 1 : 0;
                case 7: case 8:
                    int cleared = 0;
                    for (int s=2; s<TemporaryStageCatalog.Count; s++)
                        if ((i==8 || TemporaryStageCatalog.StageNumber(s)==5) && p.HasStageCleared(s)) cleared++;
                    return cleared;
                default: throw new System.ArgumentOutOfRangeException(nameof(i));
            }
        }
    }
}
