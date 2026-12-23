using System;
using System.Collections.Generic;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    public sealed class PlayerArsenal : MonoBehaviour
    {
        private readonly Dictionary<ContentId, WeaponData> definitions = new Dictionary<ContentId, WeaponData>();
        private readonly Dictionary<ContentId, IWeaponRuntime> activeWeapons = new Dictionary<ContentId, IWeaponRuntime>();
        private readonly Dictionary<ContentId, int> weaponLevels = new Dictionary<ContentId, int>();
        private readonly HashSet<ContentId> retiredFusionWeapons = new HashSet<ContentId>();
        private float globalDamageMultiplier = 1f;
        private float globalCooldownMultiplier = 1f;
        private float globalRangeMultiplier = 1f;
        private float globalDurationMultiplier = 1f;
        private float globalProjectileSpeedMultiplier = 1f;

        public float DamageScale => globalDamageMultiplier;
        public float AttackRateScale => 1f / globalCooldownMultiplier;
        public int ActiveWeaponCount => activeWeapons.Count;
        public string PrimaryWeaponCosmeticId { get; private set; }
        public event Action<string> WeaponAcquired;

        public void Initialize(
            WeaponData startingWeapon,
            IReadOnlyList<WeaponData> weaponPool,
            IReadOnlyList<WeaponEvolutionData> evolutionPool)
        {
            if (startingWeapon == null) throw new ArgumentNullException(nameof(startingWeapon));
            PrimaryWeaponCosmeticId = startingWeapon.Id.Value;
            GetComponent<Joseon.Gameplay.Player.PlayerSpriteFacingVisual>()?.ConfigurePrimaryAttack(startingWeapon.Behaviour);
            definitions.Clear();
            activeWeapons.Clear();
            weaponLevels.Clear();
            retiredFusionWeapons.Clear();
            definitions[startingWeapon.Id] = startingWeapon;
            for (var i = 0; i < weaponPool.Count; i++)
            {
                if (weaponPool[i] != null) definitions[weaponPool[i].Id] = weaponPool[i];
            }
            for (var i = 0; i < evolutionPool.Count; i++)
            {
                var evolution = evolutionPool[i];
                if (evolution != null && evolution.EvolvedWeapon != null)
                    definitions[evolution.EvolvedWeapon.Id] = evolution.EvolvedWeapon;
            }

            Acquire(startingWeapon.Id);
        }

        public bool HasWeapon(ContentId id) => activeWeapons.ContainsKey(id);
        public WeaponData DefinitionFor(ContentId id) => definitions.TryGetValue(id, out var data) ? data : null;
        public void RegisterDefinition(WeaponData data) { if (data != null) definitions[data.Id] = data; }

        public bool AcquireOrUpgrade(ContentId id, bool isNew)
        {
            if (isNew) return Acquire(id);
            if (!activeWeapons.TryGetValue(id, out var runtime) || !definitions.TryGetValue(id, out var data)) return false;
            var level = weaponLevels[id];
            if (level >= data.MaxLevel) return false;
            if (runtime is NavalWeapon naval) naval.SetLevel(level + 1);
            else if (runtime is BowProjectileWeapon bow)
                bow.SetProjectileCount(Mathf.Min(data.ProjectileCount + data.MaxLevel - 1,
                    bow.ProjectileCount + Mathf.RoundToInt(data.LevelUpEffectValue)));
            else if (runtime is OrbitCoinWeapon wisps)
                wisps.SetWispCount(Mathf.Min(data.ProjectileCount + data.MaxLevel - 1,
                    wisps.WispCount + Mathf.RoundToInt(data.LevelUpEffectValue)));
            else
            {
                // Ratios replace only this weapon's additive layer, retaining passive/account layers.
                runtime.MultiplyDamage(UpgradeRatio(data.LevelUpEffectValue, level));
                var sizeRatio = UpgradeRatio(data.LevelUpRangeBonus, level);
                // A rank grows the footprint around the same landing spot. Global reach still moves it.
                if (runtime is AreaWeapon field) field.MultiplyRadius(sizeRatio);
                else runtime.MultiplyRange(sizeRatio);
                runtime.MultiplyCooldown(1f / UpgradeRatio(data.LevelUpAttackSpeedBonus, level));
                if (runtime is AreaWeapon area) area.MultiplyDuration(UpgradeRatio(data.LevelUpDurationBonus, level));
                if (runtime is MatchlockWeapon matchlock) matchlock.SetTargetCount(data.PenetrationTargetCount + level);
            }
            weaponLevels[id] = level + 1;
            if (runtime is RegeneratingShieldWeapon shield) shield.SetLevel(level + 1);
            UpdateSwordAppearance(id, runtime, level + 1);
            return true;
        }

        private static float UpgradeRatio(float bonus, int currentLevel) =>
            (1f + currentLevel * bonus) / (1f + (currentLevel - 1) * bonus);

        public void MultiplyAllDamage(float multiplier)
        {
            globalDamageMultiplier *= multiplier;
            foreach (var runtime in activeWeapons.Values) runtime.MultiplyDamage(multiplier);
        }

        public void MultiplyAllCooldown(float multiplier)
        {
            globalCooldownMultiplier *= multiplier;
            foreach (var runtime in activeWeapons.Values) runtime.MultiplyCooldown(multiplier);
        }

        public void MultiplyAllRange(float multiplier)
        {
            globalRangeMultiplier *= multiplier;
            foreach (var runtime in activeWeapons.Values) runtime.MultiplyRange(multiplier);
        }

        public void MultiplyAllDuration(float multiplier)
        {
            globalDurationMultiplier *= multiplier;
            foreach (var pair in activeWeapons) ApplyDuration(pair.Value, definitions[pair.Key], multiplier);
        }
        public void MultiplyAllProjectileSpeed(float multiplier)
        {
            globalProjectileSpeedMultiplier *= multiplier;
            foreach (var runtime in activeWeapons.Values) ApplyProjectileSpeed(runtime, multiplier);
        }
        private static void ApplyProjectileSpeed(IWeaponRuntime runtime, float multiplier)
        {
            if (runtime is BowProjectileWeapon bow) bow.MultiplyProjectileSpeed(multiplier);
            if (runtime is JoseonRelicWeapon relic) relic.MultiplyProjectileSpeed(multiplier);
        }

        private static void ApplyDuration(IWeaponRuntime runtime, WeaponData data, float multiplier)
        {
            if (runtime is AreaWeapon area && data.Behaviour == WeaponBehaviourType.FireArea) area.MultiplyDuration(multiplier);
            else if (runtime is OrbitCoinWeapon wisps) wisps.MultiplyDuration(multiplier);
            else if (runtime is BowProjectileWeapon bow) bow.MultiplyDuration(multiplier);
            else if (runtime is JoseonRelicWeapon relic) relic.MultiplyDuration(multiplier);
        }

        public bool CanEvolve(ContentId sourceWeaponId, ContentId evolvedWeaponId, ContentId consumedWeaponId = default) =>
            activeWeapons.ContainsKey(sourceWeaponId) && definitions.ContainsKey(evolvedWeaponId) && !activeWeapons.ContainsKey(evolvedWeaponId) &&
            (!(activeWeapons[sourceWeaponId] is RegeneratingShieldWeapon) ||
                (evolvedWeaponId.Value == "weapon.shield.evolved" && sourceWeaponId.Value == "weapon.shield" &&
                 weaponLevels[sourceWeaponId] >= definitions[sourceWeaponId].MaxLevel && consumedWeaponId.IsEmpty)) &&
            (consumedWeaponId.IsEmpty || (consumedWeaponId != sourceWeaponId && activeWeapons.ContainsKey(consumedWeaponId)));

        public bool Evolve(ContentId sourceWeaponId, ContentId evolvedWeaponId, ContentId consumedWeaponId = default)
        {
            if (!CanEvolve(sourceWeaponId, evolvedWeaponId, consumedWeaponId)) return false;
            if (!activeWeapons.TryGetValue(sourceWeaponId, out var sourceRuntime)) return false;
            if (!definitions.ContainsKey(evolvedWeaponId) || activeWeapons.ContainsKey(evolvedWeaponId)) return false;

            if (sourceRuntime is RegeneratingShieldWeapon shield &&
                definitions[evolvedWeaponId].Behaviour == WeaponBehaviourType.RegeneratingShield)
            {
                // Reuse the single shield component: deferred destruction would prevent adding
                // its replacement and would reset a consumed/held charge and passive stat layers.
                activeWeapons.Remove(sourceWeaponId); weaponLevels.Remove(sourceWeaponId);
                activeWeapons.Add(evolvedWeaponId, shield); weaponLevels.Add(evolvedWeaponId, 1);
                shield.TelemetryId = evolvedWeaponId.Value; shield.SetEvolved(true);
                if (PrimaryWeaponCosmeticId == sourceWeaponId.Value) PrimaryWeaponCosmeticId = evolvedWeaponId.Value;
                retiredFusionWeapons.Add(sourceWeaponId);
                WeaponAcquired?.Invoke(evolvedWeaponId.Value);
                return true;
            }

            var inheritedArrowCount = sourceRuntime is BowProjectileWeapon sourceBow ? sourceBow.ProjectileCount : 0;
            var inheritedTargetCount = sourceRuntime is MatchlockWeapon sourceMatchlock ? sourceMatchlock.TargetCount : 0;
            var inheritedSwordDamage = sourceRuntime is MeleeArcWeapon sourceSword ? sourceSword.Damage : 0;
            var inheritedSwordRange = sourceRuntime is MeleeArcWeapon sourceMelee ? sourceMelee.Range : 0;
            var inheritedSwordCooldown = sourceRuntime is MeleeArcWeapon sourceBlade ? sourceBlade.Cooldown : 0;
            var inheritedSwordArc = sourceRuntime is MeleeArcWeapon sourceArc ? sourceArc.ArcDegrees : 90;
            if (sourceRuntime is AreaWeapon sourceArea) sourceArea.CancelAllEffects();
            activeWeapons.Remove(sourceWeaponId);
            weaponLevels.Remove(sourceWeaponId);
            if (sourceRuntime is Behaviour behaviour) behaviour.enabled = false;
            if (sourceRuntime is Component component)
            {
                if (Application.isPlaying) Destroy(component);
                else DestroyImmediate(component);
            }
            var acquired = Acquire(evolvedWeaponId);
            if (acquired && PrimaryWeaponCosmeticId == sourceWeaponId.Value) PrimaryWeaponCosmeticId = evolvedWeaponId.Value;
            if (acquired && evolvedWeaponId.Value == "weapon.sword.long" && activeWeapons[evolvedWeaponId] is MeleeArcWeapon longSword)
                longSword.Initialize(inheritedSwordDamage, inheritedSwordCooldown, inheritedSwordRange * 1.5f, Mathf.Max(90f,inheritedSwordArc));
            if (acquired) retiredFusionWeapons.Add(sourceWeaponId);
            if (acquired && !consumedWeaponId.IsEmpty)
            {
                RemoveWeapon(consumedWeaponId);
                retiredFusionWeapons.Add(sourceWeaponId);
                retiredFusionWeapons.Add(consumedWeaponId);
            }
            // Fire-trail fusion has its own fixed volley count, not the original bow's Lv5 arrows.
            if (acquired && inheritedArrowCount > 0 && !definitions[evolvedWeaponId].LeavesFireTrail &&
                !definitions[evolvedWeaponId].PiercesToMaximumRange && activeWeapons[evolvedWeaponId] is BowProjectileWeapon evolvedBow)
                evolvedBow.SetProjectileCount(Mathf.Max(evolvedBow.ProjectileCount, inheritedArrowCount));
            if (acquired && inheritedTargetCount > 0 && activeWeapons[evolvedWeaponId] is MatchlockWeapon evolvedMatchlock)
                evolvedMatchlock.SetTargetCount(Mathf.Max(evolvedMatchlock.TargetCount, inheritedTargetCount));
            return acquired;
        }

        private void RemoveWeapon(ContentId id)
        {
            var runtime = activeWeapons[id]; activeWeapons.Remove(id); weaponLevels.Remove(id);
            if (runtime is AreaWeapon area) area.CancelAllEffects();
            if (runtime is Behaviour behaviour) behaviour.enabled = false;
            if (runtime is Component component)
            { if (Application.isPlaying) Destroy(component); else DestroyImmediate(component); }
        }

        private bool Acquire(ContentId id)
        {
            if (retiredFusionWeapons.Contains(id) || activeWeapons.ContainsKey(id) || !definitions.TryGetValue(id, out var data)) return false;

            IWeaponRuntime runtime;
            switch (data.Behaviour)
            {
                case WeaponBehaviourType.SwordArc:
                    var sword = gameObject.AddComponent<MeleeArcWeapon>();
                    sword.Initialize(data.Damage, data.Cooldown, data.Range, data.ArcDegrees);
                    runtime = sword;
                    break;
                case WeaponBehaviourType.SpearThrust:
                    var spear = gameObject.AddComponent<LinearMeleeWeapon>();
                    spear.Initialize(data.Damage, data.Cooldown, data.Range, data.SecondarySize);
                    spear.SetKnockback(data.KnockbackDistance);
                    runtime = spear;
                    break;
                case WeaponBehaviourType.BowProjectile:
                    var bow = gameObject.AddComponent<BowProjectileWeapon>();
                    bow.Initialize(data.Damage, data.Cooldown, data.SecondarySize, data.ProjectileSpeed, data.ProjectileLifetime);
                    bow.SetProjectileCount(data.ProjectileCount);
                    bow.ConfigureFireTrail(data);
                    runtime = bow;
                    break;
                case WeaponBehaviourType.MatchlockShot:
                    var matchlock = gameObject.AddComponent<MatchlockWeapon>();
                    matchlock.Initialize(data.Damage, data.Cooldown, data.Range, data.SecondarySize);
                    matchlock.SetTargetCount(data.PenetrationTargetCount);
                    runtime = matchlock;
                    break;
                case WeaponBehaviourType.OrbitCoins:
                    var coins = gameObject.AddComponent<OrbitCoinWeapon>();
                    coins.Initialize(data);
                    runtime = coins;
                    break;
                case WeaponBehaviourType.FireArea:
                case WeaponBehaviourType.ThrownExplosion:
                    var area = gameObject.AddComponent<AreaWeapon>();
                    area.Initialize(data);
                    runtime = area;
                    break;
                case WeaponBehaviourType.RegeneratingShield:
                    if (GetComponent<RegeneratingShieldWeapon>() != null) return false;
                    var shield = gameObject.AddComponent<RegeneratingShieldWeapon>();
                    shield.Initialize(data.Cooldown); shield.SetEvolved(id.Value == "weapon.shield.evolved"); runtime = shield;
                    break;
                case WeaponBehaviourType.RoyalAura:
                    var aura = gameObject.AddComponent<RoyalAuraWeapon>(); aura.Initialize(data); runtime = aura;
                    break;
                case WeaponBehaviourType.SingijeonRocket:
                case WeaponBehaviourType.RoyalSeal:
                    var relic = gameObject.AddComponent<JoseonRelicWeapon>(); relic.Initialize(data); runtime = relic;
                    break;
                case WeaponBehaviourType.NavalCannon:
                case WeaponBehaviourType.NavalArchers:
                case WeaponBehaviourType.NavalScatter:
                case WeaponBehaviourType.NavalMouthFlame:
                    var naval = gameObject.AddComponent<NavalWeapon>(); naval.Initialize(data); runtime = naval;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }

            runtime.MultiplyDamage(globalDamageMultiplier);
            runtime.MultiplyCooldown(globalCooldownMultiplier);
            runtime.MultiplyRange(globalRangeMultiplier);
            ApplyDuration(runtime, data, globalDurationMultiplier);
            ApplyProjectileSpeed(runtime, globalProjectileSpeedMultiplier);
            runtime.TelemetryId = data.Id.Value;
            activeWeapons.Add(id, runtime);
            weaponLevels.Add(id, 1);
            UpdateSwordAppearance(id, runtime, 1);
            WeaponAcquired?.Invoke(id.Value);
            return true;
        }
        private void UpdateSwordAppearance(ContentId id, IWeaponRuntime runtime, int level)
        {
            if (!(runtime is MeleeArcWeapon sword)) return;
            var awakened = Joseon.Gameplay.Prototype.ContentDisplayNames.IsSaingeom(id.Value, level);
            sword.SetSaingeom(awakened);
            sword.SetAlternatingStrikes(id.Value == "weapon.sword.evolved");
            sword.SetStrikesPerAttack(id.Value == "weapon.sword.long" ? 2 : 1);
            var visual = GetComponent<Joseon.Gameplay.Player.PlayerSpriteFacingVisual>();
            visual?.SetSwordSkin(awakened);
            visual?.SetLongSwordSkin(id.Value == "weapon.sword.long");
        }
    }
}
