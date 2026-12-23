using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public sealed partial class PrototypeFrontendController
    {
        private void DrawUpgradePage(Rect area)
        {
            const float gap = 12, cardWidth = 235;
            for (var i = 0; i < AccountUpgradeCatalog.Count; i++)
            {
                var rect = new Rect(area.x + i % 4 * (cardWidth + gap), area.y + i / 4 * 176, cardWidth, 164);
                var type = (AccountUpgradeType)i; var level = profile.GetUpgradeLevel(type);
                var max = level >= AccountUpgradeCatalog.MaximumLevel; var cost = max ? 0 : AccountUpgradeCatalog.GetCost(type, level);
                FrontendTheme.Box(rect);
                if (padActive && i == padIndex) FrontendTheme.Corners(rect, FrontendTheme.Brass);
                PrototypeItemIcons.Draw(new Rect(rect.x + 12, rect.y + 14, 50, 50), PrototypeItemIcons.AccountId(i));
                frontendTheme.Text(new Rect(rect.x + 76, rect.y + 14, cardWidth - 88, 26), PrototypeLocalization.Get("account." + i, T("강화", "Upgrade") + " " + (i + 1)), 19, null, true);
                frontendTheme.Text(new Rect(rect.x + 76, rect.y + 45, cardWidth - 88, 22), "Lv " + level + " / " + AccountUpgradeCatalog.MaximumLevel, 15, FrontendTheme.Muted);
                var scale = type == AccountUpgradeType.MaxHealth ? 1f : 100f; var unit = type == AccountUpgradeType.MaxHealth ? "" : "%";
                float segment=(cardWidth-28)/AccountUpgradeCatalog.MaximumLevel;
                for(int mark=0;mark<AccountUpgradeCatalog.MaximumLevel;mark++)
                    FrontendTheme.Fill(new Rect(rect.x+14+mark*segment,rect.y+72,segment-2,4),mark<level ? FrontendTheme.Stamp : FrontendTheme.Rule);
                var current = AccountUpgradeCatalog.GetCurrentBonus(type, level) * scale;
                var next = AccountUpgradeCatalog.GetCurrentBonus(type, max ? level : level + 1) * scale;
                frontendTheme.Text(new Rect(rect.x + 14, rect.y + 80, cardWidth - 28, 24), "+" + current.ToString("0.#") + unit + (max ? "" : " → +" + next.ToString("0.#") + unit), 17, FrontendTheme.Brass, alignment: TextAnchor.MiddleCenter);
                if (frontendTheme.Button(new Rect(rect.x + 12, rect.y + 117, cardWidth - 24, 34), max ? T("최대 강화", "Max level") : T("강화  ·  ", "Upgrade  ·  ") + cost + T(" 엽전", " coins"),
                    enabled: !max && profile.TemporaryCurrency >= cost, size: 16)) TryPurchase(type);
            }
            var summary = new Rect(area.x, area.y + 366, area.width, 144); FrontendTheme.Box(summary);
            frontendTheme.Text(new Rect(summary.x + 20, summary.y + 14, 936, 25), T("수집품 누적 효과", "COLLECTION BONUSES"), 18, FrontendTheme.Brass, true);
            if (!ReferenceEquals(collectionBonusProfile, profile))
            {
                collectionBonusProfile = profile;
                foreach (var kind in SummaryKinds) collectionBonuses[(int)kind] = CollectionBonusCatalog.GetBonus(profile, kind);
            }
            for (var i = 0; i < SummaryKinds.Length; i++)
                frontendTheme.Text(new Rect(summary.x + 20 + i % 4 * 238, summary.y + 52 + i / 4 * 28, 226, 24), GetBonusName(SummaryKinds[i]) + "  +" + (collectionBonuses[(int)SummaryKinds[i]] * 100).ToString("0.#") + "%", 15, FrontendTheme.Muted);
        }

        private void DrawCollectionPage(Rect area)
        {
            var weapons = collectionCategory == CollectionCategory.Weapons;
            if (frontendTheme.Button(new Rect(area.x, area.y, 164, 36), T("무기", "Weapons"), weapons, size: 17)) ShowCollection(CollectionCategory.Weapons);
            if (frontendTheme.Button(new Rect(area.x + 174, area.y, 164, 36), T("국보", "Treasures"), !weapons, size: 17)) ShowCollection(CollectionCategory.NationalTreasures);
            var ownedCount = weapons ? profile.WeaponCollectibleCount : profile.CollectibleCount;
            var total = weapons ? WeaponCollectionCatalog.Count : NationalTreasureCatalog.Count;
            frontendTheme.Text(new Rect(area.x + 358, area.y + 5, 206, 28), ownedCount + " / " + total, 19, FrontendTheme.Brass, true, TextAnchor.MiddleRight);
            GUI.SetNextControlName("CollectionSearch");
            var oldBackground = GUI.backgroundColor; GUI.backgroundColor = new Color(.94f, .88f, .736f);
            var query = GUI.TextField(new Rect(area.x, area.y + 49, 362, 34), collectionQuery);
            GUI.backgroundColor = oldBackground;
            FrontendTheme.Frame(new Rect(area.x, area.y+49,362,34), FrontendTheme.Stamp);
            collectionSearchFocused = GUI.GetNameOfFocusedControl() == "CollectionSearch";
            if (string.IsNullOrEmpty(query) && !collectionSearchFocused)
                frontendTheme.Text(new Rect(area.x + 12, area.y + 57, 338, 23), T("이름 또는 번호로 검색", "Search by name or number"), 15, FrontendTheme.Muted);
            var owned = acquiredOnly;
            if (frontendTheme.Button(new Rect(area.x + 374, area.y + 49, 190, 34), owned ? T("수집한 항목만", "Collected only") : T("전체 항목", "All entries"), owned, size: 15)) owned = !owned;
            if (visibleCollectibles == null || query != collectionQuery || owned != acquiredOnly)
            {
                collectionQuery = query; acquiredOnly = owned; visibleCollectibles = FindVisibleCollectibles(); collectionPage = 0; collectionScroll = Vector2.zero;
                selectedCollectibleIndex = visibleCollectibles.Length == 0 ? -1 : visibleCollectibles[0];
            }
            var count = visibleCollectibles.Length; collectionPage = CollectiblePageLayout.ClampPage(collectionPage, count);
            var start = CollectiblePageLayout.StartIndex(collectionPage, count); var end = CollectiblePageLayout.EndExclusive(collectionPage, count);
            for (var i = start; i < end; i++)
            {
                var index = visibleCollectibles[i]; var offset = i - start;
                var rect = new Rect(area.x + offset % 4 * 144, area.y + 101 + offset / 4 * 118, 132, 108);
                FrontendTheme.Box(rect, index == selectedCollectibleIndex);
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) { selectedCollectibleIndex = index; collectionScroll = Vector2.zero; }
                var collected = weapons ? profile.HasWeaponCollectible(index) : profile.HasCollectible(index);
                var previous = GUI.color; if (!collected) GUI.color = new Color(.62f, .67f, .66f, .9f);
                if (weapons) PrototypeItemIcons.Draw(new Rect(rect.x + 38, rect.y + 7, 56, 50), WeaponCollectionCatalog.Get(index).iconId);
                else
                {
                    var texture = NationalTreasureArtCatalog.LoadTexture(NationalTreasureCatalog.Get(index).id);
                    if (texture != null) GUI.DrawTexture(new Rect(rect.x + 38, rect.y + 7, 56, 50), texture, ScaleMode.ScaleToFit);
                }
                GUI.color = previous;
                var name = weapons ? WeaponCollectionCatalog.Get(index).DisplayName : NationalTreasureCatalog.Get(index).officialName.Trim();
                if (!weapons)
                {
                    var number = NationalTreasureCatalog.Get(index).DesignationNumber;
                    frontendTheme.Text(new Rect(rect.x + 6, rect.y + 5, 43, 20), number, 13, FrontendTheme.Brass);
                }
                frontendTheme.Text(new Rect(rect.x + 5, rect.y + 59, 122, 44), name, 14, collected ? FrontendTheme.Paper : FrontendTheme.Muted, alignment: TextAnchor.MiddleCenter, truncate: true);
                if (collected) FrontendTheme.Fill(new Rect(rect.xMax - 13, rect.y + 9, 5, 5), FrontendTheme.Brass);
            }
            if (count == 0) frontendTheme.Text(new Rect(area.x + 10, area.y + 190, 544, 60), T("일치하는 수집품이 없습니다.", "No matching entries."), 21, FrontendTheme.Muted, alignment: TextAnchor.MiddleCenter);
            if (frontendTheme.Button(new Rect(area.x, area.y + 466, 80, 36), "<", enabled: collectionPage > 0)) ChangeCollectionPage(-1);
            frontendTheme.Text(new Rect(area.x + 90, area.y + 472, 384, 26), (collectionPage + 1) + " / " + CollectiblePageLayout.PageCount(count), 18, FrontendTheme.Muted, alignment: TextAnchor.MiddleCenter);
            if (frontendTheme.Button(new Rect(area.x + 484, area.y + 466, 80, 36), ">", enabled: collectionPage + 1 < CollectiblePageLayout.PageCount(count))) ChangeCollectionPage(1);
            var detail = new Rect(area.x + 588, area.y, 388, 510); FrontendTheme.Box(detail);
            if (selectedCollectibleIndex < 0 || selectedCollectibleIndex >= total) return;
            DrawCollectionDetail(detail, weapons);
        }
        private void DrawCollectionDetail(Rect area, bool weapons)
        {
            var index = selectedCollectibleIndex;
            var acquired = weapons ? profile.HasWeaponCollectible(index) : profile.HasCollectible(index);
            var name = weapons ? WeaponCollectionCatalog.Get(index).DisplayName : NationalTreasureCatalog.Get(index).officialName.Trim();
            var status = acquired ? T("수집 완료", "Collected") : T("미수집", "Not collected");
            if (!weapons)
            {
                var number = NationalTreasureCatalog.Get(index).DesignationNumber;
                var designation = string.IsNullOrEmpty(number) ? T("국보", "National Treasure")
                    : T("국보 제" + number + "호", "National Treasure No. " + number);
                status = designation + "   ·   " + status;
            }
            frontendTheme.Text(new Rect(area.x + 22, area.y + 16, 344, 26), status, 15, acquired ? FrontendTheme.Brass : FrontendTheme.Muted);
            if (weapons) PrototypeItemIcons.Draw(new Rect(area.x + 104, area.y + 54, 180, 160), WeaponCollectionCatalog.Get(index).iconId);
            else
            {
                var texture = NationalTreasureArtCatalog.LoadTexture(NationalTreasureCatalog.Get(index).id);
                if (texture != null) GUI.DrawTexture(new Rect(area.x + 104, area.y + 54, 180, 160), texture, ScaleMode.ScaleToFit);
            }
            frontendTheme.Text(new Rect(area.x + 22, area.y + 232, 344, 64), name, 23, null, true, TextAnchor.MiddleCenter);
            FrontendTheme.Fill(new Rect(area.x + 22, area.y + 310, 344, 1), FrontendTheme.Line);
            var effect = weapons ? CollectionBonusCatalog.WeaponEffect(WeaponCollectionCatalog.Get(index)) : GetCollectibleEffect(index);
            frontendTheme.Text(new Rect(area.x + 22, area.y + 328, 344, 49), effect, 18, acquired ? FrontendTheme.Brass : FrontendTheme.Muted, alignment: TextAnchor.MiddleCenter);
            var description = weapons ? WeaponCollectionAcquisitionText(WeaponCollectionCatalog.Get(index).id) : TreasureDescription(index);
            var style = frontendTheme.Style(15); var height = style.CalcHeight(new GUIContent(description), 320);
            var viewport = new Rect(area.x + 22, area.y + 396, 344, weapons ? 94 : 62);
            collectionScroll = GUI.BeginScrollView(viewport, collectionScroll, new Rect(0, 0, 320, Mathf.Max(viewport.height, height)));
            frontendTheme.Text(new Rect(0, 0, 320, Mathf.Max(height, viewport.height)), description, 15, FrontendTheme.Muted); GUI.EndScrollView();
            if (!weapons && frontendTheme.Button(new Rect(area.x + 22, area.y + 470, 344, 28), T("유물 정보 · 출처 보기", "Artifact details & source"), size: 14))
            {
                var definition = NationalTreasureCatalog.Get(index); var art = NationalTreasureArtCatalog.Get(definition.id);
                Application.OpenURL(art == null ? definition.sourceUrl : string.IsNullOrEmpty(art.photoSourcePage) ? art.sourcePage : art.photoSourcePage);
            }
        }
        private string TreasureDescription(int index)
        {
            var item = NationalTreasureCatalog.Get(index); var art = NationalTreasureArtCatalog.Get(item.id);
            if (art == null) return item.region;
            var description = art.IsFeatureBasedSubstitute ? T("유물 특징 기반 대체 도트 · 실물과 차이가 있을 수 있습니다.", "Feature-based illustration; details may differ from the artifact.")
                : T("사진 기반 도트 재해석 · 출처: ", "Pixel reinterpretation of a photograph · source: ") + art.provider;
            if (!string.IsNullOrEmpty(art.copyrightHolder)) description += " · " + art.copyrightHolder;
            if (!art.IsFeatureBasedSubstitute) description += " · " + (art.licenseCode == "PD-Art" ? "PD-Art" : art.licenseCode.StartsWith("A") ? "KOGL 1" : "KOGL 0");
            return item.region + "\n" + description + "\n" + art.photoDescription;
        }

        private void DrawSkinsPage(Rect area)
        {
            var library = CosmeticSkinLibrary.Load();
            if (library == null) return;
            if (frontendTheme.Button(new Rect(area.x, area.y, 260, 38), T("장수 외형", "Character"), !weaponSkinCategory, size: 17) && weaponSkinCategory)
            { weaponSkinCategory = false; skinGroupIndex = 0; skinGroupScroll = skinChoiceScroll = Vector2.zero; }
            if (frontendTheme.Button(new Rect(area.x + 276, area.y, 260, 38), T("무기 외형", "Weapon"), weaponSkinCategory, size: 17) && !weaponSkinCategory)
            { weaponSkinCategory = true; skinGroupIndex = 0; skinGroupScroll = skinChoiceScroll = Vector2.zero; }
            var groups = System.Array.FindAll(library.Skins, s => s != null && s.IsDefault && s.GroupId.StartsWith(weaponSkinCategory ? "weapon." : "character."));
            if (groups.Length == 0) return;
            skinGroupIndex = Mathf.Clamp(skinGroupIndex, 0, groups.Length - 1);
            var list = new Rect(area.x, area.y + 60, 286, 450); FrontendTheme.Box(list);
            skinGroupScroll = GUI.BeginScrollView(new Rect(list.x + 10, list.y + 10, 266, 430), skinGroupScroll, new Rect(0, 0, 244, Mathf.Max(430, groups.Length * 48)));
            for (var i = 0; i < groups.Length; i++)
                if (frontendTheme.Button(new Rect(0, i * 48, 244, 42), SkinGroupName(groups[i]), i == skinGroupIndex, size: 16)) { skinGroupIndex = i; skinChoiceScroll = Vector2.zero; }
            GUI.EndScrollView();
            var group = groups[skinGroupIndex]; var selected = library.Selected(profile, group.GroupId);
            var preview = new Rect(area.x + 310, area.y + 60, 666, 450); FrontendTheme.Box(preview);
            frontendTheme.Text(new Rect(preview.x + 24, preview.y + 22, 618, 35), SkinGroupName(group), 23, null, true);
            var display=new Rect(preview.x+24,preview.y+67,285,311);
            var oldColor=GUI.color;
            GUI.color=new Color(.75f,.65f,.48f,.31f);
            if (frontendBackdrop) GUI.DrawTexture(display,frontendBackdrop,ScaleMode.ScaleAndCrop);
            GUI.color=oldColor;
            FrontendTheme.Frame(display,FrontendTheme.Rule);
            FrontendTheme.Beam(new Rect(display.x,display.yMax-8,display.width,8));
            DrawSkinPortrait(new Rect(preview.x + 26, preview.y + 82, 282, 280), selected.Profiles[0]);
            var choices = library.ForGroup(group.GroupId);
            skinChoiceScroll = GUI.BeginScrollView(new Rect(preview.x + 338, preview.y + 90, 304, 250), skinChoiceScroll, new Rect(0, 0, 282, Mathf.Max(250, choices.Length * 55)));
            for (var i = 0; i < choices.Length; i++)
            {
                var choice = choices[i]; var label = choice.IsDefault ? T("기본 외형", "Original") : choice.DisplayName;
                if (frontendTheme.Button(new Rect(0, i * 55, 282, 46), label, choice == selected, size: 17)) TrySelectSkin(group.GroupId, choice.Id);
                if (padActive && padIndex == i) FrontendTheme.Corners(new Rect(0,i*55,282,46),FrontendTheme.Brass);
            }
            GUI.EndScrollView();
            frontendTheme.Text(new Rect(preview.x + 24, preview.y + 390, 618, 40), T("외형만 변경되며 전투 능력치는 유지됩니다.", "Appearance changes do not affect combat statistics."), 16, FrontendTheme.Muted, alignment: TextAnchor.MiddleCenter);
        }
        private string SkinGroupName(CosmeticSkinDefinition skin) => skin.GroupId switch
        {
            "character.sword" => CharacterName(0),
            "character.spear" => CharacterName(1),
            "character.bow" => CharacterName(2),
            "character.matchlock" => CharacterName(3),
            "character.yiseonggye" => T("이성계 · 승마", "Yi Seong-gye · Mounted"),
            "character.yisunsin" => T("이순신 · 함선", "Yi Sun-sin · Warships"),
            _ => PrototypeLocalization.Get(skin.GroupId + ".name", skin.Profiles[0].Template.DisplayName)
        };
    }
}
