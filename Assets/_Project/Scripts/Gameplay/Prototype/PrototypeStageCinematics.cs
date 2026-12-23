using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Stage;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(CombatPrototypeController))]
    public sealed class PrototypeStageCinematics : MonoBehaviour
    {
        private CombatPrototypeController controller;
        private PlayerProgression progression;
        private LineRenderer encounterRing;
        private Material ringMaterial;
        private LineRenderer holdBoundary;
        private void UpdateHoldBoundary()
        {
            var order = controller.Orders;
            bool show = order.Active && order.Kind == OrderKind.Hold && !controller.HasRunResult && !controller.HasPendingRevive;
            if (!show) { if (holdBoundary) holdBoundary.enabled = false; return; }
            if (!holdBoundary)
            {
                var root = new GameObject("Field order perimeter");
                root.transform.SetParent(transform,false);
                holdBoundary = root.AddComponent<LineRenderer>();
                holdBoundary.useWorldSpace = false;
                holdBoundary.loop = true;
                holdBoundary.positionCount = 64;
                holdBoundary.sharedMaterial = ringMaterial;
                holdBoundary.widthMultiplier = .045f;
                holdBoundary.sortingOrder = 1;
                holdBoundary.startColor = holdBoundary.endColor = new Color(.55f,1f,.81f,.74f);
                for(int i=0;i<64;i++)
                {
                    float angle = i*Mathf.PI/32;
                    holdBoundary.SetPosition(i,new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*FieldOrders.HoldRadius);
                }
            }
            holdBoundary.enabled = true;
            holdBoundary.transform.position = order.Anchor;
        }
        private float ringRemaining, bannerAge;
        private Vector2 ringCenter;
        private bool bannerOnRight;
        private Color ringColor;
        private FrontendTheme bannerTheme;
        private ResourceRequest commanderPortraits;
        public PresentationBannerState Banner { get; } = new PresentationBannerState();
        public int CueCount { get; private set; }
        public Rect BannerRect { get; private set; }
        public bool IsRingVisible => encounterRing != null && encounterRing.enabled;
        public string EnvironmentTitle => controller.Environment == null ? string.Empty :
            PrototypeLocalization.Get(controller.Environment.NameLocalizationKey, "임시 전장");

        private void Awake()
        {
            controller = GetComponent<CombatPrototypeController>();
            CombatSoundBus.Ensure(gameObject);
            var ring = new GameObject("Temporary Encounter Ink Ring"); ring.transform.SetParent(transform, false);
            encounterRing = ring.AddComponent<LineRenderer>(); encounterRing.useWorldSpace = true; encounterRing.loop = true;
            encounterRing.positionCount = 48; encounterRing.widthMultiplier = 0.06f; encounterRing.sortingOrder = 1;
            ringMaterial = new Material(Shader.Find("Sprites/Default")); encounterRing.sharedMaterial = ringMaterial; encounterRing.enabled = false;
        }
        private void OnEnable() { if (controller == null) controller = GetComponent<CombatPrototypeController>(); controller.PresentationCue += OnCue; }
        private System.Collections.IEnumerator Start()
        {
            while (controller.IsPreparingCombat) yield return null;
            progression = controller.PlayerProgression;
            if (progression != null) progression.ChoiceApplied += OnChoice;
            if (TemporaryStageCatalog.StageNumber(controller.SelectedStageIndex) == 5)
            {
                yield return new WaitForSeconds(12f);
                commanderPortraits = Resources.LoadAsync<Texture2D>("Presentation/CampaignCommanders");
            }
        }
        private void OnDisable() { if (controller != null) controller.PresentationCue -= OnCue; if (progression != null) progression.ChoiceApplied -= OnChoice; if (encounterRing != null) encounterRing.enabled = false; }
        private void OnDestroy()
        {
            if (ringMaterial != null) Destroy(ringMaterial);
            bannerTheme?.Dispose();
        }
        private void OnChoice(UpgradeChoice choice) { if (choice.IsEvolution) OnCue(StagePresentationCue.Evolution, progression.transform.position); }
        private void OnCue(StagePresentationCue cue, Vector2 position)
        {
            CueCount++;
            if (!Banner.Show(cue, TemporaryStageCatalog.StageNumber(controller.SelectedStageIndex) == 5)) return;
            bannerAge = 0;
            if (cue != StagePresentationCue.Arrival) CombatSoundBus.Emit(cue switch {
                StagePresentationCue.Evolution => CombatSoundCue.Evolution,
                StagePresentationCue.MiniBoss => CombatSoundCue.MiniBoss,
                StagePresentationCue.MainBoss => CombatSoundCue.MainBoss,
                StagePresentationCue.Cleared => CombatSoundCue.Clear,
                _ => CombatSoundCue.Failure
            }, position, true);
            ringRemaining = cue is StagePresentationCue.MainBoss or StagePresentationCue.MiniBoss or StagePresentationCue.Evolution ? 1.2f : 0f;
            encounterRing.enabled = ringRemaining > 0f && !PrototypeAccessibilitySettings.ReducedEffects;
            ringCenter = position;
            // Keep the notice on the opposite flank for its whole lifetime, even when the camera moves.
            var camera = Camera.main;
            bannerOnRight = camera == null || camera.WorldToViewportPoint(position).x <= .5f;
            ringColor = cue == StagePresentationCue.Evolution ? new Color(.55f, .85f, 1, .50f) : new Color(1, .55f, .35f, .45f);
            DrawRing();
        }
        private static readonly Color[] Banners = {
            new Color(.19f,.105f,.08f), new Color(.11f,.14f,.24f), new Color(.14f,.21f,.15f),
            new Color(.07f,.205f,.23f), new Color(.29f,.09f,.065f), new Color(.14f,.20f,.28f)
        };
        private static readonly string[] Seals = {"강","궁","성","해","진","설"};
        private static readonly string[] Roman = {"I","II","III","IV","V","VI"};
        private void DrawRing()
        {
            var phase = 1 - ringRemaining / 1.2f; var color = ringColor; color.a *= 1 - phase;
            int chapter = TemporaryStageCatalog.Chapter(controller.SelectedStageIndex);
            bool herald = Banner.Cue == StagePresentationCue.MainBoss && chapter > 0;
            if (herald) color = Color.Lerp(color,new Color(1f,.83f,.47f,color.a),.75f);
            encounterRing.startColor = encounterRing.endColor = color;
            var radius = Mathf.Lerp(.6f, 1.7f, Mathf.Sqrt(Mathf.Clamp01(phase)));
            // The recorded double strike lands near 0.16 s (main) or 0.12 s (mini).
            if (Banner.Cue is StagePresentationCue.MainBoss or StagePresentationCue.MiniBoss)
            {
                var beat=Banner.Cue==StagePresentationCue.MainBoss?.16f:.12f;
                var accent=Mathf.Clamp01(1-Mathf.Abs(phase*1.2f-beat)/.10f);
                encounterRing.widthMultiplier=.06f+.04f*accent;
                radius+=.09f*accent;
                // Ship sprites extend well beyond the land officer footprint.
                if (controller.IsNavalStage)
                {
                    radius+=herald?2.05f:1.25f;
                    encounterRing.widthMultiplier+=.03f;
                }
            }
            else encounterRing.widthMultiplier=.06f;
            for (var i = 0; i < 48; i++)
            {
                var a = i * Mathf.PI * 2 / 48;
                var edge = herald ? 1f + .105f * Mathf.Cos((chapter+2)*a - phase*3f) : 1f;
                encounterRing.SetPosition(i,ringCenter + new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius*edge);
            }
        }
        private void Update()
        {
            UpdateHoldBoundary();
            var delta = controller.HasRunResult ? Time.unscaledDeltaTime : Time.deltaTime;
            bannerAge += delta; Banner.Advance(delta); ringRemaining = Mathf.Max(0f, ringRemaining - delta);
            encounterRing.enabled = ringRemaining > 0f && !PrototypeAccessibilitySettings.ReducedEffects;
            if (encounterRing.enabled) DrawRing();
        }
        private void OnGUI()
        {
            if (controller.IsBalanceTestStage || PrototypeExitDialog.BlocksInput) return;
            if (!Banner.IsActive || controller.HasRunResult || controller.HasPendingRevive || controller.IsShowingStageIntro || controller.IsPaused || (progression != null && progression.IsSelecting)) return;
            if (controller.IsHistoricalTutorial && controller.TutorialProgress.Phase != Joseon.Gameplay.Stage.TutorialBattlePhase.Pursuit) return;
            var depth = GUI.depth;
            var tint = GUI.color;
            try
            {
                GUI.depth = -20;
                DrawBanner();
            }
            finally { GUI.depth = depth; GUI.color = tint; }
        }

        // Preview the authored pattern without spawning projectiles or advancing its sequence.
        private void DrawVolleyPreview(Rect frame)
        {
            if (Event.current.type != EventType.Repaint) return;
            // Show the full spread immediately. Keep the guide visible between successive volleys.
            var reduced = PrototypeAccessibilitySettings.ReducedEffects;
            var step = reduced ? 0f : bannerAge / .96f;
            var volley = new Enemies.BossVolley(controller.MainBossPattern,2,1+Mathf.FloorToInt(step),Vector2.right);
            var center = frame.center;
            var progress = Mathf.Repeat(step,1f);
            var pulse = reduced ? 21f : 8f + 13f*Mathf.Clamp01(progress/.8f);
            FrontendTheme.Fill(frame,new Color(.03f,.04f,.05f,.68f));
            FrontendTheme.Frame(frame,FrontendTheme.Brass);
            FrontendTheme.Fill(new Rect(center.x-2,center.y-2,4,4),Color.white);
            for(int i=0;i<volley.Count;i++)
            {
                Vector2 d = volley.Direction(i);
                d.y = -d.y; // IMGUI vertical coordinates run downwards.
                for (int k=8;k<=20;k+=4)
                {
                    var mark=center+d*k;
                    FrontendTheme.Fill(new Rect(mark.x-1,mark.y-1,2,2),new Color(.94f,.74f,.44f,.42f));
                }
                var tip=center+d*21f;
                FrontendTheme.Fill(new Rect(tip.x-1.5f,tip.y-1.5f,3,3),FrontendTheme.Brass);
                var end=center+d*pulse;
                FrontendTheme.Fill(new Rect(end.x-1.5f,end.y-1.5f,3,3),new Color(1,.91f,.65f));
            }
        }

        private void DrawBanner()
        {
            bannerTheme ??= new FrontendTheme(GUI.skin);
            var width = Mathf.Min(400f, Screen.width - 40f);
            if (controller.ColdExposure?.IsActive == true) width = Mathf.Min(width, Mathf.Max(200f, Screen.width - 496f));
            var top = 80f + (controller.IsMainBossAlive ? 32f : 0f) + (controller.IsMiniBossAlive ? 32f : 0f);
            var story = CampaignChronicle.For(controller.SelectedStageIndex);
            var arrival = Banner.Cue == StagePresentationCue.Arrival && story != null;
            var main = Banner.Cue == StagePresentationCue.MainBoss && story != null;
            var mini = Banner.Cue == StagePresentationCue.MiniBoss && story != null;
            var finale = main && !string.IsNullOrEmpty(story.bossHint);
            int chapter = TemporaryStageCatalog.Chapter(controller.SelectedStageIndex);
            var english = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code == "en";
            var rect = new Rect((Screen.width - width) * .5f, top, width, finale ? 90f : arrival ? 84f : main ? 65f : 49f);
            if ((main || mini) && Screen.width >= 720)
            {
                width = Mathf.Min(width, Screen.width * .42f);
                rect.width = width;
                rect.x = bannerOnRight ? Screen.width - width - 16 : 16;
                if (!bannerOnRight && controller.ColdExposure?.IsActive == true) rect.y = Mathf.Max(rect.y,128f);
            }
            var health = CombatPrototypeHud.PlayerHealthRect(controller, Camera.main);
            if (health.width > 0)
            {
                var occupied = new Rect(health.xMin - 8f, health.yMin - 5f, health.width + 16f, health.height + 55f);
                if (rect.Overlaps(occupied))
                {
                    var leftSpace = occupied.xMin - 16f;
                    var rightSpace = Screen.width - occupied.xMax - 16f;
                    var useRight = rightSpace >= leftSpace;
                    var available = useRight ? rightSpace : leftSpace;
                    if (available >= 200f)
                    {
                        width = Mathf.Min(width, available);
                        rect.width = width;
                        rect.x = useRight ? Screen.width - width - 10f : 10f;
                    }
                    else rect.y = occupied.yMax + 3f;
                }
            }
            BannerRect = rect;
            var alpha = PrototypeAccessibilitySettings.ReducedEffects ? 1f : Mathf.Clamp01(Banner.Remaining / .25f);
            var accent = Banner.Cue is StagePresentationCue.MiniBoss or StagePresentationCue.MainBoss ? FrontendTheme.Red : FrontendTheme.Brass;
            accent.a = alpha;
            var boss = main || mini;
            var reveal = PrototypeAccessibilitySettings.ReducedEffects ? 1f : Mathf.SmoothStep(0,1,bannerAge/.32f);
            var baseTint = chapter > 0 ? Banners[chapter-1] : new Color(.265f,.108f,.084f);
            baseTint.a = .96f * alpha;
            FrontendTheme.Grain(rect,boss ? baseTint : new Color(.11f,.214f,.223f,.94f*alpha));
            if (boss)
            {
                var gold = FrontendTheme.Brass; gold.a=alpha;
                var span = rect.width * reveal;
                FrontendTheme.Fill(new Rect(rect.center.x-span*.5f,rect.y,span,2),gold);
                FrontendTheme.Fill(new Rect(rect.center.x-span*.5f,rect.yMax-2,span,2),gold);
                FrontendTheme.Corners(rect,gold);
            }
            FrontendTheme.Fill(new Rect(rect.x, rect.y, 3f, rect.height), accent);
            var color = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * alpha);
            var left = rect.x + 12f;
            if (boss && chapter > 0 && width >= 300 && !finale)
            {
                var ribbon = new Rect(left, rect.y+3, 33, Mathf.Lerp(8,rect.height-10,reveal));
                FrontendTheme.Fill(ribbon,FrontendTheme.Red);
                FrontendTheme.Frame(ribbon,FrontendTheme.Brass);
                if (reveal > .78f)
                    bannerTheme.Text(ribbon,english ? Roman[chapter-1] : Seals[chapter-1],17,Color.white,true,TextAnchor.MiddleCenter);
                left += 41;
            }
            if (main && commanderPortraits?.isDone == true && commanderPortraits.asset is Texture2D portraits)
            {
                var cell = TemporaryStageCatalog.Chapter(controller.SelectedStageIndex) - 1;
                var side = Mathf.Min(rect.height-8,width >= 330f ? 73f : 49f);
                var portrait = new Rect(left, rect.center.y - side * .5f, side, side);
                var rim = FrontendTheme.Brass;
                // A moving edge on the portrait keeps the text and preview stationary.
                var slide = 6f * (1f - reveal);
                portrait.x -= slide;
                GUI.DrawTextureWithTexCoords(portrait, portraits,
                    new Rect(cell % 3 / 3f + .002f, .5f - cell / 3 * .5f + .003f, 1f / 3f - .004f, .494f));
                FrontendTheme.Frame(portrait,rim);
                if (reveal < 1f)
                    FrontendTheme.Fill(new Rect(portrait.xMax-1,portrait.y,2,side*reveal),Color.white);
                left += side + 9f;
            }
            var textWidth = rect.xMax - left - 12f;
            if (finale && textWidth >= 227f)
            {
                textWidth -= 56;
                DrawVolleyPreview(new Rect(rect.xMax-60,rect.center.y-24,48,48));
            }
            bannerTheme.Text(new Rect(left, rect.y + 3f, textWidth, 23f),
                finale ? (english ? story.bossPatternEn : story.bossPattern) : PrototypeLocalization.Get(Banner.TitleKey, "전장"), finale ? 18 : 16, bold: true, alignment: TextAnchor.MiddleCenter, truncate: true);
            var caption = finale ? (english ? story.bossHintEn : story.bossHint) : arrival ? (english ? story.arrivalEn : story.arrival)
                : main ? controller.MainBossName : mini ? controller.MiniBossName : EnvironmentTitle;
            bannerTheme.Text(new Rect(left, rect.y + 25f, textWidth, rect.height - 29f),
                caption, main && !finale ? 18 : 14, main ? Color.white : FrontendTheme.Muted, bold: main && !finale,
                alignment: TextAnchor.MiddleCenter);
        }
    }
}
