using System;
using System.IO;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Editor
{
    // Narrow migration: preserve all official metadata, IDs, ordering, art and player saves.
    public static class CollectibleBalanceRevisionBuilder
    {
        [Serializable] private sealed class Snapshot
        {
            public int schemaVersion;
            public string retrievedAt, provider, sourceUrl;
            public int officialRecordCount;
            public bool includesImages;
            public NationalTreasureDefinition[] entries;
        }

        public static void ApplyFromCommandLine()
        {
            const string path = "Assets/_Project/Resources/Collectibles/NationalTreasureCatalog.json";
            var data = JsonUtility.FromJson<Snapshot>(File.ReadAllText(path));
            if (data == null || data.schemaVersion != 1 || data.entries == null || data.entries.Length != 353)
                throw new InvalidOperationException("Expected the existing 353-item official catalog.");
            var cycle = new[] { CollectibleBonusKind.Attack, CollectibleBonusKind.Health, CollectibleBonusKind.Defense,
                CollectibleBonusKind.MoveSpeed, CollectibleBonusKind.Luck };
            var ordinary = 0; var special = 0;
            foreach (var item in data.entries)
            {
                if (item.IsSpecial)
                { item.bonusKind = (int)CollectibleBonusKind.Experience; item.bonus = .01f; special++; }
                else
                { item.bonusKind = (int)cycle[ordinary++ % cycle.Length]; item.bonus = .001f; }
            }
            if (special != 10) throw new InvalidOperationException("Expected exactly ten special treasures.");
            File.WriteAllText(path, JsonUtility.ToJson(data, true) + "\n");
            AssetDatabase.Refresh();
            var collection = LocalizationEditorSettings.GetStringTableCollection(PrototypeLocalization.TableName);
            if (collection == null) throw new InvalidOperationException("Existing localization is required.");
            var entries = new (string Key, string Ko, string En)[]
            {
                ("collectible.stat.attack", "공격력", "Attack"),
                ("collectible.stat.health", "최대 체력", "Max HP"),
                ("collectible.stat.defense", "방어력", "Defense"),
                ("collectible.stat.move", "이동 속도", "Move speed"),
                ("collectible.stat.luck", "행운", "Luck"),
                ("collectible.stat.experience", "경험치 획득", "Experience gain"),
                ("collectible.special", "★ 특별 수집품 · 추첨 가중치 1/100", "Special treasure · Draw weight 1/100"),
                ("frontend.collection_totals", "수집품 누적 효과 (계정 강화와 곱연산)", "Collection bonuses (multiply with account upgrades)"),
                ("frontend.upgrade_current", "현재", "Current"),
                ("frontend.character_header", "캐릭터 선택 (숫자 1/2/3/4)", "Select character (1/2/3/4)")
            };
            foreach (var language in new[] { SystemLanguage.Korean, SystemLanguage.English })
            {
                var locale = LocalizationEditorSettings.GetLocale(language);
                var table = locale == null ? null : collection.GetTable(locale.Identifier) as StringTable;
                if (table == null) throw new InvalidOperationException("Missing existing locale: " + language);
                foreach (var entry in entries) table.AddEntry(entry.Key, language == SystemLanguage.Korean ? entry.Ko : entry.En);
                EditorUtility.SetDirty(table); EditorUtility.SetDirty(table.SharedData);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Collection balance applied: " + special + " special / " + ordinary + " ordinary. Stable IDs preserved.");
        }
    }
}
