using System.Collections.Generic;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Stage;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    [DisallowMultipleComponent]
    public sealed class PrototypeColdExposure : MonoBehaviour
    {
        public const string DamageSourceId = "environment.hypothermia";
        private Health health;
        private PlayerMotor motor;
        private StageWarmthMap warmthMap;
        private readonly List<Vector2> markers = new List<Vector2>(45);
        public ColdExposureState State { get; private set; }
        public WarmthQuery Warmth { get; private set; }
        public bool IsActive => isActiveAndEnabled && State != null && State.Enabled;
        public void Initialize(StageEnvironmentData data, StageTraversalMap traversal, Health playerHealth, PlayerMotor playerMotor)
        {
            if (motor != null) motor.SetEnvironmentSpeedMultiplier(1f);
            health = playerHealth; motor = playerMotor;
            State = new ColdExposureState(data != null && data.HasColdExposure ? data.ColdExposure : default);
            warmthMap = new StageWarmthMap(data, traversal);
            Warmth = health == null ? default : warmthMap.Query(health.transform.position);
        }
        public void Advance(float seconds, bool active)
        {
            if (!IsActive) { motor?.SetEnvironmentSpeedMultiplier(1f); return; }
            if (!active || seconds <= 0f || health == null || !health.IsAlive) return;
            Warmth = warmthMap.Query(health.transform.position);
            var ticks = State.Advance(seconds, Warmth.IsWarming, true);
            motor?.SetEnvironmentSpeedMultiplier(State.MovementMultiplier);
            if (ticks > 0) health.TakeEnvironmentalDamage(health.MaxHealth * State.Settings.DamageHealthFraction * ticks, DamageSourceId);
        }
        public IReadOnlyList<Vector2> NearbyMarkers
        {
            get
            {
                if (IsActive && health != null) warmthMap.CopyNearbySources(health.transform.position, markers);
                else markers.Clear();
                return markers;
            }
        }
        public void ResetForRevive()
        { State?.Reset(); motor?.SetEnvironmentSpeedMultiplier(1f); }
        private void OnDisable() => motor?.SetEnvironmentSpeedMultiplier(1f);
    }
}
