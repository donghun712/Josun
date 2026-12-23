using System;
using System.IO;
using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using Object = UnityEngine.Object;

namespace Joseon.Editor
{
    public static class WihwadoTutorialRevisionBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private const string Art = "Assets/_Project/Resources/";
        public const string HeroAtlas = "MountedMotion/Mounted_YiSeongGye_v4";
        public const string SingleSword = "PrototypeArt/Weapon_Ssangryonggeom_Single_v1";

        public static void ApplyFromCommandLine()
        {
            MountedMotionRevisionBuilder.Import(Art + HeroAtlas + ".png", true);
            foreach (var name in new[] { "Pursuer", "Blocker" })
                PlayerMotionAssetBuilder.Import(Art + "EnemyMotion/Enemy_Wihwado" + name + "_v1.png", 3, false, false, true);
            ImportSword();
            SwordEvolutionBranchRevisionBuilder.ApplyData();
            ApplyData();
            MountedAnimationCatalog.ClearCache(); PlayerAnimationCatalog.ClearCache();
            ContentRegistryValidator.ValidateAll();
            RenderPreview();
            Debug.Log("WIHWADO APPLIED: 120-second pursuit, withdraw all pursuers, then defeat 100 Goryeo soldiers; Gakgung=3 range-piercing arrows.");
        }

        public static void ApplyGameplayFromCommandLine()
        {
            ApplyData();
            ContentRegistryValidator.ValidateAll();
            Debug.Log("WIHWADO GAMEPLAY APPLIED: two-phase objective, preserved hero/enemy artwork.");
        }

