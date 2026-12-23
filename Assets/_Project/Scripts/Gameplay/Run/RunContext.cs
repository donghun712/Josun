using System;
using System.Collections.Generic;
using Joseon.Core.Content;

namespace Joseon.Gameplay.Run
{
    /// <summary>
    /// Mutable state for one run. This object is discarded when the player returns to frontend.
    /// It deliberately contains no persistent account progression.
    /// </summary>
    public sealed class RunContext
    {
        private readonly List<RunItemState> weapons = new List<RunItemState>(5);
        private readonly List<RunItemState> passives = new List<RunItemState>(5);

        public RunContext(ContentId stageId, ContentId characterId, int randomSeed)
        {
            if (stageId.IsEmpty)
            {
                throw new ArgumentException("Stage ID is required.", nameof(stageId));
            }

            if (characterId.IsEmpty)
            {
                throw new ArgumentException("Character ID is required.", nameof(characterId));
            }

            StageId = stageId;
            CharacterId = characterId;
            RandomSeed = randomSeed;
            Level = 1;
        }

        public const int MaxWeaponSlots = 5;
        public const int MaxPassiveSlots = 5;

        public ContentId StageId { get; }
        public ContentId CharacterId { get; }
        public int RandomSeed { get; }
        public int Level { get; private set; }
        public int Experience { get; private set; }
        public int RunCurrency { get; private set; }
        public bool HasUsedRevive { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public IReadOnlyList<RunItemState> Weapons => weapons;
        public IReadOnlyList<RunItemState> Passives => passives;

        public void SetElapsedSeconds(float seconds)
        {
            ElapsedSeconds = Math.Max(0f, seconds);
        }

        public void AddExperience(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            Experience = checked(Experience + amount);
        }

        public void AddRunCurrency(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            RunCurrency = checked(RunCurrency + amount);
        }

        public void SetLevel(int level)
        {
            if (level < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(level));
            }

            Level = level;
        }

        public bool TryUseRevive()
        {
            if (HasUsedRevive)
            {
                return false;
            }

            HasUsedRevive = true;
            return true;
        }

        public bool TryAddWeapon(ContentId id, int level = 1) =>
            TryAddItem(weapons, MaxWeaponSlots, id, level);

        public bool TryAddPassive(ContentId id, int level = 1) =>
            TryAddItem(passives, MaxPassiveSlots, id, level);

        private static bool TryAddItem(
            ICollection<RunItemState> items,
            int capacity,
            ContentId id,
            int level)
        {
            if (id.IsEmpty || level < 1 || items.Count >= capacity)
            {
                return false;
            }

            foreach (var item in items)
            {
                if (item.Id == id)
                {
                    return false;
                }
            }

            items.Add(new RunItemState(id, level));
            return true;
        }
    }

    public sealed class RunItemState
    {
        public RunItemState(ContentId id, int level)
        {
            Id = id;
            Level = level;
        }

        public ContentId Id { get; }
        public int Level { get; private set; }

        public void SetLevel(int level)
        {
            if (level < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(level));
            }

            Level = level;
        }
    }
}

