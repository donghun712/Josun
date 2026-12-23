using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Stage;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeBalanceReportBuilder
    {
        private const string ReportPath = "Reports/Prototype_Balance_Report_v1.7.md";

        [MenuItem("Joseon/Build Temporary Balance Report")]
        public static void Build()
        {
            var stages = AssetDatabase.FindAssets("t:PrototypeStageData", new[] { "Assets/_Project/Data/Prototype" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid)))
                .OrderBy(stage => stage.Id.Value).ToArray();
            var report = new StringBuilder("# 임시 웨이브 밸런스 보고서 v1.7\n\n");
            report.AppendLine("범위: 캠페인 30개 + 샌드박스·튜토리얼 = 32개. 데이터·타이머·생성 위치 검증이며 실플레이 완주나 재미 검증이 아닙니다.\n");
            var valid = stages.Length == 32;
            var simulatedSeconds = 0f;
            var spawnProbes = 0;
            foreach (var stage in stages)
            {
                if (stage == null || stage.Wave == null)
                {
                    valid = false;
                    report.AppendLine("- 스테이지 데이터 누락");
                    continue;
                }

                var summary = WaveBalanceAnalyzer.Analyze(stage.Wave.DurationSeconds, stage.Wave.Segments);
                valid &= summary.IsValid;
                var traversal = new StageTraversalMap(stage.Environment);
                var timer = stage.Wave.CreateTimeline();
                var completionCount = 0;
                var mini = new TimedStageEvent(stage.Wave.MiniBossEvent.TriggerSeconds);
                var second = stage.Wave.SecondMiniBossEvent.IsConfigured ? new TimedStageEvent(stage.Wave.SecondMiniBossEvent.TriggerSeconds) : null;
                var eventCount = 0;
                var stageProbes = 0;
                var stageValid = true;
                // Deterministic one-second timeline traversal, not a shortened live run.
                while (!timer.IsComplete)
                {
                    var tick = timer.Advance(1f);
                    if (tick.CompletedThisTick) completionCount++;
                    if (mini.TryTrigger(tick.PreviousSeconds, tick.CurrentSeconds)) eventCount++;
                    if (second != null && second.TryTrigger(tick.PreviousSeconds, tick.CurrentSeconds)) eventCount++;
                    if ((int)tick.CurrentSeconds % 15 != 0) continue;
                    var seconds = tick.CurrentSeconds;
                    var requested = traversal.IsRepeating
                        ? new Vector2(seconds * 2f - 600f, Mathf.Sin(seconds * 0.03f) * 96f)
                        : new Vector2(Mathf.Sin(seconds * 0.03f) * 16f, Mathf.Cos(seconds * 0.02f) * 16f);
                    var player = traversal.FindOpenPosition(requested, 0.48f);
                    for (var angle = 0; angle < 8; angle++)
                    {
                        stageProbes++;
                        stageValid &= traversal.TryFindSpawn(player, angle * Mathf.PI / 4f, stage.Wave.MinimumSpawnDistance, 0.85f, out var point) &&
                            traversal.IsWalkable(point, 0.85f);
                    }
                }
                stageValid &= completionCount == 1 && !timer.Advance(10f).CompletedThisTick && eventCount == (second == null ? 1 : 2);
                valid &= stageValid;
                simulatedSeconds += timer.DurationSeconds;
                spawnProbes += stageProbes;
                report.AppendLine($"## {stage.Id.Value}");
                report.AppendLine();
                report.AppendLine("| 구간 | 길이(초) | 이론적 생성 기회 | 압박 지수 |");
                report.AppendLine("|---:|---:|---:|---:|");
                foreach (var segment in summary.Segments)
                    report.AppendLine($"| {segment.Index + 1} | {Format(segment.Duration)} | {segment.SpawnOpportunities} | {Format(segment.PressureIndex)} |");
                report.AppendLine();
                report.AppendLine($"- 전체 이론적 생성 기회: {summary.TotalSpawnOpportunities}");
                report.AppendLine($"- 안전 예산 및 난이도 증가 검증: {(summary.IsValid ? "통과" : "확인 필요")}");
                report.AppendLine($"- 전체 {timer.DurationSeconds:0}초 타이머·중간 보스 이벤트 {eventCount}회·생성 위치 {stageProbes}개: {(stageValid ? "통과" : "실패")}");
                foreach (var warning in summary.Warnings) report.AppendLine("- 경고: " + warning);
                report.AppendLine();
            }

            report.AppendLine("압박 지수는 최대 동시 적 수 × 피해 배율 × 속도 배율 ÷ 생성 간격으로 계산한 임시 비교 지표입니다.");
            report.AppendLine($"총 결과: {(valid ? "통과" : "실패")} · {stages.Length}개 · 타이머 합계 {simulatedSeconds:0}초 · 생성 위치 {spawnProbes}개");
            report.AppendLine("기존 상한 4,000을 넘던 8개 캠페인 마지막 구간만 생성 간격을 늘려 목표 3,960으로 조정했습니다. 체력·피해·보스·경험치·저장 구조는 유지합니다.");
            report.AppendLine("적 처치·레벨업 선택·무기 조합·생존 여부·렌더링 FPS를 이 데이터 시뮬레이션으로 검증한 것은 아닙니다.");
            var absolute = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ReportPath);
            File.WriteAllText(absolute, report.ToString(), Encoding.UTF8);
            Debug.Log($"Temporary balance report created: {absolute} (valid={valid})");
            if (!valid) throw new System.InvalidOperationException("Temporary balance validation produced warnings. See the report.");
        }

        public static void BuildFromCommandLine() => Build();

        private static string Format(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