        public static void ApplyData()
        {
            var bow = Load<WeaponData>("Weapon_Bow.asset");
            var evolved = Load<WeaponData>("Weapon_BowEvolved.asset");
            var so = new SerializedObject(bow);
            so.FindProperty("debugDisplayName").stringValue = "활";
            so.FindProperty("piercesToMaximumRange").boolValue = false;
            Save(so);
            so = new SerializedObject(evolved);
            so.FindProperty("debugDisplayName").stringValue = "각궁";
            so.FindProperty("debugLevelUpDescription").stringValue = "화살 3발 · 부채꼴 발사 · 사거리 끝까지 적 관통";
            so.FindProperty("projectileCount").intValue = 3;
            so.FindProperty("range").floatValue = evolved.ProjectileSpeed * evolved.ProjectileLifetime;
            so.FindProperty("piercesToMaximumRange").boolValue = true;
            so.FindProperty("leavesFireTrail").boolValue = false;
            Save(so);
            var recipe = Load<WeaponEvolutionData>("Evolution_BowAttackSpeed.asset");
            so = new SerializedObject(recipe);
            so.FindProperty("debugDisplayName").stringValue = "각궁";
            so.FindProperty("debugDescription").stringValue = "활 Lv5 + 공격속도 Lv3 · 화살 3발 · 사거리 끝까지 관통";
            Save(so); // Existing 5/3 requirements are deliberately untouched.

            var pursuer = Enemy("Pursuer", "추격 병사", "enemy.wihwado.pursuer", 48, 2.5f, 6);
            var blocker = Enemy("Blocker", "방해 병사", "enemy.wihwado.blocker", 64, 1.4f, 7);
            var scenario = Create<HistoricalScenarioData>("Scenario_WihwadoTutorial.asset");
            so = new SerializedObject(scenario);
            so.FindProperty("heroNameKey").stringValue = "character.yi_seong_gye.name";
            so.FindProperty("mountedAtlas").stringValue = HeroAtlas;
            so.FindProperty("narrationKey").stringValue = "tutorial.wihwado.narration";
            so.FindProperty("startingEvolution").objectReferenceValue = Load<WeaponEvolutionData>("Evolution_YiSunSinLongSword.asset");
            so.FindProperty("survivalSeconds").floatValue = 120;
            so.FindProperty("requiredBlockerKills").intValue = 100;
            so.FindProperty("pursuer").objectReferenceValue = pursuer;
            so.FindProperty("blocker").objectReferenceValue = blocker;
            so.FindProperty("mountedMoveMultiplier").floatValue = 1.35f;
            var equipment = so.FindProperty("equipment"); equipment.arraySize = 4;
            var items = new ScriptableObject[] { Load<WeaponData>("Weapon_Sword.asset"), bow,
                Load<PassiveData>("Passive_AttackPower.asset"), Load<PassiveData>("Passive_AttackSpeed.asset") };
            var levels = new[] { 5, 3, 5, 5 };
            for (var i = 0; i < items.Length; i++)
            {
                var slot = equipment.GetArrayElementAtIndex(i);
                slot.FindPropertyRelative("weapon").objectReferenceValue = items[i] as WeaponData;
                slot.FindPropertyRelative("passive").objectReferenceValue = items[i] as PassiveData;
                slot.FindPropertyRelative("level").intValue = levels[i];
            }
            Save(so);
            var stage = Load<PrototypeStageData>("Stage_TutorialPrototype.asset");
            so = new SerializedObject(stage);
            so.FindProperty("historicalScenario").objectReferenceValue = scenario;
            so.FindProperty("infantry").objectReferenceValue = pursuer;
            var enemies = so.FindProperty("enemyPool"); enemies.arraySize = 3;
            enemies.GetArrayElementAtIndex(0).objectReferenceValue = pursuer;
            enemies.GetArrayElementAtIndex(1).objectReferenceValue = blocker;
            enemies.GetArrayElementAtIndex(2).objectReferenceValue = pursuer;
            Save(so);
            var environment = stage.Environment;
            so = new SerializedObject(environment);
            so.FindProperty("theme").enumValueIndex = (int)TemporaryEnvironmentTheme.RiversideField;
            so.FindProperty("layout").enumValueIndex = (int)TemporaryPathLayout.Crossroads;
            so.FindProperty("worldMode").enumValueIndex = (int)StageWorldMode.RepeatingTerrain;
            so.FindProperty("decorationSeed").intValue = 1388;
            so.FindProperty("groundColor").colorValue = new Color(.19f, .23f, .19f);
            so.FindProperty("pathColor").colorValue = new Color(.29f, .28f, .23f);
            Save(so);
            so = new SerializedObject(stage.Wave);
            so.FindProperty("minimumSpawnDistance").floatValue = 7;
            so.FindProperty("maximumSpawnDistance").floatValue = 10;
            var segments = so.FindProperty("segments");
            var labels = new[] { "추격병 버티기", "회군 행렬", "고려 군사 격파" };
            for (var i = 0; i < segments.arraySize; i++)
            {
                var segment = segments.GetArrayElementAtIndex(i);
                segment.FindPropertyRelative("debugName").stringValue = labels[Math.Min(i, 2)];
                segment.FindPropertyRelative("damageMultiplier").floatValue = .5f + .1f * i;
            }
            Save(so);
            var registry = Load<ContentRegistry>("ContentRegistry_Prototype.asset");
            so = new SerializedObject(registry); var definitions = so.FindProperty("definitions");
            foreach (var enemy in new[] { pursuer, blocker })
            {
                if (registry.Definitions.Contains(enemy)) continue;
                var index = definitions.arraySize++; definitions.GetArrayElementAtIndex(index).objectReferenceValue = enemy;
            }
            Save(so); registry.Rebuild(); EditorUtility.SetDirty(registry);
            SetLocalizedStrings(); AssetDatabase.SaveAssets(); PrototypeLocalization.ClearCache();
        }

        private static EnemyData Enemy(string suffix, string title, string id, float health, float speed, float damage)
        {
            var enemy = Create<EnemyData>("Enemy_Wihwado" + suffix + ".asset");
            EditorUtility.CopySerialized(Load<EnemyData>("Enemy_Infantry.asset"), enemy);
            enemy.name = "Enemy_Wihwado" + suffix;
            var so = new SerializedObject(enemy);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("nameLocalizationKey").stringValue = id + ".name";
            so.FindProperty("descriptionLocalizationKey").stringValue = id + ".description";
            so.FindProperty("animationResource").stringValue = "EnemyMotion/Enemy_Wihwado" + suffix + "_v1";
            so.FindProperty("maxHealth").floatValue = health;
            so.FindProperty("moveSpeed").floatValue = speed;
            so.FindProperty("contactDamage").floatValue = damage;
            so.FindProperty("experienceValue").intValue = 4;
            so.FindProperty("attackWindup").floatValue = .25f;
            so.FindProperty("attackCooldown").floatValue = 1.1f;
            Save(so); return enemy;
        }

