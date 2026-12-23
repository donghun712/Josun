using System;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Editor
{
    public static class WeaponCollectionRevisionBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype";
        private const string CatalogPath = "Assets/_Project/Resources/Collectibles/WeaponCollectionCatalog.json";
        [Serializable] private sealed class Snapshot { public int schemaVersion = 1; public WeaponCollectibleDefinition[] entries; }
        [MenuItem("Joseon/Apply Weapon Collection Revision")]
        public static void ApplyFromCommandLine()
        {
            PrototypeLocalizationBuilder.Build(); AssetDatabase.SaveAssets();
            Debug.Log("Weapon / National Treasure collections applied. Starter weapons follow character unlocks; other entries require five separate runs.");
        }
        public static void BuildCatalog()
        {
            var weapons = AssetDatabase.FindAssets("t:WeaponData", new[] { Root })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                .OrderBy(w => w.MaxLevel == 1).ThenBy(w => (int)w.Behaviour).ThenBy(w => w.RawId, StringComparer.Ordinal).ToArray();
            var recipes = AssetDatabase.FindAssets("t:WeaponEvolutionData", new[] { Root })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            // Existing collection pages retain their indices when new weapon
            // families are registered. Save ownership itself uses stable IDs.
            var previous = File.Exists(CatalogPath) ? JsonUtility.FromJson<Snapshot>(File.ReadAllText(CatalogPath)) : null;
            var oldIds = previous?.entries?.Select(e => e.id).ToArray() ?? Array.Empty<string>();
            var entries = weapons.Select(weapon =>
            {
                var related = recipes.Where(r => r.SourceWeapon == weapon || r.EvolvedWeapon == weapon).ToArray();
                var passives = related.SelectMany(r => r.AdditionalRequiredPassive == null ? new[] { r.RequiredPassive }
                    : new[] { r.RequiredPassive, r.AdditionalRequiredPassive }).Where(p => p != null)
                    .GroupBy(p => p.RawId).Select(g => g.First()).OrderBy(p => p.RawId, StringComparer.Ordinal).ToArray();
                if (passives.Length == 0) throw new InvalidOperationException("Weapon has no evolution-related passive: " + weapon.RawId);
                return new WeaponCollectibleDefinition {
                    id = weapon.RawId, nameLocalizationKey = weapon.NameLocalizationKey,
                    fallbackName = ContentDisplayNames.Clean(new SerializedObject(weapon).FindProperty("debugDisplayName").stringValue),
                    iconId = ContentDisplayNames.Icon(weapon.RawId, 1), isEvolved = weapon.MaxLevel == 1,
                    bonusKinds = passives.Select(p => (int)Kind(p.ToUpgradeDefinition().Effect)).Distinct().OrderBy(k => k).ToArray(),
                    relatedPassiveIds = passives.Select(p => p.RawId).ToArray()
                };
            }).OrderBy(entry => { var index = Array.IndexOf(oldIds, entry.id); return index < 0 ? int.MaxValue : index; }).ToArray();
            Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
            var json = JsonUtility.ToJson(new Snapshot { entries = entries }, true);
            if (!File.Exists(CatalogPath) || File.ReadAllText(CatalogPath) != json) File.WriteAllText(CatalogPath, json);
            AssetDatabase.ImportAsset(CatalogPath, ImportAssetOptions.ForceSynchronousImport);
            WeaponCollectionCatalog.ClearCache();
        }
        private static CollectibleBonusKind Kind(UpgradeType effect) => effect switch
        {
            UpgradeType.SwordDamage => CollectibleBonusKind.Attack, UpgradeType.SwordCooldown => CollectibleBonusKind.AttackSpeed,
            UpgradeType.SwordRange => CollectibleBonusKind.Area, UpgradeType.MoveSpeed => CollectibleBonusKind.MoveSpeed,
            UpgradeType.MaxHealth => CollectibleBonusKind.Health, UpgradeType.DamageReduction => CollectibleBonusKind.Defense,
            UpgradeType.ExperienceGain => CollectibleBonusKind.Experience, UpgradeType.Magnetism => CollectibleBonusKind.Magnetism,
            UpgradeType.CurrencyGain => CollectibleBonusKind.Currency, UpgradeType.Luck => CollectibleBonusKind.Luck,
            UpgradeType.Duration => CollectibleBonusKind.Duration, _ => throw new InvalidOperationException("Unsupported collection passive stat: " + effect)
        };
        public static void SetLocalizedStrings()
        {
            var ko = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_ko.asset");
            var en = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_en.asset");
            if (ko == null || en == null) return;
            var entries = new (string key, string ko, string en)[] {
                ("frontend.collection_weapons", "무기", "Weapons"), ("frontend.collection_treasures", "국보", "National Treasures"),
                ("frontend.weapon_collection_header", "무기 수집 {0}/{1} · 기본·진화 무기", "Weapons collected {0}/{1} · base and evolved weapons"),
                ("frontend.weapon_collection_base", "기본 무기", "Base weapon"), ("frontend.weapon_collection_evolved", "진화 무기", "Evolved weapon"),
                ("frontend.weapon_collection_effect", "수집 효과: {0}", "Collection bonus: {0}"),
                ("frontend.weapon_collection_inactive", "미수집 · 효과 미적용", "Uncollected · bonus inactive"),
                ("frontend.weapon_collection_active", "수집 완료 · 다음 전투부터 적용", "Collected · applies from the next run"),
                ("frontend.weapon_collection_pending", "일반 전투에서 처음 얻거나 진화시킬 때마다 1회로 셉니다.", "Counts once per regular battle, on first acquisition or evolution."),
                ("frontend.weapon_collection_progress", "누적 획득 {0}/{1}회", "Acquired in {0}/{1} runs"),
                ("frontend.weapon_collection_character_short", "캐릭터 해금 필요", "Unlock its character"),
                ("frontend.weapon_collection_character", "{0} 해금 시 도감에 등록됩니다.", "Unlock the {0} to add this weapon to the collection."),
                ("reward.weapon_collected", "무기 도감 등록: {0} · 다음 전투부터 수집 효과 적용", "Weapon collected: {0} · bonus applies from the next run"),
                ("frontend.collection_art_header", "국보 {0}/{1} · 도트 이미지 {2}/{1}", "National Treasures {0}/{1} · pixel art {2}/{1}"),
                ("frontend.collection_totals", "무기·국보 누적 수집 효과 (계정 강화와 곱연산)", "Weapon + treasure collection bonuses (multiply account upgrades)"),
                ("collectible.stat.attack_speed", "공격 속도", "Attack speed"), ("collectible.stat.area", "공격 범위", "Attack area"),
                ("collectible.stat.duration", "지속시간", "Duration"), ("collectible.stat.magnetism", "자력", "Magnetism"),
                ("collectible.stat.currency", "재화 획득", "Currency gain")
            };
            foreach (var entry in entries) { ko.AddEntry(entry.key, entry.ko); en.AddEntry(entry.key, entry.en); }
            EditorUtility.SetDirty(ko); EditorUtility.SetDirty(en); EditorUtility.SetDirty(ko.SharedData); EditorUtility.SetDirty(en.SharedData);
        }
    }
}
