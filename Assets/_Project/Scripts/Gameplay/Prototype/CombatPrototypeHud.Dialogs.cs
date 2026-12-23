using System;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Stage;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public sealed partial class CombatPrototypeHud
    {
        private FrontendTheme modalTheme;
        public bool ShowingWeaponDamage { get; set; }
        private Vector2 damageScroll;
        public void ScrollWeaponDamage(int rows) => damageScroll.y = Mathf.Clamp(damageScroll.y + rows * 56f,
            0f, Mathf.Max(0f, controller.ResultDamage.Count * 56f - 336f));

        private static string HudText(string korean, string english)
            => UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code == "en" ? english : korean;

        private void DrawModal(Action draw, float dim = .76f)
        {
            var matrix = GUI.matrix;
            var skin = GUI.skin;
            try
            {
                Paint(new Rect(0, 0, Screen.width, Screen.height), new Color(.015f, .025f, .03f, dim));
                GUI.matrix = FrontendTheme.CanvasMatrix(Screen.width, Screen.height);
                GUI.skin = modalTheme.Skin;
                FrontendTheme.OnPaper = true;
                draw();
            }
            finally { FrontendTheme.OnPaper = false; GUI.matrix = matrix; GUI.skin = skin; }
        }

        private void DrawPauseMenu()
        {
            DrawJournal();
            var previousMatrix = GUI.matrix;
            GUI.matrix *= Matrix4x4.Translate(new Vector3(-318,0,0));
            FrontendTheme.ModalSurface(new Rect(356, 146, 556, 428), FrontendTheme.Brass);
            modalTheme.Text(new Rect(388, 174, 504, 50), HudText("일시정지", "Paused"), 34, bold: true);
            if (modalTheme.Button(new Rect(388, 236, 504, 52), HudText("계속하기 · Esc / P / Start", "Resume · Esc / P / Start"), primary: true))
                controller.SetPaused(false);

            modalTheme.Text(new Rect(388, 313, 200, 32), HudText("화면 모드", "Display mode"), 17, FrontendTheme.Muted);
            if (modalTheme.Button(new Rect(632, 305, 260, 40), controller.FullScreen ? HudText("전체 화면", "Fullscreen") : HudText("창 모드", "Windowed"), size: 16))
                controller.ToggleFullScreen();
            modalTheme.Text(new Rect(388, 365, 200, 30), HudText("전체 음량", "Master volume"), 17, FrontendTheme.Muted);
            var volume = controller.MasterVolumeStep;
            if (modalTheme.Button(new Rect(632, 357, 48, 40), "−", enabled: volume > 0)) controller.ChangeMasterVolume(-1);
            modalTheme.Text(new Rect(686, 357, 152, 40), volume * 10 + "%", 22, bold: true, alignment: TextAnchor.MiddleCenter);
            if (modalTheme.Button(new Rect(844, 357, 48, 40), "+", enabled: volume < 10)) controller.ChangeMasterVolume(1);

            FrontendTheme.Fill(new Rect(388, 418, 504, 1), FrontendTheme.Line);
            var dialog = GetComponent<PrototypeExitDialog>();
            if (modalTheme.Button(new Rect(388, 440, 246, 44), HudText("메뉴로 돌아가기", "Return to menu"), size: 16))
                dialog.OpenReturnToMenu(controller.ReturnToFrontend);
            if (modalTheme.Button(new Rect(646, 440, 246, 44), PrototypeExitDialog.QuitLabel, size: 16))
                dialog.Open(controller.PrepareForQuit, true);
            if (controller.IsRewardNoticeVisible)
                modalTheme.Text(new Rect(388, 498, 504, 58), controller.RewardNotice, 16, FrontendTheme.Brass);
            GUI.matrix = previousMatrix;
        }

        private void DrawReviveSelection()
        {
            FrontendTheme.ModalSurface(new Rect(332, 194, 616, 332), FrontendTheme.Brass);
            modalTheme.Text(new Rect(366, 224, 548, 48), HudText("다시 일어서기", "Revive"), 32, bold: true);
            var cost = RevivalPurchaseService.TemporaryCost;
            var canAfford = controller.IsBalanceTestStage || controller.TotalTemporaryCurrency >= cost;
            var detail = controller.IsBalanceTestStage
                ? HudText("훈련 중 한 번 무료로 부활할 수 있습니다.", "Revive once for free during training.")
                : HudText($"전투당 1회 · 필요 엽전 {cost:N0} · 보유 {controller.TotalTemporaryCurrency:N0}",
                    $"Once per battle · Cost {cost:N0} coins · Balance {controller.TotalTemporaryCurrency:N0}");
            modalTheme.Text(new Rect(366, 286, 548, 44), detail, 18, FrontendTheme.Muted);
            var note = !canAfford ? HudText("부활에 필요한 엽전이 부족합니다.", "You do not have enough coins to revive.")
                : !string.IsNullOrEmpty(controller.ReviveMessage) ? controller.ReviveMessage
                : HudText("체력 50%로 복귀 · 2초 동안 무적", "Return with 50% health · 2 seconds of invulnerability");
            modalTheme.Text(new Rect(366, 341, 548, 60), note, 17, FrontendTheme.Brass);
            if (modalTheme.Button(new Rect(366, 445, 265, 50), HudText("결과 보기 · Esc / B", "View results · Esc / B"), size: 16))
                controller.DeclineRevive();
            if (modalTheme.Button(new Rect(649, 445, 265, 50), HudText("부활 · Enter / A", "Revive · Enter / A"), primary: true, enabled: canAfford, size: 16))
                controller.TryPurchaseRevive();
        }

        private string BattlefieldName()
        {
            if (controller.IsBalanceTestStage) return HudText("훈련장", "Training");
            if (controller.IsHistoricalTutorial)
                return PrototypeLocalization.Get("stage.prototype.tutorial.name", "위화도 회군 · 튜토리얼");
            if (TemporaryStageCatalog.IsCampaign(controller.SelectedStageIndex))
            {
                var spec = CampaignStageCatalog.Get(controller.SelectedStageIndex);
                return PrototypeLocalization.Get(spec.NameKey, spec.Title);
            }
            return PrototypeLocalization.Get("stage.prototype.combat.name", "전장");
        }

        // The identical strings, sizes and text rectangles are used during idle menu frames and in combat.
        internal sealed class Briefing
        {
            internal readonly string[] Lines;
            internal Briefing(string[] lines) { Lines = lines; }
            internal void DrawLine(FrontendTheme theme, int line)
            {
                var text = Lines[line];
                if (string.IsNullOrEmpty(text)) return;
                switch (line)
                {
                    case 0: theme.Text(new Rect(308, 125, 664, 50), text, 32, bold: true); break;
                    case 1: theme.Text(new Rect(308, 182, 664, 28), text, 17, FrontendTheme.Brass); break;
                    case 2: theme.Text(new Rect(308, string.IsNullOrEmpty(Lines[1]) ? 184 : 219, 664, 96), text, 18); break;
                    case 3: theme.Text(new Rect(326, 330, 628, 24), text, 15, FrontendTheme.Brass); break;
                    case 4: theme.Text(new Rect(326, 354, 628, 30), text, 20, bold: true); break;
                    case 5: theme.Text(new Rect(308, 413, 664, 56), text, 17); break;
                    case 6: theme.Text(new Rect(308, 482, 664, 54), text, 15, FrontendTheme.Muted); break;
                    case 7: theme.Text(new Rect(318, 553, 216, 40), text, 16, alignment: TextAnchor.MiddleCenter); break;
                    case 8: theme.Text(new Rect(570, 553, 392, 40), text, 18, bold: true, alignment: TextAnchor.MiddleCenter); break;
                }
            }
        }

        internal static Briefing CreateBriefing(int index, bool tutorial, bool naval, string narrationKey, string environmentKey)
        {
            var title = tutorial ? PrototypeLocalization.Get("stage.prototype.tutorial.name", "위화도 회군 · 튜토리얼")
                : PrototypeLocalization.Get(CampaignStageCatalog.Get(index).NameKey, CampaignStageCatalog.Get(index).Title);
            var lead = string.Empty;
            string narration, objective, detail, note, start;
            if (tutorial)
            {
                narration = PrototypeLocalization.Get(narrationKey, "1388년, 이성계는 위화도에서 군대를 돌렸습니다.");
                objective = HudText("2분 생존 후 고려군 100명 처치", "Survive 2 minutes, then defeat 100 Goryeo troops");
                detail = PrototypeLocalization.Get("tutorial.wihwado.loadout", "이성계 · 승마 · 쌍룡검 · 활 Lv3 · 공격력/공격속도 Lv5");
                note = PrototypeLocalization.Get("tutorial.wihwado.fiction_notice", "추격·방해 병력과 장비는 게임을 위한 각색입니다.");
                start = HudText("회군 시작 · Enter / A", "Begin retreat · Enter / A");
            }
            else if (naval)
            {
                lead = HudText("이순신 · 판옥선", "Yi Sun-sin · Panokseon");
                var story = CampaignChronicle.For(index);
                narration = story == null ? PrototypeLocalization.Get("naval.intro", "수로를 확보하고 적 지휘선을 격침하세요.")
                    : HudText(story.arrival, story.arrivalEn);
                objective = HudText("3분·6분 중간 지휘선 · 10분 최종 지휘선", "Command ships at 3 and 6 min · flagship at 10 min");
                detail = LocalOptions.MovementHint(PrototypeLocalization.Get("naval.controls", "이동: 방향키 / WASD / 게임패드 · 공격: 자동"));
                note = HudText("선박 패시브 5종을 Lv3으로 올리면 거북선으로 개조할 수 있습니다.", "Raise all five ship passives to Lv3 to refit as a turtle ship.");
                start = HudText("출항 · Enter / A", "Set sail · Enter / A");
            }
            else
            {
                var spec = CampaignStageCatalog.Get(index);
                var chapter = CampaignStageCatalog.GetChapter(spec.Chapter);
                lead = PrototypeLocalization.Get(CampaignStageCatalog.ChapterKey(spec.Chapter, "name"), chapter.Name) + " · " + chapter.Era;
                narration = PrototypeLocalization.Get(CampaignStageCatalog.ChapterKey(spec.Chapter, "intro"), chapter.Narration);
                objective = PrototypeLocalization.Get("environment.objective", "3분·6분 중간 보스 → 10분 최종 보스 처치");
                var story = CampaignChronicle.For(index);
                detail = HudText(story.arrival, story.arrivalEn);
                note = PrototypeLocalization.Get("campaign.fiction_notice", CampaignStageCatalog.FictionNotice);
                start = HudText("전투 시작 · Enter / A", "Begin battle · Enter / A");
            }
            return new Briefing(new[] { title, lead, narration, HudText("목표", "Objective"), objective, detail, note,
                HudText("메뉴로 · Esc / B", "Menu · Esc / B"), start });
        }

        private Briefing stageBriefing;
        private string briefingLocale;
        private void DrawStageIntro()
        {
#if JOSEON_RELEASE_DIAGNOSTICS
            EntryTiming.GuiPhase?.Invoke("briefing.begin");
#endif
            FrontendTheme.ModalSurface(new Rect(274, 98, 732, 524), FrontendTheme.Brass);
            var locale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code;
            if (stageBriefing == null || briefingLocale != locale)
            {
                briefingLocale = locale;
                stageBriefing = CreateBriefing(controller.SelectedStageIndex, controller.IsHistoricalTutorial,
                    controller.IsNavalStage, controller.HistoricalScenario?.NarrationKey, controller.Environment?.DescriptionLocalizationKey);
            }
#if JOSEON_RELEASE_DIAGNOSTICS
            EntryTiming.GuiPhase?.Invoke("briefing.text-ready");
#endif
            FrontendTheme.Box(new Rect(308, 320, 664, 76));
            for (var i = 0; i < 7; i++) stageBriefing.DrawLine(modalTheme, i);
            if (modalTheme.Button(new Rect(308, 550, 236, 46), stageBriefing.Lines[7], size: 16))
                controller.ReturnToFrontend();
            if (modalTheme.Button(new Rect(560, 550, 412, 46), stageBriefing.Lines[8], primary: true))
                controller.DismissStageIntro();
        }

        private float resultOpened=-1;
        private void DrawRunResult()
        {
            if (ShowingWeaponDamage) { DrawWeaponDamage(); return; }
            var result = controller.Result;
            var stage = controller.SelectedStageIndex;
            var chapterEnd = result.IsClear && TemporaryStageCatalog.StageNumber(stage) == 5;
            
            var story = result.IsClear ? CampaignChronicle.For(stage) : null;
            var outroHeight = chapterEnd ? 109f : story != null ? 60f : 0f;
            var showCause = !result.IsClear && controller.FatalSource != null;
            var statusHeight = controller.HasPendingResultSave || controller.CanAdvance || showCause ? 46f : 0f;
            var height = 414f + outroHeight + statusHeight;
            var top = (FrontendTheme.Height - height) * .5f;
            var actions = top + 310f + outroHeight + statusHeight;
            FrontendTheme.ModalSurface(new Rect(262, top, 756, height), result.IsClear ? FrontendTheme.Brass : FrontendTheme.Red);
            if(resultOpened<0)resultOpened=Time.unscaledTime;
            float settle=Persistence.PrototypeAccessibilitySettings.ReducedEffects?1f:Mathf.SmoothStep(0,1,(Time.unscaledTime-resultOpened)/.42f);
            var seal=new Rect(296,top+22,52,52);
            FrontendTheme.Grain(seal,result.IsClear?FrontendTheme.Stamp:FrontendTheme.Indigo);
            FrontendTheme.Frame(new Rect(seal.x+3,seal.y+3,46,46),FrontendTheme.Gold);
            modalTheme.Text(seal,result.IsClear?HudText("승","W"):HudText("패","L"),26,Color.white,true,TextAnchor.MiddleCenter);
            modalTheme.Text(new Rect(362,top+22,235,52),result.IsClear?HudText("전투 승리","Victory"):HudText("전투 패배","Defeat"),32,bold:true,alignment:TextAnchor.MiddleLeft);
            FrontendTheme.Fill(new Rect(296,top+78,688*settle,2),FrontendTheme.Stamp);
            if(controller.ResultDamage?.Count>0 && controller.ResultDamage[0].totalDamage>0){
                var best=controller.ResultDamage[0];
                var def=controller.PlayerArsenal?.DefinitionFor(new Joseon.Core.Content.ContentId(best.sourceId));
                var name=def!=null?def.ToUpgradeDefinition().Title:PrototypeLocalization.Get(best.sourceId+".name",HudText("기타","Other"));
                PrototypeItemIcons.Draw(new Rect(640,top+22,49,49),ContentDisplayNames.Icon(best.sourceId,1));
                modalTheme.Text(new Rect(705,top+22,279,23),HudText("최다 피해","Most damage"),15,FrontendTheme.Brass,true);
                modalTheme.Text(new Rect(705,top+44,279,31),name+"  ·  "+best.totalDamage.ToString("N0"),18,null,true,TextAnchor.MiddleLeft,true);
            }
            modalTheme.Text(new Rect(296, top + 82f, 516, 30), BattlefieldName(), 18, FrontendTheme.Muted);

            var elapsed = Mathf.FloorToInt(result.ElapsedSeconds);
            DrawResultStat(296, top + 120f, HudText("생존 시간", "Survival"), $"{elapsed / 60:00}:{elapsed % 60:00}");
            DrawResultStat(529, top + 120f, controller.NewKillRecord?HudText("처치 신기록","Best kills"):HudText("처치 수", "Defeated"), result.Kills.ToString("N0"));
            DrawResultStat(762, top + 120f, controller.NewLevelRecord?HudText("레벨 신기록","Best level"):HudText("도달 레벨", "Level reached"), result.Level.ToString());

            if(controller.PlayerProgression?.Loadout!=null){
                float right=982;
                foreach(var weapon in controller.PlayerProgression.Loadout.Weapons)
                    if(weapon.IsEvolved){right-=32;PrototypeItemIcons.Draw(new Rect(right,top+83,28,28),weapon.IconId);}
            }
            var newCount = 0;
            var duplicateCount = 0;
            foreach (var entry in controller.RunCollectibles)
                if (entry.IsNew) newCount++; else duplicateCount++;
            var reward = controller.IsBalanceTestStage ? HudText("훈련 완료 · 계정 보상 없음", "Training complete · no account rewards")
                : controller.HasPendingResultSave ? HudText("보상 정산 대기 중", "Rewards pending")
                : HudText($"총 획득 엽전 {controller.RunCurrencyReward:N0}개 · 현재 보유 {controller.TotalTemporaryCurrency:N0}개",
                    $"Total coins earned {controller.RunCurrencyReward:N0} · Balance {controller.TotalTemporaryCurrency:N0}");
            if(!controller.IsBalanceTestStage && !controller.HasPendingResultSave && settle<1f)
                reward=HudText("획득 엽전  +","Coins earned  +")+Mathf.RoundToInt(controller.RunCurrencyReward*settle).ToString("N0");
            modalTheme.Text(new Rect(296, top + 221f, 688, 29), reward, 19, FrontendTheme.Brass, true);
            if (!controller.IsBalanceTestStage)
                modalTheme.Text(new Rect(296, top + 251f, 688, 34),
                    HudText($"전장 습득 {controller.RunFieldCurrency:N0}개 · 중복 보상 {controller.RunDuplicateCurrency:N0}개   |   수집품 신규 {newCount} · 중복 {duplicateCount}",
                        $"Field coins {controller.RunFieldCurrency:N0} · Duplicate coins {controller.RunDuplicateCurrency:N0}   |   Finds {newCount} new · {duplicateCount} duplicates"),
                    17, FrontendTheme.Muted);

            if (story != null)
            {
                FrontendTheme.Box(new Rect(296, top + 287f, 688, outroHeight - 5f));
                modalTheme.Text(new Rect(312, top + 290f, 656, chapterEnd ? 37f : 46f), HudText(story.aftermath, story.aftermathEn), 16);
                if (chapterEnd)
                {
                    var chapter = TemporaryStageCatalog.Chapter(stage);
                    modalTheme.Text(new Rect(312, top + 330f, 656, 56f),
                        PrototypeLocalization.Get(CampaignStageCatalog.ChapterKey(chapter, "outro"), CampaignStageCatalog.GetChapter(chapter).Outro), 15, FrontendTheme.Muted);
                }
            }
            var statusY = top + 287f + outroHeight;
            if (controller.HasPendingResultSave)
            {
                modalTheme.Text(new Rect(296, statusY + 6f, 495, 38), controller.SaveErrorMessage, 16, new Color(1f, .65f, .56f));
                if (modalTheme.Button(new Rect(814, statusY, 170, 39), HudText("다시 저장", "Retry save"), size: 16)) controller.TrySaveRunResult();
            }
            else if (showCause)
                modalTheme.Text(new Rect(296, statusY+5, 688, 34), HudText("마지막 피해  ·  ","Last damage  ·  ") + DefeatReason(),18,FrontendTheme.Brass);
            else if (controller.AdvanceError != null)
                modalTheme.Text(new Rect(296, statusY+5, 688, 34), controller.AdvanceError,17,FrontendTheme.Brass);
            else if (controller.CanAdvance)
                modalTheme.Text(new Rect(296, statusY + 6f, 688, 32), HudText("다음 전장이 열렸습니다.", "The next battlefield is unlocked."), 17, FrontendTheme.Brass);

            FrontendTheme.Fill(new Rect(296, actions - 10f, 688, 1), FrontendTheme.Line);
            if (modalTheme.Button(new Rect(296, actions + 6f, 336, 50), HudText("메뉴로 · Esc / M / B", "Menu · Esc / M / B")))
                controller.ReturnToFrontend();
            if (controller.CanAdvance)
            {
                if (modalTheme.Button(new Rect(648, actions + 6, 336, 50), HudText("다음 전장 · Enter / A","Next stage · Enter / A"), primary:true))
                    controller.AdvanceStage();
                if (modalTheme.Button(new Rect(582, actions + 62, 220, 32), HudText("다시 시작 · R","Retry · R"), size:16))
                    controller.RestartRun();
            }
            else if (modalTheme.Button(new Rect(648, actions + 6f, 336, 50), HudText("다시 시작 · R / A", "Retry battle · R / A"), primary: true))
                controller.RestartRun();
            if (modalTheme.Button(new Rect(296, actions + 62f, 274, 32), HudText("무기별 피해량 · Tab / X", "Damage by weapon · Tab / X"), size: 16))
                ShowingWeaponDamage = true;
            if (modalTheme.Button(new Rect(814, actions + 62f, 170, 32), PrototypeExitDialog.QuitLabel, size: 14))
                GetComponent<PrototypeExitDialog>().Open(controller.PrepareForQuit);
        }

        private void DrawWeaponDamage()
        {
            FrontendTheme.ModalSurface(new Rect(262, 83, 756, 554), FrontendTheme.Brass);
            modalTheme.Text(new Rect(296, 105, 688, 46), HudText("무기별 피해량", "Damage by weapon"), 30, bold: true);
            var rows = controller.ResultDamage;
            double total = 0;
            foreach (var row in rows) total += row.totalDamage;
            modalTheme.Text(new Rect(296, 159, 688, 32), HudText($"총 피해 {total:N1}", $"Total damage {total:N1}"), 19, FrontendTheme.Brass);
            if (rows.Count == 0)
                modalTheme.Text(new Rect(296, 246, 670, 45), HudText("기록된 피해가 없습니다.", "No damage recorded."), 20);
            damageScroll = GUI.BeginScrollView(new Rect(296, 207, 688, 336), damageScroll,
                new Rect(0, 0, 662, Mathf.Max(336, rows.Count * 56)));
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var y = i * 56f;
                var fraction = total > 0 ? (float)(row.totalDamage / total) : 0;
                PrototypeItemIcons.Draw(new Rect(0, y + 3, 38, 38), ContentDisplayNames.Icon(row.sourceId, 1));
                var definition = controller.PlayerArsenal?.DefinitionFor(new Joseon.Core.Content.ContentId(row.sourceId));
                var title = definition != null ? definition.ToUpgradeDefinition().Title :
                    row.sourceId.StartsWith("weapon.", StringComparison.Ordinal)
                        ? PrototypeLocalization.Get(row.sourceId + ".name", HudText("기타 무기", "Other weapon"))
                        : HudText("기타 피해", "Other damage");
                modalTheme.Text(new Rect(52, y, 354, 32), title, 20);
                modalTheme.Text(new Rect(410, y, 250, 32), $"{row.totalDamage:N1}   ·   {fraction:P0}", 18,
                    alignment: TextAnchor.MiddleRight);
                FrontendTheme.Fill(new Rect(52, y + 37, 608, 4), FrontendTheme.Line);
                FrontendTheme.Fill(new Rect(52, y + 37, 608 * fraction, 4), FrontendTheme.Brass);
            }
            GUI.EndScrollView();
            if (modalTheme.Button(new Rect(296, 563, 688, 46), HudText("결과 요약으로 · Esc / B", "Back to summary · Esc / B")))
                ShowingWeaponDamage = false;
        }

        private void DrawResultStat(float x, float y, string label, string value)
        {
            FrontendTheme.Fill(new Rect(x,y,222,1),FrontendTheme.Rule);
            FrontendTheme.Fill(new Rect(x,y+84,222,1),FrontendTheme.Rule);
            modalTheme.Text(new Rect(x+4,y+8,214,23),label,16,FrontendTheme.Brass,true,TextAnchor.MiddleCenter);
            modalTheme.Text(new Rect(x+4,y+33,214,42),value,29,null,true,TextAnchor.MiddleCenter);
        }

        private void DrawPreparingUpgrade()
        {
            var refitting = controller.PlayerProgression.IsNavalRefitting;
            var rect = new Rect(430, refitting ? 511f : 321f, 420, 67);
            FrontendTheme.ModalSurface(rect, FrontendTheme.Brass);
            modalTheme.Text(new Rect(rect.x + 18, rect.y + 12, rect.width - 36, 42),
                PrototypeLocalization.Get(refitting ? "naval.refitting" : "hud.preparing_choices",
                    refitting ? "거북선 개조 중…" : "강화 선택 준비 중…"), 20, alignment: TextAnchor.MiddleCenter);
        }

        private void OnDestroy()
        {
            if (watched != null) watched.ChoiceApplied -= AnnounceEvolution;
            NationalTreasureArtCatalog.ReleaseTextures();
            modalTheme?.Dispose();
        }
    }
}