        private static void ImportSword()
        {
            var path = Art + SingleSword + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var texture = new Texture2D(2, 2); texture.LoadImage(File.ReadAllBytes(path));
            try
            {
                var pixels = texture.GetPixels32(); var left = texture.width; var right = 0; var bottom = texture.height; var top = 0;
                for (var y = 0; y < texture.height; y++) for (var x = 0; x < texture.width; x++)
                    if (pixels[y * texture.width + x].a >= 80)
                    { left = Math.Min(left, x); right = Math.Max(right, x); bottom = Math.Min(bottom, y); top = Math.Max(top, y); }
                var rect = new Rect(left, bottom, right - left + 1, top - bottom + 1);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.spritePixelsPerUnit = 100; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Point; importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
#pragma warning disable CS0618
                importer.spritesheet = new[] { new SpriteMetaData { name = "Ssangryonggeom", rect = rect,
                    alignment = (int)SpriteAlignment.Custom, pivot = new Vector2((texture.width * .5f - left) / rect.width, (420f - bottom) / rect.height) } };
#pragma warning restore CS0618
                importer.SaveAndReimport();
            }
            finally { Object.DestroyImmediate(texture); }
        }

        public static void SetLocalizedStrings()
        {
            var ko = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_ko.asset");
            var en = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_en.asset");
            if (ko == null || en == null) return;
            var entries = new (string key, string ko, string en)[] {
                ("character.yi_seong_gye.name", "이성계", "Yi Seong-gye"),
                ("stage.prototype.tutorial.name", "위화도 회군 · 튜토리얼", "Wihwado Retreat · Tutorial"),
                ("stage.prototype.tutorial.description", "이성계 전용 · 명나라 추격병 2분 버티기 → 고려 군사 100명 처치", "Stage-only Yi Seong-gye · survive Ming pursuers for 2 min, then defeat 100 Goryeo soldiers"),
                ("tutorial.wihwado.narration", "1388년, 고려군은 요동 원정을 위해 압록강의 위화도에 머물렀습니다.\n이성계는 원정에 반대했고, 군대를 돌려 개경으로 향했습니다.\n\n명나라 추격병을 2분간 버티세요. 추격병이 모두 퇴각하면 회군을 막는 고려 군사 100명을 처치하세요.", "In 1388, the Goryeo army waited at Wihwado on the Yalu River before a Liaodong expedition. Yi Seong-gye opposed the campaign and turned the army toward Gaegyeong.\n\nSurvive Ming pursuers for 2 minutes. All pursuers then withdraw; defeat 100 Goryeo soldiers blocking the retreat."),
                ("tutorial.wihwado.fiction_notice", "추격·방해 병력과 전투는 게임 각색입니다. 추격 병사는 명대 색감, 방해 병사는 고려 갑옷을 참고했습니다.", "Pursuit troops and combat are fictionalized. Pursuers use a Ming-inspired palette; blockers wear Goryeo-inspired armor."),
                ("tutorial.wihwado.loadout", "이성계 · 승마 · 쌍룡검 · 활 Lv3\n공격력 Lv5 · 공격속도 Lv5", "Yi Seong-gye · Mounted · Ssangryonggeom · Bow Lv3\nAttack Lv5 · Attack Speed Lv5"),
                ("tutorial.wihwado.frontend", "이성계는 튜토리얼 전용입니다. 다른 스테이지의 일반 캐릭터 선택과 강화 상태는 그대로 유지됩니다.", "Yi Seong-gye is stage-only. Your ordinary character selection and upgrades remain unchanged."),
                ("tutorial.wihwado.hero_header", "이성계 · 튜토리얼 전용 특별 캐릭터", "Yi Seong-gye · Tutorial-only Hero"),
                ("tutorial.wihwado.selection", "이성계 · 2분 버티기 + 100명 처치 · 수집품 {0}/{1}", "Yi Seong-gye · survive 2 min + defeat 100 · Collection {0}/{1}"),
                ("tutorial.wihwado.begin", "회군 시작 (Enter / A)", "Begin Retreat (Enter / A)"),
                ("tutorial.wihwado.timer", "추격병 버티기 {0:00}:{1:00}", "Survive pursuers {0:00}:{1:00}"),
                ("tutorial.wihwado.kill_count", "고려 군사 처치 {0}/{1}", "Goryeo soldiers {0}/{1}"),
                ("tutorial.wihwado.phase_change", "추격병이 모두 퇴각했습니다 · 고려 군사 100명을 처치하세요", "All pursuers have withdrawn · defeat 100 Goryeo soldiers"),
                ("tutorial.wihwado.pursuit_hint", "① 명나라 추격병을 2분간 버티세요\n이동: 방향키 / WASD · 공격: 자동 · 경험치를 모아 강화", "1. Survive Ming pursuers for 2 minutes\nArrows / WASD: move · Auto attack · Collect XP to upgrade"),
                ("tutorial.wihwado.battle_hint", "② 회군을 막는 고려 군사 100명을 처치하세요\n명나라 추격병 처치는 목표에 포함되지 않습니다", "2. Defeat 100 Goryeo soldiers blocking the retreat\nMing pursuer kills do not count toward this objective"),
                ("hud.minimap.title", "미니맵 · 북 ↑", "Minimap · N ↑"),
                ("hud.minimap.legend", "M 중간 · B 보스 · 청록: 나", "M: Mini · B: Boss · Cyan: You"),
                ("hud.minimap.empty", "현재 보스 없음", "No active bosses"),
                ("hud.minimap.distance", "가까운 보스 {0:0}m", "Nearest boss {0:0}m"),
                ("tutorial.wihwado.step.0", "① 방향키 / WASD / 왼쪽 스틱으로 이동하세요 (4m)", "1. Move with arrows / WASD / left stick (4m)"),
                ("tutorial.wihwado.step.1", "② 가까운 적 3명을 처치하세요. 공격은 자동으로 나갑니다.", "2. Defeat 3 nearby enemies. Attacks fire automatically."),
                ("tutorial.wihwado.step.2", "③ 적이 떨어뜨린 경험치를 모아 레벨업하세요.", "3. Collect experience drops and level up."),
                ("tutorial.wihwado.step.3", "④ 레벨업 선택지에서 강화 하나를 선택하세요 (1 / 2 / 3).", "4. Choose one level-up upgrade (1 / 2 / 3)."),
                ("tutorial.wihwado.step.4", "⑤ 회군 행렬을 지키며 집결 준비를 기다리세요. Esc / P는 일시정지입니다.", "5. Protect the retreat until muster is ready. Esc / P pauses."),
                ("tutorial.wihwado.step.5", "⑥ 화살표를 따라 초록색 집결 원 안으로 이동하면 완료됩니다.", "6. Follow the arrow into the green muster circle to finish."),
                ("tutorial.wihwado.step.6", "회군 완료", "Retreat Complete"),
                ("weapon.bow.name", "활", "Bow"),
                ("weapon.bow.evolved.name", "각궁", "Gakgung"),
                ("weapon.bow.evolved.description", "화살 3발 · 부채꼴 발사 · 사거리 끝까지 적 관통", "3 fan-spread arrows · pierces enemies to maximum range"),
                ("evolution.bow.attack_speed.name", "각궁", "Gakgung"),
                ("evolution.bow.attack_speed.description", "활 Lv5 + 공격속도 Lv3 · 화살 3발 · 사거리 끝까지 관통", "Bow Lv5 + Attack Speed Lv3 · 3 arrows pierce to maximum range"),
                ("wave.tutorial.segment.1.name", "추격병 버티기", "Survive Pursuers"),
                ("wave.tutorial.segment.2.name", "회군 행렬", "Retreat Column"),
                ("wave.tutorial.segment.3.name", "고려 군사 격파", "Defeat Goryeo Soldiers"),
                ("enemy.wihwado.pursuer.name", "명나라 추격병", "Ming Pursuer"),
                ("enemy.wihwado.pursuer.description", "명대 적갈색·철색을 참고한 각색 병력", "Fictional troops with Ming-inspired brick-red and iron colors"),
                ("enemy.wihwado.blocker.name", "고려 군사", "Goryeo Soldier"),
                ("enemy.wihwado.blocker.description", "고려 갑옷 디자인을 참고한 각색 병력", "Fictional troops with Goryeo-inspired lamellar armor")
            };
            foreach (var e in entries) { ko.AddEntry(e.key, e.ko); en.AddEntry(e.key, e.en); }
            EditorUtility.SetDirty(ko); EditorUtility.SetDirty(en); EditorUtility.SetDirty(ko.SharedData); EditorUtility.SetDirty(en.SharedData);
        }

