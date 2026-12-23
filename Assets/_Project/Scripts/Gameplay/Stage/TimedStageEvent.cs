using System;

namespace Joseon.Gameplay.Stage
{
    public sealed class TimedStageEvent
    {
        public TimedStageEvent(float triggerSeconds)
        {
            if (triggerSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(triggerSeconds));
            TriggerSeconds = triggerSeconds;
        }

        public float TriggerSeconds { get; }
        public bool HasTriggered { get; private set; }

        public bool TryTrigger(float previousSeconds, float currentSeconds)
        {
            if (previousSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(previousSeconds));
            if (currentSeconds < previousSeconds) throw new ArgumentOutOfRangeException(nameof(currentSeconds));
            if (HasTriggered || currentSeconds < TriggerSeconds) return false;
            if (previousSeconds > TriggerSeconds) return false;

            HasTriggered = true;
            return true;
        }
    }
}
