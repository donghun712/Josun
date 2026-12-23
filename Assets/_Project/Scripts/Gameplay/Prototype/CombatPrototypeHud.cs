using Joseon.Gameplay.Progression;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    [RequireComponent(typeof(CombatPrototypeController))]
    public sealed partial class CombatPrototypeHud : MonoBehaviour
    {
        private CombatPrototypeController controller;
        private PrototypeFeedbackController feedback;
        private PrototypeTutorialGuide tutorialGuide;
        private GUIStyle titleStyle;
        private GUIStyle bodyStyle;
        private GUIStyle minimapStyle;
        private float radarVisibility = 1f, radarRestore;
        private int radarFrame = -1;
        private int briefingRepaints;
        private GUIStyle coldStyle, coldHintStyle;
        private UpgradeChoice[] presentedChoices;
        private UpgradeCardPresentation[] presentedCards;
        private bool presentedEnglish;
        private sealed class SlotPresentation
        {
            public LoadoutItemState item;
            public int level, charges;
            public bool english, evolved;
            public string levelText;
            public GUIContent tooltip;
        }
        private readonly SlotPresentation[] slotPresentations = new SlotPresentation[10];
        private int displayedLevel = -1, displayedKills = -1, displayedCurrency = -1;
        private string summaryText, currencyText;
        private readonly System.Collections.Generic.List<BossMapMarker> bossMapMarkers = new System.Collections.Generic.List<BossMapMarker>(4);

        private void Awake()
        {
            controller = GetComponent<CombatPrototypeController>();
            feedback = GetComponent<PrototypeFeedbackController>();
            tutorialGuide = GetComponent<PrototypeTutorialGuide>();
        }

        private void OnGUI()
        {
#if JOSEON_RELEASE_DIAGNOSTICS
            EntryTiming.GuiPhase?.Invoke(Event.current.type == EventType.Repaint ? "hud.repaint.begin" : "hud.layout.begin");
#endif
            var enabled = GUI.enabled;
            try
            {
                GUI.enabled = enabled && !PrototypeExitDialog.BlocksInput;
                DrawHud();
            }
            finally
            {
                GUI.enabled = enabled;
                PrototypeSceneTransition.DrawOverlay();
#if JOSEON_RELEASE_DIAGNOSTICS
                EntryTiming.GuiPhase?.Invoke("hud.end");
#endif
            }
        }

        private void DrawHud()
        {
            if (controller.IsPreparingCombat) return;
            modalTheme ??= new FrontendTheme(GUI.skin);
            EnsureStyles();
            if (controller.HasRunResult)
            {
                DrawModal(DrawRunResult);
                return;
            }
            if (controller.HasPendingRevive)
            {
                DrawModal(DrawReviveSelection);
                return;
            }
            if (controller.IsShowingStageIntro)
            {
                DrawModal(DrawStageIntro);
                if (Event.current.type == EventType.Repaint && briefingRepaints < 4)
                {
                    // Let the first briefing frame present before priming one radar label per repaint.
                    if (briefingRepaints > 0)
                        BossMinimap.WarmBriefingLabel(briefingRepaints - 1, minimapStyle,
                            controller.ColdExposure != null && controller.ColdExposure.IsActive);
                    briefingRepaints++;
                }
                return;
            }
            if (controller.IsPaused)
            {
                DrawModal(DrawPauseMenu);
                return;
            }
            var progression = controller.PlayerProgression;
            var selecting = progression != null && progression.IsSelecting;
            if (!selecting && modalTheme.Button(new Rect(Screen.width - 88f, 15f, 70f, 36f), HudText("정지", "Pause"), size: 14))
                controller.SetPaused(true);
            var level = progression == null ? 1 : progression.Level;
            var statPanel=new Rect(18,14,204,54);
            FrontendTheme.Lacquer(statPanel);
            FrontendTheme.Fill(new Rect(18,14,3,54),FrontendTheme.Gold);
            if (displayedLevel != level || displayedKills != controller.Kills)
            { displayedLevel = level; displayedKills = controller.Kills; summaryText = "Lv " + level + "   ·   " + HudText("처치 ", "KOs ") + controller.Kills; }
            if (displayedCurrency != controller.RunFieldCurrency)
            { displayedCurrency = controller.RunFieldCurrency; currencyText = HudText("엽전 ", "Coins ") + displayedCurrency; }
            modalTheme.Text(new Rect(30,16,185,25), summaryText, Mathf.RoundToInt(16*HudScale),bold:true,alignment:TextAnchor.MiddleLeft);
            modalTheme.Text(new Rect(30,40,185,25), currencyText, Mathf.RoundToInt(15*HudScale), FrontendTheme.Gold,alignment:TextAnchor.MiddleLeft);
            if (controller.IsBalanceTestStage && !selecting) DrawBalanceTestControls(progression);
#if JOSEON_RELEASE_DIAGNOSTICS
            EntryTiming.GuiPhase?.Invoke("hud.health");
#endif
            DrawPlayerHealth();
            DrawColdWeatherHint();

            if (controller.IsReviveNoticeVisible)
            {
                var noticeWidth = Mathf.Min(440f, Screen.width - 40f);
                DrawNotice(new Rect((Screen.width - noticeWidth) * .5f, Screen.height * .54f, noticeWidth, 48f),
                    string.IsNullOrEmpty(controller.ReviveMessage) ? PrototypeLocalization.Get("hud.revive_notice", "부활 · 체력 50% 회복 · 2초 무적") : controller.ReviveMessage);
            }

            DrawExperienceBar(progression);
            if (controller.IsRewardNoticeVisible && (discoveryTreasure == null || Time.time >= discoveryUntil))
            {
                var noticeWidth = Mathf.Min(560f, Screen.width - 40f);
                var noticeY = controller.IsHistoricalTutorial ? 146f : LoadoutPanelRect(new Vector2(Screen.width, Screen.height)).y - 80f;
                if (controller.IsReviveNoticeVisible) noticeY = 146f;
                DrawNotice(new Rect((Screen.width - noticeWidth) * .5f, noticeY, noticeWidth, 48f), controller.RewardNotice);
            }
#if JOSEON_RELEASE_DIAGNOSTICS
            EntryTiming.GuiPhase?.Invoke("hud.timer");
#endif
            DrawStageTimer();
            if (!selecting && !controller.IsMainBossAlive) DrawOrders();
            if (controller.IsMainBossAlive)
                DrawBossHealth(82f, controller.MainBossName, controller.MainBossCurrentHealth, controller.MainBossMaxHealth, controller.MainBossNormalizedHealth, new Color(.65f, .13f, .21f));
            if (controller.IsMiniBossAlive)
                DrawBossHealth(controller.IsMainBossAlive ? 114f : 82f, controller.MiniBossName, controller.MiniBossCurrentHealth, controller.MiniBossMaxHealth,
                    controller.MiniBossNormalizedHealth, new Color(.49f, .21f, .60f));
#if JOSEON_RELEASE_DIAGNOSTICS
            EntryTiming.GuiPhase?.Invoke("hud.loadout");
#endif
            DrawLoadout(progression);
            DrawTutorialGuide();
            if (!selecting) DrawDiscovery();
#if JOSEON_RELEASE_DIAGNOSTICS
            EntryTiming.GuiPhase?.Invoke("hud.minimap");
#endif
            if (progression != null)
            {
                controller.CopyBossMapMarkers(bossMapMarkers);
                var radar = BossMinimap.PanelRect(new Vector2(Screen.width, Screen.height));
                if (Event.current.type == EventType.Repaint && radarFrame != Time.frameCount)
                {
                    radarFrame=Time.frameCount;
                    if (controller.RadarThreat(radar,Camera.main)) { radarVisibility=.09f; radarRestore=Time.time+.28f; }
                    else if(Time.time>=radarRestore) radarVisibility=Mathf.MoveTowards(radarVisibility,1,Time.deltaTime*5);
                }
                if(bossMapMarkers.Count>0) BossMinimap.DrawOffscreen(bossMapMarkers,Camera.main,radar);
                if(bossMapMarkers.Count>0 || controller.ColdExposure?.IsActive==true || Persistence.PrototypeAccessibilitySettings.MinimapSize!=0)
                    BossMinimap.Draw(radar, progression.transform.position,
                    progression.GetComponent<Joseon.Gameplay.Player.PlayerFacing>().Direction, bossMapMarkers, minimapStyle,
                    controller.ColdExposure != null && controller.ColdExposure.IsActive ? controller.ColdExposure.NearbyMarkers : null, radarVisibility);
            }

            if (selecting)
            {
                // Share the preloaded Hangul atlas used by briefings, including the first card.
                var oldSkin=GUI.skin;
                try { GUI.skin=modalTheme.Skin; DrawUpgradeSelection(progression); }
                finally { GUI.skin=oldSkin; }
            }

        }

        private void DrawNotice(Rect rect, string message)
        {
            FrontendTheme.Box(rect);
            modalTheme.Text(new Rect(rect.x + 10, rect.y + 3, rect.width - 20, rect.height - 6), message, 15,
                FrontendTheme.Paper, alignment: TextAnchor.MiddleCenter);
        }

        private void DrawBalanceTestControls(PlayerProgression progression)
        {
            var width = Mathf.Min(540f, Screen.width - 280f);
            var left = (Screen.width - width) * .5f;
            GUI.Box(new Rect(left, 116f, width, 82f), GUIContent.none);
            GUI.Label(new Rect(left + 8f, 118f, width - 16f, 38f),
                PrototypeLocalization.Get("balance.hud", "Lv30 무기·밸런스 테스트 · 계정 강화/보상 저장 없음"),
                new GUIStyle(bodyStyle) { fontSize = 14, wordWrap = true });
            var enabled = GUI.enabled;
            GUI.enabled = enabled && progression != null && !progression.IsSelecting;
            if (GUI.Button(new Rect(left + 8f, 163f, (width - 32f) / 3f, 28f),
                    PrototypeLocalization.Get("balance.extra_level", "강화 선택 +1"))) progression.GrantExperienceToLevel(progression.Level + 1);
            GUI.enabled = enabled;
            if (GUI.Button(new Rect(left + 16f + (width - 32f) / 3f, 163f, (width - 32f) / 3f, 28f),
                    PrototypeLocalization.Get("balance.restart", "Lv30부터 다시 시작"))) controller.RestartRun();
            if (GUI.Button(new Rect(left + 24f + (width - 32f) * 2f / 3f, 163f, (width - 32f) / 3f, 28f),
                    PrototypeLocalization.Get("hud.return_menu", "메뉴로 돌아가기"))) controller.ReturnToFrontend();
        }

        private string orderText;
        private int lastOrderKey = -1;
        private void DrawOrders()
        {
            var order = controller.Orders;
            var now = controller.StageElapsedSeconds;
            if (!order.Active && now >= order.NoticeEnd) return;
            var en = HudText("한","en") == "en";
            var seconds = Mathf.Max(0,Mathf.CeilToInt(order.Deadline-now));
            var done = Mathf.FloorToInt(order.Progress);
            var key = order.Sequence * 1000000 + (order.Active ? 100000 : 0) + seconds * 1000 + done * 2 + (en ? 1 : 0);
            if (key != lastOrderKey)
            {
                lastOrderKey = key;
                var unit = order.Kind == Stage.OrderKind.Patrol ? "m" : order.Kind == Stage.OrderKind.Breakthrough ? "" : HudText("초","s");
                orderText = order.Title(en) + "  ·  " + (order.Active ?
                    $"{order.Instruction(en)}  {done}/{order.Goal}{unit}   ·   {seconds}{HudText("초","s")}" :
                    order.Success ? HudText("완수  엽전 +","Complete  Coins +") + order.Reward : HudText("시간 종료","Time up"));
            }
            var width = Mathf.Min(414,Screen.width - (controller.ColdExposure?.IsActive == true ? 492 : 32));
            var y = controller.IsMiniBossAlive ? 114 : 77;
            var rect = new Rect((Screen.width-width)/2, y, width, 32);
            if (width < 300) rect = new Rect(Screen.width-320,y,304,32);
            FrontendTheme.Grain(rect, new Color(.09f,.19f,.19f,.93f));
            FrontendTheme.Fill(new Rect(rect.x,rect.yMax-2,rect.width*Mathf.Clamp01(order.Progress/order.Goal),2),FrontendTheme.Brass);
            modalTheme.Text(rect, orderText, 14, Color.white,true, TextAnchor.MiddleCenter);
        }

        private string cachedClock;
        private string eventLabel, eventAction;
        public Rect EncounterRect { get; private set; }
        public int EncounterOverflows { get; private set; }
        private (int remaining,int wave,int notice,int countdown,bool english) clockKey;
        private void DrawStageTimer()
        {
            var remaining = Mathf.CeilToInt(controller.StageRemainingSeconds);
            var minutes = remaining / 60;
            var seconds = remaining % 60;
            string text;
            EncounterRect=default;
            if (controller.IsHistoricalTutorial)
                text = controller.TutorialProgress.Phase == Joseon.Gameplay.Stage.TutorialBattlePhase.Pursuit
                    ? PrototypeLocalization.Format("tutorial.wihwado.timer", "추격병 버티기 {0:00}:{1:00}", minutes, seconds)
                    : PrototypeLocalization.Format("tutorial.wihwado.kill_count", "고려 군사 처치 {0}/{1}",
                        controller.TutorialProgress.BlockerKills, controller.TutorialProgress.RequiredKills);
            else
            {
                var encounter = controller.IsMainBossAlive ? default : controller.Encounter;
                var en = HudText("한","en") == "en";
                var countdown = Mathf.Max(0,Mathf.CeilToInt(-encounter.Elapsed));
                var key = (remaining,controller.CurrentWaveNumber,encounter.Number,countdown,en);
                if (cachedClock==null || !clockKey.Equals(key))
                {
                    clockKey=key;
                    if (encounter.Number!=0)
                    {
                        cachedClock=$"{minutes:00}:{seconds:00}";
                        eventLabel=encounter.Active?encounter.Title(en):en?$"In {countdown}s":$"{countdown}초 후";
                        var bearing=encounter.Bearing(en);
                        eventAction=encounter.Formation==Stage.CampaignEncounter.Shape.Gap
                            ? (en?$"Escape · {bearing}":$"돌파구 · {bearing.Replace(" 틈","")}")
                            : $"{bearing} · {encounter.Cue(en)}";
                    }
                    else cachedClock=PrototypeLocalization.Format("hud.timer_format",
                        "{0:00}:{1:00}   웨이브 {2}/{3} · {4}",
                        minutes, seconds, controller.CurrentWaveNumber, controller.WaveCount, controller.CurrentWaveName);
                }
                text=cachedClock;
                if(encounter.Number!=0)
                {
                    DrawEncounterClock(encounter.Active, en);
                    return;
                }
            }
            var width = Mathf.Min(380f, Mathf.Max(180f, Screen.width - 488f));
            var rect = new Rect((Screen.width - width) * .5f, 43f, width, 30f);
            FrontendTheme.Box(rect);
            modalTheme.Text(new Rect(rect.x + 12f, rect.y + 3f, rect.width - 24f, 24f), text, 16, bold: true,
                alignment: TextAnchor.MiddleCenter, truncate: true);
        }

        private void DrawEncounterClock(bool active,bool en)
        {
            var w=Mathf.Min(450,Screen.width-464);
            if(w<315) w=Mathf.Min(Screen.width-32,315);
            var rect=new Rect(Mathf.Floor((Screen.width-w)*.5f),42,w,32);
            EncounterRect=rect;
            var left=rect.x+61;
            var labelWidth=Mathf.Floor((w-68)*(en?.48f:.45f));
            var border=left+labelWidth;
            var before=FrontendTheme.TextOverflowCount;
            FrontendTheme.Lacquer(rect);
            FrontendTheme.Grain(new Rect(left,rect.y+3,labelWidth,26),
                active?new Color(.12f,.31f,.30f,.98f):new Color(.51f,.16f,.11f,.98f));
            FrontendTheme.Fill(new Rect(border,rect.y+6,1,20),FrontendTheme.Brass);
            modalTheme.Text(new Rect(rect.x+4,rect.y+2,55,28),cachedClock,15,Color.white,true,TextAnchor.MiddleCenter);
            modalTheme.Text(new Rect(left+2,rect.y+2,labelWidth-4,28),eventLabel,15,Color.white,true,TextAnchor.MiddleCenter);
            modalTheme.Text(new Rect(border+4,rect.y+2,rect.xMax-border-9,28),eventAction,16,FrontendTheme.Gold,true,TextAnchor.MiddleCenter);
            EncounterOverflows+=FrontendTheme.TextOverflowCount-before;
        }

        private void DrawTutorialGuide()
        {
            if (tutorialGuide == null || !tutorialGuide.IsActive) return;
            var key = tutorialGuide.CurrentMessageKey;
            var fallback = tutorialGuide.CurrentStep switch
            {
                0 => "임시 안내 1/5 · WASD, 방향키 또는 왼쪽 스틱으로 이동하세요.",
                1 => "임시 안내 2/5 · 공격은 자동입니다. 계속 움직이며 초록색 경험치를 모으세요.",
                2 => "임시 안내 3/5 · 레벨을 올리고 세 가지 임시 강화 중 하나를 선택하세요.",
                3 => "임시 안내 4/5 · 임시 중간 보스가 다가옵니다. 공격 예고를 확인하세요.",
                _ => "임시 안내 5/5 · 임시 최종 보스까지 생존한 뒤 처치하세요."
            };
            var screen = new Vector2(Screen.width, Screen.height);
            var content = new GUIContent(LocalOptions.MovementHint(PrototypeLocalization.Get(key, fallback)));
            var guideStyle = new GUIStyle(titleStyle) { alignment = TextAnchor.MiddleCenter,
                fontSize = Screen.width < 1000 ? 15 : 17, wordWrap = true,
                padding = new RectOffset(), margin = new RectOffset(), fixedHeight = 0f };
            var rect = TutorialGuidePanelRect(screen, 60f);
            var height = guideStyle.CalcHeight(content, rect.width - 28f);
            rect = TutorialGuidePanelRect(screen, height + 20f);
            height = guideStyle.CalcHeight(content, rect.width - 28f);
            rect = TutorialGuidePanelRect(screen, height + 20f);
            FrontendTheme.Box(rect);
            GUI.Label(TutorialGuideTextRect(rect), content, guideStyle);
        }

        // Measure the wrapped label before allocating its box; never squeeze two lines into 36px.
        public static Rect TutorialGuidePanelRect(Vector2 screen, float contentHeight)
        {
            var width = Mathf.Min(760f, screen.x - 36f);
            var height = Mathf.Max(54f, Mathf.Ceil(contentHeight));
            var rect = new Rect((screen.x - width) * .5f, screen.y - 155f - height, width, height);
            var map = BossMinimap.PanelRect(screen);
            if (rect.Overlaps(map)) { rect.x = 18f; rect.width = Mathf.Max(100f, map.x - 32f); }
            return rect;
        }
        public static Rect TutorialGuideTextRect(Rect panel) =>
            new Rect(panel.x + 14f, panel.y + 10f, panel.width - 28f, panel.height - 20f);

        private void DrawExperienceBar(PlayerProgression progression)
        {
            if (progression == null)
            {
                return;
            }

            var rect = ExperienceBarRect(new Vector2(Screen.width, Screen.height));
            Paint(rect,FrontendTheme.Indigo);
            FrontendTheme.Frame(rect,FrontendTheme.Gold);
            var oldColor = GUI.color;
            GUI.color = new Color(.32f,.85f,.79f);
            GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f, (rect.width - 4f) * progression.NormalizedExperience, rect.height - 4f), Texture2D.whiteTexture);
            GUI.color = oldColor;
        }

        public static Rect ExperienceBarRect(Vector2 screen)
        {
            // Leave space for the level and pause controls at narrow resolutions.
            const float left = 250f;
            var available = Mathf.Max(80f, screen.x - left - 148f);
            var width = Mathf.Min(700f, available);
            return new Rect(left + (available - width)*.5f,16f,width,Mathf.Round(14f*HudScale));
        }

        private void DrawBossHealth(float top, string name, float health, float maxHealth, float fraction, Color tint)
        {
            var width = Mathf.Min(520f, Screen.width - 80f);
            var rect = new Rect((Screen.width - width) * .5f, top, width, 28f);
            FrontendTheme.Box(rect);
            Paint(new Rect(rect.x + 2, rect.y + 2, (rect.width - 4) * fraction, rect.height - 4), tint);
            modalTheme.Text(new Rect(rect.x + 10, rect.y + 2, rect.width - 20, rect.height - 4),
                PrototypeLocalization.Format("hud.boss_health_format", "{0}  {1:0}/{2:0}", name, health, maxHealth),
                15, Color.white, true, TextAnchor.MiddleCenter);
        }

        private void DrawUpgradeSelection(PlayerProgression progression)
        {
            var choices = progression.Choices;
            // Ship refit deliberately clears choices for the crossfade while keeping
            // selection paused. Never dereference that transitional null array.
            if (!progression.HasSelectableChoices || choices == null)
            {
                DrawModal(DrawPreparingUpgrade, progression.IsNavalRefitting ? .12f : .72f);
                return;
            }
            var english = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code == "en";
            if (presentedChoices != choices || presentedCards == null || presentedEnglish != english)
            {
                presentedChoices = choices; presentedEnglish = english;
                presentedCards = new UpgradeCardPresentation[choices.Length];
                for (var i = 0; i < choices.Length; i++) presentedCards[i] = progression.DescribeChoice(choices[i], english);
            }
            var panel = UpgradeCardView.PanelRect(new Vector2(Screen.width, Screen.height), choices.Length);
            var cardScale = UpgradeCardView.GridScale(new Vector2(Screen.width, Screen.height),choices.Length);
            var panelWidth = panel.width; var panelHeight = panel.height; var left = panel.x; var top = panel.y;
            Paint(new Rect(0, 0, Screen.width, Screen.height), new Color(.015f, .025f, .035f, .66f));
            FrontendTheme.ModalSurface(panel, FrontendTheme.Brass);
            var recipesRect=new Rect(panel.xMax-370f*cardScale,top+12*cardScale,226*cardScale,36*cardScale);
            var recipes=recipesRect.Contains(Event.current.mousePosition)
                || UnityEngine.InputSystem.Keyboard.current?.shiftKey.isPressed==true
                || UnityEngine.InputSystem.Gamepad.current?.leftTrigger.isPressed==true;
            FrontendTheme.Frame(recipesRect,recipes?FrontendTheme.Gold:FrontendTheme.Line);
            modalTheme.Text(recipesRect,HudText("진화 조건  ·  Shift / LT","Recipes  ·  Shift / LT"),Mathf.RoundToInt(15*cardScale),FrontendTheme.Gold,true,TextAnchor.MiddleCenter);
            var menuRect = new Rect(panel.xMax - 132f * cardScale, top + 12f * cardScale, 112f * cardScale, 36f * cardScale);
            if (modalTheme.Button(menuRect, HudText("메뉴로", "Menu"), size: Mathf.RoundToInt(15 * cardScale)))
            {
                GetComponent<PrototypeExitDialog>().OpenReturnToMenu(controller.ReturnToFrontend);
                return;
            }
            GUI.Label(new Rect(left + 24f * cardScale, top + 14f * cardScale, panelWidth - 172f * cardScale, 30f * cardScale),
                progression.IsChestRewardSelecting
                    ? HudText("보상 상자 · 강화 선택", "Reward chest · Choose an upgrade")
                    : HudText("레벨 업 · 강화 선택", "Level up · Choose an upgrade"),
                new GUIStyle(titleStyle) { fontSize = Mathf.Max(9, Mathf.RoundToInt(15 * cardScale)) });

            for (var i = 0; i < choices.Length; i++)
            {
                var choice = choices[i];
                var rect = UpgradeCardRect(new Vector2(Screen.width, Screen.height), i, choices.Length);
                var clicked = UpgradeCardView.Draw(rect, choice, presentedCards[i], progression.SelectedChoiceIndex == i, i, english, choices.Length,recipes);
                if (clicked)
                {
                    progression.Choose(i);
                    return; // Do not draw any stale cards after selection changes state.
                }
            }

            if (progression.PendingLevelUps > 1)
            {
                GUI.Label(new Rect(left + 24f * cardScale, top + panelHeight - 28f * cardScale, panelWidth - 48f * cardScale, 24f * cardScale),
                    PrototypeLocalization.Format(
                        "hud.pending_choices_format",
                        "대기 중인 추가 선택: {0}",
                        progression.PendingLevelUps - 1), new GUIStyle(bodyStyle) { fontSize = Mathf.Max(8, Mathf.RoundToInt(13 * cardScale)) });
            }
            else
                modalTheme.Text(new Rect(left + 24f * cardScale, top + panelHeight - 27f * cardScale, panelWidth - 48f * cardScale, 23f * cardScale),
                    HudText("숫자키 또는 방향키 + Enter", "Number keys or arrows + Enter"),
                    Mathf.Max(9, Mathf.RoundToInt(13 * cardScale)), FrontendTheme.Muted, alignment: TextAnchor.MiddleCenter, truncate: true);
        }

        public static Rect UpgradeCardRect(Vector2 screen, int index, int choiceCount = 3)
            => UpgradeCardView.CardRect(screen, index, choiceCount);

        internal static Rect PlayerHealthRect(CombatPrototypeController controller, Camera camera)
        {
            var health = controller.PlayerHealth;
            if (health == null || camera == null) return default;
            var visual = health.GetComponent<Joseon.Gameplay.Player.PlayerSpriteFacingVisual>();
            var point = camera.WorldToScreenPoint(health.transform.position + Vector3.up * (controller.IsNavalStage ? 1.7f : visual == null ? .78f : visual.HealthBarOffset));
            return point.z <= 0f ? default : new Rect(point.x - (controller.IsNavalStage ? 36 : 28), Screen.height - point.y - 10f, controller.IsNavalStage ? 72 : 56, 9f);
        }

        private void DrawPlayerHealth()
        {
            var health = controller.PlayerHealth; var camera = Camera.main;
            var rect = PlayerHealthRect(controller, camera);
            if (rect.width == 0f) return;
            // Keep invulnerability feedback on the existing health bar.
            Paint(rect, health.IsAlive && health.IsInvulnerable ? new Color(.65f, .88f, 1f, .92f) : new Color(.04f, .05f, .05f, .9f));
            if (feedback != null)
            {
                var trail = feedback.PlayerHealthTrail(health, out var frost);
                var loss = (rect.width - 4f) * (trail - health.NormalizedHealth);
                if (loss > .01f)
                    Paint(new Rect(rect.x + 2f + (rect.width - 4f) * health.NormalizedHealth, rect.y + 2f, loss, 5f),
                        frost ? new Color(.64f, .88f, 1f) : new Color(1f, .62f, .48f));
                DrawPlayerImpact(health, camera, rect);
            }
            Paint(new Rect(rect.x + 2f, rect.y + 2f, (rect.width - 4f) * health.NormalizedHealth, 5f),
                health.NormalizedHealth > .25f ? new Color(.3f, .9f, .4f) : new Color(1f, .25f, .2f));
            var cold = controller.ColdExposure;
            if (cold == null || !cold.IsActive) return;
            var state = cold.State;
            var tint = state.IsWarming ? new Color(1f, .68f, .28f) : state.IsDangerous ? new Color(.88f, .37f, .4f) : new Color(.45f, .78f, 1f);
            var bar = new Rect(rect.x, rect.y - 9f, rect.width, 6f);
            Paint(bar, new Color(.04f, .05f, .08f, .9f));
            Paint(new Rect(bar.x + 1f, bar.y + 1f, (bar.width - 2f) * state.Exposure / 100f, 4f), tint);
            var status = PrototypeLocalization.Get(state.IsWarming ? "cold.warming" : state.IsDangerous ? "cold.danger" : "cold.exposure",
                state.IsWarming ? "몸 녹이는 중" : state.IsDangerous ? "저체온증 위험" : "추위");
            var label = new Rect(Mathf.Round(bar.center.x) - 85f, Mathf.Round(bar.y) - 20f, 170f, 18f);
            var text = status + " " + Mathf.RoundToInt(state.Exposure) + "%";
            // Outline the glyphs so snow and the torch glow cannot wash out the status.
            var oldColor = GUI.color;
            GUI.color = new Color(.045f,.065f,.10f,oldColor.a);
            for(int axis=0;axis<4;axis++)
            {
                var copy = label;
                copy.position += axis == 0 ? Vector2.left : axis == 1 ? Vector2.right : axis == 2 ? Vector2.up : Vector2.down;
                GUI.Label(copy,text,coldStyle);
            }
            GUI.color = oldColor;
            GUI.Label(label,text,coldStyle);
        }

        private void DrawPlayerImpact(Combat.Health health, Camera camera, Rect bar)
        {
            var hasDirection = feedback.TryGetPlayerHitDirection(health, out var side, out var tint);
            if (!hasDirection) return;

            var point = camera.WorldToScreenPoint(health.transform.position);
            var center = new Vector2(point.x, Screen.height - point.y);
            var naval = controller.IsNavalStage;
            var halfWidth = Mathf.Clamp((center.y - bar.y) * (naval ? .77f : .51f), 14f, naval ? 70f : 35f);
            var halfHeight = Mathf.Clamp((center.y - bar.y) * .68f, 14f, naval ? 70f : 38f);
            var screenSide = new Vector2(side.x, -side.y);
            var marker = center + new Vector2(screenSide.x * (halfWidth + 8f), screenSide.y * (halfHeight + 7f));
            const float armLength = 11f;
            if (screenSide.y < 0f)
                marker.y = Mathf.Max(marker.y, bar.yMax + armLength + 3f);
            // Point inwards from the side that the attack came from.
            var original = GUI.matrix;
            var angle = Mathf.Atan2(-screenSide.y, -screenSide.x) * Mathf.Rad2Deg;
            GUIUtility.RotateAroundPivot(angle + 36f, marker);
            PaintImpactStroke(new Rect(marker.x - armLength, marker.y - 1.5f, armLength, 3f), tint);
            GUI.matrix = original;
            GUIUtility.RotateAroundPivot(angle - 36f, marker);
            PaintImpactStroke(new Rect(marker.x - armLength, marker.y - 1.5f, armLength, 3f), tint);
            GUI.matrix = original;
        }

        private static void PaintImpactStroke(Rect rect, Color color)
        {
            Paint(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f),
                new Color(.09f, .055f, .08f, color.a * .9f));
            Paint(rect, color);
        }

        private void DrawColdWeatherHint()
        {
            var cold = controller.ColdExposure;
            if (cold == null || !cold.IsActive || cold.State.ActiveSeconds > cold.State.Settings.GraceSeconds) return;
            var rect = new Rect(18f, 73f, 220f, 48f);
            Paint(rect, new Color(.04f, .06f, .08f, .82f));
            GUI.Label(new Rect(rect.x + 8f, rect.y + 4f, rect.width - 16f, rect.height - 8f),
                PrototypeLocalization.Get("cold.hint", "추위가 쌓이면 횃불로 이동하세요.\n미니맵 주황색 점: 횃불"), coldHintStyle);
        }

        private float fadeGearUntil;
        private int gearFrame=-1;
        private static float HudScale=>LocalOptions.Scale*.01f;
        private void DrawLoadout(PlayerProgression progression)
        {
            if (progression == null || progression.Loadout == null)
            {
                return;
            }

            var previousMatrix = GUI.matrix;
            var equipmentScale = Mathf.Min(Mathf.Clamp(Screen.height / 760f, .8f, 1f)*HudScale, Screen.height/680f,Screen.width/700f);
            var previousTint=GUI.color;
            if(Event.current.type==EventType.Repaint && gearFrame!=Time.frameCount){
                gearFrame=Time.frameCount;
                if(controller.RadarThreat(LoadoutPanelRect(new Vector2(Screen.width,Screen.height)),Camera.main))fadeGearUntil=Time.time+.24f;
            }
            if(Time.time<fadeGearUntil)GUI.color*=new Color(1,1,1,.24f);
            GUIUtility.ScaleAroundPivot(Vector2.one * equipmentScale, new Vector2(18, Screen.height-18f));
            try { DrawEquipment(progression); }
            finally { GUI.matrix = previousMatrix;GUI.color=previousTint; }
        }

        private void DrawEquipment(PlayerProgression progression)
        {
            var columns=Mathf.Clamp(Mathf.Max(progression.Loadout.Weapons.Count,progression.Loadout.Passives.Count),progression.IsNaval?4:1,5);
            bool second=progression.Loadout.Passives.Count>0;
            var panel=new Rect(18,Screen.height-(second?132:74),columns*62,second?114:56);
            var left=panel.x;var top=panel.y;
            DrawSlots(progression.Loadout.Weapons,left,top,false);
            if(second) DrawSlots(progression.Loadout.Passives,left,top+58,true);
            if (progression.IsNaval)
            {
                var slot = new Rect(left + 3 * 62f, top, 56, 52);
                Paint(slot, new Color(.18f, .24f, .29f, .95f));
                if (progression.NavalEvolution.Evolved)
                {
                    NavalArtCatalog.DrawIcon(new Rect(slot.x + 10, slot.y + 3, 36, 32), "weapon.naval.flame");
                }
                var levelLabel = progression.NavalEvolution.Evolved ? "Lv 1" : HudText("잠금", "Locked");
                var labelRect = progression.NavalEvolution.Evolved
                    ? new Rect(slot.x + 2, slot.y + 33, 52, 18) : slot;
                modalTheme.Text(labelRect, levelLabel, 13, FrontendTheme.Muted, alignment: TextAnchor.MiddleCenter);
                GUI.Label(slot, new GUIContent("", progression.NavalEvolution.Evolved
                    ? PrototypeLocalization.Get("weapon.naval.flame.name", "용머리 화염") + " · Lv 1"
                    : HudText("거북선으로 개조하면 열립니다.", "Refit as a turtle ship to unlock.")));
                if (string.IsNullOrEmpty(GUI.tooltip))
                    modalTheme.Text(new Rect(panel.x, panel.y - 24, panel.width, 22),
                        progression.NavalEvolution.Evolved ? HudText("이순신 · 거북선", "Yi Sun-sin · Geobukseon")
                        : HudText("판옥선   ·   거북선 개조 ", "Panokseon   ·   Refit ") + ReadyShipParts() + "/5", 15, alignment: TextAnchor.MiddleCenter);
            }
            if (panel.Contains(Event.current.mousePosition) && !string.IsNullOrEmpty(GUI.tooltip))
            {
                var tipWidth = Mathf.Max(320f, panel.width);
                DrawNotice(new Rect(panel.x, panel.y - 35f, tipWidth, 33f), GUI.tooltip);
            }
        }
        public static Rect LoadoutPanelRect(Vector2 screen)
        {
            float scale=Mathf.Min(Mathf.Clamp(screen.y/760f,.8f,1f)*HudScale,screen.y/680f,screen.x/700f);
            return new Rect(18,screen.y-18-114*scale,310*scale,114*scale);
        }

        private void DrawSlots(System.Collections.Generic.IReadOnlyList<LoadoutItemState> items, float left, float top, bool passive)
        {
            var english = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code == "en";
            var ribbon=passive?new Color(.35f,.74f,.66f):FrontendTheme.Gold;
            for (var i = 0; i < Mathf.Min(5, items.Count); i++)
            {
                var rect=new Rect(left+i*62f,top,56,52);
                FrontendTheme.Fill(rect,new Color(.046f,.087f,.104f,.88f));
                FrontendTheme.Frame(rect,FrontendTheme.Line);
                FrontendTheme.Fill(new Rect(rect.x,rect.y,3,52),ribbon);
                var item = items[i]; var iconRect = new Rect(rect.x + 5f, rect.y + 1f, 46f, 35f);
                PrototypeItemIcons.Draw(iconRect, item.IconId);
                var charges = item.Definition.Id.Value == "passive.phoenix" && controller.PlayerHealth != null ? controller.PlayerHealth.RevivalCharges : -1;
                var evolved = item.IsEvolved || !passive && item.Definition.MaxLevel == 1;
                var slot = i + (passive ? 5 : 0); var presentation = slotPresentations[slot];
                if (presentation == null || presentation.item != item || presentation.level != item.Level || presentation.english != english || presentation.charges != charges || presentation.evolved != evolved)
                {
                    presentation = slotPresentations[slot] = new SlotPresentation { item = item, level = item.Level, english = english, charges = charges, evolved = evolved };
                    presentation.levelText = charges >= 0 ? charges + (english ? " left" : "회 남음") : evolved ? (english ? "EVO" : "진화") : "Lv " + item.Level;
                    presentation.tooltip = new GUIContent("", item.DisplayTitle + (evolved ? (english ? " · Evolution complete" : " · 진화 완료") : " · Lv " + item.Level + "/" + item.Definition.MaxLevel));
                }
                modalTheme.Text(new Rect(rect.x + 2f, rect.y + 33f, 52f, 16f), presentation.levelText, 12, alignment: TextAnchor.MiddleCenter);
                var ranks = Mathf.Clamp(item.Definition.MaxLevel, 1, 5);
                for (var rank = 0; rank < ranks; rank++)
                    Paint(new Rect(rect.x + 5f + rank * (46f / ranks), rect.yMax - 3, 46f / ranks - 2, 2),
                        evolved ? new Color(.53f,.8f,.89f) : rank < item.Level ? QualityPresentationStyle.Brass : new Color(.28f,.28f,.23f));
                GUI.Label(rect, presentation.tooltip);
            }
        }
        private static void Paint(Rect rect, Color color)
        { var previous = GUI.color; GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = previous; }

        private void EnsureStyles()
        {
            if (titleStyle != null)
            {
                return;
            }

            titleStyle = new GUIStyle(modalTheme.Skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
            bodyStyle = new GUIStyle(modalTheme.Skin.label) { fontSize = 13 };
            minimapStyle = new GUIStyle(bodyStyle) { fontSize = 11 };
            coldStyle = new GUIStyle(minimapStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            coldStyle.normal.textColor = Color.white;
            coldHintStyle = new GUIStyle(minimapStyle) { wordWrap = true, alignment = TextAnchor.UpperLeft };
        }
    }
}