        public static void RenderPreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Single sword QA").AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 4.5f;
            camera.transform.position = Vector3.back * 10; camera.backgroundColor = new Color(.08f, .12f, .14f); camera.clearFlags = CameraClearFlags.SolidColor;
            for (var column = 0; column < 3; column++) for (var row = 0; row < 3; row++)
            {
                var actor = new GameObject("Sword QA"); actor.transform.position = new Vector3((column - 1) * 4f, 2.5f - row * 2.5f, 0);
                var def = TemporaryCharacterCatalog.Get(0); actor.AddComponent<SpriteRenderer>();
                actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(def.SpriteResourcePath), Color.white, 1.15f, 10);
                var direction = new[] { Vector2.down, Vector2.right, Vector2.up }[row];
                actor.AddComponent<PlayerFacing>().SetFromMovement(direction);
                var visual = actor.AddComponent<PlayerSpriteFacingVisual>(); visual.InitializeForCharacter(def);
                if (column == 0) { visual.SetLongSwordSkin(true); visual.Mount(HeroAtlas); }
                else { visual.SetLongSwordSkin(true); if (column == 2) visual.Mount(); }
                visual.AdvanceGait(.45f, .07f); visual.ApplyFacing();
                var label = new GameObject("Label").AddComponent<TextMesh>(); label.transform.position = actor.transform.position + Vector3.up * 1.15f;
                label.text = new[] { "YI / ONE SWORD", "SOLDIER / ONE SWORD", "MOUNTED / ONE SWORD" }[column];
                label.fontSize = 28; label.characterSize = .06f; label.anchor = TextAnchor.MiddleCenter;
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            }
            Capture("Reports/Wihwado_SingleSword_Preview.png");
            foreach (var visual in Object.FindObjectsByType<PlayerSpriteFacingVisual>(FindObjectsSortMode.None))
            {
                visual.CommitSpriteAttack(WeaponBehaviourType.SwordArc, visual.GetComponent<PlayerFacing>().Direction);
                visual.AdvanceGait(.1f, .04f); visual.ApplyFacing();
            }
            Capture("Reports/Wihwado_SingleSword_AttackPreview.png");
            void Capture(string output)
            {
            var render = new RenderTexture(1800, 1200, 24); camera.targetTexture = render; camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = render; var texture = new Texture2D(1800, 1200, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1800, 1200), 0, 0); texture.Apply(); Directory.CreateDirectory("Reports");
            File.WriteAllBytes(output, texture.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null; Object.DestroyImmediate(texture); Object.DestroyImmediate(render);
            }
        }

        private static T Load<T>(string name) where T : Object => AssetDatabase.LoadAssetAtPath<T>(Root + name)
            ?? throw new InvalidOperationException("Missing " + name);
        private static T Create<T>(string name) where T : ScriptableObject
        { var asset = AssetDatabase.LoadAssetAtPath<T>(Root + name); if (asset != null) return asset; asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, Root + name); return asset; }
        private static void Save(SerializedObject so) { so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(so.targetObject); }
    }
}
