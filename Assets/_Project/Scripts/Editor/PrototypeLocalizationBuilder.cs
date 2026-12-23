using System.Collections.Generic;
using System.IO;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Joseon.Editor
{
    public static class PrototypeLocalizationBuilder
    {
        private const string RootDirectory = "Assets/_Project/Localization";
        private const string LocalePath = RootDirectory + "/Korean (ko-KR).asset";
        private const string EnglishLocalePath = RootDirectory + "/English (en).asset";
        private const string SettingsPath = RootDirectory + "/LocalizationSettings.asset";

        private static readonly IReadOnlyDictionary<string, string> KoreanStrings =
            new Dictionary<string, string>
            {
                ["hud.title"] = "조선 · Land of the Morning Calm",
                ["hud.luck_format"] = "임시 행운 ×{0:0.00}",
                ["reward.new_collectible"] = "{0} 획득 · 즉시 저장",
                ["reward.duplicate_collectible"] = "{0} 중복 · 재화 +{1}",
                ["reward.field_save_failed"] = "수집품 저장 실패 · 잠시 후 다시 획득합니다",
                ["result.collection_summary"] = "수집품 신규 {0} · 중복 {1} · 중복 재화 +{2}",
                ["result.save_failed"] = "저장 실패 · 다시 저장을 눌러 주세요",
                ["result.retry_save"] = "다시 저장",
                ["frontend.collection_owned_only"] = "획득한 수집품만",
                ["frontend.collection_empty"] = "일치하는 수집품이 없습니다",
                ["passive.luck.name"] = "임시 행운",
                ["passive.luck.description"] = "수집품 획득과 상자 다중 강화 확률 +10%",
                ["hud.controls"] = "이동: WASD / 방향키 / 게임패드 · 일시정지: Esc/P\n무기: 자동 공격 · 초록색=경험치",
                ["hud.stats_format"] = "체력 {0}   레벨 {1}   경험치 {2}\n처치 {3}   적 {4}   풀 적/보석 {5}/{6}",
                ["hud.revive_available"] = "임시 재화 부활: 사용 가능",
                ["hud.revive_used"] = "임시 재화 부활: 사용됨",
                ["hud.revive_notice"] = "임시 재화 부활 · 체력 50% 회복 · 2초 무적",
                ["hud.defeat"] = "패배 — Play 버튼을 다시 눌러 재시작",
                ["hud.clear"] = "10분 웨이브 완료\n프로토타입 클리어",
                ["hud.timer_format"] = "{0:00}:{1:00}   웨이브 {2}/{3} · {4}",
                ["hud.boss_health_format"] = "{0}  {1:0}/{2:0}",
                ["hud.main_boss_health_format"] = "{0}  {1:0}/{2:0}",
                ["hud.field_status_format"] = "임시 필드 재화 {0} · 필드 드롭 {1}",
                ["hud.pause_title"] = "임시 일시정지",
                ["hud.pause_weapon_format"] = "시작 무기: {0}",
                ["hud.resume"] = "계속하기 (Esc / P)",
                ["hud.fullscreen_format"] = "전체 화면: {0}",
                ["hud.on"] = "켜짐",
                ["hud.off"] = "꺼짐",
                ["hud.volume_format"] = "전체 음량: {0}%",
                ["hud.volume_down"] = "음량 -",
                ["hud.volume_up"] = "음량 +",
                ["hud.return_menu"] = "임시 메뉴로 돌아가기",
                ["frontend.title"] = "조선 · Land of the Morning Calm",
                ["frontend.tabs"] = "출전|임시 스테이지|임시 캐릭터|임시 강화|임시 수집품|설정",
                ["frontend.controls_full"] = "Q/E 또는 LB/RB: 메뉴 이동 · Enter/Space/A: 전투 시작",
                ["frontend.subtitle"] = "10분 전투 세로 슬라이스",
                ["frontend.start"] = "임시 전투 시작",
                ["frontend.controls"] = "Enter / Space / 게임패드 A",
                ["frontend.profile_format"] = "임시 재화 {0} · 도전 {1}회 · 클리어 {2}회 · 최고 처치 {3}",
                ["frontend.account_upgrades"] = "임시 계정 강화 (숫자 1/2/3 · 게임패드 ←/↑/→)",
                ["frontend.upgrade_health"] = "1 · 임시 최대 체력",
                ["frontend.upgrade_move_speed"] = "2 · 임시 이동 속도",
                ["frontend.upgrade_attack"] = "3 · 임시 공격력",
                ["frontend.upgrade_cost_format"] = "Lv {0}/{1} · 비용 {2}",
                ["frontend.upgrade_max_format"] = "Lv {0}/{1} · 최대",
                ["frontend.selection_format"] = "선택: 임시 캐릭터 {0} · {1}분 · 수집품 {2}/{3}",
                ["frontend.stage_header"] = "임시 스테이지 선택 (숫자 1/2)",
                ["frontend.stage_state_selected"] = "선택 중",
                ["frontend.stage_state_select"] = "선택",
                ["frontend.stage_card_format"] = "{0} · {1}\n{2}\n{3}분 · {4}",
                ["frontend.character_header"] = "이전 이미지 기반 임시 캐릭터 (숫자 1/2/3/4)",
                ["frontend.character_names"] = "검병|창병|궁수|조총병",
                ["frontend.character_selected"] = "선택 중",
                ["frontend.character_unlocked"] = "해금됨",
                ["frontend.character_cost_format"] = "비용 {0}",
                ["frontend.character_card_format"] = "{0} · 임시 {1} 캐릭터\n{2}",
                ["frontend.upgrade_header"] = "임시 계정 강화 (숫자 1/2/3)",
                ["frontend.currency_format"] = "보유 임시 재화: {0}",
                ["frontend.collection_header_format"] = "임시 수집품 {0}/{1} · 국보 자료 기반 · 사진 준비 중",
                ["frontend.collectible_format"] = "{0}\n\n{1}",
                ["frontend.collection_page_format"] = "{0}/{1} 페이지 · ←/→ 또는 십자키",
                ["frontend.collection_reference_format"] = "참고 국보: {0}\n지역: {1} · 자료 출처: 국가유산청\n{2}",
                ["frontend.acquired"] = "획득",
                ["frontend.collectible_effect_pending"] = "효과 미정",
                ["frontend.not_acquired"] = "미획득",
                ["frontend.effect_attack"] = "공격력 +0.1%",
                ["frontend.effect_health"] = "최대 체력 +0.1%",
                ["frontend.effect_move"] = "이동 속도 +0.1%",
                ["frontend.resolution_format"] = "해상도: {0} × {1}",
                ["frontend.fullscreen_format"] = "전체 화면: {0}",
                ["frontend.volume_format"] = "마스터 음량: {0}%",
                ["frontend.language_format"] = "언어: {0}",
                ["frontend.reduced_effects_format"] = "효과 감소: {0}",
                ["frontend.status_stage"] = "임시 스테이지 선택 완료",
                ["frontend.status_resolution"] = "해상도 설정 저장 완료",
                ["frontend.status_screen"] = "화면 모드 설정 저장 완료",
                ["frontend.status_volume"] = "음량 설정 저장 완료",
                ["frontend.status_language"] = "언어 설정 저장 완료",
                ["frontend.status_effects"] = "효과 감소 설정 저장 완료",
                ["frontend.status_upgrade_purchased"] = "임시 강화 구매 완료",
                ["frontend.status_insufficient_currency"] = "임시 재화가 부족합니다",
                ["frontend.status_upgrade_max"] = "이미 최대 레벨입니다",
                ["frontend.status_upgrade_invalid"] = "구매할 수 없는 강화입니다",
                ["frontend.status_upgrade_save_failed"] = "임시 강화 저장에 실패했습니다",
                ["frontend.status_character_selected"] = "임시 캐릭터 선택 완료",
                ["frontend.status_character_unlocked"] = "임시 캐릭터 해금 및 선택 완료",
                ["frontend.status_character_invalid"] = "선택할 수 없는 캐릭터입니다",
                ["frontend.status_character_save_failed"] = "임시 캐릭터 저장에 실패했습니다",
                ["frontend.status_stage_save_failed"] = "임시 스테이지 저장에 실패했습니다",
                ["result.clear"] = "임시 전투 결과 · 클리어",
                ["result.defeat"] = "임시 전투 결과 · 패배",
                ["result.stats_format"] = "생존 시간  {0:00}:{1:00}\n처치 수  {2}\n도달 레벨  {3}",
                ["result.currency_format"] = "획득 임시 재화 +{0} · 보유 {1}",
                ["result.field_currency_format"] = "필드에서 획득한 임시 재화: {0}",
                ["result.performance_format"] = "개발 성능 · 평균 {0:0.0} FPS · p95 {1:0.0} ms · 최대 적 {2}\n메인 스레드 GC {3:0.0} KB · 최대 투사체/드롭 {4}/{5}",
                ["result.collectible_format"] = "새 수집품 획득: {0}",
                ["result.restart"] = "다시 시작 (R)",
                ["result.menu"] = "임시 메뉴로 (M / Esc)",
                ["result.gamepad"] = "게임패드 A: 다시 시작 · B: 임시 메뉴",
                ["hud.level_up"] = "레벨 업 — 강화 선택 (숫자키 또는 방향키 + Enter)",
                ["hud.chest_reward"] = "임시 보상 상자 — 보유 장비 강화 선택",
                ["hud.evolution_replace"] = "진화 · 기존 무기 교체",
                ["hud.new_item_format"] = "신규 획득 · Lv 1/{0}",
                ["hud.level_change_format"] = "Lv {0} → {1}/{2}",
                ["hud.pending_choices_format"] = "대기 중인 추가 선택: {0}",
                ["hud.loadout_format"] = "장비  무기 {0}/5 · 패시브 {1}/5",
                ["hud.weapon_slot_format"] = "[무기] {0}  Lv {1}/{2}",
                ["hud.passive_slot_format"] = "[패시브] {0}  Lv {1}/{2}",
                ["tutorial.move"] = "임시 안내 1/5 · WASD, 방향키 또는 왼쪽 스틱으로 이동하세요.",
                ["tutorial.attack"] = "임시 안내 2/5 · 공격은 자동입니다. 계속 움직이며 초록색 경험치를 모으세요.",
                ["tutorial.level"] = "임시 안내 3/5 · 레벨을 올리고 세 가지 임시 강화 중 하나를 선택하세요.",
                ["tutorial.miniboss"] = "임시 안내 4/5 · 임시 중간 보스가 다가옵니다. 공격 예고를 확인하세요.",
                ["tutorial.survive"] = "임시 안내 5/5 · 임시 최종 보스까지 생존한 뒤 처치하세요.",

                ["character.swordsman.name"] = "임시 플레이어",
                ["character.swordsman.description"] = "임시 플레이어 캐릭터",
                ["weapon.sword.name"] = "임시 도검",
                ["weapon.sword.description"] = "강화마다 피해량·공격 속도 +10% · 사거리 +5% (합산)",
                ["weapon.spear.name"] = "임시 창",
                ["weapon.spear.description"] = "임시 창 피해량 +22%",
                ["weapon.bow.name"] = "임시 활",
                ["weapon.bow.description"] = "강화마다 화살 +1발 · 부채꼴 동시 발사",
                ["weapon.matchlock.name"] = "임시 조총",
                ["weapon.matchlock.description"] = "강화마다 피해량 +10% (합산) · 관통 대상 +1명",
                ["weapon.sword.evolved.name"] = "임시 진화 도검",
                ["weapon.sword.evolved.description"] = "2회 공격마다 푸른 관통 검기 / 전방 순차 낙뢰 교대 · 각 피해 100% · 사거리 1.5배",
                ["weapon.spear.evolved.name"] = "임시 진화 창",
                ["weapon.spear.evolved.description"] = "더 넓고 빠른 직선 찌르기를 사용합니다",
                ["weapon.bow.evolved.name"] = "임시 진화 활",
                ["weapon.bow.evolved.description"] = "더 빠르고 강한 화살을 연속 발사합니다",
                ["weapon.matchlock.evolved.name"] = "임시 진화 조총",
                ["weapon.matchlock.evolved.description"] = "사거리 9→11 · 강화된 관통 인원 유지",
                ["passive.attack_power.name"] = "임시 공격력",
                ["passive.attack_power.description"] = "모든 무기 피해량 +15%",
                ["passive.attack_speed.name"] = "임시 공격 속도",
                ["passive.attack_speed.description"] = "모든 무기 공격 속도 +10% (합산)",
                ["passive.area.name"] = "임시 공격 범위",
                ["passive.area.description"] = "모든 무기 공격 범위 +12%",
                ["passive.move_speed.name"] = "임시 이동 속도",
                ["passive.move_speed.description"] = "이동 속도 +10%",
                ["passive.vitality.name"] = "임시 체력",
                ["passive.vitality.description"] = "최대 체력 +15, 즉시 회복",
                ["passive.defense.name"] = "임시 방어",
                ["passive.defense.description"] = "받는 피해 -8%",
                ["passive.experience_gain.name"] = "임시 경험치 획득",
                ["passive.experience_gain.description"] = "경험치 획득 +12%",
                ["passive.magnetism.name"] = "임시 자력",
                ["passive.magnetism.description"] = "경험치 흡인 범위 +10% (합산)",
                ["passive.currency_gain.name"] = "임시 재화 획득",
                ["passive.currency_gain.description"] = "필드 재화 획득 +15%",
                ["evolution.sword.attack_power.name"] = "임시 진화 도검",
                ["evolution.sword.attack_power.description"] = "환도 Lv5 + 공격력 Lv3 + 행운 Lv3 · 2회 공격마다 검기 / 순차 낙뢰 교대",
                ["evolution.spear.area.name"] = "임시 진화 창",
                ["evolution.spear.area.description"] = "임시 창 Lv5 + 임시 공격 범위 Lv3 · 넓고 빠른 찌르기로 진화",
                ["evolution.bow.attack_speed.name"] = "임시 진화 활",
                ["evolution.bow.attack_speed.description"] = "임시 활 Lv5 + 임시 공격 속도 Lv3 · 빠른 부채꼴 사격으로 진화",
                ["evolution.matchlock.magnetism.name"] = "임시 진화 조총",
                ["evolution.matchlock.magnetism.description"] = "임시 조총 Lv5 + 임시 이동 속도 Lv3 · 긴 사거리의 강한 사격으로 진화",
                ["enemy.infantry.name"] = "임시 일반 적",
                ["enemy.infantry.description"] = "임시 근접 적",
                ["enemy.spearman.name"] = "임시 창병",
                ["enemy.spearman.description"] = "예고 후 긴 사거리로 찌르는 임시 적",
                ["enemy.archer.name"] = "임시 궁수",
                ["enemy.archer.description"] = "거리를 유지하며 투사체를 발사하는 임시 적",
                ["enemy.miniboss.name"] = "임시 중간 보스",
                ["enemy.miniboss.description"] = "3분에 등장하는 임시 중간 보스",
                ["enemy.main_boss.name"] = "임시 메인 보스",
                ["enemy.main_boss.description"] = "10분 생존 종료 후 등장하는 임시 메인 보스",
                ["stage.prototype.combat.name"] = "자유 전투",
                ["stage.prototype.combat.description"] = "10분 동안 버티고 마지막 지휘관을 처치하세요.",
                ["stage.prototype.tutorial.name"] = "임시 튜토리얼 스테이지",
                ["stage.prototype.tutorial.description"] = "3분 기본 흐름 검증용 임시 스테이지",
                ["wave.segment.1.name"] = "임시 구간 1",
                ["wave.segment.2.name"] = "임시 구간 2",
                ["wave.segment.3.name"] = "임시 구간 3",
                ["wave.segment.4.name"] = "임시 구간 4",
                ["wave.segment.5.name"] = "임시 구간 5",
                ["wave.segment.6.name"] = "임시 구간 6",
                ["wave.segment.7.name"] = "임시 구간 7",
                ["wave.segment.8.name"] = "임시 구간 8",
                ["wave.segment.9.name"] = "임시 구간 9",
                ["wave.segment.10.name"] = "임시 구간 10",
                ["wave.tutorial.segment.1.name"] = "임시 튜토리얼 1단계",
                ["wave.tutorial.segment.2.name"] = "임시 튜토리얼 2단계",
                ["wave.tutorial.segment.3.name"] = "임시 튜토리얼 3단계"
            };

        private static readonly IReadOnlyDictionary<string, string> EnglishStrings =
            new Dictionary<string, string>
            {
                ["hud.title"] = "Joseon · Land of the Morning Calm",
                ["hud.controls"] = "Move: WASD / Arrows / Gamepad · Pause: Esc/P\nWeapons attack automatically · Green=EXP",
                ["hud.stats_format"] = "HP {0}   Level {1}   EXP {2}\nKills {3}   Enemies {4}   Pooled enemies/gems {5}/{6}",
                ["hud.revive_available"] = "Temporary paid revival: Ready",
                ["hud.revive_used"] = "Temporary paid revival: Used",
                ["hud.revive_notice"] = "Temporary paid revival · 50% HP · 2 sec invulnerability",
                ["hud.defeat"] = "Defeated — press Play again to restart",
                ["hud.clear"] = "Temporary wave complete\nPrototype cleared",
                ["hud.timer_format"] = "{0:00}:{1:00}   Wave {2}/{3} · {4}",
                ["hud.boss_health_format"] = "{0}  {1:0}/{2:0}",
                ["hud.main_boss_health_format"] = "{0}  {1:0}/{2:0}",
                ["hud.field_status_format"] = "Temporary currency {0} · Field drops {1}",
                ["hud.pause_title"] = "Temporary Pause",
                ["hud.pause_weapon_format"] = "Starting weapon: {0}",
                ["hud.resume"] = "Resume (Esc / P)",
                ["hud.fullscreen_format"] = "Fullscreen: {0}",
                ["hud.on"] = "On",
                ["hud.off"] = "Off",
                ["hud.volume_format"] = "Master volume: {0}%",
                ["hud.volume_down"] = "Volume -",
                ["hud.volume_up"] = "Volume +",
                ["hud.return_menu"] = "Return to temporary menu",
                ["frontend.title"] = "Joseon · Land of the Morning Calm",
                ["hud.luck_format"] = "Temporary luck x{0:0.00}",
                ["reward.new_collectible"] = "{0} acquired · Saved",
                ["reward.duplicate_collectible"] = "Duplicate {0} · Currency +{1}",
                ["reward.field_save_failed"] = "Collectible save failed · Retrying shortly",
                ["result.collection_summary"] = "New {0} · Duplicates {1} · Duplicate currency +{2}",
                ["result.save_failed"] = "Save failed · Please retry",
                ["result.retry_save"] = "Retry save",
                ["frontend.collection_owned_only"] = "Acquired only",
                ["frontend.collection_empty"] = "No matching collectibles",
                ["passive.luck.name"] = "Temporary Luck",
                ["passive.luck.description"] = "Collectible and multi-upgrade chest chance +10%",
                ["frontend.subtitle"] = "Temporary 10-minute combat vertical slice",
                ["frontend.controls"] = "Enter / Space / Gamepad A",
                ["frontend.account_upgrades"] = "Temporary account upgrades (1/2/3 · Gamepad Left/Up/Right)",
                ["frontend.tabs"] = "Deploy|Temporary Stage|Temporary Character|Temporary Upgrade|Temporary Collection|Settings",
                ["frontend.controls_full"] = "Q/E or LB/RB: Change menu · Enter/Space/A: Start combat",
                ["frontend.start"] = "Start Temporary Combat",
                ["frontend.profile_format"] = "Temporary currency {0} · Runs {1} · Clears {2} · Best kills {3}",
                ["frontend.selection_format"] = "Selected: Temporary character {0} · {1} min · Collection {2}/{3}",
                ["frontend.stage_header"] = "Select temporary stage (1/2)",
                ["frontend.stage_state_selected"] = "Selected",
                ["frontend.stage_state_select"] = "Select",
                ["frontend.stage_card_format"] = "{0} · {1}\n{2}\n{3} min · {4}",
                ["frontend.character_header"] = "Temporary characters using supplied images (1/2/3/4)",
                ["frontend.character_names"] = "Swordsman|Spearman|Archer|Gunner",
                ["frontend.character_selected"] = "Selected",
                ["frontend.character_unlocked"] = "Unlocked",
                ["frontend.character_cost_format"] = "Cost {0}",
                ["frontend.character_card_format"] = "{0} · Temporary {1} Character\n{2}",
                ["frontend.upgrade_header"] = "Temporary account upgrades (1/2/3)",
                ["frontend.upgrade_health"] = "1 · Temporary Max HP",
                ["frontend.upgrade_move_speed"] = "2 · Temporary Move Speed",
                ["frontend.upgrade_attack"] = "3 · Temporary Attack Power",
                ["frontend.upgrade_cost_format"] = "Lv {0}/{1} · Cost {2}",
                ["frontend.upgrade_max_format"] = "Lv {0}/{1} · MAX",
                ["frontend.currency_format"] = "Temporary currency: {0}",
                ["frontend.collection_header_format"] = "Temporary collection {0}/{1} · National treasures · Images pending",
                ["frontend.collectible_format"] = "{0}\n\n{1}",
                ["frontend.collection_page_format"] = "Page {0}/{1} · Left/Right or D-pad",
                ["frontend.collection_reference_format"] = "Reference treasure: {0}\nRegion: {1} · Source: Korea Heritage Service\n{2}",
                ["frontend.acquired"] = "Acquired",
                ["frontend.collectible_effect_pending"] = "Effect pending",
                ["frontend.not_acquired"] = "Not acquired",
                ["frontend.effect_attack"] = "Attack +0.1%",
                ["frontend.effect_health"] = "Max HP +0.1%",
                ["frontend.effect_move"] = "Move speed +0.1%",
                ["frontend.resolution_format"] = "Resolution: {0} × {1}",
                ["frontend.fullscreen_format"] = "Fullscreen: {0}",
                ["frontend.volume_format"] = "Master volume: {0}%",
                ["frontend.language_format"] = "Language: {0}",
                ["frontend.reduced_effects_format"] = "Reduced effects: {0}",
                ["frontend.status_stage"] = "Temporary stage selected",
                ["frontend.status_resolution"] = "Resolution saved",
                ["frontend.status_screen"] = "Display mode saved",
                ["frontend.status_volume"] = "Volume saved",
                ["frontend.status_language"] = "Language saved",
                ["frontend.status_effects"] = "Reduced effects saved",
                ["frontend.status_upgrade_purchased"] = "Temporary upgrade purchased",
                ["frontend.status_insufficient_currency"] = "Not enough temporary currency",
                ["frontend.status_upgrade_max"] = "Already at maximum level",
                ["frontend.status_upgrade_invalid"] = "This upgrade cannot be purchased",
                ["frontend.status_upgrade_save_failed"] = "Failed to save temporary upgrade",
                ["frontend.status_character_selected"] = "Temporary character selected",
                ["frontend.status_character_unlocked"] = "Temporary character unlocked and selected",
                ["frontend.status_character_invalid"] = "This character cannot be selected",
                ["frontend.status_character_save_failed"] = "Failed to save temporary character",
                ["frontend.status_stage_save_failed"] = "Failed to save temporary stage",
                ["result.clear"] = "Temporary Combat Result · Clear",
                ["result.defeat"] = "Temporary Combat Result · Defeat",
                ["result.stats_format"] = "Survival  {0:00}:{1:00}\nKills  {2}\nLevel  {3}",
                ["result.currency_format"] = "Temporary currency +{0} · Total {1}",
                ["result.field_currency_format"] = "Temporary field currency collected: {0}",
                ["result.performance_format"] = "DEV PERFORMANCE · Avg {0:0.0} FPS · p95 {1:0.0} ms · Peak enemies {2}\nMain-thread GC {3:0.0} KB · Peak projectiles/drops {4}/{5}",
                ["result.collectible_format"] = "New collectible: {0}",
                ["result.restart"] = "Restart (R)",
                ["result.menu"] = "Temporary menu (M / Esc)",
                ["result.gamepad"] = "Gamepad A: Restart · B: Temporary menu",
                ["hud.level_up"] = "LEVEL UP — Choose an upgrade (number keys or arrows + Enter)",
                ["hud.chest_reward"] = "Temporary reward chest — Upgrade owned equipment",
                ["hud.evolution_replace"] = "Evolution · Replaces source weapon",
                ["hud.new_item_format"] = "New · Lv 1/{0}",
                ["hud.level_change_format"] = "Lv {0} → {1}/{2}",
                ["hud.pending_choices_format"] = "Additional pending choices: {0}",
                ["hud.loadout_format"] = "Loadout  Weapons {0}/5 · Passives {1}/5",
                ["hud.weapon_slot_format"] = "[Weapon] {0}  Lv {1}/{2}",
                ["hud.passive_slot_format"] = "[Passive] {0}  Lv {1}/{2}",
                ["tutorial.move"] = "TEMPORARY GUIDE 1/5 · Move with WASD, arrow keys, or the left stick.",
                ["tutorial.attack"] = "TEMPORARY GUIDE 2/5 · Attacks are automatic. Keep moving and collect green EXP.",
                ["tutorial.level"] = "TEMPORARY GUIDE 3/5 · Level up and choose one of three temporary upgrades.",
                ["tutorial.miniboss"] = "TEMPORARY GUIDE 4/5 · A temporary miniboss is coming. Watch its attack warning.",
                ["tutorial.survive"] = "TEMPORARY GUIDE 5/5 · Survive until the temporary boss and defeat it.",
                ["character.swordsman.name"] = "Temporary Player",
                ["character.swordsman.description"] = "Temporary player character",
                ["weapon.sword.name"] = "Temporary Sword",
                ["weapon.sword.description"] = "Damage and attack speed +10%, reach +5% per upgrade (additive)",
                ["weapon.spear.name"] = "Temporary Spear",
                ["weapon.spear.description"] = "Temporary spear damage +22%",
                ["weapon.bow.name"] = "Temporary Bow",
                ["weapon.bow.description"] = "+1 arrow per upgrade · simultaneous fan spread",
                ["weapon.matchlock.name"] = "Temporary Matchlock",
                ["weapon.matchlock.description"] = "Damage +10% (additive), +1 penetration target per upgrade",
                ["weapon.sword.evolved.name"] = "Temporary Evolved Sword",
                ["weapon.sword.evolved.description"] = "Every 2 attacks alternate a blue piercing wave and sequential sky strikes ahead; each deals 100% damage at 1.5x reach",
                ["weapon.spear.evolved.name"] = "Temporary Evolved Spear",
                ["weapon.spear.evolved.description"] = "Uses a wider and faster linear thrust",
                ["weapon.bow.evolved.name"] = "Temporary Evolved Bow",
                ["weapon.bow.evolved.description"] = "Rapidly fires faster and stronger arrows",
                ["weapon.matchlock.evolved.name"] = "Temporary Evolved Matchlock",
                ["weapon.matchlock.evolved.description"] = "Range 9 to 11; retains upgraded penetration count",
                ["passive.attack_power.name"] = "Temporary Attack Power",
                ["passive.attack_power.description"] = "All weapon damage +15%",
                ["passive.attack_speed.name"] = "Temporary Attack Speed",
                ["passive.attack_speed.description"] = "All weapon attack speed +10% (additive)",
                ["passive.area.name"] = "Temporary Area",
                ["passive.area.description"] = "All weapon area +12%",
                ["passive.move_speed.name"] = "Temporary Move Speed",
                ["passive.move_speed.description"] = "Move speed +10%",
                ["passive.vitality.name"] = "Temporary Vitality",
                ["passive.vitality.description"] = "Max HP +15 and heal immediately",
                ["passive.defense.name"] = "Temporary Defense",
                ["passive.defense.description"] = "Damage taken -8%",
                ["passive.experience_gain.name"] = "Temporary EXP Gain",
                ["passive.experience_gain.description"] = "EXP gain +12%",
                ["passive.magnetism.name"] = "Temporary Magnetism",
                ["passive.magnetism.description"] = "EXP attraction range +10% (additive)",
                ["passive.currency_gain.name"] = "Temporary Currency Gain",
                ["passive.currency_gain.description"] = "Field currency gain +15%",
                ["evolution.sword.attack_power.name"] = "Temporary Evolved Sword",
                ["evolution.sword.attack_power.description"] = "Hwando Lv5 + Attack Lv3 + Luck Lv3; alternate a blue wave and sequential lightning every 2 attacks",
                ["evolution.spear.area.name"] = "Temporary Evolved Spear",
                ["evolution.spear.area.description"] = "Temporary Spear Lv5 + Temporary Area Lv3",
                ["evolution.bow.attack_speed.name"] = "Temporary Evolved Bow",
                ["evolution.bow.attack_speed.description"] = "Temporary Bow Lv5 + Temporary Attack Speed Lv3",
                ["evolution.matchlock.magnetism.name"] = "Temporary Evolved Matchlock",
                ["evolution.matchlock.magnetism.description"] = "Temporary Matchlock Lv5 + Temporary Move Speed Lv3",
                ["enemy.infantry.name"] = "Temporary Enemy",
                ["enemy.infantry.description"] = "Temporary melee enemy",
                ["enemy.spearman.name"] = "Temporary Spearman",
                ["enemy.spearman.description"] = "Telegraphs a long-range thrust",
                ["enemy.archer.name"] = "Temporary Archer",
                ["enemy.archer.description"] = "Keeps distance and fires projectiles",
                ["enemy.miniboss.name"] = "Temporary Miniboss",
                ["enemy.miniboss.description"] = "Temporary mid-stage boss",
                ["enemy.main_boss.name"] = "Temporary Main Boss",
                ["enemy.main_boss.description"] = "Temporary final boss",
                ["stage.prototype.combat.name"] = "Free Battle",
                ["stage.prototype.combat.description"] = "Survive for 10 minutes and defeat the final commander.",
                ["stage.prototype.tutorial.name"] = "Temporary Tutorial Stage",
                ["stage.prototype.tutorial.description"] = "Temporary 3-minute core-flow validation stage",
                ["wave.segment.1.name"] = "Temporary Wave 1", ["wave.segment.2.name"] = "Temporary Wave 2",
                ["wave.segment.3.name"] = "Temporary Wave 3", ["wave.segment.4.name"] = "Temporary Wave 4",
                ["wave.segment.5.name"] = "Temporary Wave 5", ["wave.segment.6.name"] = "Temporary Wave 6",
                ["wave.segment.7.name"] = "Temporary Wave 7", ["wave.segment.8.name"] = "Temporary Wave 8",
                ["wave.segment.9.name"] = "Temporary Wave 9", ["wave.segment.10.name"] = "Temporary Wave 10",
                ["wave.tutorial.segment.1.name"] = "Temporary Tutorial 1",
                ["wave.tutorial.segment.2.name"] = "Temporary Tutorial 2",
                ["wave.tutorial.segment.3.name"] = "Temporary Tutorial 3"
            };

        [MenuItem("Joseon/Build Prototype Localization")]
        public static void Build()
        {
            Directory.CreateDirectory(RootDirectory);

            var settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                settings.name = "Prototype Localization Settings";
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            LocalizationEditorSettings.ActiveLocalizationSettings = settings;

            var locale = LocalizationEditorSettings.GetLocale(SystemLanguage.Korean);
            if (locale == null)
            {
                locale = Locale.CreateLocale(SystemLanguage.Korean);
                locale.name = "Korean (ko-KR)";
                AssetDatabase.CreateAsset(locale, LocalePath);
                LocalizationEditorSettings.AddLocale(locale);
            }
            var englishLocale = LocalizationEditorSettings.GetLocale(SystemLanguage.English);
            if (englishLocale == null)
            {
                englishLocale = Locale.CreateLocale(SystemLanguage.English);
                englishLocale.name = "English (en)";
                AssetDatabase.CreateAsset(englishLocale, EnglishLocalePath);
                LocalizationEditorSettings.AddLocale(englishLocale);
            }

            LocalizationSettings.ProjectLocale = locale;
            foreach (var selector in settings.GetStartupLocaleSelectors())
            {
                if (selector is SpecificLocaleSelector specific) specific.LocaleId = locale.Identifier;
            }

            var settingsObject = new SerializedObject(settings);
            settingsObject.FindProperty("m_InitializeSynchronously").boolValue = true;
            settingsObject.ApplyModifiedPropertiesWithoutUndo();

            var collection = LocalizationEditorSettings.GetStringTableCollection(PrototypeLocalization.TableName);
            if (collection == null)
            {
                collection = LocalizationEditorSettings.CreateStringTableCollection(
                    PrototypeLocalization.TableName,
                    RootDirectory,
                    new List<Locale> { locale, englishLocale });
            }

            var table = collection.GetTable(locale.Identifier) as StringTable;
            if (table == null) table = collection.AddNewTable(locale.Identifier) as StringTable;

            foreach (var pair in KoreanStrings)
            {
                table.AddEntry(pair.Key, pair.Value);
            }
            var englishTable = collection.GetTable(englishLocale.Identifier) as StringTable;
            if (englishTable == null) englishTable = collection.AddNewTable(englishLocale.Identifier) as StringTable;
            foreach (var pair in EnglishStrings) englishTable.AddEntry(pair.Key, pair.Value);
            AddExpansionStrings(table, englishTable);
            AddWeaponExpansionStrings(table, englishTable);
            AddEnvironmentStrings(table, englishTable);
            table.AddEntry("weapon.sword.saingeom.name", "사인검"); englishTable.AddEntry("weapon.sword.saingeom.name", "Saingeom");
            table.AddEntry("passive.move_speed.mounted.name", "말 (승마)"); englishTable.AddEntry("passive.move_speed.mounted.name", "Horse (Mounted)");
            table.AddEntry("passive.move_speed.description", "이동 속도 +10% (합산) · 최대 강화 후 말 진화 선택 가능");
            englishTable.AddEntry("passive.move_speed.description", "Move speed +10% additive; horse evolution becomes available after maximum upgrade.");
            table.AddEntry("passive.move_speed.mounted.description", "이동 속도 최대 강화 → 말 · 선택하면 승마 · 기존 이동 속도 보너스 유지");
            englishTable.AddEntry("passive.move_speed.mounted.description", "Max Move Speed → Horse; choose to mount, retaining the existing movement bonus.");
            table.AddEntry("hud.passive_evolution_replace", "진화 · 기존 패시브 변경");
            englishTable.AddEntry("hud.passive_evolution_replace", "Evolution · replaces existing passive");
            table.AddEntry("stage.imjin_prefix", "임진왜란 · "); englishTable.AddEntry("stage.imjin_prefix", "Imjin War · ");
            table.AddEntry("character.gunner_lock", "임진왜란 (4챕터) 진입 시 조총병·조총·비격진천뢰 해금");
            englishTable.AddEntry("character.gunner_lock", "Enter Imjin War (Chapter 4) to unlock gunner, matchlock and Bigyeokjincheolloe");
            table.AddEntry("weapon.sword.evolved.name", "진화 사인검"); englishTable.AddEntry("weapon.sword.evolved.name", "Evolved Saingeom");
            table.AddEntry("evolution.sword.attack_power.name", "진화 사인검"); englishTable.AddEntry("evolution.sword.attack_power.name", "Evolved Saingeom");
            table.AddEntry("weapon.sword.description", SwordEvolutionBranchRevisionBuilder.BaseDescription);
            englishTable.AddEntry("weapon.sword.description", "Damage and attack speed +10%, reach +5% per upgrade (additive); evolution is a separate choice after Lv5");
            SwordEvolutionBranchRevisionBuilder.SetLocalizedDescriptions();
            table.AddEntry("weapon.shield.name", "방패"); englishTable.AddEntry("weapon.shield.name", "Shield");
            table.AddEntry("weapon.shield.description", "공격 1회 방어 · 소모 후 12초 재생 · 강화마다 재생 속도 +10% (합산) · 중첩 없음");
            englishTable.AddEntry("weapon.shield.description", "Blocks one hit · recharges after consumption (base 12s) · +10% recharge speed per upgrade · never stacks");
            table.AddEntry("frontend.character_gunner_campaign_lock", "임진왜란 (4챕터) 진입 시 조총병·조총·비격진천뢰 해금");
            englishTable.AddEntry("frontend.character_gunner_campaign_lock", "Enter Imjin War (Chapter 4) to unlock gunner, matchlock and Bigyeokjincheolloe");
            foreach (var entry in table.Values) entry.Value = ContentDisplayNames.Clean(entry.Value);
            foreach (var entry in englishTable.Values) entry.Value = ContentDisplayNames.Clean(entry.Value);
            NationalTreasureArtImportBuilder.UpdateLocalization();
            WihwadoTutorialRevisionBuilder.SetLocalizedStrings();
            TutorialPoisonShieldRevisionBuilder.SetLocalizedStrings();
            WeaponCollectionRevisionBuilder.BuildCatalog();
            WeaponCollectionRevisionBuilder.SetLocalizedStrings();
            RoyalAuraBalanceRevisionBuilder.SetLocalizedStrings();

            LocalizationEditorSettings.SetPreloadTableFlag(table, true);
            LocalizationEditorSettings.SetPreloadTableFlag(englishTable, true);
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(locale);
            EditorUtility.SetDirty(table);
            EditorUtility.SetDirty(table.SharedData);
            EditorUtility.SetDirty(englishLocale);
            EditorUtility.SetDirty(englishTable);
            AssetDatabase.SaveAssets();
            PrototypeLocalization.ClearCache();
            Debug.Log("Prototype localization created with " + table.Count + " Korean and " + englishTable.Count + " English entries.");
        }

        private static void AddExpansionStrings(StringTable korean, StringTable english)
        {
            var entries = new (string Key, string Ko, string En)[]
            {
                ("account.header", "임시 계정 강화 8종 (숫자 1~8)", "8 Temporary Account Upgrades (1–8)"),
                ("enemy.charger.name", "임시 돌진 적", "Temporary Charger"),
                ("enemy.charger.description", "예고 후 짧게 돌진하는 임시 적", "Temporary enemy that charges after a warning"),
                ("enemy.burst_archer.name", "임시 연사 적", "Temporary Burst Archer"),
                ("enemy.burst_archer.description", "세 방향으로 투사체를 발사하는 임시 적", "Temporary enemy firing three projectiles"),
                ("account.0", "임시 최대 체력", "Temp. Max HP"), ("account.1", "임시 이동 속도", "Temp. Movement"),
                ("account.2", "임시 공격력", "Temp. Attack"), ("account.3", "임시 방어", "Temp. Defense"),
                ("account.4", "임시 경험치", "Temp. EXP Gain"), ("account.5", "임시 자력", "Temp. Pickup Radius"),
                ("account.6", "임시 재화 획득", "Temp. Currency Gain"), ("account.7", "임시 행운", "Temp. Luck"),
                ("character.gunner_lock", "임시 챕터 3-5 클리어 후 자동 해금", "Auto-unlock after temporary chapter 3-5"),
                ("character.growth_help", "시작 패시브 1칸 · 매 5레벨 성장\n임시 검: 공격 · 임시 창: 범위 · 임시 활/조총: 공격 간격", "One starting passive · growth every 5 levels\nSword: damage · Spear: range · Bow/Matchlock: attack interval"),
                ("character.growth_count", "5레벨 성장 적용: {0}회", "5-level growth bonuses: {0}"),
                ("revive.available", "임시 재화 부활: 1회 가능", "Temporary paid revival: once per run"),
                ("revive.insufficient", "임시 재화가 부족합니다", "Not enough temporary currency"),
                ("revive.save_failed", "저장 실패 · 재시도하거나 결과로 이동하세요", "Save failed · retry or finish the run"),
                ("revive.prompt", "임시 부활 · 1회만 가능\n비용 {0} · 보유 {1}", "Temporary revival · once per run\nCost {0} · Balance {1}"),
                ("revive.buy", "재화 사용 후 부활 (Enter/A)", "Pay and revive (Enter/A)"),
                ("revive.decline", "부활하지 않고 결과 보기 (Esc/B)", "Finish without reviving (Esc/B)"),
                ("stage.locked", "이전 스테이지를 먼저 클리어하세요", "Clear the previous stage first"),
                ("stage.locked_short", "잠김", "Locked"), ("stage.cleared", "클리어", "Cleared"),
                ("stage.header", "임시 스테이지 · 숫자 1~8 · 좌우: 페이지 이동", "Temporary Stages · 1–8 · Left/Right: page"),
                ("stage.campaign_title", "임시 챕터 {0}-{1}", "Temporary Chapter {0}-{1}"),
                ("stage.campaign_description", "임시 웨이브 · 순차 해금 · 임시 보스", "Temporary waves · sequential unlocks · temporary bosses"),
                ("stage.intro_placeholder", "임시 설명 화면입니다. 역사 서술은 검증 후 교체합니다.\n10분을 버틴 뒤 임시 보스를 처치하세요.\n다섯 번째 스테이지에서는 임시 대표 수집품을 받습니다.", "Placeholder briefing; historical narration will be verified later.\nSurvive 10 minutes, then defeat the temporary boss.\nStage 5 grants a temporary representative collectible."),
                ("stage.begin", "시작 (Enter/A)", "Begin (Enter/A)"),
                ("stage.clear_notice", "임시 스테이지 클리어 저장 · 다음 스테이지 해금", "Temporary stage clear saved · next stage unlocked"),
                ("settings.save_failed", "설정 저장 실패 · 다시 시도하세요", "Settings save failed · please retry")
            };
            foreach (var entry in entries) { korean.AddEntry(entry.Key, entry.Ko); english.AddEntry(entry.Key, entry.En); }
        }

        private static void AddWeaponExpansionStrings(StringTable korean, StringTable english)
        {
            korean.AddEntry("passive.duration.name", "임시 지속시간"); english.AddEntry("passive.duration.name", "Temporary Duration");
            korean.AddEntry("passive.duration.description", "화염·불길·도깨비불 지속시간 +10% (합산)");
            english.AddEntry("passive.duration.description", "Fire areas, fire trails and spirit flame duration +10% (additive)");
            korean.AddEntry("weapon.jujakung.name", "임시 주작궁"); english.AddEntry("weapon.jujakung.name", "Temporary Jujakung");
            korean.AddEntry("weapon.jujakung.description", "사거리 안의 적을 관통하는 화살 3발 · 경로 불길 기본 1.5초 유지");
            english.AddEntry("weapon.jujakung.description", "Three piercing arrows leave burning paths for a base duration of 1.5 seconds");
            korean.AddEntry("evolution.jujakung.name", "임시 주작궁 합성"); english.AddEntry("evolution.jujakung.name", "Temporary Jujakung Fusion");
            korean.AddEntry("evolution.jujakung.description", "활 Lv5 + 공격 속도 Lv3 + 화염 지대 Lv5 · 화염 지대를 소모하고 주작궁으로 합성");
            english.AddEntry("evolution.jujakung.description", "Bow Lv5 + Attack Speed Lv3 + Fire Area Lv5; consumes Fire Area to create Jujakung");
            var ids = new[] { "coins", "fire", "explosive" };
            var koNames = new[] { "임시 도깨비불", "임시 화염 지대", "임시 폭발 투척" };
            var enNames = new[] { "Temporary Spirit Flame", "Temporary Fire Area", "Temporary Thrown Explosive" };
            var koDescriptions = new[] { "2초간 회전 · 강화마다 +1개 · 진화 후 적 탄막 상쇄", "강화마다 피해량·지속시간·범위 +10% (합산)",
                "강화마다 피해량·범위 +10% (합산)" };
            var enDescriptions = new[] { "Orbits for 2 seconds · +1 flame per upgrade · evolution cancels enemy projectiles", "Damage, duration and range +10% per upgrade (additive)",
                "Damage and range +10% per upgrade (additive)" };
            var koEvolved = new[] { "도깨비불 5개 · 잠시 회전 · 적 투사체 상쇄", "더 넓고 강한 임시 지속 피해 지대", "더 넓고 강한 임시 지연 폭발" };
            var enEvolved = new[] { "Five temporary orbiting spirit flames · cancels hostile projectiles", "Wider and stronger temporary damage zone", "Wider and stronger temporary delayed blast" };
            var koPassive = new[] { "임시 경험치 획득", "임시 지속시간", "임시 공격력" };
            var enPassive = new[] { "Temporary EXP Gain", "Temporary Duration", "Temporary Attack" };
            for (var i = 0; i < ids.Length; i++)
            {
                var prefix = "weapon." + ids[i];
                korean.AddEntry(prefix + ".name", koNames[i]); english.AddEntry(prefix + ".name", enNames[i]);
                korean.AddEntry(prefix + ".description", koDescriptions[i]); english.AddEntry(prefix + ".description", enDescriptions[i]);
                korean.AddEntry(prefix + ".evolved.name", "임시 진화 " + koNames[i].Substring(3));
                english.AddEntry(prefix + ".evolved.name", "Temporary Evolved " + enNames[i].Substring(10));
                korean.AddEntry(prefix + ".evolved.description", koEvolved[i]); english.AddEntry(prefix + ".evolved.description", enEvolved[i]);
                korean.AddEntry("evolution." + ids[i] + ".name", "임시 진화 " + koNames[i].Substring(3));
                english.AddEntry("evolution." + ids[i] + ".name", "Temporary Evolved " + enNames[i].Substring(10));
                korean.AddEntry("evolution." + ids[i] + ".description", koNames[i] + " Lv5 + " + koPassive[i] + " Lv3 · " + koEvolved[i]);
                english.AddEntry("evolution." + ids[i] + ".description", enNames[i] + " Lv5 + " + enPassive[i] + " Lv3 · " + enEvolved[i]);
            }
            korean.AddEntry("tutorial.preview", "임시 강한 빌드 미리보기 · 다음 일반 런에서는 Lv1 장비로 초기화");
            english.AddEntry("tutorial.preview", "Temporary strong-build preview · normal runs reset to Lv1 equipment");
        }

        private static void AddEnvironmentStrings(StringTable ko, StringTable en)
        {
            var koNames = new[] { "임시 강변 들판", "임시 궁궐 마당", "임시 야간 마당", "임시 해안 진지", "임시 소실 마을", "임시 겨울 성채" };
            var enNames = new[] { "Temporary Riverside Field", "Temporary Palace Court", "Temporary Night Court", "Temporary Coastal Camp", "Temporary Charred Village", "Temporary Winter Fort" };
            var descriptions = new[] { "강변과 보급 거점을 배경으로 한 넓은 들판입니다.", "기와 문루와 돌바닥을 배경으로 한 집결 마당입니다.", "낮은 조도와 등불을 배경으로 한 야간 마당입니다.", "바닷가·천막·정박선을 배경으로 한 해안 진지입니다.", "무너진 지붕과 잔해를 배경으로 한 임시 마을입니다.", "눈 덮인 마당과 외곽 성벽을 배경으로 한 겨울 진지입니다." };
            var english = new[] { "An open field framed by a riverbank and supply posts.", "A muster court framed by tiled gates and stone paving.", "A dim courtyard framed by quiet lanterns.", "A coastal camp framed by tents and moored boats.", "A temporary village framed by broken roofs and rubble.", "A winter court framed by snow and outer fort walls." };
            for (var i = 0; i < koNames.Length; i++) { ko.AddEntry("environment.theme." + i + ".name", koNames[i]); en.AddEntry("environment.theme." + i + ".name", enNames[i]); ko.AddEntry("environment.theme." + i + ".description", descriptions[i]); en.AddEntry("environment.theme." + i + ".description", english[i]); }
            var entries = new (string Key, string Ko, string En)[] {
                ("presentation.arrival", "전투 개시", "Battle begins"),
                ("presentation.miniboss", "임시 중간 보스 · 접근", "Temporary Miniboss · Approaching"),
                ("presentation.mainboss", "임시 최종 보스 · 결전", "Temporary Main Boss · Final Encounter"),
                ("presentation.evolution", "임시 무기 · 진화", "Temporary Weapon · Evolution"),
                ("presentation.cleared", "임시 전장 · 클리어", "Temporary Field · Cleared"),
                ("presentation.defeated", "임시 전장 · 패배", "Temporary Field · Defeated"),
                ("environment.prototype_notice", "역사 재현이 아닌 임시 배치입니다. 건물·천막·문기둥은 이동과 직선 투사체를 막습니다. 넓은 연결 통로를 이용하세요.", "Placeholder layout, not a historical reconstruction. Buildings, tents and gate piers block movement and straight projectiles. Use the open connecting lanes."),
                ("environment.objective", "3분·6분 중간 보스 → 10분 최종 보스 처치", "3/6-minute minibosses → defeat the final boss after 10 minutes."),
                ("environment.mode.repeat", "임시 반복형 전장 · 지형이 사방으로 이어집니다.", "Temporary repeating field · terrain continues in all directions."),
                ("environment.mode.bounded", "임시 제한형 보스 전장 · 표시된 경계 안에서 전투합니다.", "Temporary bounded boss arena · fight inside the marked border."),
                ("environment.outro", "임시 전장 종료 · 역사 결과 서술은 검증 후 교체합니다.\n보상·진행 기록은 결과 저장 상태를 따릅니다.", "Temporary field concluded; historical outcome text will be verified later.\nRewards and progression follow the result-save status.") };
            foreach (var entry in entries) { ko.AddEntry(entry.Key, entry.Ko); en.AddEntry(entry.Key, entry.En); }
        }

        public static void BuildFromCommandLine()
        {
            Build();
        }
    }
}
