using System.Collections.Generic;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Joseon.Gameplay.Prototype
{
    public sealed partial class CombatPrototypeHud
    {
        private readonly List<string> journal = new List<string>();
        private int journalPage, journalOffset, seenRewards;
        private float discoveryUntil;
        private string discoveryName, discoveryIcon;
        private NationalTreasureDefinition discoveryTreasure;
        private PlayerProgression watched;

        private void Update()
        {
            if (controller == null) return;
            if (watched == null && controller.PlayerProgression != null)
            {
                watched = controller.PlayerProgression;
                watched.ChoiceApplied += AnnounceEvolution;
            }
            if (controller.HasRunResult) return;
            while (seenRewards < controller.RunCollectibles.Count)
            {
                var reward = controller.RunCollectibles[seenRewards++];
                if (!reward.IsNew) continue;
                discoveryTreasure = NationalTreasureCatalog.Get(reward.Index);
                discoveryName = discoveryTreasure.DisplayName;
                discoveryIcon = null;
                discoveryUntil = Time.time + 2.5f;
            }
            if (!controller.IsPaused) { if (journal.Count != 0) journal.Clear(); return; }
            if (PrototypeExitDialog.BlocksInput) return;
            var pad = Gamepad.current;
            if (pad?.buttonEast.wasPressedThisFrame == true) { controller.SetPaused(false); return; }
            if (pad?.buttonWest.wasPressedThisFrame == true) { GetComponent<PrototypeExitDialog>().OpenReturnToMenu(controller.ReturnToFrontend); return; }
            var keys = Keyboard.current;
            if (keys?.tabKey.wasPressedThisFrame == true || pad?.rightShoulder.wasPressedThisFrame == true)
                ChangeJournal((journalPage + 1) % 3);
            if (pad?.leftShoulder.wasPressedThisFrame == true) ChangeJournal((journalPage + 2) % 3);
            if (keys?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true) journalOffset++;
            if (keys?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true) journalOffset--;
        }

        private void AnnounceEvolution(UpgradeChoice choice)
        {
            if (!choice.IsEvolution) return;
            discoveryTreasure = null;
            discoveryName = choice.Evolution.Title;
            discoveryIcon = choice.Evolution.Id.Value == NavalEvolutionRules.EvolutionId
                ? "weapon.naval.flame" : choice.Evolution.EvolvedWeapon.Id.Value;
            discoveryUntil = Time.time + 1.25f;
        }

        private void DrawDiscovery()
        {
            if (Time.time >= discoveryUntil || string.IsNullOrEmpty(discoveryName)) return;
            var remaining = discoveryUntil - Time.time;
            var progress = Mathf.Clamp01((discoveryTreasure == null ? 1.25f : 2.5f) - remaining);
            var width = Mathf.Min(412, Screen.width - 36);
            var box = new Rect((Screen.width - width) / 2, 148 - 10 * Mathf.Clamp01(progress * 5), width, 70);
            var tint = GUI.color;
            GUI.color *= new Color(1, 1, 1, Mathf.Clamp01(remaining * 5));
            var accent = discoveryTreasure == null ? new Color(.48f,.85f,.94f) : FrontendTheme.Brass;
            var unfurl=Persistence.PrototypeAccessibilitySettings.ReducedEffects?1f:Mathf.SmoothStep(0,1,progress*5);
            var sheet=new Rect(box.x,box.y,Mathf.Lerp(74,width,unfurl),box.height);
            var previousPaper=FrontendTheme.OnPaper;
            FrontendTheme.OnPaper=true;
            FrontendTheme.ModalSurface(sheet,accent);
            FrontendTheme.OnPaper=previousPaper;
            for(int i=0;i<2;i++){
                var x=i==0?sheet.x-3:sheet.xMax-4;
                FrontendTheme.Fill(new Rect(x,sheet.y-4,7,sheet.height+8),FrontendTheme.Indigo);
                FrontendTheme.Fill(new Rect(x+2,sheet.y-1,2,sheet.height+2),FrontendTheme.Gold);
            }
            var size = 48 + (Persistence.PrototypeAccessibilitySettings.ReducedEffects?0:9*Mathf.Sin(Mathf.Clamp01(progress*3)*Mathf.PI));
            var icon = new Rect(box.x + 36 - size/2, box.center.y - size/2, size, size);
            if (discoveryTreasure == null) PrototypeItemIcons.Draw(icon, discoveryIcon);
            else
            {
                var art = NationalTreasureArtCatalog.LoadTexture(discoveryTreasure.id);
                if (art != null) GUI.DrawTexture(icon, art, ScaleMode.ScaleToFit);
            }
            var title = discoveryTreasure == null ? HudText("진화 완료","Evolution complete") :
                discoveryTreasure.IsSpecial ? HudText("특별 국보 발견","Rare treasure") : HudText("국보 발견","Treasure found");
            if(unfurl<.99f){GUI.color=tint;return;}
            FrontendTheme.OnPaper=true;
            modalTheme.Text(new Rect(box.x+74, box.y+7, width-88, 21), title, 14, FrontendTheme.Brass, true);
            modalTheme.Text(new Rect(box.x+74, box.y+28, width-88, 38), discoveryName, 18, truncate:true);
            FrontendTheme.OnPaper=previousPaper;
            FrontendTheme.Fill(new Rect(box.x,box.yMax-2,width * Mathf.Min(1,remaining),2),accent);
            GUI.color = tint;
        }

        private void ChangeJournal(int page)
        {
            journal.Clear();
            journalPage = page;
            journalOffset = 0;
        }

        private int ReadyShipParts()
        {
            var count = 0;
            foreach (var id in NavalEvolutionRules.RequiredPassives)
                if (controller.PlayerProgression.Loadout.GetLevel(new ContentId(id)) >= 3) count++;
            return count;
        }

        private string Requirement(ContentId id, int target)
        {
            var p = controller.PlayerProgression;
            return p.ItemName(id) + " " + p.Loadout.GetLevel(id) + "/" + target;
        }

        private void FillJournal()
        {
            journal.Clear();
            var p = controller.PlayerProgression;
            var loadout = p.Loadout;
            if (journalPage == 0)
            {
                var arsenal = controller.PlayerArsenal;
                var health = controller.PlayerHealth;
                journal.Add(HudText("체력","HP") + $"  {health.CurrentHealth:0.#} / {health.MaxHealth:0.#}     " +
                    HudText("피해 감소","Reduction") + $"  {1-health.DamageTakenMultiplier:P0}");
                journal.Add(HudText("공격력","Damage") + $"  ×{arsenal.DamageScale:0.##}     " + HudText("공격 속도","Attack speed") + $"  ×{arsenal.AttackRateScale:0.##}");
                journal.Add(HudText("이동 속도","Speed") + $"  {health.GetComponent<PlayerMotor>().EffectiveMoveSpeed:0.##}     " +
                    HudText("행운","Luck") + $"  ×{p.LuckMultiplier:0.##}");
                journal.Add(HudText("경험치","XP") + $"  ×{p.ExperienceGainMultiplier:0.##}     " + HudText("자력","Pickup") + $"  ×{p.PickupRadiusMultiplier:0.##}");
                foreach (var item in loadout.Weapons) journal.Add(item.DisplayTitle + "   Lv " + item.Level);
                foreach (var item in loadout.Passives)
                {
                    var amount = item.Level * item.Definition.EffectValue;
                    var effect = item.Definition.Id.Value switch
                    {
                        "passive.projectile_speed" => HudText("투사체 속도", "Projectile speed") + $" +{amount * 100:0.#}%",
                        "passive.phoenix" => HudText("남은 부활", "Revives left") + $" {health.RevivalCharges}",
                        "passive.regeneration" => HudText("초당 체력 회복", "HP per second") + $" +{amount:0.#}",
                        _ => string.Empty
                    };
                    journal.Add(item.DisplayTitle + "   Lv " + item.Level + (effect.Length == 0 ? "" : "  ·  " + effect));
                }
                return;
            }
            if (journalPage == 2)
            {
                var rows = controller.GetComponent<PrototypeRunTelemetry>()?.ResultWeaponDamage();
                if (rows != null) foreach (var row in rows)
                {
                    var weapon = controller.PlayerArsenal.DefinitionFor(new ContentId(row.sourceId));
                    journal.Add((weapon == null ? HudText("기타 피해","Other") : weapon.ToUpgradeDefinition().Title) + $"   {row.totalDamage:N0}");
                }
                return;
            }
            if (p.IsNaval)
            {
                journal.Add(p.NavalEvolution.Evolved ? HudText("거북선 개조 완료","Refit complete") :
                    HudText("거북선 개조","Turtle ship") + "   " + ReadyShipParts() + "/5");
                foreach (var id in NavalEvolutionRules.RequiredPassives) journal.Add(Requirement(new ContentId(id),3));
                return;
            }
            foreach (var recipe in p.Recipes)
            {
                if (loadout.HasCompletedEvolution(recipe.Id)) { journal.Add(recipe.Title + HudText(" · 완료"," · Complete")); continue; }
                if (loadout.GetLevel(recipe.SourceWeaponId) == 0) continue;
                var line = recipe.Title + "   ←   " + Requirement(recipe.SourceWeaponId, recipe.RequiredWeaponLevel);
                if (!recipe.RequiredPassiveId.IsEmpty) line += " · " + Requirement(recipe.RequiredPassiveId,recipe.RequiredPassiveLevel);
                if (!recipe.AdditionalRequiredPassiveId.IsEmpty) line += " · " + Requirement(recipe.AdditionalRequiredPassiveId,recipe.AdditionalRequiredPassiveLevel);
                if (!recipe.ConsumedWeaponId.IsEmpty) line += " · " + Requirement(recipe.ConsumedWeaponId,recipe.RequiredConsumedWeaponLevel) + HudText(" 소모"," consumed");
                journal.Add(line);
            }
        }

        private void DrawJournal()
        {
            FrontendTheme.ModalSurface(new Rect(610, 105, 620, 510),FrontendTheme.Brass);
            var tabs = new[] { HudText("능력치 · 장비","Stats & gear"), HudText("진화 조합","Evolutions"), HudText("누적 피해","Damage") };
            for (var i = 0; i < 3; i++)
                if (modalTheme.Button(new Rect(630 + 194*i,128,186,44),tabs[i],selected:journalPage==i)) ChangeJournal(i);
            if (journal.Count == 0) FillJournal();
            const int visible = 7;
            var last = Mathf.Max(0,journal.Count-visible);
            journalOffset = Mathf.Clamp(journalOffset,0,last);
            for (int i = 0; i < visible && journalOffset+i < journal.Count; i++)
            {
                if (i%2==0) FrontendTheme.Fill(new Rect(630,185+i*48,578,47),new Color(.42f,.24f,.09f,.11f));
                int row = i+journalOffset;
                if(journalPage==0 && row<4)
                {
                    int gap = journal[row].IndexOf("     ",System.StringComparison.Ordinal);
                    if (gap>=0)
                    {
                        modalTheme.Text(new Rect(644,187+i*48,274,44),journal[row].Substring(0,gap),17,alignment:TextAnchor.MiddleLeft);
                        modalTheme.Text(new Rect(930,187+i*48,264,44),journal[row].Substring(gap+5),17,alignment:TextAnchor.MiddleLeft);
                        continue;
                    }
                }
                if(journalPage==0 && row>=4)
                {
                    var gear=controller.PlayerProgression.Loadout;
                    int slot=row-4;
                    var item=slot<gear.Weapons.Count ? gear.Weapons[slot] : gear.Passives[slot-gear.Weapons.Count];
                    PrototypeItemIcons.Draw(new Rect(644,191+i*48,34,34),item.IconId);
                    modalTheme.Text(new Rect(694,187+i*48,500,44),journal[row],17,alignment:TextAnchor.MiddleLeft);
                }
                else modalTheme.Text(new Rect(642,187+i*48,556,44),journal[row],17,alignment:TextAnchor.MiddleLeft);
            }
            if (journal.Count==0) modalTheme.Text(new Rect(644,200,540,46),HudText("표시할 기록이 없습니다.","No entries yet."),18);
            modalTheme.Text(new Rect(634,551,420,35),HudText("탭 전환  Tab / LB · RB     스크롤  ↑ ↓","Tab / LB · RB     Scroll  ↑ ↓"),15,FrontendTheme.Muted);
            if (modalTheme.Button(new Rect(1094,545,52,38),"↑",enabled:journalOffset>0)) journalOffset--;
            if (modalTheme.Button(new Rect(1156,545,52,38),"↓",enabled:journalOffset<last)) journalOffset++;
        }

        private string DefeatReason()
        {
            if (controller.FatalSource == PrototypeColdExposure.DamageSourceId) return HudText("저체온증","Hypothermia");
            return controller.FatalImpact switch
            {
                ImpactKind.Sword => HudText("적의 베기","Enemy slash"),
                ImpactKind.Spear => HudText("적의 찌르기","Enemy thrust"),
                ImpactKind.Matchlock => HudText("적의 사격","Enemy shot"),
                ImpactKind.Arrow => HudText("적의 화살","Enemy arrow"),
                ImpactKind.Cannon => HudText("적 함선의 포격","Enemy cannon fire"),
                ImpactKind.Ram => HudText("적 함선 충돌","Enemy ship collision"),
                _ => controller.FatalSource == "enemy.projectile" ? HudText("적 투사체","Enemy projectile") : HudText("적의 공격","Enemy attack")
            };
        }
    }
}
