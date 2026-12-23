using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Progression;

namespace Joseon.Gameplay.Prototype
{
    // Item-local numbers: never simulate an upgrade or mutate the active weapon to preview it.
    public static class WeaponCardNumbers
    {
        private readonly struct Stat
        {
            public readonly string Key, Label, Unit;
            public readonly float Value;
            public Stat(string key, string label, float value, string unit = "") { Key = key; Label = label; Value = value; Unit = unit; }
        }
        public static string Compare(UpgradeChoice choice, WeaponData next, WeaponData source, bool en, bool turtle)
        {
            if (next == null) return (en ? "Bonus " : "강화 ") + "+" + (choice.Definition.EffectValue * choice.CurrentLevel * 100).ToString("0.#", CultureInfo.InvariantCulture) + "% → +" +
                (choice.Definition.EffectValue * choice.NextLevel * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";
            var before = Values(choice.IsEvolution ? source : next,
                choice.IsEvolution ? choice.Evolution.RequiredWeaponLevel : choice.CurrentLevel, en, turtle);
            var after = Values(next, choice.IsEvolution ? 1 : choice.NextLevel, en, turtle);
            if (choice.IsEvolution && next.Id.Value == "weapon.sword.long")
                for (var i = 0; i < after.Count; i++)
                {
                    var stat = after[i]; var inherited = before.FirstOrDefault(s => s.Key == stat.Key).Value;
                    if (stat.Key == "damage" || stat.Key == "interval" || stat.Key == "reach")
                        after[i] = new Stat(stat.Key, stat.Label, stat.Key == "reach" ? inherited * 1.5f : stat.Key == "interval" ? UnityEngine.Mathf.Max(.3f, inherited) : inherited, stat.Unit);
                }
            if (!choice.IsEvolution && choice.CurrentLevel == 0)
                return string.Join("\n", after.Select(stat => stat.Label + " " + Format(stat.Value) + stat.Unit));
            var rows = new List<string>();
            foreach (var stat in after)
            {
                var old = before.FirstOrDefault(s => s.Key == stat.Key).Value;
                if (System.Math.Abs(old - stat.Value) < .0001f) continue;
                rows.Add(stat.Label + " " + Format(old) + " → " + Format(stat.Value) + stat.Unit);
            }
            return rows.Count > 0 ? string.Join("\n", rows) : (en ? "Damage " : "피해 ") + Format(next.Damage) + " → " + Format(next.Damage);
        }
        private static string Format(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        private static List<Stat> Values(WeaponData data, int level, bool en, bool turtle)
        {
            var result = new List<Stat>(); if (data == null || level <= 0) return result;
            var rank = level - 1;
            var countWeapon = data.Behaviour == WeaponBehaviourType.BowProjectile || data.Behaviour == WeaponBehaviourType.OrbitCoins;
            var naval = data.Behaviour == WeaponBehaviourType.NavalCannon || data.Behaviour == WeaponBehaviourType.NavalArchers || data.Behaviour == WeaponBehaviourType.NavalScatter;
            var damage = data.Damage * (countWeapon || data.Behaviour == WeaponBehaviourType.NavalArchers ? 1 : 1 + rank * data.LevelUpEffectValue);
            if (naval && turtle && data.Behaviour != WeaponBehaviourType.NavalScatter) damage *= .75f;
            if (damage > 0) result.Add(new Stat("damage", en ? "Damage" : "피해", damage));
            if (data.Behaviour != WeaponBehaviourType.RegeneratingShield)
            {
                var interval = data.Cooldown / (1 + rank * data.LevelUpAttackSpeedBonus);
                if (data.Behaviour == WeaponBehaviourType.BowProjectile) interval += data.LeavesFireTrail ? .24f : .12f;
                else if (data.Behaviour == WeaponBehaviourType.SpearThrust) interval += .12f;
                else if (data.Behaviour == WeaponBehaviourType.MatchlockShot) interval += .32f;
                else if (data.Id.Value == "weapon.sword.long") interval = UnityEngine.Mathf.Max(.3f, interval);
                result.Add(new Stat("interval", en ? "Attack interval" : "공격 간격", interval, en ? "s" : "초"));
            }
            if (countWeapon) result.Add(new Stat("count", data.Behaviour == WeaponBehaviourType.OrbitCoins ? en ? "Wisps" : "도깨비불" : en ? "Arrows" : "화살",
                data.ProjectileCount + rank * data.LevelUpEffectValue, en ? "" : data.Behaviour == WeaponBehaviourType.OrbitCoins ? "개" : "발"));
            if (data.Behaviour == WeaponBehaviourType.SwordArc)
            {
                result.Add(new Stat("reach", en ? "Reach" : "사거리", data.Range * (1 + rank * data.LevelUpRangeBonus)));
                result.Add(new Stat("strikes", en ? "Slashes" : "연속 베기", data.Id.Value == "weapon.sword.long" ? 2 : 1, en ? "" : "회"));
            }
            if (data.Behaviour == WeaponBehaviourType.SpearThrust || data.Behaviour == WeaponBehaviourType.MatchlockShot)
                result.Add(new Stat("reach", en ? "Reach" : "사거리", data.Range));
            if (data.Behaviour == WeaponBehaviourType.MatchlockShot)
                result.Add(new Stat("pierce", en ? "Pierce" : "관통", data.PenetrationTargetCount + rank, en ? "" : "명"));
            if (data.Behaviour == WeaponBehaviourType.FireArea || data.Behaviour == WeaponBehaviourType.ThrownExplosion || data.Behaviour == WeaponBehaviourType.RoyalAura)
                result.Add(new Stat("radius", en ? "Radius" : "범위", (data.Behaviour == WeaponBehaviourType.RoyalAura ? data.Range : data.SecondarySize) * (1 + rank * data.LevelUpRangeBonus)));
            if (data.Behaviour == WeaponBehaviourType.FireArea)
                result.Add(new Stat("duration", en ? "Duration" : "지속시간", data.EffectDuration * (1 + rank * data.LevelUpDurationBonus), en ? "s" : "초"));
            if (data.Behaviour == WeaponBehaviourType.RegeneratingShield)
            {
                result.Add(new Stat("blocks", en ? "Blocks" : "방어 횟수", 1, en ? "" : "회"));
                result.Add(new Stat("recharge", en ? "Recharge" : "재생 시간", data.Cooldown / (1 + rank * data.LevelUpAttackSpeedBonus), en ? "s" : "초"));
            }
            if (data.KnockbackDistance > 0) result.Add(new Stat("push", en ? "Knockback" : "넉백", data.KnockbackDistance));
            if (data.Behaviour == WeaponBehaviourType.SingijeonRocket || data.Behaviour == WeaponBehaviourType.RoyalSeal)
            {
                result.Add(new Stat("radius", en ? "Radius" : "범위", data.SecondarySize * (1 + rank * data.LevelUpRangeBonus)));
                if (data.Behaviour == WeaponBehaviourType.SingijeonRocket)
                    result.Add(new Stat("count", en ? "Rockets" : "발사 수", data.ProjectileCount, en ? "" : "발"));
                else
                {
                    result.Add(new Stat("slow", en ? "Slow" : "둔화", data.MaxLevel == 1 ? 45 : 20, "%"));
                    result.Add(new Stat("duration", en ? "Duration" : "지속시간", data.EffectDuration, en ? "s" : "초"));
                }
            }
            if (data.Behaviour == WeaponBehaviourType.NavalCannon || data.Behaviour == WeaponBehaviourType.NavalArchers)
                result.Add(new Stat("banks", en ? "Firing directions" : "사격 방향", turtle ? 4 : level >= 2 ? 2 : 1));
            if (data.Behaviour == WeaponBehaviourType.NavalArchers)
                result.Add(new Stat("count", en ? "Arrows / direction" : "방향당 화살", level + 2, en ? "" : "발"));
            if (data.Behaviour == WeaponBehaviourType.NavalScatter)
                result.Add(new Stat("reach", en ? "Reach" : "사거리", data.Range * (1 + rank * .1f)));
            return result;
        }
    }
}
