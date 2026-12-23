using UnityEngine;
using UnityEngine.InputSystem;
using Joseon.Gameplay.Persistence;

namespace Joseon.Gameplay.Prototype
{
    public sealed partial class PrototypeFrontendController
    {
        private string WeaponDisplay(string id) => id switch
        {
            "weapon.sword" => T("환도","Hwando"),
            "weapon.spear" => T("창","Spear"),
            "weapon.bow" => T("활","Bow"),
            "weapon.matchlock" => T("조총","Matchlock"),
            _ => PrototypeLocalization.Get(id + ".name",id)
        };

        private bool FirstSortie => profile.TotalRuns == 0 && profile.SelectedStageIndex == 0;
        private static readonly Color[] UnitColors =
        {
            new Color(.69f,.23f,.17f), new Color(.38f,.58f,.71f),
            new Color(.24f,.6f,.47f), new Color(.82f,.55f,.25f)
        };

        private void DrawWordmark()
        {
            var seal = new Rect(22,22,54,73);
            FrontendTheme.Grain(seal,new Color(.68f,.16f,.096f));
            FrontendTheme.Frame(new Rect(25,25,48,67),FrontendTheme.Gold);
            frontendTheme.Text(new Rect(26,23,46,68),"조\n선",25,Color.white,true,TextAnchor.MiddleCenter);
            frontendTheme.Text(new Rect(87,22,131,72),"Land of the\nMorning Calm",16,FrontendTheme.Paper,true,TextAnchor.MiddleLeft);
            FrontendTheme.Fill(new Rect(18,111,188,1),FrontendTheme.Brass);
            FrontendTheme.Sign(new Rect(104,103,17,17),10,FrontendTheme.Gold);
        }

