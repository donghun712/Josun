using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Joseon.Gameplay.Prototype
{
    public sealed partial class PrototypeFrontendController
    {
        private int padIndex;
        private bool padActive;

        private bool HandlePad(Gamepad pad)
        {
            if (Mouse.current?.delta.ReadValue().sqrMagnitude > 0) padActive = false;
            if (pad == null) return false;
            if(pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame)return false;
            var x=pad.dpad.right.wasPressedThisFrame||pad.leftStick.right.wasPressedThisFrame?1:
                pad.dpad.left.wasPressedThisFrame||pad.leftStick.left.wasPressedThisFrame?-1:0;
            var y=pad.dpad.down.wasPressedThisFrame||pad.leftStick.down.wasPressedThisFrame?1:
                pad.dpad.up.wasPressedThisFrame||pad.leftStick.up.wasPressedThisFrame?-1:0;
            return NavigateItems(x,y,pad.buttonSouth.wasPressedThisFrame,pad.buttonWest.wasPressedThisFrame,pad.buttonNorth.wasPressedThisFrame,false);
        }
        private bool keyboardFocus;
        private bool NavigateItems(int horizontal,int vertical,bool confirm,bool alternate,bool filter,bool keys)
        {
            if(horizontal==0&&vertical==0&&!confirm&&!alternate&&!filter)return false;
            keyboardFocus=keys;padActive=true;statusMessage=string.Empty;
            if((horizontal!=0||vertical!=0) && NavigateRoster(horizontal,vertical))return true;
            switch (page)
            {
                case FrontendPage.Training:
                    balanceCharacterIndex = Mathf.Clamp(balanceCharacterIndex + horizontal,0,3);
                    if (confirm || alternate) StartBalanceTest(alternate ? 0 : balanceCharacterIndex,alternate);
                    break;
                case FrontendPage.Upgrade:
                    padIndex = Mathf.Clamp(padIndex + horizontal + vertical*4,0,AccountUpgradeCatalog.Count-1);
                    if (confirm) TryPurchase((AccountUpgradeType)padIndex);
                    break;
                case FrontendPage.Settings:
                    padIndex=(padIndex+vertical+14)%14;
                    if(horizontal!=0||confirm) AdjustSetting(padIndex,horizontal==0?1:horizontal,confirm);
                    break;
                case FrontendPage.Collection:
                    if (alternate) ShowCollection(collectionCategory == CollectionCategory.Weapons ?
                        CollectionCategory.NationalTreasures : CollectionCategory.Weapons);
                    if (filter)
                    {
                        acquiredOnly = !acquiredOnly;
                        visibleCollectibles = null;
                        ChangeCollectionPage(-collectionPage);
                    }
                    visibleCollectibles ??= FindVisibleCollectibles();
                    if (visibleCollectibles.Length == 0) break;
                    int current = System.Array.IndexOf(visibleCollectibles,selectedCollectibleIndex);
                    int position = Mathf.Clamp(current + horizontal + vertical*CollectiblePageLayout.Columns,0,visibleCollectibles.Length-1);
                    selectedCollectibleIndex = visibleCollectibles[position];
                    collectionPage = position/CollectiblePageLayout.PageSize;
                    collectionScroll = Vector2.zero;
                    break;
                case FrontendPage.Skins:
                    if (alternate) ShowSkins(!weaponSkinCategory);
                    var library = CosmeticSkinLibrary.Load();
                    if (library == null) break;
                    var groups = System.Array.FindAll(library.Skins, s => s != null && s.IsDefault &&
                        s.GroupId.StartsWith(weaponSkinCategory ? "weapon." : "character."));
                    if (groups.Length == 0) break;
                    skinGroupIndex = Mathf.Clamp(skinGroupIndex+vertical,0,groups.Length-1);
                    skinGroupScroll.y = Mathf.Max(0,skinGroupIndex*48-374);
                    var group = groups[skinGroupIndex].GroupId;
                    var choices = library.ForGroup(group);
                    if (alternate || vertical != 0) padIndex = 0;
                    padIndex = Mathf.Clamp(padIndex+horizontal,0,choices.Length-1);
                    skinChoiceScroll.y = Mathf.Max(0,padIndex*55-194);
                    if (confirm) TrySelectSkin(group,choices[padIndex].Id);
                    break;
                default: return false;
            }
            return true;
        }

        private string PadHelp() => keyboardFocus ? (page switch
        {
            FrontendPage.Settings=>T("↑ ↓ 항목   ← → 변경   Enter 확인   Q / E 메뉴","↑ ↓ Select   ← → Adjust   Enter Confirm   Q / E Menu"),
            FrontendPage.Collection=>T("방향키 이동   X 분류   Y 수집 필터   Esc 뒤로","Arrows Move   X Category   Y Filter   Esc Back"),
            FrontendPage.Training=>T("← → 장수   Enter 육상   X 해상","← → Warrior   Enter Land   X Sea"),
            FrontendPage.Skins=>T("↑ ↓ 장비   ← → 외형   X 분류   Enter 적용","↑ ↓ Group   ← → Skin   X Category   Enter Apply"),
            _=>T("방향키 이동   Enter 선택   Q / E 메뉴   Esc 뒤로","Arrows Move   Enter Select   Q / E Menu   Esc Back")
        }) : page switch
        {
            FrontendPage.Skins => T("↑ ↓ 장비   ← → 외형   X 분류   A 적용","↑ ↓ Group   ← → Skin   X Category   A Apply"),
            FrontendPage.Collection => T("방향키 이동   X 분류   Y 수집 필터","D-pad Move   X Category   Y Filter"),
            FrontendPage.Settings => T("↑ ↓ 항목   ← → 변경","↑ ↓ Select   ← → Change"),
            FrontendPage.Training => T("← → 장수   A 육상   X 해상","← → Warrior   A Land   X Sea"),
            _ => T("LB / RB 메뉴   방향키 이동   A 선택   B 뒤로","LB / RB Menu   D-pad Move   A Select   B Back")
        };
    }
}
