using System;
using System.Collections.Generic;

namespace Joseon.Gameplay.Progression
{
    public sealed class UpgradeChoiceService
    {
        public const double OwnedUpgradeWeight = 1.5;
        public static double SelectionWeight(UpgradeChoice choice) => !choice.IsEvolution && choice.CurrentLevel > 0 ? OwnedUpgradeWeight : 1.0;
        public UpgradeChoice[] CreateChoices(
            int seed,
            int level,
            LoadoutRuntime loadout,
            IReadOnlyList<UpgradeDefinition> catalog)
        {
            return CreateChoices(seed, level, loadout, catalog, Array.Empty<EvolutionDefinition>());
        }

        public UpgradeChoice[] CreateChoices(
            int seed,
            int level,
            LoadoutRuntime loadout,
            IReadOnlyList<UpgradeDefinition> catalog,
            IReadOnlyList<EvolutionDefinition> evolutions,
            UpgradeChoice? specialEvolution = null,
            bool guaranteeSpecialEvolution = false)
        {
            if (loadout == null) throw new ArgumentNullException(nameof(loadout));
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (evolutions == null) throw new ArgumentNullException(nameof(evolutions));

            return CreateChoices(seed, level, loadout, catalog, evolutions, false, specialEvolution, guaranteeSpecialEvolution);
        }

        public UpgradeChoice[] CreateOwnedChoices(
            int seed,
            int rewardIndex,
            LoadoutRuntime loadout,
            IReadOnlyList<UpgradeDefinition> catalog,
            IReadOnlyList<EvolutionDefinition> evolutions)
        {
            return CreateChoices(seed, rewardIndex, loadout, catalog, evolutions, true);
        }

        private static UpgradeChoice[] CreateChoices(
            int seed,
            int sequence,
            LoadoutRuntime loadout,
            IReadOnlyList<UpgradeDefinition> catalog,
            IReadOnlyList<EvolutionDefinition> evolutions,
            bool ownedOnly,
            UpgradeChoice? specialEvolution = null,
            bool guaranteeSpecialEvolution = false)
        {
            if (loadout == null) throw new ArgumentNullException(nameof(loadout));
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (evolutions == null) throw new ArgumentNullException(nameof(evolutions));

            var eligible = new List<UpgradeChoice>(catalog.Count);
            var guaranteed = new List<UpgradeChoice>();
            if (!ownedOnly && specialEvolution.HasValue)
            {
                if (guaranteeSpecialEvolution) guaranteed.Add(specialEvolution.Value);
                else eligible.Add(specialEvolution.Value);
            }
            for (var i = 0; i < evolutions.Count; i++)
            {
                if (ownedOnly || !loadout.CanEvolve(evolutions[i])) continue;
                // Each recipe gets its own first offer. A ready fusion must not retire the normal branch.
                var choice = new UpgradeChoice(evolutions[i]);
                // If the player postponed Gakgung while building the second ingredient,
                // present both paths on the first fusion offer. Later rolls remain random.
                bool firstBranch = false;
                if (evolutions[i].ConsumedWeaponId.IsEmpty)
                    for(int j=0;j<evolutions.Count;j++)
                        if (!evolutions[j].ConsumedWeaponId.IsEmpty && evolutions[j].SourceWeaponId==evolutions[i].SourceWeaponId &&
                            !loadout.WasEvolutionGuaranteed(evolutions[j].Id) && loadout.CanEvolve(evolutions[j]))
                        { firstBranch=true; break; }
                if (firstBranch || !loadout.WasEvolutionGuaranteed(evolutions[i].Id)) guaranteed.Add(choice);
                else eligible.Add(choice);
            }

            for (var i = 0; i < catalog.Count; i++)
            {
                var definition = catalog[i];
                if (loadout.CanApply(definition) && (!ownedOnly || loadout.GetLevel(definition.Id) > 0))
                {
                    eligible.Add(new UpgradeChoice(definition, loadout.GetLevel(definition.Id)));
                }
            }

            var random = new Random(unchecked(seed * 397 ^ sequence * 7919));
            var count = Math.Min(Math.Max(3, guaranteed.Count), eligible.Count + guaranteed.Count);
            var result = new UpgradeChoice[count];
            for (var i = 0; i < guaranteed.Count; i++)
            {
                result[i] = guaranteed[i];
                loadout.MarkEvolutionGuaranteed(guaranteed[i].Evolution.Id);
            }
            // Weighted sampling WITHOUT replacement. No owned card or position is guaranteed.
            // Seen-but-unselected evolutions rejoin the ordinary random pool, at weight 1.
            for (var i = guaranteed.Count; i < count; i++)
            {
                var total = 0.0;
                foreach (var choice in eligible) total += SelectionWeight(choice);
                var roll = random.NextDouble() * total;
                var selected = eligible.Count - 1;
                for (var j = 0; j < eligible.Count; j++)
                {
                    roll -= SelectionWeight(eligible[j]);
                    if (roll >= 0.0) continue;
                    selected = j; break;
                }
                result[i] = eligible[selected]; eligible.RemoveAt(selected);
            }
            return result;
        }
    }
}
