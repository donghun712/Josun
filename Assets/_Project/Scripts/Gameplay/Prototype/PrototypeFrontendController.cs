using Joseon.Core.Flow;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Joseon.Gameplay.Prototype
{
    public sealed partial class PrototypeFrontendController : MonoBehaviour
    {
        private enum FrontendPage { Deploy, Stage, Character, Upgrade, Collection, Settings, Skins, Training }

        private ProfileSaveData profile = new ProfileSaveData();
        private ProfileSaveService saveService;
        private AccountUpgradeService upgradeService;
        private CharacterUnlockService characterService;
        private StageSelectionService stageService;
        private PrototypeSettingsService settingsService;
        private FrontendPage page;
        private int collectionPage;
        private CollectionCategory collectionCategory = CollectionCategory.NationalTreasures;
        private Vector2 collectionScroll;
        private Vector2 skinGroupScroll, skinChoiceScroll;
        private bool weaponSkinCategory;
        private int skinGroupIndex;
        private int stageListPage;
        private int balanceCharacterIndex;
        private int selectedCollectibleIndex;
        private string collectionQuery = string.Empty;
        private bool acquiredOnly;
        private int[] visibleCollectibles;
        private string statusMessage = string.Empty;
        private ProfileSaveData collectionBonusProfile;
        private readonly float[] collectionBonuses = new float[12];
        private static readonly CollectibleBonusKind[] SummaryKinds = { CollectibleBonusKind.Attack, CollectibleBonusKind.Health,
            CollectibleBonusKind.Defense, CollectibleBonusKind.MoveSpeed, CollectibleBonusKind.Luck, CollectibleBonusKind.Experience,
            CollectibleBonusKind.AttackSpeed, CollectibleBonusKind.Area, CollectibleBonusKind.Duration, CollectibleBonusKind.Magnetism, CollectibleBonusKind.Currency, CollectibleBonusKind.ProjectileSpeed };

        public GameFlowState CurrentFlowState => GameFlowState.Frontend;
        public ProfileSaveData Profile => profile;
        public CollectionCategory SelectedCollectionCategory => collectionCategory;
        public void ShowCollection(CollectionCategory category)
        {
            page = FrontendPage.Collection; collectionCategory = category;
            collectionSearchFocused = false; clearFrontendFocus = true;
            collectionQuery = string.Empty; acquiredOnly = false; collectionPage = 0; collectionScroll = Vector2.zero;
            visibleCollectibles = FindVisibleCollectibles();
            selectedCollectibleIndex = visibleCollectibles.Length == 0 ? -1 : visibleCollectibles[0];
        }

        private void Awake()
        {
            BalanceTestSession.End();
            if (GetComponent<PrototypeExitDialog>() == null) gameObject.AddComponent<PrototypeExitDialog>();
            try
            {
                saveService = ProfileSaveService.CreateDefault();
                upgradeService = new AccountUpgradeService(saveService);
                characterService = new CharacterUnlockService(saveService);
                stageService = new StageSelectionService(saveService);
                settingsService = new PrototypeSettingsService(saveService);
                profile = saveService.Load();
                balanceCharacterIndex = profile.SelectedCharacterIndex;
                PrototypeSettingsService.Apply(profile);
                if (!Application.isBatchMode && !titleSeen && !PlayerPrefs.HasKey("Joseon.SkipTitle")
                    && !System.Array.Exists(System.Environment.GetCommandLineArgs(),arg=>arg=="-runTests" || arg=="--entry-roundtrips" || arg=="--capture-interface-flow")) ShowTitle();
                if (PrototypeLaunchOptions.ConsumeBalanceAutoLaunch()) StartBalanceTest(balanceCharacterIndex, PrototypeLaunchOptions.BalanceNavalMode);
                else if (PrototypeLaunchOptions.ConsumeNavalAutoLaunch()) StartRun();
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Temporary profile could not be loaded: " + exception.Message, this);
                profile = new ProfileSaveData();
            }
        }

        private void Update()
        {
            if (PrototypeExitDialog.BlocksInput) return;
            var keyboard = Keyboard.current;
            if(titleOpen){TitleKeys(keyboard,Gamepad.current);return;}
            if(page!=FrontendPage.Settings)binding=-1;
            if(binding>=0)
            {
                if(keyboard?.escapeKey.wasPressedThisFrame==true || Gamepad.current?.buttonEast.wasPressedThisFrame==true)binding=-1;
                else if(keyboard!=null)for(Key k=Key.A;k<=Key.Z;k++)
                    if(keyboard[k].wasPressedThisFrame && k!=Key.P){LocalOptions.Bind(binding,k);binding=-1;break;}
                return;
            }
            if(keyboard!=null && !honoursOpen && !collectionSearchFocused && page!=FrontendPage.Deploy)
            {
                int x=keyboard.rightArrowKey.wasPressedThisFrame?1:keyboard.leftArrowKey.wasPressedThisFrame?-1:0;
                int y=keyboard.downArrowKey.wasPressedThisFrame?1:keyboard.upArrowKey.wasPressedThisFrame?-1:0;
                bool ok=keyboard.enterKey.wasPressedThisFrame||keyboard.spaceKey.wasPressedThisFrame;
                if((x!=0||y!=0||ok||keyboard.xKey.wasPressedThisFrame||keyboard.yKey.wasPressedThisFrame)
                    && NavigateItems(x,y,ok,keyboard.xKey.wasPressedThisFrame,keyboard.yKey.wasPressedThisFrame,true))return;
            }
            if (page == FrontendPage.Deploy)
            {
                var pad = Gamepad.current;
                if (keyboard?.hKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true)
                { honoursOpen = !honoursOpen; return; }
                if (honoursOpen)
                {
                    if (keyboard?.qKey.wasPressedThisFrame==true || pad?.leftShoulder.wasPressedThisFrame==true) { MovePage(-1); return; }
                    if (keyboard?.eKey.wasPressedThisFrame==true || pad?.rightShoulder.wasPressedThisFrame==true) { MovePage(1); return; }
                    if (keyboard?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
                        honoursOpen = false;
                    else if (keyboard?.enterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
                        CollectHonours();
                    return;
                }
            }
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && collectionSearchFocused)
            { collectionSearchFocused = false; clearFrontendFocus = true; return; }
            if (keyboard != null && !(page == FrontendPage.Collection && collectionSearchFocused))
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    if (page == FrontendPage.Deploy) GetComponent<PrototypeExitDialog>().Open();
                    else SelectPage(FrontendPage.Deploy);
                    return;
                }
                if (page == FrontendPage.Deploy && FirstSortie && keyboard.fKey.wasPressedThisFrame) { StartRun(); return; }
                if (keyboard.qKey.wasPressedThisFrame) MovePage(-1);
                else if (keyboard.eKey.wasPressedThisFrame) MovePage(1);
                else if (page == FrontendPage.Collection && keyboard.leftArrowKey.wasPressedThisFrame) ChangeCollectionPage(-1);
                else if (page == FrontendPage.Collection && keyboard.rightArrowKey.wasPressedThisFrame) ChangeCollectionPage(1);
                else if (page == FrontendPage.Stage && keyboard.leftArrowKey.wasPressedThisFrame) ChangeStagePage(-1);
                else if (page == FrontendPage.Stage && keyboard.rightArrowKey.wasPressedThisFrame) ChangeStagePage(1);
                else if (keyboard.digit1Key.wasPressedThisFrame) HandleNumberShortcut(0);
                else if (keyboard.digit2Key.wasPressedThisFrame) HandleNumberShortcut(1);
                else if (keyboard.digit3Key.wasPressedThisFrame) HandleNumberShortcut(2);
                else if (keyboard.digit4Key.wasPressedThisFrame) HandleNumberShortcut(3);
                else if (keyboard.digit5Key.wasPressedThisFrame) HandleNumberShortcut(4);
                else if (keyboard.digit6Key.wasPressedThisFrame) HandleNumberShortcut(5);
                else if (keyboard.digit7Key.wasPressedThisFrame) HandleNumberShortcut(6);
                else if (keyboard.digit8Key.wasPressedThisFrame) HandleNumberShortcut(7);
                else if (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
                {
                    ActivatePagePrimary();
                    return;
                }
            }

            var gamepad = Gamepad.current;
            if (HandlePad(gamepad) || gamepad == null) return;
            if (page == FrontendPage.Deploy && FirstSortie && gamepad.buttonWest.wasPressedThisFrame) { StartRun(); return; }
            if (gamepad.leftShoulder.wasPressedThisFrame) MovePage(-1);
            else if (gamepad.rightShoulder.wasPressedThisFrame) MovePage(1);
            else if (page == FrontendPage.Collection && gamepad.dpad.left.wasPressedThisFrame) ChangeCollectionPage(-1);
            else if (page == FrontendPage.Collection && gamepad.dpad.right.wasPressedThisFrame) ChangeCollectionPage(1);
            else if (page == FrontendPage.Stage && gamepad.dpad.left.wasPressedThisFrame) ChangeStagePage(-1);
            else if (page == FrontendPage.Stage && gamepad.dpad.right.wasPressedThisFrame) ChangeStagePage(1);
            else if (gamepad.buttonEast.wasPressedThisFrame) SelectPage(FrontendPage.Deploy);
            else if (gamepad.buttonSouth.wasPressedThisFrame) ActivatePagePrimary();
        }

        public void StartRun()
        {
            PrototypeSceneTransition.TryLoad("Sandbox_Combat", BalanceTestSession.End);
        }

        public void StartBalanceTest(int characterIndex, bool navalMode = false)
        {
            if (PrototypeSceneTransition.IsBusy) return;
            var testStage = BalanceTestSession.StageFor(navalMode);
            if (testStage == null || !testStage.IsConfigured)
            {
                statusMessage = PrototypeLocalization.Get("balance.missing", "테스트 스테이지 데이터가 없습니다");
                return;
            }
            PrototypeSceneTransition.TryLoad("Sandbox_Combat", () => BalanceTestSession.Begin(characterIndex, navalMode));
        }

        public AccountUpgradePurchaseResult TryPurchase(AccountUpgradeType type)
        {
            if (upgradeService == null) return AccountUpgradePurchaseResult.InvalidUpgrade;
            try
            {
                var purchase = upgradeService.Purchase(type);
                profile = purchase.Profile;
                statusMessage = purchase.Result switch
                {
                    AccountUpgradePurchaseResult.Purchased => PrototypeLocalization.Get("frontend.status_upgrade_purchased", "임시 강화 구매 완료"),
                    AccountUpgradePurchaseResult.InsufficientCurrency => PrototypeLocalization.Get("frontend.status_insufficient_currency", "임시 재화가 부족합니다"),
                    AccountUpgradePurchaseResult.MaximumLevel => PrototypeLocalization.Get("frontend.status_upgrade_max", "이미 최대 레벨입니다"),
                    _ => PrototypeLocalization.Get("frontend.status_upgrade_invalid", "구매할 수 없는 강화입니다")
                };
                return purchase.Result;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Temporary upgrade could not be purchased: " + exception.Message, this);
                statusMessage = PrototypeLocalization.Get("frontend.status_upgrade_save_failed", "임시 강화 저장에 실패했습니다");
                return AccountUpgradePurchaseResult.InvalidUpgrade;
            }
        }

        public CharacterSelectionResult TrySelectCharacter(int index)
        {
            if (characterService == null) return CharacterSelectionResult.InvalidCharacter;
            try
            {
                var selection = characterService.UnlockOrSelect(index);
                profile = selection.Profile;
                statusMessage = selection.Result switch
                {
                    CharacterSelectionResult.Selected => PrototypeLocalization.Get("frontend.status_character_selected", "임시 캐릭터 선택 완료"),
                    CharacterSelectionResult.UnlockedAndSelected => PrototypeLocalization.Get("frontend.status_character_unlocked", "임시 캐릭터 해금 및 선택 완료"),
                    CharacterSelectionResult.InsufficientCurrency => PrototypeLocalization.Get("frontend.status_insufficient_currency", "임시 재화가 부족합니다"),
                    CharacterSelectionResult.ProgressionLocked => PrototypeLocalization.Get("character.gunner_lock", "임시 챕터 3-5 클리어 후 자동 해금"),
                    _ => PrototypeLocalization.Get("frontend.status_character_invalid", "선택할 수 없는 캐릭터입니다")
                };
                return selection.Result;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Temporary character could not be selected: " + exception.Message, this);
                statusMessage = PrototypeLocalization.Get("frontend.status_character_save_failed", "임시 캐릭터 저장에 실패했습니다");
                return CharacterSelectionResult.InvalidCharacter;
            }
        }

        public bool TrySelectStage(int index)
        {
            if (stageService == null || index < 0 || index >= TemporaryStageCatalog.Count) return false;
            if (!profile.IsStageUnlocked(index))
            {
                statusMessage = PrototypeLocalization.Get("stage.locked", "이전 스테이지를 먼저 클리어하세요");
                return false;
            }
            try
            {
                profile = stageService.Select(index);
                statusMessage = PrototypeLocalization.Get("frontend.status_stage", "임시 스테이지 선택 완료");
                return true;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Temporary stage could not be selected: " + exception.Message, this);
                statusMessage = PrototypeLocalization.Get("frontend.status_stage_save_failed", "임시 스테이지 저장에 실패했습니다");
                return false;
            }
        }



        public void ShowSkins(bool weapons = false) { SelectPage(FrontendPage.Skins); weaponSkinCategory = weapons; skinGroupIndex = 0; skinGroupScroll = skinChoiceScroll = Vector2.zero; }
        public bool TrySelectSkin(string group, string skinId)
        {
            var library = CosmeticSkinLibrary.Load(); var skin = library == null ? null : System.Array.Find(library.Skins, s => s.GroupId == group && s.Id == skinId);
            if (skin == null || saveService == null) return false;
            var previous = profile.GetSelectedSkin(group); profile.SetSelectedSkin(group, skinId);
            try { saveService.Save(profile); statusMessage = SkinText("스킨 저장 완료 · 전투 성능은 변하지 않습니다", "Skin saved · combat statistics are unchanged"); return true; }
            catch (System.Exception error) { profile.SetSelectedSkin(group, previous); statusMessage = SkinText("스킨 저장 실패", "Skin save failed"); Debug.LogWarning(error.Message, this); return false; }
        }
        private string SkinText(string ko, string en) => profile.LanguageIndex == 0 ? ko : en;
        private void DrawSkinPortrait(Rect area, CosmeticSkinProfile skin)
        {
            var template = skin.Template;
            if (FrontendPortraitCatalog.DrawForTemplate(area, template.Id, profile)) return;
            // Character cards and the skin page must show the same masked/composited
            // portrait, including protected equipment pixels and the selected costume.
            var characterIndex = System.Array.IndexOf(new[] { "character.sword", "character.spear", "character.bow", "character.matchlock" }, template.Id);
            var characterPortrait = characterIndex >= 0 ? PlayerPortraitCatalog.Get(characterIndex, profile) :
                template.Id == "character.yiseonggye.mounted" ? PlayerPortraitCatalog.Hero(profile) : null;
            if (characterPortrait != null)
            {
                var source = characterPortrait.rect; var portraitTexture = characterPortrait.texture;
                var scale = Mathf.Min(area.width/source.width, area.height/source.height);
                GUI.DrawTextureWithTexCoords(new Rect(area.center.x-source.width*scale*.5f, area.center.y-source.height*scale*.5f,
                    source.width*scale, source.height*scale), portraitTexture,
                    new Rect(source.x/portraitTexture.width, source.y/portraitTexture.height, source.width/portraitTexture.width, source.height/portraitTexture.height));
                return;
            }
            if (template.Kind == MotionTemplateKind.Weapon)
            {
                if (template.Id.StartsWith("weapon.naval."))
                {
                    var icon = NavalArtCatalog.Icon(template.Id);
                    if (icon != null)
                    {
                        var image = skin.ReplacementFor(icon.texture) ?? icon.texture; var source = icon.rect;
                        var scale = Mathf.Min(area.width / source.width, area.height / source.height);
                        GUI.DrawTextureWithTexCoords(new Rect(area.center.x - source.width * scale / 2, area.center.y - source.height * scale / 2, source.width * scale, source.height * scale), image,
                            new Rect(source.x / image.width, source.y / image.height, source.width / image.width, source.height / image.height));
                        return;
                    }
                }
                foreach (var slot in template.TextureSlots) if (slot.role == "icon.reference")
                { GUI.DrawTexture(area, skin.ReplacementFor(slot.source) ?? slot.source, ScaleMode.ScaleToFit, true); return; }
            }
            if (template.Clips.Count == 0) return; var frame = template.Clips[0].frames[0];
            var texture = skin.ReplacementFor(frame.texture) ?? frame.texture; var previous = GUI.color;
            var rendererName = template.Kind == MotionTemplateKind.MountedCharacter ? "Mounted rider" : template.Kind == MotionTemplateKind.Ship ? "Ship hull" : "Player Motion Silhouette";
            GUI.color *= skin.ColorForRenderer(rendererName);
            var ratio = frame.rect.width / frame.rect.height;
            var height = Mathf.Min(area.height, area.width / ratio); var width = height * ratio;
            GUI.DrawTextureWithTexCoords(new Rect(area.center.x - width / 2, area.center.y - height / 2, width, height), texture,
                new Rect(frame.rect.x / texture.width, frame.rect.y / texture.height, frame.rect.width / texture.width, frame.rect.height / texture.height));
            GUI.color = previous;
        }



        private void ChangeStagePage(int delta)
        {
            stageListPage=Mathf.Clamp(stageListPage+delta,0,(TemporaryStageCatalog.Count-1)/8);
            stagePreviewIndex=stageListPage*8;
        }





        private void OnDestroy() { NationalTreasureArtCatalog.ReleaseTextures(); PlayerPortraitCatalog.Clear(); frontendTheme?.Dispose(); }

        private int[] FindVisibleCollectibles() => collectionCategory == CollectionCategory.Weapons
            ? WeaponCollectionCatalog.Find(collectionQuery, acquiredOnly, profile)
            : CollectibleCatalogFilter.Find(collectionQuery, acquiredOnly, profile);

        private void ChangeCollectionPage(int amount)
        {
            if (visibleCollectibles == null) visibleCollectibles = FindVisibleCollectibles();
            collectionPage = CollectiblePageLayout.ClampPage(collectionPage + amount, visibleCollectibles.Length);
            collectionScroll = Vector2.zero;
            selectedCollectibleIndex = visibleCollectibles.Length == 0 ? -1 : visibleCollectibles[CollectiblePageLayout.StartIndex(collectionPage, visibleCollectibles.Length)];
        }


        private string WeaponCollectionAcquisitionText(string id)
        {
            var character = WeaponCollectionRules.CharacterIndex(id);
            if (character >= 0) return PrototypeLocalization.Format("frontend.weapon_collection_character", "{0} 해금 시 도감에 등록됩니다.", CharacterName(character));
            return PrototypeLocalization.Format("frontend.weapon_collection_progress", "누적 획득 {0}/{1}회", profile.WeaponAcquisitionCount(id), WeaponCollectionRules.RequiredRuns) + "\n" +
                PrototypeLocalization.Get("frontend.weapon_collection_pending", "전투마다 최초 획득·진화 1회 집계 · 강화 제외 · 튜토리얼·테스트 제외");
        }

        private static string GetBonusName(CollectibleBonusKind kind) => CollectionBonusCatalog.StatName(kind);

        private static string GetCollectibleEffect(int index)
        {
            var item = NationalTreasureCatalog.Get(index);
            return GetBonusName((CollectibleBonusKind)item.bonusKind) + " +" + (item.bonus * 100f).ToString("0.#") + "%" +
                   (item.IsSpecial ? "\n" + PrototypeLocalization.Get("collectible.special", "★ 특별 수집품 · 추첨 가중치 1/100") : "");
        }



        private void HandleNumberShortcut(int index)
        {
            if (page == FrontendPage.Stage && stageListPage * 8 + index < TemporaryStageCatalog.Count) stagePreviewIndex = stageListPage * 8 + index;
            else if (page == FrontendPage.Character && !FixedHeroSelection && index < TemporaryCharacterCatalog.Count) characterPreviewIndex = index;
        }

        private void MovePage(int amount)
        {
            var pos = honoursOpen ? 5 : (int)page + ((int)page >= 5 ? 1 : 0);
            int next=(pos+amount+9)%9;
            if (next==5) { SelectPage(FrontendPage.Deploy); honoursOpen=true; }
            else SelectPage((FrontendPage)(next>5 ? next-1 : next));
        }

        private void ActivatePagePrimary()
        {
            if (page == FrontendPage.Deploy) BeginDeployment();
            else if (page == FrontendPage.Character && FixedHeroSelection) SelectPage(FrontendPage.Deploy);
            else if (page == FrontendPage.Character && !FixedHeroSelection)
            {
                if (characterPreviewIndex >= 0 && characterPreviewIndex != profile.SelectedCharacterIndex) TrySelectCharacter(characterPreviewIndex);
            }
            else if (page == FrontendPage.Stage)
            {
                var index = stagePreviewIndex < 0 ? profile.SelectedStageIndex : stagePreviewIndex;
                if (index == profile.SelectedStageIndex) StartRun(); else TrySelectStage(index);
            }
        }

        private void ChangeResolution(int amount)
        {
            if (settingsService == null) return;
            var index = (profile.ResolutionIndex + amount + TemporaryDisplaySettings.ResolutionCount) %
                        TemporaryDisplaySettings.ResolutionCount;
            SaveSettings(() => settingsService.SetResolution(index), "frontend.status_resolution", "해상도 설정 저장 완료");
        }

        private void SetFullScreen(bool value)
        {
            if (settingsService == null) return;
            SaveSettings(() => settingsService.SetFullScreen(value), "frontend.status_screen", "화면 모드 설정 저장 완료");
        }

        private void ChangeVolume(int amount)
        {
            if (settingsService == null) return;
            SaveSettings(() => settingsService.SetMasterVolumeStep(profile.MasterVolumeStep + amount), "frontend.status_volume", "음량 설정 저장 완료");
        }

        private void ChangeLanguage()
        {
            if (settingsService == null) return;
            SaveSettings(() => settingsService.SetLanguage((profile.LanguageIndex + 1) % TemporaryLanguageSettings.Count), "frontend.status_language", "언어 설정 저장 완료");
        }

        private void SetReducedEffects(bool value)
        {
            if (settingsService == null) return;
            SaveSettings(() => settingsService.SetReducedEffects(value), "frontend.status_effects", "효과 감소 설정 저장 완료");
        }

        private void CycleMinimap(int direction=1)
        {
            SaveSettings(()=>settingsService.SetMinimapSize((profile.MinimapSize+direction+3)%3),"frontend.status_effects","미니맵 설정 저장 완료");
        }
        private void SetCombatVisibility(bool faintFields, bool sparseNumbers)
        {
            SaveSettings(() => settingsService.SetCombatVisibility(faintFields, sparseNumbers), "frontend.status_effects", "시각 효과 설정 저장 완료");
        }

        private void SaveSettings(System.Func<ProfileSaveData> apply, string statusKey, string fallback)
        {
            try
            {
                profile = apply();
                PrototypeLocalization.ClearCache();
                statusMessage = PrototypeLocalization.Get(statusKey, fallback);
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Settings could not be saved: " + exception.Message, this);
                statusMessage = PrototypeLocalization.Get("settings.save_failed", "설정 저장 실패 · 다시 시도하세요");
            }
        }

        private static string GetStageTitle(int index) => TemporaryStageCatalog.IsCampaign(index)
            ? PrototypeLocalization.Get(Joseon.Gameplay.Stage.CampaignStageCatalog.Get(index).NameKey, TemporaryStageCatalog.Get(index).Title)
            : PrototypeLocalization.Get(
            index == 1 ? "stage.prototype.tutorial.name" : "stage.prototype.combat.name",
            TemporaryStageCatalog.Get(index).Title);

        private static string GetStageDescription(int index) => TemporaryStageCatalog.IsCampaign(index)
            ? PrototypeLocalization.Get(Joseon.Gameplay.Stage.CampaignStageCatalog.Get(index).DescriptionKey, TemporaryStageCatalog.Get(index).Description) : PrototypeLocalization.Get(
            index == 1 ? "stage.prototype.tutorial.description" : "stage.prototype.combat.description",
            TemporaryStageCatalog.Get(index).Description);
    }
}
