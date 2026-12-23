using Joseon.Gameplay.Data;

namespace Joseon.Gameplay.Enemies
{
    // Appearance only. The five AI roles retain their existing stats, timings and attack shapes.
    public static class CampaignEnemyArtCatalog
    {
        public static readonly string[] Factions = { "Goryeo", "Joseon", "Japanese", "Qing" };
        public static readonly string[] Roles = { "Infantry", "Spearman", "Archer" };
        public static string Faction(int chapter) => chapter switch
        { 1 => "Goryeo", 2 or 3 => "Joseon", 4 or 5 => "Japanese", 6 => "Qing", _ => null };
        public static string FinalePath(int chapter) => chapter == 4 ? EnemyAnimationCatalog.Path(EnemyBehaviourType.BossCommander) :
            $"EnemyMotion/Enemy_Boss{chapter:00}_v1";
        public static string OfficerPath(int chapter, EnemyBehaviourType role) =>
            Path(chapter, role == EnemyBehaviourType.BossCommander ? EnemyBehaviourType.ArcherProjectile : role);
        public static string Path(int chapter, EnemyBehaviourType role)
        {
            var faction = Faction(chapter);
            if (faction == null || role == EnemyBehaviourType.BossCommander) return EnemyAnimationCatalog.Path(role);
            var name = role == EnemyBehaviourType.SpearThrust || role == EnemyBehaviourType.Charger ? "Spearman" :
                role == EnemyBehaviourType.ArcherProjectile || role == EnemyBehaviourType.BurstArcher ? "Archer" : "Infantry";
            return "EnemyMotion/Enemy_" + faction + "_" + name + "_v1";
        }
    }
}