        private bool honoursOpen;
        private ProfileSaveData honourSnapshot;
        private readonly int[] honourProgress = new int[CampaignHonours.Count];
        private int pendingCoins, completed;
        private static readonly string[] goalsKo = { "첫 승리", "한 전투에서 250명 처치", "한 전투에서 30레벨 도달", "누적 5승", "무기 10종 등록", "국보 50점 수집", "한산도 해상전 승리", "여섯 장의 최종 전장 정복", "정규 전장 30곳 정복", "국보 전종 수집" };
        private static readonly string[] goalsEn = { "First victory", "250 kills in one run", "Reach level 30 in one run", "Win five battles", "Register 10 weapons", "Collect 50 treasures", "Win at Hansan", "Clear all chapter finales", "Clear all campaign stages", "Collect every treasure" };
        private void RefreshHonours()
        {
            if (honourSnapshot == profile) return;
            pendingCoins = completed = 0;
            for (int i=0;i<CampaignHonours.Count;i++)
            {
                honourProgress[i] = Mathf.Min(CampaignHonours.Progress(profile,i),CampaignHonours.Goal(i));
                if (honourProgress[i] < CampaignHonours.Goal(i)) continue;
                completed++;
                if (!profile.HonourClaimed(i)) pendingCoins += CampaignHonours.Reward(i);
            }
            honourSnapshot = profile;
        }
        private void CollectHonours()
        {
            RefreshHonours();
            if (pendingCoins == 0) return;
            try
            {
                profile = saveService.ClaimHonours(out var coins);
                statusMessage = T("공적 보상으로 받은 엽전  +","Coins received  +") + coins;
                RefreshHonours();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("Honours could not be saved. " + ex.Message);
                statusMessage = T("저장 실패 · 다시 시도하세요","Save failed. Please retry.");
            }
        }
        private static readonly int[] ledgerOrder = {0,3,1,2,6, 7,8,4,5,9};
        private static readonly string[] honourArt = {
            "weapon.sword","passive.attack_power","passive.experience_gain","passive.defense","weapon.bow",
            "passive.currency_gain","", "weapon.shield.evolved","passive.magnetism","passive.luck"
        };
        private void DrawHonours(Rect a)
        {
            string[] ranks = {T("신병","Recruit"),T("별장","Officer"),T("부장","Captain"),T("장군","Commander"),T("대장군","General")};
            int rank = completed>=10 ? 4 : completed>=7 ? 3 : completed>=4 ? 2 : completed>=1 ? 1 : 0;
            int nextRank = completed < 1 ? 1 : completed < 4 ? 4 : completed < 7 ? 7 : 10;
            FrontendTheme.OnPaper = false;
            FrontendTheme.Lacquer(new Rect(a.x,a.y,976,82));
            FrontendTheme.Beam(new Rect(a.x,a.y+76,976,8));
            var seal = new Rect(a.x+16,a.y+12,58,58);
            FrontendTheme.Grain(seal,new Color(.586f,.167f,.10f));
            FrontendTheme.Frame(new Rect(seal.x+3,seal.y+3,52,52),FrontendTheme.Gold);
            FrontendPortraitCatalog.DrawCharacter(new Rect(seal.x+5,seal.y+5,48,48),profile.SelectedCharacterIndex,profile,true);
            frontendTheme.Text(new Rect(a.x+92,a.y+9,218,39),ranks[rank],26,Color.white,true,TextAnchor.MiddleLeft);
            frontendTheme.Text(new Rect(a.x+92,a.y+44,230,26),T($"공적 {completed} / 10",$"{completed} of 10 earned"),16,FrontendTheme.Gold);
            for(int i=0;i<10;i++)
            {
                var mark = new Rect(a.x+300+i*36,a.y+25,30,30);
                FrontendTheme.Sign(mark,10,i<completed ? FrontendTheme.Gold : new Color(.38f,.48f,.51f));
            }
            frontendTheme.Text(new Rect(a.x+663,a.y+14,288,54),rank==4 ? T("모든 공적 달성","All honours earned") :
                T($"{ranks[rank+1]}까지 {nextRank-completed}건", $"{nextRank-completed} to {ranks[rank+1]}"),19,FrontendTheme.Paper,true,TextAnchor.MiddleRight);
            FrontendTheme.OnPaper = true;
            for(int col=0;col<2;col++)
            {
                float x=a.x+col*500;
                frontendTheme.Text(new Rect(x+4,a.y+92,320,32),col==0?T("전투 기록","Battle record"):T("정복과 수집","Conquest and collection"),20,FrontendTheme.Brass,true,TextAnchor.MiddleLeft);
                frontendTheme.Text(new Rect(x+337,a.y+92,130,32),T("보상","Reward"),16,FrontendTheme.Muted,false,TextAnchor.MiddleRight);
                FrontendTheme.Fill(new Rect(x,a.y+125,476,2),FrontendTheme.Stamp);
            }
            for(int j=0;j<ledgerOrder.Length;j++)
            {
                int i=ledgerOrder[j];
                float x=a.x+j/5*500, y=a.y+128+j%5*62;
                int goal=CampaignHonours.Goal(i);
                bool ready=honourProgress[i]>=goal, claimed=profile.HonourClaimed(i);
                if(ready && !claimed) FrontendTheme.Fill(new Rect(x,y,476,61),new Color(.88f,.54f,.16f,.21f));
                var art=new Rect(x+6,y+8,46,46);
                if (i==6) FrontendPortraitCatalog.DrawPanokseon(art,profile);
                else if (i==5 || i==9)
                {
                    var image = NationalTreasureArtCatalog.LoadTexture(NationalTreasureCatalog.Get(i==5 ? 0 : 2).id);
                    if(image) GUI.DrawTexture(art,image,ScaleMode.ScaleToFit);
                    else FrontendTheme.Sign(art,4,FrontendTheme.Stamp);
                }
                else if(i==8) FrontendTheme.Sign(art,0,FrontendTheme.Stamp);
                else PrototypeItemIcons.Draw(art,honourArt[i]);
                frontendTheme.Text(new Rect(x+66,y+4,300,30),T(goalsKo[i],goalsEn[i]),17,null,true,TextAnchor.MiddleLeft);
                if(goal>1)
                {
                    FrontendTheme.Fill(new Rect(x+67,y+43,187,5),new Color(.25f,.18f,.12f,.16f));
                    FrontendTheme.Fill(new Rect(x+67,y+43,187*honourProgress[i]/(float)goal,5),ready?FrontendTheme.Stamp:new Color(.13f,.34f,.32f));
                }
                frontendTheme.Text(new Rect(x+(goal>1?259:66),y+31,goal>1?102:215,26),
                    goal>1 ? $"{honourProgress[i]} / {goal}" : ready?T("달성","Earned"):T("미달성","In progress"),15,FrontendTheme.Muted,false,goal>1?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft);
                if(claimed)
                {
                    FrontendTheme.Frame(new Rect(x+386,y+13,81,35),FrontendTheme.Stamp,2);
                    frontendTheme.Text(new Rect(x+386,y+13,81,35),T("수령","Claimed"),16,FrontendTheme.Brass,true,TextAnchor.MiddleCenter);
                }
                else
                {
                    FrontendTheme.Sprite(new Rect(x+381,y+19,24,24),ProductionArtCatalog.Pickup("Pickup_Currency"));
                    frontendTheme.Text(new Rect(x+402,y+9,65,43),"+"+CampaignHonours.Reward(i),17,FrontendTheme.Brass,true,TextAnchor.MiddleRight);
                }
                FrontendTheme.Fill(new Rect(x,y+61,476,1),FrontendTheme.Rule);
            }
            if (frontendTheme.Button(new Rect(a.x,a.y+455,240,52),T("돌아가기","Back"))) honoursOpen=false;
            if (pendingCoins>0)
            {
                if (frontendTheme.Button(new Rect(a.x+488,a.y+455,488,52),T($"엽전 {pendingCoins}개 받기",$"Claim {pendingCoins} coins"),primary:true)) CollectHonours();
            }
            else frontendTheme.Text(new Rect(a.x+260,a.y+455,710,52),completed==10?T("모든 보상을 받았습니다.","All rewards claimed."):T("지금 받을 보상이 없습니다.","No rewards pending."),16,FrontendTheme.Muted,false,TextAnchor.MiddleRight);
        }
        private void DrawCamp(Rect area)
        {
            RefreshHonours();
            if (honoursOpen) { DrawHonours(area); return; }
            var stage = FirstSortie ? 1 : profile.SelectedStageIndex;
            var character = profile.SelectedCharacterIndex;
            // Keep the landscape continuous across character and mission.
            var view = new Rect(area.x,area.y,area.width,352);
            var tick = profile.ReducedEffects ? 0 : Time.unscaledTime;
            GUI.BeginGroup(view);
            var backdrop = frontendBackdrop;
            FrontendTheme.OnPaper = false;
            if (backdrop != null) GUI.DrawTexture(new Rect(-16+Mathf.Sin(tick*.17f)*10,-12,view.width+32,view.height+24),backdrop,ScaleMode.ScaleAndCrop);
            FrontendTheme.LandscapeShade(new Rect(0,0,view.width,view.height));
            var portrait = new Rect(44,16+Mathf.Sin(tick*1.65f)*2,336,253);
            if (FirstSortie) FrontendPortraitCatalog.DrawHero(portrait,profile);
            else DrawDeploymentPortrait(portrait);
            frontendTheme.Text(new Rect(14,277,396,36),FirstSortie ? T("이성계","Yi Seong-gye") : DeploymentName,26,Color.white,true,TextAnchor.MiddleCenter);
            var equipment = stage == 1 ? T("쌍룡검 · 활 · 승마","Ssangryonggeom · Bow · Mounted") :
                NavalSelection ? T("판옥선 · 해상 전용 무장","Panokseon · Naval arms") :
                T("시작 무기   ","Starting weapon   ") + WeaponDisplay(TemporaryCharacterCatalog.Get(character).StartingWeaponId);
            frontendTheme.Text(new Rect(14,313,396,27),equipment,16,FrontendTheme.Gold,true,TextAnchor.MiddleCenter);
            FrontendTheme.Beam(new Rect(0,0,view.width,9));
            var chapter = TemporaryStageCatalog.Chapter(stage);
            var heading = chapter > 0 ? T("제"+chapter+"장","CHAPTER "+chapter) :
                stage == 1 ? T("서장","PROLOGUE") : T("자유 전투","FREE BATTLE");
            FrontendTheme.Grain(new Rect(450,56,144,36),FrontendTheme.Stamp);
            frontendTheme.Text(new Rect(450,56,144,36),heading,18,Color.white,true,TextAnchor.MiddleCenter);
            frontendTheme.Text(new Rect(448,106,502,78),GetStageTitle(stage),33,Color.white,true,TextAnchor.MiddleLeft);
            FrontendTheme.Fill(new Rect(450,193,466,1),FrontendTheme.Brass);
            var mark = new Rect(451,224,105,86);
            DrawStageImage(mark,stage);
            FrontendTheme.Frame(mark,FrontendTheme.Brass);
            frontendTheme.Text(new Rect(580,220,342,29),T("승리 조건","Objective"),16,FrontendTheme.Gold,true);
            frontendTheme.Text(new Rect(580,252,342,65),StageObjective(stage),19,Color.white);
            if (pendingCoins>0 && frontendTheme.Button(new Rect(view.width-221,18,201,44),T("공적 보상 +","Claim +")+pendingCoins,primary:true,size:16)) honoursOpen=true;
            GUI.EndGroup();
            FrontendTheme.OnPaper = true;
            FrontendTheme.Frame(view,FrontendTheme.Line);
            if (frontendTheme.Button(new Rect(area.x,area.y+365,370,42),T("장수 확인","Review warrior"))) SelectPage(FrontendPage.Character);
            if (frontendTheme.Button(new Rect(area.x+382,area.y+365,594,42),T("전장 변경","Change stage"))) SelectPage(FrontendPage.Stage);
            if (FirstSortie)
            {
                if (frontendTheme.Button(new Rect(area.x,area.y+422,370,64),T("자유 전투 · F / X","Free battle · F / X"))) StartRun();
            }
            else
            {
                frontendTheme.Text(new Rect(area.x,area.y+425,368,27),T($"출전 {profile.TotalRuns}회    ·    한 전투 최다 처치 {profile.BestKills}",
                    $"Runs {profile.TotalRuns}    ·    Best KOs {profile.BestKills}"),16);
                frontendTheme.Text(new Rect(area.x,area.y+460,368,28),T("수집 도감   ","Collection   ") + profile.TotalCollectibleCount + "/" +
                    (NationalTreasureCatalog.Count+WeaponCollectionCatalog.Count),17,FrontendTheme.Brass,true);
            }
            if (frontendTheme.Button(new Rect(area.x+382,area.y+422,594,64),FirstSortie ? T("위화도 회군 · 튜토리얼 시작","Begin the Wihwado tutorial") :
                T("출전하기","Enter battle"),primary:true,size:23)) BeginDeployment();
            frontendTheme.Text(new Rect(area.x+382,area.y+488,594,22),T("Enter / Space · 게임패드 A","Enter / Space · Gamepad A"),15,FrontendTheme.Muted,alignment:TextAnchor.MiddleCenter);
        }

        private void BeginDeployment()
        {
            if (!FirstSortie || TrySelectStage(1)) StartRun();
        }

        private bool NavigateRoster(int horizontal,int vertical)
        {
            if(page!=FrontendPage.Stage && page!=FrontendPage.Character)return false;
            if(page==FrontendPage.Stage)
            {
                if(horizontal!=0)ChangeStagePage(horizontal);
                if(vertical!=0)stagePreviewIndex=Mathf.Clamp(stagePreviewIndex+vertical,0,TemporaryStageCatalog.Count-1);
                stageListPage=stagePreviewIndex/8;
            }
            else characterPreviewIndex=Mathf.Clamp(characterPreviewIndex+horizontal+2*vertical,0,TemporaryCharacterCatalog.Count-1);
            return true;
        }
    }
}
