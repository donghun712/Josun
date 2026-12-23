using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class MotionSkinTemplateBuilder
    {
        public const string Root = "Assets/_Project/Resources/MotionTemplates";
        public const string ExportRoot = "ArtTemplates/MotionSkins";
        private static readonly string[] ids = { "sword", "spear", "bow", "matchlock" };
        private static readonly string[] labels = { "검 병사", "창 병사", "궁수", "조총병" };
        private static readonly List<MotionSkinTemplate> result = new List<MotionSkinTemplate>();

        [MenuItem("Joseon/Cosmetics/Build Motion Skin Templates")]
        public static void BuildFromCommandLine()
        {
            result.Clear(); Folder(Root); Folder(Root + "/GeneratedReferences");
            for (var i = 0; i < 4; i++)
            {
                var definition = TemporaryCharacterCatalog.Get(i);
                var walk = PlayerAnimationCatalog.Walk(i);
                var side = Resources.LoadAll<Sprite>(definition.SideWalkResourcePath);
                var attack = PlayerAnimationCatalog.Attack((WeaponBehaviourType)i);
                var clips = Humanoid(walk, side, attack, 6, 8, 6, false);
                Add("character." + ids[i], labels[i], MotionTemplateKind.Character, "", "PlayerSpriteFacingVisual", clips,
                    "정면과 후면 걷기 6프레임, 측면 8프레임, 공격 각 방향 6프레임. 측면 좌향은 미러링. 모션 및 피격 판정은 기존 캐릭터를 사용합니다.");
                Mounted("character." + ids[i] + ".mounted", labels[i] + " 승마", MountedAnimationCatalog.Get(i));
            }
            Mounted("character.yiseonggye.mounted", "이성계 승마", MountedAnimationCatalog.GetResource("MountedMotion/Mounted_YiSeongGye_v4"));
            Ship("character.yisunsin.panok", "이순신 판옥선", false, false, false);
            Ship("character.yisunsin.turtle", "이순신 거북선", true, false, false);
            Ship("enemy.ship.sekibune", "일본 소형 전투선", false, true, false);
            Ship("enemy.ship.atakebune", "일본 지휘선", false, true, true);
            foreach (var type in Enumerable.Range(0, 6))
            {
                var sources = EnemyAnimationCatalog.Sources((EnemyBehaviourType)type, type == 3);
                var clips = new List<CosmeticMotionClip>();
                for (var d = 0; d < 3; d++)
                {
                    var name = new[] { "front", "side", "back" }[d];
                    var frames = Sequence(sources, "attack" + name + "_", 6);
                    clips.Add(Clip("idle." + name, CosmeticMotionState.Idle, name, new[] { frames[0] }, 1));
                    clips.Add(Clip("attack." + name, CosmeticMotionState.Attack, name, frames, .36f));
                    var walking = Resources.LoadAll<Sprite>(EnemyAnimationCatalog.WalkPath(EnemyAnimationCatalog.Path((EnemyBehaviourType)type, type == 3)));
                    if (walking.Length == 18) clips.Add(Clip("walk." + name, CosmeticMotionState.Walk, name, Sequence(walking, "walk" + name + "_", 6), .8f));
                }
                Add("enemy." + EnemyAnimationCatalog.Names[type].ToLowerInvariant(), "적 " + new[] { "검병", "창병", "궁병", "지휘관", "돌격병", "연사 궁병" }[type],
                    MotionTemplateKind.Enemy, "", "EnemySpriteAnimation", clips.ToArray(), "각 방향 보행/공격 6프레임. 실제 이동 거리 기반 보행보다 예고·타격·복귀가 우선하며 판정은 변경하지 않습니다.");
            }
            TutorialEnemy("enemy.wihwado.pursuer", "위화도 명나라 추격병", "EnemyMotion/Enemy_WihwadoPursuer_v1", "enemy.infantry");
            TutorialEnemy("enemy.wihwado.blocker", "위화도 고려 방해 병력", "EnemyMotion/Enemy_WihwadoBlocker_v1", "enemy.infantry");
            var activeIds = new HashSet<string>(Enumerable.Range(0, WeaponCollectionCatalog.Count).Select(i => WeaponCollectionCatalog.Get(i).id));
            var weapons = AssetDatabase.FindAssets("t:WeaponData", new[] { "Assets/_Project/Data" })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w => activeIds.Contains(w.Id.Value) || w.Id.Value.StartsWith("weapon.naval.")).OrderBy(w => w.Id.Value).ToArray();
            foreach (var weapon in weapons) Weapon(weapon);
            var catalog = Asset<MotionSkinTemplateCatalog>(Root + "/Catalog.asset"); catalog.Configure(result.ToArray()); catalog.Validate();
            Folder(Root + "/Defaults");
            foreach (var template in result)
            {
                var profile = Asset<CosmeticSkinProfile>(Root + "/Defaults/" + template.Id.Replace('.', '_') + ".asset");
                profile.Configure(template, Array.Empty<CosmeticTextureReplacement>());
                profile.Validate(); EditorUtility.SetDirty(profile);
            }
            EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets();
            CosmeticSkinLibraryBuilder.BuildDefaults(catalog);
            Export(catalog);
            Debug.Log("Motion/skin templates created: " + result.Count + " entries; original artwork, gameplay definitions and animations preserved.");
        }

        private static CosmeticMotionClip[] Humanoid(Sprite[] walk, Sprite[] side, Sprite[] attack, int walkCount, int sideCount, int attackCount, bool mounted)
        {
            var clips = new List<CosmeticMotionClip>();
            for (var d = 0; d < 3; d++)
            {
                var direction = new[] { "front", "side", "back" }[d];
                var gait = Sequence(d == 1 ? side : walk, "walk" + direction + "_", d == 1 ? sideCount : walkCount);
                clips.Add(Clip("idle." + direction, CosmeticMotionState.Idle, direction, new[] { gait[0] }, 1));
                clips.Add(Clip("walk." + direction, CosmeticMotionState.Walk, direction, gait, .8f));
                clips.Add(Clip("attack." + direction, CosmeticMotionState.Attack, direction,
                    Sequence(attack, "attack" + direction + "_", attackCount), mounted ? .44f : .36f));
            }
            return clips.ToArray();
        }
        private static void Mounted(string id, string label, MountedAnimationCatalog.Clip data)
        {
            var walk = data.Walk.SelectMany(a => a).ToArray(); var attack = data.Attack.SelectMany(a => a).ToArray();
            Add(id, label, MotionTemplateKind.MountedCharacter, "", "MountedSoldierVisual",
                Humanoid(walk, walk, attack, 8, 8, 8, true), "승마 각 방향 걷기와 공격 8프레임. 안장과 발굽 기준점은 원본 Metrics를 그대로 사용합니다.");
        }
        private static void Ship(string id, string label, bool turtle, bool enemy, bool commander)
        {
            var clips = new List<CosmeticMotionClip>();
            for (var d = 0; d < 4; d++)
            {
                var direction = new[] { "front", "right", "back", "left" }[d];
                var sprite = enemy ? NavalArtCatalog.EnemyHull(commander, d) : NavalArtCatalog.Hull(turtle, d);
                clips.Add(Clip("idle." + direction, CosmeticMotionState.Idle, direction, new[] { sprite }, 1));
                clips.Add(Clip("move." + direction, CosmeticMotionState.Walk, direction, new[] { sprite }, 1));
            }
            Add(id, label, enemy ? MotionTemplateKind.Enemy : MotionTemplateKind.Ship, "", "NavalShipVisual", clips.ToArray(),
                "4방향 선체. 노는 없습니다. 선체 방향 전환과 항적은 기존 드라이버를 공유하며 선체 길이와 충돌 반경은 변경하지 않습니다.");
        }
        private static void Weapon(WeaponData data)
        {
            var type = data.Behaviour;
            var naval = type >= WeaponBehaviourType.NavalCannon && type <= WeaponBehaviourType.NavalMouthFlame;
            var shared = (int)type < 4 ? "character." + ids[(int)type] : naval ? "character.yisunsin.panok" : "";
            var clips = new List<CosmeticMotionClip>();
            if ((int)type < 7)
                for (var d = 0; d < 3; d++)
                {
                    var direction = new[] { "front", "side", "back" }[d];
                    clips.Add(Clip("attack." + direction, CosmeticMotionState.Attack, direction,
                        Sequence(PlayerAnimationCatalog.Attack(type), "attack" + direction + "_", 6), .36f));
                }
            if ((int)type < 4)
            {
                var foot = result.Single(t => t.Id == "character." + ids[(int)type]);
                foreach (var c in foot.Clips.Where(c => c.state != CosmeticMotionState.Attack)) clips.Add(c);
                foreach (var c in result.Single(t => t.Id == foot.Id + ".mounted").Clips) clips.Add(ContextClip("mounted.", c));
                if (type == WeaponBehaviourType.SwordArc)
                    foreach (var c in result.Single(t => t.Id == "character.yiseonggye.mounted").Clips) clips.Add(ContextClip("yiseonggye.", c));
            }
            var extra = new List<CosmeticTextureSlot>();
            if (HistoricalItemIconCatalog.TryGetPath(data.Id.Value, out var path))
            {
                var icon = Resources.Load<Texture2D>(path);
                if (icon != null) extra.Add(Slot(icon, "icon.reference"));
            }
            if (type == WeaponBehaviourType.SingijeonRocket)
            {
                // Hwacha's cart is its UI reference; skin authors still need the flying rocket atlas.
                var rocket = Resources.Load<Texture2D>("PrototypeArt/ItemIcons_v2/Singijeon_v1");
                if (rocket != null && !extra.Any(slot => slot.source == rocket)) extra.Add(Slot(rocket, "projectile.sprite"));
            }
            if (data.Id.Value.StartsWith("weapon.naval."))
            {
                var icon = NavalArtCatalog.Icon(data.Id.Value);
                if (icon != null) extra.Add(Slot(icon.texture, "icon.reference"));
            }
            if (data.Id.Value == "weapon.sword.evolved") extra.Add(Slot(SaingeomSkinCatalog.Sword.texture, "held.sprite"));
            if (data.Id.Value == "weapon.sword.long") extra.Add(Slot(PlayerSpriteFacingVisual.LongSwordSprite.texture, "held.sprite"));
            if (type == WeaponBehaviourType.OrbitCoins) extra.Add(Slot(Resources.Load<Sprite>("PrototypeArt/Weapon_SpiritFlame_v1").texture, "effect.sprite"));
            if (data.Id.Value == "weapon.shield.evolved") extra.Add(Slot(Resources.Load<Sprite>("PrototypeArt/Weapon_DokkaebiShield_v1").texture, "effect.sprite"));
            if (type == WeaponBehaviourType.BowProjectile || type == WeaponBehaviourType.NavalArchers)
                extra.Add(GeneratedSlot("ArrowFriendly", RangedProjectileArt.Arrow(false).texture, "projectile.sprite"));
            if (type == WeaponBehaviourType.FireArea || naval)
                extra.Add(GeneratedSlot("Flame", WeaponEffectVisual.FlameSprite.texture, "effect.sprite"));
            if (data.Id.Value == "weapon.jujakung") extra.Add(GeneratedSlot("Flame", WeaponEffectVisual.FlameSprite.texture, "effect.sprite"));
            if (type == WeaponBehaviourType.FireArea || type == WeaponBehaviourType.ThrownExplosion || type == WeaponBehaviourType.MatchlockShot || naval || type == WeaponBehaviourType.RoyalAura)
                extra.Add(GeneratedSlot("Disc", WeaponEffectVisual.DiscSprite.texture, "effect.sprite"));
            if (type == WeaponBehaviourType.RoyalAura)
            {
                var emblem = Resources.Load<Texture2D>("PrototypeArt/ItemIcons_v2/KingsAura_v1");
                if (emblem != null && !extra.Any(slot => slot.source == emblem)) extra.Add(Slot(emblem, "effect.emblem"));
            }
            if (type == WeaponBehaviourType.NavalCannon || type == WeaponBehaviourType.NavalScatter)
            {
                var reference = new GameObject("Transient template projectile reference") { hideFlags = HideFlags.HideAndDontSave };
                try { var renderer = reference.AddComponent<SpriteRenderer>(); NavalProjectileArt.Apply(renderer, false, 1); extra.Add(GeneratedSlot("IronBall", renderer.sprite.texture, "projectile.sprite")); }
                finally { UnityEngine.Object.DestroyImmediate(reference); }
            }
            Add(data.Id.Value, data.ToUpgradeDefinition().Title, MotionTemplateKind.Weapon, shared, Driver(type, data.Id.Value), clips.ToArray(),
                "외형과 이펙트의 색상 및 텍스처만 교체합니다. 공격 범위, 탄도, 피해, 발사 수, 지속시간, 진화 조건은 원본 무기 데이터에서 결정됩니다. 보조 무기는 시작 무기의 몸체 공격 모션을 바꾸지 않습니다.", extra,
                Prefixes(type, data.Id.Value), new[] { new CosmeticEffectTrack { name = "weapon.visual", states = EffectStates(type, data.Id.Value),
                    reuseRule = "Reuse existing driver and event timing. RGB/texture substitutions only; visual geometry and gameplay are not reauthored by skins." } });
        }
        private static CosmeticMotionClip ContextClip(string prefix, CosmeticMotionClip source) => new CosmeticMotionClip {
            id = prefix + source.id, state = source.state, direction = source.direction, mirrorForLeft = source.mirrorForLeft,
            loop = source.loop, previewSeconds = source.previewSeconds, phaseLayout = source.phaseLayout, frames = source.frames };
        private static void TutorialEnemy(string id, string label, string resource, string shared)
        {
            var clips = new List<CosmeticMotionClip>(); var sources = Resources.LoadAll<Sprite>(resource);
            foreach (var direction in new[] { "front", "side", "back" })
            {
                var frames = Sequence(sources, "attack" + direction + "_", 6);
                clips.Add(Clip("idle." + direction, CosmeticMotionState.Idle, direction, new[] { frames[0] }, 1));
                clips.Add(Clip("attack." + direction, CosmeticMotionState.Attack, direction, frames, .36f));
                var walking = Resources.LoadAll<Sprite>(EnemyAnimationCatalog.WalkPath(resource));
                if (walking.Length == 18) clips.Add(Clip("walk." + direction, CosmeticMotionState.Walk, direction, Sequence(walking, "walk" + direction + "_", 6), .8f));
            }
            Add(id, label, MotionTemplateKind.Enemy, shared, "EnemySpriteAnimation", clips.ToArray(),
                "튜토리얼 병력의 기존 외형과 공격 6프레임. 해당 병력의 진영·갑옷 구분을 유지하며 공유된 공격/이동 타이밍은 바꾸지 않습니다.");
        }
        private static string EffectStates(WeaponBehaviourType type, string id)
        {
            if (id == "weapon.sword.evolved") return "two shared slashes -> blue wave; next two shared slashes -> sequential sky lightning; repeat alternation";
            if (id == "weapon.sword.long") return "shared sword anticipation -> first slash -> second slash -> recovery";
            if (id == "weapon.jujakung") return "shared bow release -> piercing fire arrow -> fading ground trail";
            return type switch {
                WeaponBehaviourType.SwordArc => "anticipation -> white slash -> recovery",
                WeaponBehaviourType.SpearThrust => "anticipation -> shaft/head thrust -> recovery",
                WeaponBehaviourType.BowProjectile => "draw -> release -> projectile travel -> recycle",
                WeaponBehaviourType.MatchlockShot => "aim -> muzzle flash/recoil -> visible bullet -> recycle",
                WeaponBehaviourType.OrbitCoins => "appear -> orbit -> disappear; evolved projectile interception keeps the same geometry",
                WeaponBehaviourType.FireArea => "activate -> ground flame/poison pulses -> fade",
                WeaponBehaviourType.ThrownExplosion => "throw -> landing -> expanding explosion -> fade",
                WeaponBehaviourType.RegeneratingShield => "regenerate -> hold one shield -> break -> cooldown; evolved break knockback stays unchanged",
                WeaponBehaviourType.RoyalAura => "faint dragon motif -> timed radial damage; evolved motif fills range -> periodic slight repulsion; no body attack animation",
                WeaponBehaviourType.SingijeonRocket => "rocket travel -> impact -> blast fade; same hitbox for skins",
                WeaponBehaviourType.RoyalSeal => "ground marker -> falling seal -> damage / slow -> fade",
                WeaponBehaviourType.NavalCannon => "battery muzzle/recoil -> iron ball -> impact or splash -> recycle",
                WeaponBehaviourType.NavalArchers => "battery fan volley -> arrow travel -> recycle",
                WeaponBehaviourType.NavalScatter => "scatter shot -> travel -> hit -> recycle",
                _ => "periodic mouth breath -> four existing ticks -> stop -> cooldown"
            };
        }
        private static string Driver(WeaponBehaviourType type, string id)
        {
            if (id == "weapon.sword.evolved") return "MeleeArcWeapon + SaingeomSpecialStrike";
            return type switch {
                WeaponBehaviourType.SwordArc => "MeleeArcWeapon + MeleeWeaponEffectVisual",
                WeaponBehaviourType.SpearThrust => "LinearMeleeWeapon + MeleeWeaponEffectVisual",
                WeaponBehaviourType.BowProjectile => "BowProjectileWeapon + ArrowProjectile + FireTrailField",
                WeaponBehaviourType.MatchlockShot => "MatchlockWeapon + MatchlockShotVisual",
                WeaponBehaviourType.OrbitCoins => "OrbitCoinWeapon",
                WeaponBehaviourType.FireArea => "AreaWeapon + TimedWeaponArea + WeaponEffectVisual",
                WeaponBehaviourType.ThrownExplosion => "AreaWeapon + TimedWeaponArea + WeaponEffectVisual",
                WeaponBehaviourType.RegeneratingShield => "RegeneratingShieldWeapon",
                WeaponBehaviourType.RoyalAura => "RoyalAuraWeapon",
                WeaponBehaviourType.SingijeonRocket => "JoseonRelicWeapon",
                WeaponBehaviourType.RoyalSeal => "JoseonRelicWeapon",
                _ => "NavalWeapon + NavalProjectile + NavalCombatEffects"
            };
        }
        private static string[] Prefixes(WeaponBehaviourType type, string id)
        {
            if (id == "weapon.jujakung") return new[] { "Fire path", "Path flame ", "Arrow (Pooled)" };
            if (id == "weapon.sword.evolved") return new[] { "Blue blade wave", "Icy blade core", "Blue falling lightning", "Lightning white-blue core", "Saingeom constellation glint" };
            return type switch {
                WeaponBehaviourType.SwordArc => new[] { "Melee colored stroke", "Melee bright core" },
                WeaponBehaviourType.SpearThrust => new[] { "Melee colored stroke", "Melee bright core", "Steel spearhead" },
                WeaponBehaviourType.FireArea => new[] { "Damage area glow", "Damage area boundary", "Flame " },
                WeaponBehaviourType.ThrownExplosion => new[] { "Travelling bomb", "Damage area glow", "Damage area boundary", "Explosion spark ", "Explosion smoke " },
                WeaponBehaviourType.OrbitCoins => new[] { "Temporary Spirit Flame ", "Spirit Flame Glow" },
                WeaponBehaviourType.MatchlockShot => new[] { "Shot dark outline", "Shot golden tracer", "Lead ball dark rim", "Bright matchlock bullet", "Lead ball glint", "Muzzle flash" },
                WeaponBehaviourType.RegeneratingShield => new[] { "Single regenerating shield", "Shield charge badge", "Faint dokkaebi shield motif" },
                WeaponBehaviourType.RoyalAura => new[] { "Royal Aura boundary", "Royal Aura field", "Royal Aura emblem" },
                WeaponBehaviourType.SingijeonRocket => new[] { "Relic icon", "Relic impact / projectile" },
                WeaponBehaviourType.RoyalSeal => new[] { "Relic icon", "Relic impact / projectile" },
                WeaponBehaviourType.NavalMouthFlame => new[] { "Mouth flame ", "Translucent mouth-connected flame cone" },
                WeaponBehaviourType.NavalCannon => new[] { "Naval projectile", "Short iron-shot motion streak", "Brief white core", "Gunpowder flash", "Gunpowder smoke ", "Short bronze cannon recoil", "Impact/splash ring", "Wood/iron fragment " },
                WeaponBehaviourType.NavalScatter => new[] { "Naval projectile" },
                _ => Array.Empty<string>()
            };
        }
        public static CosmeticMotionClip Clip(string id, CosmeticMotionState state, string direction, Sprite[] sources, float seconds)
        {
            var frames = sources.Select((s, i) => Frame(s, state == CosmeticMotionState.Attack
                ? (i < 3 ? i * .04f : .12f + (i - 3) * ((seconds - .12f) / (sources.Length - 3))) / seconds
                : i / (float)sources.Length)).ToArray();
            return new CosmeticMotionClip { id = id, state = state, direction = direction, mirrorForLeft = direction == "side",
                loop = state == CosmeticMotionState.Walk, previewSeconds = seconds, frames = frames,
                phaseLayout = state == CosmeticMotionState.Attack ? "0..2 anticipation; 3 contact pose; remaining recovery. Preview only; actual combat events stay in the existing runtime." : "Original distance-driven gait / fixed directional pose" };
        }
        private static CosmeticFrameTemplate Frame(Sprite s, float time)
        {
            if (s == null) throw new InvalidOperationException("Missing source motion sprite.");
            var f = new CosmeticFrameTemplate { name = s.name, texture = s.texture, rect = s.rect, pivotPixels = s.pivot, pixelsPerUnit = s.pixelsPerUnit, normalizedTime = time };
            var pose = SaingeomSkinCatalog.Get(s);
            if (pose != null && pose.bladeLength > 0 && pose.direction.sqrMagnitude > .001f)
            { f.hasWeaponSocket = true; f.weaponGripPixels = pose.guard; f.weaponForward = pose.direction; f.weaponLengthPixels = pose.bladeLength; }
            // Metrics exist for authored body sheets; ships/static references use the original pivot/PPU.
            if (Resources.Load<TextAsset>((s.texture.name.StartsWith("Enemy_") ? "EnemyMotion/" : "PlayerMotion/") + s.texture.name + "_Metrics") != null)
                f.bodyHeightPixels = PlayerAnimationCatalog.BodyPixels(s);
            return f;
        }
        private static Sprite[] Sequence(Sprite[] sources, string prefix, int count)
        {
            var result = new Sprite[count];
            for (var i = 0; i < count; i++) result[i] = sources.Single(s => s.name == prefix + i);
            return result;
        }
        private static CosmeticTextureSlot Slot(Texture2D texture, string role) => new CosmeticTextureSlot { source = texture, runtimeTextureName = texture.name, role = role };
        private static CosmeticTextureSlot GeneratedSlot(string key, Texture2D original, string role)
        {
            var path = Root + "/GeneratedReferences/MotionReference_" + key + ".png";
            if (!File.Exists(path))
            {
                // Exact readback of an existing code-native sprite, not new artwork.
                var rt = RenderTexture.GetTemporary(original.width, original.height, 0, RenderTextureFormat.ARGB32);
                var previous = RenderTexture.active; var copy = new Texture2D(original.width, original.height, TextureFormat.RGBA32, false);
                try { Graphics.Blit(original, rt); RenderTexture.active = rt; copy.ReadPixels(new Rect(0, 0, original.width, original.height), 0, 0); copy.Apply(); File.WriteAllBytes(path, copy.EncodeToPNG()); }
                finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.DestroyImmediate(copy); }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.isReadable = true; importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Point; importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            return new CosmeticTextureSlot { source = AssetDatabase.LoadAssetAtPath<Texture2D>(path),
                runtimeTextureName = string.IsNullOrEmpty(original.name) ? "$weapon." + key.ToLowerInvariant() : original.name, role = role };
        }
        private static void Add(string id, string label, MotionTemplateKind kind, string shared, string driver, CosmeticMotionClip[] clips, string note,
            List<CosmeticTextureSlot> extra = null, string[] prefixes = null, CosmeticEffectTrack[] effects = null)
        {
            var slots = clips.SelectMany(c => c.frames).Select(f => f.texture).Distinct().Select(t => Slot(t, "motion.atlas")).ToList();
            if (extra != null) slots.AddRange(extra);
            var template = Asset<MotionSkinTemplate>(Root + "/" + id.Replace('.', '_') + ".asset");
            template.Configure(id, label, kind, shared, driver, note, clips, slots.ToArray(), prefixes ?? new[] { "Player Motion Silhouette", "Player Moving Attack Legs", "Mounted rider", "Mounted continuous horse gait", "Ship hull", "Ship turn blend", "Enemy Motion Silhouette" }, effects);
            template.Validate(); EditorUtility.SetDirty(template); result.Add(template);
        }
        private static void Folder(string path)
        { if (AssetDatabase.IsValidFolder(path)) return; Folder(Path.GetDirectoryName(path).Replace('\\', '/')); AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path)); }
        private static T Asset<T>(string path) where T : ScriptableObject
        { var asset = AssetDatabase.LoadAssetAtPath<T>(path); if (asset == null) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); } return asset; }

        [Serializable] private sealed class ExportFrame { public string name, sourceImage; public Rect rect; public Vector2 pivotPixels; public float ppu, normalizedTime, bodyHeightPixels; public bool hasWeaponSocket; public Vector2 weaponGripPixels, weaponForward; public float weaponLengthPixels; }
        [Serializable] private sealed class ExportClip { public string id, state, direction, phaseLayout; public bool mirrorForLeft, loop; public float previewSeconds; public ExportFrame[] frames; }
        [Serializable] private sealed class ExportSlot { public string sourceImage, runtimeTextureName, role; }
        [Serializable] private sealed class ExportTemplate { public string id, name, kind, sharedMotionId, playbackDriver, applicationNote; public bool cosmeticOnly = true; public ExportClip[] clips; public CosmeticEffectTrack[] effectTracks; public ExportSlot[] textureSlots; public string[] referenceImages, anchorMetadata, tintRendererPrefixes; }
        [Serializable] private sealed class ExportIndex { public int schemaVersion = 1; public string[] templateIds; public string rule = "Cosmetic only. Keep frame names, rectangles, pivots, alpha masks and body anchors. Never modify gameplay data or collider/attack geometry."; }
        private static string ExportImage(Texture2D source)
        {
            var path = AssetDatabase.GetAssetPath(source);
            var name = Path.GetFileName(path); var destination = ExportRoot + "/References/" + name;
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) throw new InvalidOperationException("Nonpersistent template texture: " + source.name);
            File.Copy(path, destination, true); return "References/" + name;
        }
        public static void Export(MotionSkinTemplateCatalog catalog)
        {
            Directory.CreateDirectory(ExportRoot + "/References"); Directory.CreateDirectory(ExportRoot + "/Definitions");
            foreach (var t in catalog.Templates)
            {
                var dto = new ExportTemplate { id = t.Id, name = t.DisplayName, kind = t.Kind.ToString(), sharedMotionId = t.SharedMotionId,
                    playbackDriver = t.PlaybackDriver, applicationNote = t.ApplicationNote, tintRendererPrefixes = t.TintRendererPrefixes.ToArray(),
                    effectTracks = t.EffectTracks.ToArray(), anchorMetadata = ExportMetadata(t),
                    textureSlots = t.TextureSlots.Select(s => new ExportSlot { sourceImage = ExportImage(s.source), runtimeTextureName = s.runtimeTextureName, role = s.role }).ToArray(),
                    referenceImages = t.TextureSlots.Select(s => ExportImage(s.source)).Distinct().ToArray(),
                    clips = t.Clips.Select(c => new ExportClip { id = c.id, state = c.state.ToString(), direction = c.direction, phaseLayout = c.phaseLayout, mirrorForLeft = c.mirrorForLeft,
                        loop = c.loop, previewSeconds = c.previewSeconds, frames = c.frames.Select(f => new ExportFrame { name = f.name, sourceImage = ExportImage(f.texture), rect = f.rect,
                            pivotPixels = f.pivotPixels, ppu = f.pixelsPerUnit, normalizedTime = f.normalizedTime, bodyHeightPixels = f.bodyHeightPixels,
                            hasWeaponSocket = f.hasWeaponSocket, weaponGripPixels = f.weaponGripPixels, weaponForward = f.weaponForward, weaponLengthPixels = f.weaponLengthPixels }).ToArray() }).ToArray() };
                File.WriteAllText(ExportRoot + "/Definitions/" + t.Id + ".json", JsonUtility.ToJson(dto, true));
            }
            File.WriteAllText(ExportRoot + "/catalog.json", JsonUtility.ToJson(new ExportIndex { templateIds = catalog.Templates.Select(t => t.Id).ToArray() }, true));
        }
        private static string[] ExportMetadata(MotionSkinTemplate t)
        {
            var files = new HashSet<string>();
            foreach (var slot in t.TextureSlots)
            {
                var path = AssetDatabase.GetAssetPath(slot.source);
                var metrics = Path.ChangeExtension(path, null) + "_Metrics.json";
                var socket = "Assets/_Project/Resources/Saingeom/" + slot.source.name + ".json";
                foreach (var file in new[] { metrics, socket }) if (File.Exists(file))
                {
                    var destination = "References/" + Path.GetFileName(file);
                    File.Copy(file, ExportRoot + "/" + destination, true); files.Add(destination);
                }
            }
            return files.OrderBy(p => p).ToArray();
        }
    }
}
