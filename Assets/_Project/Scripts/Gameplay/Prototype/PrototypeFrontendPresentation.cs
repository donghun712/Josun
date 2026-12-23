using System.Collections.Generic;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Stage;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public sealed partial class PrototypeFrontendController
    {
        private FrontendTheme frontendTheme;
        private Texture2D frontendBackdrop;
        private readonly Dictionary<int, Texture2D> stagePreviews = new Dictionary<int, Texture2D>();
        private int characterPreviewIndex = -1, stagePreviewIndex = -1;
        private CombatPrototypeHud.Briefing upcomingBriefing;
        private int preparedStage = -1, nextBriefingLine, preparedWidth, preparedHeight, lastWarmFrame;
        private string preparedLocale;
        private bool collectionSearchFocused, clearFrontendFocus;
        private string T(string ko, string en) => SkinText(ko, en);
        private static readonly Rect ContentArea = new Rect(260, 126, 976, 510);
        private string PageName(FrontendPage value) => value switch
        {
            FrontendPage.Deploy => T("출전", "Deploy"), FrontendPage.Stage => T("전장 선택", "Stages"),
            FrontendPage.Character => T("장수 선택", "Characters"), FrontendPage.Upgrade => T("계정 강화", "Upgrades"),
            FrontendPage.Collection => T("수집 도감", "Collection"), FrontendPage.Settings => T("환경 설정", "Settings"),
            FrontendPage.Skins => T("외형", "Appearance"), _ => T("훈련장", "Training")
        };
        private string PageDescription => page switch
        {
            FrontendPage.Deploy => FirstSortie ? T("첫 출전은 위화도에서 이성계와 함께 시작합니다.", "Join Yi Seong-gye at Wihwado for your first battle.") : T($"최고 레벨 {profile.BestLevel}    ·    누적 승리 {profile.TotalClears}회", $"Best level {profile.BestLevel}    ·    Wins {profile.TotalClears}"),
            FrontendPage.Stage => T("전장을 돌파하면 다음 전장이 열립니다.", "Clear a battlefield to open the next."),
            FrontendPage.Character => T("장수마다 시작 무기와 성장 특성이 다릅니다.", "Each warrior has a starting weapon and a growth trait."),
            FrontendPage.Upgrade => T("전투에서 모은 엽전으로 영구 능력치를 강화합니다.", "Spend earned coins on permanent upgrades."),
            FrontendPage.Collection => T("수집한 무기와 국보의 효과는 전투마다 적용됩니다.", "Collected weapons and treasures grant bonuses in every battle."),
            FrontendPage.Skins => T("선택한 외형은 다음 전투에 적용됩니다.", "Your chosen appearance applies in the next battle."),
            FrontendPage.Settings => T("변경한 설정은 자동으로 저장됩니다.", "Changes are saved automatically."),
            _ => T("시작과 함께 Lv30까지 성장해 무기를 시험합니다.", "Start with enough experience for level 30 to test your build.")
        };

        private void OnGUI()
        {
            frontendTheme ??= new FrontendTheme(GUI.skin);
            frontendBackdrop ??= Resources.Load<Texture2D>("Frontend/InkLandscape_v1");
            var matrix = GUI.matrix; var skin = GUI.skin; var color = GUI.color; var background = GUI.backgroundColor;
            var enabled = GUI.enabled;
            try
            {
                GUI.color = Color.white;
                if(titleOpen){DrawTitle();return;}
                if (frontendBackdrop != null) GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), frontendBackdrop, ScaleMode.ScaleAndCrop);
                else FrontendTheme.Fill(new Rect(0, 0, Screen.width, Screen.height), FrontendTheme.Ink);
                FrontendTheme.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.025f, .055f, .06f, .68f));
                GUI.matrix = FrontendTheme.CanvasMatrix(Screen.width, Screen.height); GUI.skin = frontendTheme.Skin;
                WarmSelectedBriefing();
                if (clearFrontendFocus) { GUI.FocusControl(null); clearFrontendFocus = false; }
                if (Event.current.type == EventType.Repaint) FrontendTheme.ResetReviewMetrics();
                GUI.enabled = enabled && !PrototypeExitDialog.BlocksInput;
                FrontendTheme.Grain(new Rect(231,0,1049,720),new Color(1,.955f,.837f,.98f));
                if (frontendBackdrop != null)
                {
                    GUI.color=new Color(.34f,.27f,.14f,.14f);
                    GUI.DrawTexture(new Rect(231,0,1049,112),frontendBackdrop,ScaleMode.ScaleAndCrop);
                    GUI.color=Color.white;
                }
                FrontendTheme.Fill(new Rect(232,111,1048,2),FrontendTheme.Rule);
                FrontendTheme.Fill(new Rect(232,114,1048,1),FrontendTheme.Rule);
                DrawFrontendNavigation();
                FrontendTheme.OnPaper = true;
                frontendTheme.Text(new Rect(260, 17, 710, 48), honoursOpen ? T("공적록","Honours") : page == FrontendPage.Deploy ? T("출전 준비", "Ready for battle") : PageName(page), 32, null, true);
                frontendTheme.Text(new Rect(262, 72, 760, 27), honoursOpen ? T("공적마다 엽전을 한 번씩 받을 수 있습니다.","Each honour grants a one-time coin reward.") : PageDescription, 17, FrontendTheme.Muted);
                FrontendTheme.Sprite(new Rect(1044,39,36,36),ProductionArtCatalog.Pickup("Pickup_Currency"));
                frontendTheme.Text(new Rect(1081,35,154,44),T("엽전 ","Coins ") + profile.TemporaryCurrency.ToString("N0"),20,FrontendTheme.Brass,true,TextAnchor.MiddleRight);
                FrontendTheme.Fill(new Rect(1040,81,196,1),FrontendTheme.Rule);
                switch (page)
                {
                    case FrontendPage.Stage: DrawStagePage(ContentArea); break;
                    case FrontendPage.Character: DrawCharacterPage(ContentArea); break;
                    case FrontendPage.Upgrade: DrawUpgradePage(ContentArea); break;
                    case FrontendPage.Collection: DrawCollectionPage(ContentArea); break;
                    case FrontendPage.Settings: DrawSettingsPage(ContentArea); break;
                    case FrontendPage.Skins: DrawSkinsPage(ContentArea); break;
                    case FrontendPage.Training: DrawTrainingPage(ContentArea); break;
                    default: DrawDeployPage(ContentArea); break;
                }
                FrontendTheme.Fill(new Rect(260, 653, 976, 1), FrontendTheme.Line);
                var shortcut = page == FrontendPage.Deploy
                    ? T("Q / E 메뉴 이동   ·   Esc 종료 메뉴", "Q / E switch page   ·   Esc quit menu")
                    : T("Q / E 메뉴 이동   ·   Esc / B 출전 화면", "Q / E switch page   ·   Esc / B deployment");
                frontendTheme.Text(new Rect(260, 666, 976, 26), string.IsNullOrEmpty(statusMessage)
                    ? (honoursOpen ? T("Enter / A 보상 수령   ·   Esc / B 돌아가기","Enter / A claim   ·   Esc / B return") : padActive ? PadHelp() : shortcut) : statusMessage, 15, FrontendTheme.Muted);
            }
            finally
            {
                FrontendTheme.OnPaper = false;
                GUI.matrix = matrix; GUI.skin = skin; GUI.color = color; GUI.backgroundColor = background; GUI.enabled = enabled;
                PrototypeSceneTransition.DrawOverlay();
            }
        }

        private void WarmSelectedBriefing()
        {
            if (Event.current.type != EventType.Repaint || lastWarmFrame == Time.frameCount) return;
            lastWarmFrame = Time.frameCount;
            var stage = profile.SelectedStageIndex;
            var locale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code;
            if (stage != preparedStage || locale != preparedLocale || preparedWidth != Screen.width || preparedHeight != Screen.height)
            {
                preparedStage = stage;
                preparedLocale = locale;
                preparedWidth = Screen.width;
                preparedHeight = Screen.height;
                nextBriefingLine = 0;
                var number = TemporaryStageCatalog.StageNumber(stage);
                upcomingBriefing = stage == 1 || number == 1 || number == 5
                    ? CombatPrototypeHud.CreateBriefing(stage, stage == 1, NavalSelection, "tutorial.wihwado.narration", null)
                    : null;
            }
            if (upcomingBriefing == null || nextBriefingLine >= upcomingBriefing.Lines.Length) return;
            // Populate the real IMGUI text cache at the destination scale. No hidden buttons receive input.
            var tint = GUI.color;
            try
            {
                GUI.color = Color.clear;
                upcomingBriefing.DrawLine(frontendTheme, nextBriefingLine++);
            }
            finally { GUI.color = tint; }
        }

        private void DrawFrontendNavigation()
        {
            FrontendTheme.Grain(new Rect(0,0,232,720),FrontendTheme.Indigo);
            FrontendTheme.Fill(new Rect(225,0,7,720),new Color(.21f,.117f,.078f));
            FrontendTheme.Fill(new Rect(221,0,1,720),FrontendTheme.Brass);
            FrontendTheme.Beam(new Rect(0,0,223,10));
            FrontendTheme.Beam(new Rect(0,710,223,10));
            DrawWordmark();
            for(int i=0;i<10;i++)
            {
                bool current = i==9 ? honoursOpen : !honoursOpen && (int)page==i;
                int pos = i==9 ? 5 : i>=5 ? i+1 : i;
                var r=new Rect(12,129 + pos*51 + (pos>=6 ? 16:0) + (pos==9 ? 28:0),202,46);
                bool hover = r.Contains(Event.current.mousePosition) && GUI.enabled;
                if (current)
                {
                    FrontendTheme.Grain(r,new Color(.60f,.158f,.102f));
                    FrontendTheme.Fill(new Rect(r.x,r.y,4,r.height),FrontendTheme.Gold);
                    FrontendTheme.Fill(new Rect(r.x,r.y+1,r.width,1),FrontendTheme.Brass);
                    FrontendTheme.Fill(new Rect(r.x,r.yMax-2,r.width,1),FrontendTheme.Brass);
                }
                else if (hover) FrontendTheme.Fill(r,new Color(.97f,.81f,.52f,.12f));
                string name = i==9 ? T("공적록","Honours") : i==8 ? PrototypeExitDialog.QuitLabel : PageName((FrontendPage)i);
                FrontendTheme.Sign(new Rect(29,r.y+10,26,26),i==9?10:i,current?FrontendTheme.Gold:FrontendTheme.Brass);
                frontendTheme.Text(new Rect(69,r.y+3,140,40),name,19,current || hover ? Color.white : FrontendTheme.Paper,current,TextAnchor.MiddleLeft);
                if (!GUI.Button(r,GUIContent.none,GUIStyle.none)) continue;
                if(i==8) GetComponent<PrototypeExitDialog>().Open();
                else if(i==9) { SelectPage(FrontendPage.Deploy); honoursOpen=true; }
                else { honoursOpen=false; SelectPage((FrontendPage)i); }
            }
            FrontendTheme.Fill(new Rect(24,440,173,1),FrontendTheme.Line);
            FrontendTheme.Fill(new Rect(24,612,173,1),FrontendTheme.Line);
        }
        private void SelectPage(FrontendPage next)
        {
            honoursOpen = false;
            if (page == next) { statusMessage=string.Empty; return; }
            padIndex = 0;
            page = next; statusMessage = string.Empty; collectionSearchFocused = false; clearFrontendFocus = true;
            if (next == FrontendPage.Stage) { stagePreviewIndex = profile.SelectedStageIndex; stageListPage = stagePreviewIndex / 8; }
            if (next == FrontendPage.Character) characterPreviewIndex = profile.SelectedCharacterIndex;
        }
        private Texture2D StagePreview(int index)
        {
            if (!stagePreviews.TryGetValue(index, out var texture))
            { texture = Resources.Load<Texture2D>("Frontend/Stages/Stage_" + index.ToString("00")); stagePreviews[index] = texture; }
            return texture ?? frontendBackdrop;
        }
        private void DrawStageImage(Rect area, int index, float dim = 0)
        {
            var texture = StagePreview(index);
            if (texture != null) GUI.DrawTexture(area, texture, ScaleMode.ScaleAndCrop);
            if (dim > 0) FrontendTheme.Fill(area, new Color(.02f, .04f, .045f, dim));
            FrontendTheme.Frame(area, FrontendTheme.Line);
        }
        private static string CharacterName(int index) => PrototypeLocalization.Get("frontend.character_names", "검병|창병|궁수|조총병").Split('|')[index];
        private bool NavalSelection => profile.SelectedStageIndex == 21;
        private bool FixedHeroSelection => profile.SelectedStageIndex == 1 || NavalSelection;
        private string DeploymentName => profile.SelectedStageIndex == 1 ? T("이성계", "Yi Seong-gye") : NavalSelection ? T("이순신", "Yi Sun-sin") : CharacterName(profile.SelectedCharacterIndex);
        private void DrawDeploymentPortrait(Rect area)
        {
            if (NavalSelection) FrontendPortraitCatalog.DrawPanokseon(area, profile);
            else if (profile.SelectedStageIndex == 1) FrontendPortraitCatalog.DrawHero(area, profile);
            else FrontendPortraitCatalog.DrawCharacter(area, profile.SelectedCharacterIndex, profile);
        }
        private string StageObjective(int index) => index == 1 ? T("2분 생존 후 고려군 100명 처치", "Survive 2 min, then defeat 100 Goryeo troops")
            : T("10분 생존 후 지휘관 처치", "Survive 10 min, then defeat the commander");

        private void DrawDeployPage(Rect area) => DrawCamp(area);

        private void DrawStagePage(Rect area)
        {
            var previewIndex = stagePreviewIndex < 0 ? profile.SelectedStageIndex : stagePreviewIndex;
            DrawAtlas(area,previewIndex);
            var detail = new Rect(area.x + 588, area.y, 388, 510); FrontendTheme.Box(detail);
            DrawStageImage(new Rect(detail.x + 14, detail.y + 14, 360, 143), previewIndex);
            frontendTheme.Text(new Rect(detail.x + 22, detail.y + 163, 344, 62), GetStageTitle(previewIndex), 25, null, true);
            var story = CampaignChronicle.For(previewIndex);
            if (story == null)
                frontendTheme.Text(new Rect(detail.x + 22, detail.y + 234, 344, 146), GetStageDescription(previewIndex), 18, FrontendTheme.Muted);
            else
            {
                frontendTheme.Text(new Rect(detail.x + 22, detail.y + 228, 344, 78), T(story.arrival, story.arrivalEn), 16);
                frontendTheme.Text(new Rect(detail.x + 22, detail.y + 308, 344, 85), GetStageDescription(previewIndex), 15, FrontendTheme.Muted);
            }
            var unlocked = profile.IsStageUnlocked(previewIndex);
            frontendTheme.Text(new Rect(detail.x + 22, detail.y + 395, 344, 48), !unlocked ? T(GetStageTitle(previewIndex - 1) + " 클리어 시 개방", "Unlock by clearing " + GetStageTitle(previewIndex - 1))
                : profile.HasStageCleared(previewIndex) ? T("클리어 완료", "Cleared") : T("도전 가능한 전장", "Available battlefield"), 16, FrontendTheme.Brass);
            if (frontendTheme.Button(new Rect(detail.x + 22, detail.y + 452, 344, 40), profile.SelectedStageIndex == previewIndex ? T("이 전장으로 출전", "Deploy here") : T("이 전장 선택", "Select this battlefield"), primary: true, enabled: unlocked))
            { if (profile.SelectedStageIndex == previewIndex) StartRun(); else TrySelectStage(previewIndex); }
        }

        private void DrawCharacterPage(Rect area)
        {
            if (FixedHeroSelection) { DrawHeroPage(area); return; }
            var selected = characterPreviewIndex < 0 ? profile.SelectedCharacterIndex : characterPreviewIndex;
            for (var i = 0; i < 4; i++)
            {
                var rect = new Rect(area.x + i % 2 * 274, area.y + i / 2 * 249, 258, 233);
                FrontendTheme.Box(rect, i == selected);
                var backdrop = new Rect(rect.x+6,rect.y+6,rect.width-12,160);
                var portraitTint=GUI.color;
                GUI.color=new Color(.77f,.65f,.46f,.26f);
                if(frontendBackdrop) GUI.DrawTexture(backdrop,frontendBackdrop,ScaleMode.ScaleAndCrop);
                GUI.color=portraitTint;
                FrontendTheme.Fill(new Rect(rect.x+6,rect.y + 166,rect.width-12,3), UnitColors[i]);
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) characterPreviewIndex = i;
                var color = GUI.color; if (!profile.IsCharacterUnlocked(i)) GUI.color = new Color(.6f, .65f, .65f, .8f);
                float breath=i==selected && !profile.ReducedEffects ? 2.4f*Mathf.Sin(Time.unscaledTime*2.6f) : 0;
                FrontendPortraitCatalog.DrawCharacter(new Rect(rect.x + 34, rect.y + 14-breath, 190, 152+breath), i, profile, true); GUI.color = color;
                FrontendTheme.Fill(new Rect(rect.x+12,rect.y+12,28,28),FrontendTheme.Indigo);
                frontendTheme.Text(new Rect(rect.x+12,rect.y+12,28,28),(i+1).ToString(),16,Color.white,true,TextAnchor.MiddleCenter);
                frontendTheme.Text(new Rect(rect.x + 16, rect.y + 171, 226, 26), CharacterName(i), 21, null, true, TextAnchor.MiddleCenter);
                frontendTheme.Text(new Rect(rect.x + 10, rect.y + 204, 238, 22), profile.SelectedCharacterIndex == i ? T("선택 중", "Selected") : profile.IsCharacterUnlocked(i) ? T("해금 완료", "Unlocked") : T("미해금", "Locked"), 15, i == profile.SelectedCharacterIndex ? FrontendTheme.Brass : FrontendTheme.Muted, alignment: TextAnchor.MiddleCenter);
            }
            var panel = new Rect(area.x + 564, area.y, 412, 510); FrontendTheme.Box(panel);
            frontendTheme.Text(new Rect(panel.x + 26, panel.y + 20, 360, 38), CharacterName(selected), 28, null, true);
            var tactic = selected switch
            {
                0 => T("근접 · 전방을 넓게 베기","Melee · Sweeping slash"),
                1 => T("중거리 · 일렬로 찌르기","Reach · Linear thrust"),
                2 => T("원거리 · 부채꼴 사격","Ranged · Fan volley"),
                _ => T("원거리 · 직선 관통","Ranged · Piercing shot")
            };
            frontendTheme.Text(new Rect(panel.x+26,panel.y+59,360,27),tactic,16,FrontendTheme.Brass);
            var character = TemporaryCharacterCatalog.Get(selected);
            PrototypeItemIcons.Draw(new Rect(panel.x + 28, panel.y + 90, 86, 86), character.StartingWeaponId);
            frontendTheme.Text(new Rect(panel.x + 132, panel.y + 94, 252, 25), T("시작 무기", "Starting weapon"), 16, FrontendTheme.Muted);
            frontendTheme.Text(new Rect(panel.x + 132, panel.y + 131, 252, 36), WeaponDisplay(character.StartingWeaponId), 24, null, true);
            FrontendTheme.Fill(new Rect(panel.x + 26, panel.y + 204, 360, 1), FrontendTheme.Line);
            frontendTheme.Text(new Rect(panel.x + 26, panel.y + 228, 360, 28), T("성장 특성", "Growth trait"), 19, FrontendTheme.Brass, true);
            var trait = selected == 0 ? T("매 5레벨 공격력 증가", "Attack power increases every 5 levels") : selected == 1 ? T("매 5레벨 공격 범위 증가", "Attack area increases every 5 levels") : T("매 5레벨 공격 간격 감소", "Attack interval decreases every 5 levels");
            frontendTheme.Text(new Rect(panel.x + 26, panel.y + 272, 360, 54), trait, 19);
            PrototypeItemIcons.Draw(new Rect(panel.x + 26, panel.y + 328, 34, 34), character.StartingPassiveId);
            var passiveKind = selected == 0 ? CollectibleBonusKind.Attack : selected == 1 ? CollectibleBonusKind.Area : selected == 2 ? CollectibleBonusKind.AttackSpeed : CollectibleBonusKind.Magnetism;
            frontendTheme.Text(new Rect(panel.x + 74, panel.y + 334, 312, 27), T("시작  ", "Starts with  ") + GetBonusName(passiveKind) + " Lv1", 17, FrontendTheme.Brass);
            frontendTheme.Text(new Rect(panel.x + 26, panel.y + 389, 360, 40), selected == 3 && !profile.IsCharacterUnlocked(3)
                ? T("3-5 클리어 후 자동 해금", "Automatically unlocked after clearing 3-5") : profile.IsCharacterUnlocked(selected) ? T("출전 준비가 완료되었습니다.", "Ready to deploy.") : T("해금 비용  ", "Unlock cost  ") + character.UnlockCost + T(" 엽전", " coins"), 17, FrontendTheme.Muted);
            var unlocked = profile.IsCharacterUnlocked(selected);
            if (selected == profile.SelectedCharacterIndex)
            {
                frontendTheme.Text(new Rect(panel.x + 26,panel.y + 448,360,42),T("현재 출전 장수","Current warrior"),20,FrontendTheme.Stamp,true,TextAnchor.MiddleCenter);
                return;
            }
            if (frontendTheme.Button(new Rect(panel.x + 26, panel.y + 448, 360, 42), unlocked ? T("이 장수 선택", "Select this warrior") : T("해금하고 선택", "Unlock and select"), primary: true,
                enabled: unlocked || selected != 3 && profile.TemporaryCurrency >= character.UnlockCost)) TrySelectCharacter(selected);
        }
        private void DrawHeroPage(Rect area)
        {
            FrontendTheme.Box(area);
            DrawDeploymentPortrait(new Rect(area.x + 32, area.y + 44, 392, 380));
            var x = area.x + 472;
            frontendTheme.Text(new Rect(x, area.y + 42, 468, 47), DeploymentName, 34, null, true);
            frontendTheme.Text(new Rect(x, area.y + 111, 468, 30), T("이 전장 전용 장수", "STAGE-SPECIFIC HERO"), 18, FrontendTheme.Brass);
            frontendTheme.Text(new Rect(x, area.y + 174, 452, 100), NavalSelection ? T("판옥선으로 출전합니다.\n선체를 거북선으로 진화시킬 수 있습니다.", "Enter aboard a Panokseon.\nEvolve the hull into a Geobukseon.") :
                T("승마 · 쌍룡검 · 활 Lv3\n공격력 Lv5 · 공격속도 Lv5", "Mounted · Ssangryonggeom · bow Lv3\nAttack power Lv5 · attack speed Lv5"), 22);
            frontendTheme.Text(new Rect(x, area.y + 306, 452, 70), T("일반 전장의 장수 선택은 유지됩니다.", "Your regular battlefield character selection is preserved."), 18, FrontendTheme.Muted);
            if (frontendTheme.Button(new Rect(x, area.y + 432, 452, 48), T("출전 준비로", "Return to deployment"), primary: true)) SelectPage(FrontendPage.Deploy);
        }
        private int binding=-1, moveSlot;
        private void AdjustSetting(int row,int delta,bool confirm)
        {
            switch(row)
            {
                case 0:ChangeResolution(delta);break;
                case 1:SetFullScreen(!profile.FullScreen);break;
                case 2:ChangeLanguage();break;
                case 4:CycleMinimap(delta);break;
                case 6:if(confirm)binding=moveSlot;else moveSlot=(moveSlot+delta+4)%4;break;
                case 7:ChangeVolume(delta);break;
                case 10:SetReducedEffects(!profile.ReducedEffects);break;
                case 11:SetCombatVisibility(!profile.FaintAlliedFields,profile.SparseDamageNumbers);break;
                case 12:SetCombatVisibility(profile.FaintAlliedFields,!profile.SparseDamageNumbers);break;
                case 13:if(confirm){LocalOptions.Bind(0,UnityEngine.InputSystem.Key.A);LocalOptions.Bind(1,UnityEngine.InputSystem.Key.D);
                    LocalOptions.Bind(2,UnityEngine.InputSystem.Key.S);LocalOptions.Bind(3,UnityEngine.InputSystem.Key.W);}break;
                default:LocalOptions.Shift(row,delta);break;
            }
        }
        private void DrawSettingsPage(Rect area)
        {
            var res=TemporaryDisplaySettings.GetResolution(profile.ResolutionIndex);
            for(int i=0;i<14;i++)
            {
                float x=area.x+(i/7)*498, y=area.y+62+(i%7)*59;
                if(i%7==0){
                    FrontendTheme.Box(new Rect(x,area.y,478,510));
                    frontendTheme.Text(new Rect(x+20,area.y+14,432,37),i==0?T("화면과 조작","Display & controls"):T("소리와 효과","Audio & effects"),22,FrontendTheme.Brass,true);
                }
                var label=i switch{
                    0=>T("해상도","Resolution"),1=>T("화면 모드","Display mode"),2=>T("언어","Language"),3=>T("전투 표시 크기","HUD scale"),
                    4=>T("미니맵","Minimap"),5=>T("타이틀 건너뛰기","Skip title"),6=>T("이동 키 지정","Move keys"),
                    7=>T("전체 음량","Master"),8=>T("배경음악","Music"),9=>T("효과음","Effects"),10=>T("시각 효과","Visuals"),
                    11=>T("아군 장판","Allied fields"),12=>T("피해 숫자","Damage numbers"),_=>T("이동 키 초기화","Reset movement")};
                var value=i switch{
                    0=>res.x+" × "+res.y,1=>profile.FullScreen?T("전체 화면","Fullscreen"):T("창 모드","Windowed"),
                    2=>TemporaryLanguageSettings.GetDisplayName(profile.LanguageIndex),3=>LocalOptions.Scale+"%",
                    4=>profile.MinimapSize==1?T("작게","Small"):profile.MinimapSize==2?T("크게","Large"):T("자동","Auto"),
                    5=>PlayerPrefs.HasKey("Joseon.SkipTitle")?T("켜짐","On"):T("꺼짐","Off"),
                    6=>binding>=0?T("영문 키 입력","Press a letter"):"←→↓↑"[moveSlot]+"   "+LocalOptions.Move[moveSlot],
                    7=>profile.MasterVolumeStep*10+"%",8=>LocalOptions.Music*10+"%",9=>LocalOptions.Effects*10+"%",
                    10=>profile.ReducedEffects?T("감소","Reduced"):T("기본","Full"),11=>profile.FaintAlliedFields?T("연하게","Faint"):T("기본","Normal"),
                    12=>profile.SparseDamageNumbers?T("적게","Fewer"):T("전체","All"),_=>"W A S D"};
                var focus=padActive && padIndex==i;
                if(focus)FrontendTheme.Fill(new Rect(x+10,y-4,458,51),new Color(.75f,.42f,.09f,.18f));
                frontendTheme.Text(new Rect(x+22,y,181,42),label,17,focus?FrontendTheme.Brass:FrontendTheme.Soot,focus,TextAnchor.MiddleLeft);
                FrontendTheme.Fill(new Rect(x+20,y+50,438,1),FrontendTheme.Line);
                var arrows=i is 0 or 3 or 4 or 6 or 7 or 8 or 9;
                if(arrows){
                    if(frontendTheme.Button(new Rect(x+207,y,39,42),"<"))AdjustSetting(i,-1,false);
                    if(frontendTheme.Button(new Rect(x+419,y,39,42),">"))AdjustSetting(i,1,false);
                }
                if(arrows && i!=6)frontendTheme.Text(new Rect(x+249,y,166,42),value,18,null,true,TextAnchor.MiddleCenter);
                else if(frontendTheme.Button(new Rect(x+(arrows?251:207),y,arrows?163:251,42),value,size:17))AdjustSetting(i,1,true);
            }
            frontendTheme.Text(new Rect(area.x+18,area.y+473,450,28),T("방향키 항상 사용 가능 · P 제외 · Esc 취소","Arrows always work · P reserved · Esc cancels"),14,FrontendTheme.Muted);
        }
        private void DrawTrainingPage(Rect area)
        {
            FrontendTheme.Box(area);
            frontendTheme.Text(new Rect(area.x + 30, area.y + 24, 916, 40), T("Lv30 무기 시험", "LEVEL 30 WEAPON TRIAL"), 27, null, true);
            frontendTheme.Text(new Rect(area.x + 30, area.y + 80, 916, 50), T("훈련 결과는 계정 진행도와 수집에 반영되지 않습니다.", "Training does not change campaign progress or collections."), 18, FrontendTheme.Muted);
            for (var i = 0; i < 4; i++)
            {
                var card = new Rect(area.x + 30 + i * 232, area.y + 150, 220, 218);
                FrontendTheme.Box(card, i == balanceCharacterIndex);
                if (GUI.Button(card, GUIContent.none, GUIStyle.none)) balanceCharacterIndex = i;
                FrontendPortraitCatalog.DrawCharacter(new Rect(card.x + 28, card.y + 16, 164, 150), i, profile, true);
                frontendTheme.Text(new Rect(card.x + 12, card.y + 180, 196, 26), CharacterName(i), 21, null, true, TextAnchor.MiddleCenter);
            }
            if (frontendTheme.Button(new Rect(area.x + 30, area.y + 414, 444, 60), T("육상 훈련 시작", "Start land trial"), primary: true)) StartBalanceTest(balanceCharacterIndex);
            if (frontendTheme.Button(new Rect(area.x + 498, area.y + 414, 448, 60), T("해상 훈련 시작", "Start naval trial"))) StartBalanceTest(0, true);
        }
    }
}
