using Joseon.Gameplay.Combat;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    [DisallowMultipleComponent]
    public sealed class CombatDamageNumbers : MonoBehaviour
    {
        public const int MaximumNumbers = 384;
        private readonly FloatingDamageNumber[] slots = new FloatingDamageNumber[MaximumNumbers];
        private int next, sequence;
        public int CreatedNumbers { get; private set; }
        public int DisplayedHits { get; private set; }
        public FloatingDamageNumber LastNumber { get; private set; }
        public int ActiveNumbers
        { get { var count = 0; for (var i = 0; i < CreatedNumbers; i++) if (slots[i] != null && slots[i].IsActive) count++; return count; } }
        private void OnEnable() => Health.AnyDamaged += OnDamaged;
        private void OnDisable()
        {
            Health.AnyDamaged -= OnDamaged;
            for (var i = 0; i < CreatedNumbers; i++) if (slots[i] != null) slots[i].Hide();
        }
        private void OnDamaged(Health target, DamageRequest request, DamageResult result)
        {
            if (result.Applied && target != null && target.Team == CombatTeam.Enemy && request.SourceTeam == CombatTeam.Player)
                Show(target.transform.position, result.Damage);
        }
        public FloatingDamageNumber Show(Vector3 position, float damage)
        {
            if (!isActiveAndEnabled || damage <= 0 || float.IsNaN(damage) || float.IsInfinity(damage)) return null;
            var index = -1;
            var limit = Joseon.Gameplay.Persistence.PrototypeAccessibilitySettings.SparseNumbers ? 32 : MaximumNumbers;
            for (var i = 0; i < Mathf.Min(CreatedNumbers, limit); i++)
                if (slots[i] != null && !slots[i].IsActive) { index = i; break; }
            if (index < 0)
            {
                if (CreatedNumbers < limit) index = CreatedNumbers;
                else if (limit < MaximumNumbers) return null;
                else index = next;
            }
            var view = slots[index];
            if (view == null)
            {
                var actor = new GameObject("Floating damage number (Pooled)"); actor.transform.SetParent(transform, false);
                view = slots[index] = actor.AddComponent<FloatingDamageNumber>();
                if (index == CreatedNumbers) CreatedNumbers++;
            }
            next = (index + 1) % MaximumNumbers; view.Show(position, damage, sequence++);
            DisplayedHits++; LastNumber = view; return view;
        }
        private void Update() { if (Time.timeScale > 0) Advance(Time.deltaTime); }
        public void Advance(float seconds)
        { if (seconds > 0) for (var i = 0; i < CreatedNumbers; i++) if (slots[i] != null) slots[i].Advance(seconds); }
    }
}
