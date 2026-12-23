using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeReleaseReadinessBuilder
    {
        private const string Root = "Assets/_Project";
        private const string ReportPath = "Reports/Prototype_Release_Readiness_v1.13.md";

        [MenuItem("Joseon/Build Prototype Release Readiness Report")]
        public static void Build()
        {
            var checks = new List<(string Name, bool Passed, string Detail)>();
            Add(checks, "전면 메뉴 씬", File.Exists(Root + "/Scenes/Frontend_Prototype.unity"), "Frontend_Prototype");
            Add(checks, "전투 씬", File.Exists(Root + "/Scenes/Sandbox_Combat.unity"), "Sandbox_Combat");
            Add(checks, "빌드 씬 2개", EditorBuildSettings.scenes.Count(scene => scene.enabled) == 2,
                EditorBuildSettings.scenes.Count(scene => scene.enabled) + "개");

            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(Root + "/Data/Prototype/ContentRegistry_Prototype.asset");
            var registryValid = registry != null;
            if (registryValid)
            {
                try { registry.Rebuild(); }
                catch { registryValid = false; }
            }
            Add(checks, "콘텐츠 레지스트리", registryValid && registry.Definitions.Count == 115,
                registry == null ? "누락" : registry.Definitions.Count + "개 정의");

            var combat = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(Root + "/Data/Prototype/Stage_CombatSandbox.asset");
            var tutorial = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(Root + "/Data/Prototype/Stage_TutorialPrototype.asset");
            Add(checks, "10분 스테이지 데이터", combat != null && combat.IsConfigured && combat.Wave.DurationSeconds == 600f, "600초");
            Add(checks, "3분 튜토리얼 데이터", tutorial != null && tutorial.IsConfigured && tutorial.Wave.DurationSeconds == 180f, "180초");
            var campaignValid = true;
            for (var chapter = 1; chapter <= TemporaryStageCatalog.ChapterCount; chapter++)
                for (var number = 1; number <= TemporaryStageCatalog.StagesPerChapter; number++)
                {
                    var data = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(Root + $"/Data/Prototype/Stage_Chapter{chapter:00}_{number:00}.asset");
                    campaignValid &= data != null && data.IsConfigured && data.ChapterBossReward == (number == 5);
                }
            Add(checks, "임시 캠페인 데이터 30개", campaignValid, "6챕터 × 5스테이지 · 고유 역사 콘텐츠는 별도");
            var environments = AssetDatabase.FindAssets("t:StageEnvironmentData", new[] { Root + "/Data/Prototype" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            Add(checks, "임시 맵 데이터 32개", environments.Length == 32 && environments.All(data => data.IsConfigured) &&
                environments.Select(data => data.Id).Distinct().Count() == 32, "캠페인 30개 + 샌드박스·튜토리얼");
            Add(checks, "6테마·5길 배치", environments.Select(data => data.Theme).Distinct().Count() == 6 &&
                environments.GroupBy(data => data.Theme).All(group => group.Select(data => data.Layout).Distinct().Count() == 5),
                "건물 장애물 · 연결 통로 · 스폰·우회 자동 검증");
            Add(checks, "반복형 26개·제한형 6개", environments.Count(data => data.IsRepeating) == 26 && environments.Count(data => !data.IsRepeating) == 6,
                "일반 24 + 튜토리얼·샌드박스 반복 · 챕터 마지막은 제한형");
            Add(checks, "장애물 공통 정의·통로", environments.All(data =>
            {
                var map = new StageTraversalMap(data);
                return map.Obstacles.Length >= 6 && map.IsWalkable(Vector2.zero, 0.85f) &&
                    Enumerable.Range(-19, 39).All(distance => map.IsWalkable(Vector2.right * distance, 0.85f) && map.IsWalkable(Vector2.up * distance, 0.85f));
            }), "렌더링·실제 콜라이더·스폰·우회가 같은 발자국 사용");
            var cinematicGuid = AssetDatabase.AssetPathToGUID(Root + "/Scripts/Gameplay/Prototype/PrototypeStageCinematics.cs");
            Add(checks, "맵 연출 연결", !string.IsNullOrEmpty(cinematicGuid) &&
                File.ReadAllText(Root + "/Scenes/Sandbox_Combat.unity").Contains(cinematicGuid),
                "한지색 안내 · 보스·진화 알림 · 챕터 마무리 · 효과 줄이기");
            Add(checks, "계정 강화 8종", AccountUpgradeCatalog.Count == 8 && AccountUpgradeCatalog.MaximumLevel == 10, "8종 × 10레벨");
            Add(checks, "재화 부활 연결", RevivalPurchaseService.TemporaryCost == 50, "임시 비용 50 · 선택 UI · 1회 제한 통합 테스트");
            Add(checks, "시작 패시브 4종 매핑", Enumerable.Range(0, 4).All(index => combat.PassivePool.Any(passive =>
                passive.Id.Value == TemporaryCharacterCatalog.Get(index).StartingPassiveId)), "시작 1칸 · 매 5레벨 성장");
            Add(checks, "일반 적 행동 5종", File.Exists(Root + "/Data/Prototype/Enemy_Charger.asset") &&
                File.Exists(Root + "/Data/Prototype/Enemy_BurstArcher.asset"), "보병 · 창 · 활 · 돌진 · 연사");
            Add(checks, "3분·6분 중간 보스", combat != null && combat.Wave != null &&
                combat.Wave.MiniBossEvent.TriggerSeconds == 180f && combat.Wave.SecondMiniBossEvent.IsConfigured &&
                combat.Wave.SecondMiniBossEvent.TriggerSeconds == 360f, "180초 / 360초");
            Add(checks, "임시 패시브 10종", combat != null && combat.PassivePool.Length == 10, "행운 포함");
            Add(checks, "임시 무기 7계열", combat != null && combat.WeaponPool.Length == 6 &&
                combat.WeaponPool.Append(combat.StartingWeapon).Select(data => data.Behaviour).Distinct().Count() == 7,
                "도검 · 창 · 활 · 조총 · 도깨비불 · 화염 · 폭발");
            Add(checks, "임시 진화 7종", combat != null && combat.EvolutionPool.Length == 7 &&
                combat.EvolutionPool.All(data => data.IsConfigured), "슬롯 교체 · 추가 3종은 무기 Lv3 + 패시브 Lv3");
            Add(checks, "튜토리얼 강한 빌드 미리보기", tutorial != null && tutorial.WeaponPool.Any(data => data.Id.Value == "weapon.coins"),
                "시작 장비 강화 + 도깨비불 추가 · 일반 런 초기화 통합 테스트");
            Add(checks, "사진 없는 수집품 353칸", NationalTreasureCatalog.Count == 353, "공식 텍스트 + 임시 표시명");
            Add(checks, "챕터 보스 확정 보상 테스트 경로", combat != null && combat.ChapterBossReward &&
                NationalTreasureCatalog.ContainsId(combat.RepresentativeCollectibleId), "현재 10분 샌드박스에 시범 연결");
            CollectibleRewardRules.Active.Validate();
            Add(checks, "수집품·상자 임시 확률 정책", true, "독립 필드 드랍 / 클리어 0~3개 / 상자 1~3회");
            var ambientGuid = AssetDatabase.AssetPathToGUID(Root + "/Scripts/Gameplay/Prototype/PrototypeAmbientAudio.cs");
            Add(checks, "임시 배경음 연결", !string.IsNullOrEmpty(ambientGuid) &&
                File.ReadAllText(Root + "/Scenes/Frontend_Prototype.unity").Contains(ambientGuid) &&
                File.ReadAllText(Root + "/Scenes/Sandbox_Combat.unity").Contains(ambientGuid),
                "메뉴·전투 반복음 / 마스터 음량 적용");

            var sheetNames = new[] { "Sword", "Spear", "Bow", "Rifle" };
            foreach (var sheetName in sheetNames)
            {
                var path = Root + "/Resources/PrototypeArt/Player_" + sheetName + "_WalkSheet_v1.png";
                var spriteCount = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Count();
                Add(checks, "임시 " + sheetName + " 이동 시트", spriteCount == 12, spriteCount + " 프레임");
            }

            Add(checks, "한국어 현지화", File.Exists(Root + "/Localization/Prototype UI_ko.asset"), "ko-KR");
            Add(checks, "영어 현지화", File.Exists(Root + "/Localization/Prototype UI_en.asset"), "en");
            for (var i = 0; i < TemporaryDisplaySettings.ResolutionCount; i++)
            {
                var resolution = TemporaryDisplaySettings.GetResolution(i);
                Add(checks, "해상도 " + resolution.x + "×" + resolution.y,
                    PrototypeQaRules.IsSupportedResolution(resolution), "16:9 UI 안전 범위");
            }

            var projectRoot = Directory.GetParent(Application.dataPath).FullName;
            AddTestResult(checks, projectRoot, "EditMode", "editmode-v1.13.xml", 276);
            AddTestResult(checks, projectRoot, "PlayMode", "playmode-v1.13.xml", 34);
            Add(checks, "6테마 실제 렌더링", File.Exists(Path.Combine(projectRoot, "Reports/Map_Art_Themes_v1.13.png")),
                "1200×800 · 재질·길 경계·대비 다듬기 · 실플레이 아님");
            Add(checks, "반복 경계 렌더링", File.Exists(Path.Combine(projectRoot, "Reports/Map_Art_Transition_v1.13.png")),
                "원점·구역 경계·2구역 이동 후 동일 배치 렌더링");
            Add(checks, "플레이어·적·아이템 배치 렌더링", File.Exists(Path.Combine(projectRoot, "Reports/Combat_Art_Preview_v1.13.png")),
                "제공 플레이어 + 적 6종 + 드랍 6종 · 배치 확인용");
            Add(checks, "야간 가독성 렌더링", File.Exists(Path.Combine(projectRoot, "Reports/Night_Art_Preview_v1.13.png")),
                "같은 배우·아이템 배치 · 정적 구분 표식 · 섬광 없음");
            var renderValidation = Path.Combine(projectRoot, "Reports/art-render-validation-v1.13.txt");
            Add(checks, "실제 출력 픽셀 검사", File.Exists(renderValidation) && File.ReadAllText(renderValidation).StartsWith("PASS:"),
                "6테마 지형 출력 + 주간/야간 플레이어 표식 + 셰이더 컴파일 오류 없음");
            Add(checks, "공격 모션 렌더링", File.Exists(Path.Combine(projectRoot, "Reports/Attack_Motion_Preview_v1.13.png")), "이동 시트 배율 · 공격 전/중/후 렌더링");
            Add(checks, "구조물 깊이·가림 렌더링", File.Exists(Path.Combine(projectRoot, "Reports/Structure_Depth_Preview_v1.13.png")), "건물 앞/뒤/옆 · 지면 기준 깊이 · 플레이어 가림 완화");
            var itemIds = HistoricalItemIconCatalog.Entries.Select(entry => entry.Id).ToArray();
            Add(checks, "무기·진화·패시브·말 아이콘 30종", itemIds.Select(PrototypeItemIcons.Get).Distinct().Count() == 30 &&
                HistoricalItemIconCatalog.Entries.All(entry => Resources.Load<Texture2D>(entry.ResourcePath) != null) &&
                File.Exists(Path.Combine(projectRoot, HistoricalItemIconRevisionBuilder.PreviewPath)), "역사적 형태 참고 / 도감·선택 카드·장비창·계정 강화 공통 매핑 / 기존 전투 PNG 유지");
            Add(checks, "연속 보행 렌더링", File.Exists(Path.Combine(projectRoot,"Reports/Continuous_Gait_Preview_v1.13.png")), "앞·옆·뒤 / 이동 거리 기반 / 프레임 혼합 잔상 제거");
            Add(checks, "종료 확인·보상 저장 경로", typeof(CombatPrototypeController).GetMethod("PrepareForQuit") != null &&
                typeof(PrototypeExitDialog).GetMethod("Cancel") != null, "확인창 입력 차단·취소·보상 중복 방지 통합 테스트");
            var experienceCurve = combat.ExperienceCurve.CreateRuntimeCurve();
            Add(checks, "후반 경험치 요구량 증가", experienceCurve.GetRequiredExperience(20) == 598 && experienceCurve.GetRequiredExperience(30) == 1918, "10레벨 78 · 20레벨 598 · 30레벨 1,918 · 초과량 유지");
            var spearman = combat.EnemyPool.First(enemy => enemy.Behaviour == EnemyBehaviourType.SpearThrust);
            Add(checks, "창병 사거리·예고 보정", spearman.AttackRange == 1.35f && spearman.AttackWindup == .55f, "거리 1.35 · 폭 .55 · 준비 .55초 · 타격 예고 유지");
            Add(checks, "새 입력 시스템 활성화", File.ReadAllText("ProjectSettings/ProjectSettings.asset").Contains("activeInputHandler: 2"), "방향키/WASD 코드와 플레이어 입력 설정 일치");
            Add(checks, "다듬기 셰이더 빌드 포함", Resources.Load<Shader>("ProductionArt/TerrainPolish") != null && Resources.Load<Shader>("ProductionArt/GroundMarker") != null && Resources.Load<Shader>("ProductionArt/AttackMotion") != null,
                "Resources 3개 · 원본 PNG 유지 · 공유 재질 사용");
            var artAtlases = new[] { "Environment_Architecture_v1", "Environment_Details_v1", "Terrain_Materials_v1", "Enemies_v1", "Pickups_v1" };
            Add(checks, "신규 아트 5장·35종", artAtlases.Sum(atlas => AssetDatabase.LoadAllAssetsAtPath(ProductionArtBuilder.Root + atlas + ".png").OfType<Sprite>().Count()) == 35 &&
                artAtlases.All(atlas => AssetImporter.GetAtPath(ProductionArtBuilder.Root + atlas + ".png") is TextureImporter importer &&
                    importer.filterMode == FilterMode.Point && !importer.mipmapEnabled && importer.textureCompression == TextureImporterCompression.Uncompressed),
                "건축 9 · 소품 6 · 재질 8 · 적 6 · 필드 아이템 6 · Point/무압축");
            Add(checks, "제공 아트 보존 기록·생성 프롬프트", File.Exists(Path.Combine(projectRoot, "Reports/Supplied_Art_Integrity_v1.8.json")) &&
                File.Exists(Path.Combine(projectRoot, "Reports/Art_Generation_Prompts_v1.8.md")),
                "플레이어·패시브 PNG 17개 SHA-256 일치 검사는 EditMode에 포함");
            var balancePath = Path.Combine(projectRoot, "Reports/Prototype_Balance_Report_v1.7.md");
            Add(checks, "32개 웨이브 밸런스 보고서", File.Exists(balancePath) && File.ReadAllText(balancePath).Contains("총 결과: 통과 · 32개"), "전체 타이머·생성 위치 데이터 분석 · 실플레이 아님");
            var waves = AssetDatabase.FindAssets("t:WaveData", new[] { Root + "/Data/Prototype" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<WaveData>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            Add(checks, "32개 웨이브 압박 상한", waves.Length == 32 && waves.All(wave => WaveBalanceAnalyzer.Analyze(wave.DurationSeconds, wave.Segments).IsValid),
                "기존 상한 4,000 유지 · 초과 구간 생성 간격만 보정");
            Add(checks, "군중 근접 검사 예산", StageCrowdField.MaximumNeighbourChecks == 64 &&
                !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(Root + "/Scripts/Gameplay/Stage/StageCrowdField.cs")),
                "최대 64 이웃 · 공유 공간 버킷 · 보정 후 건물 이동 검사");
            Add(checks, "Windows 실행 파일", File.Exists(Path.Combine(projectRoot, "Build/Windows/JoseonPrototype.exe")), "개발 빌드");

            var report = new StringBuilder();
            report.AppendLine("# 프로토타입 릴리스 준비 점검 v1.13");
            report.AppendLine();
            report.AppendLine("- Unity: " + Application.unityVersion);
            report.AppendLine("- 점검 시각: " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            report.AppendLine();
            report.AppendLine("| 항목 | 결과 | 세부 정보 |");
            report.AppendLine("|---|---|---|");
            foreach (var check in checks)
                report.AppendLine($"| {check.Name} | {(check.Passed ? "통과" : "실패")} | {check.Detail} |");
            var passed = checks.Count(check => check.Passed);
            report.AppendLine();
            report.AppendLine($"총 결과: {passed}/{checks.Count} 통과");
            report.AppendLine();
            report.AppendLine("자동 점검 범위 밖: 사람의 10분 실플레이 감각, 아트 최종 승인·적 애니메이션, 정식 음원 품질, Steam 배포 설정.");
            File.WriteAllText(Path.Combine(projectRoot, ReportPath), report.ToString(), Encoding.UTF8);
            Debug.Log($"Temporary release readiness: {passed}/{checks.Count} passed.");
            if (passed != checks.Count) throw new System.InvalidOperationException("Prototype release readiness checks failed. See " + ReportPath);
        }

        public static void BuildFromCommandLine() => Build();

        private static void Add(List<(string Name, bool Passed, string Detail)> checks, string name, bool passed, string detail) =>
            checks.Add((name, passed, detail));

        private static void AddTestResult(List<(string Name, bool Passed, string Detail)> checks, string projectRoot,
            string label, string fileName, int expectedCount)
        {
            var path = Path.Combine(projectRoot, "Reports", fileName);
            var passed = false;
            if (File.Exists(path))
            {
                var result = new System.Xml.XmlDocument();
                result.Load(path);
                var root = result.DocumentElement;
                passed = root != null && root.GetAttribute("result") == "Passed" &&
                         root.GetAttribute("passed") == expectedCount.ToString() && root.GetAttribute("failed") == "0";
            }
            Add(checks, label + " 자동 테스트", passed, passed ? expectedCount + "/" + expectedCount : "결과 확인 필요");
        }
    }
}
