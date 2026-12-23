using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using Object = UnityEngine.Object;

namespace Joseon.Editor
{
    // Deliberately does not invoke the original scene/content builder: doing so would
    // reset subsequent weapon, collection, tutorial and artwork revisions.
    public static class CampaignStagesBuilder
    {
        public const string Root = "Assets/_Project/Data/Prototype/";
        public const string PreviewPath = "Reports/Campaign_Stages_Preview_v1.png";
        private static StringTable ko, en;
        private static readonly string[] troopFiles = { "Infantry", "Spearman", "Archer", "Charger", "BurstArcher" };
        private static readonly string[] troopNames = { "검병", "창병", "궁병", "돌격병", "연사 궁병" };
        private static readonly string[] troopEnglish = { "Infantry", "Spearman", "Archer", "Charger", "Volley Archer" };
        private static readonly string[] phaseNames = { "정찰 병력", "전열 형성", "원거리 지원", "첫 지휘관", "증원 진격", "기동 압박", "두 번째 지휘관", "혼성 공세", "총공세", "마지막 저항" };
        private static readonly string[] phaseEnglish = { "Scouts", "Forming Ranks", "Ranged Support", "First Officer", "Reinforcements", "Mobile Pressure", "Second Officer", "Mixed Assault", "Full Assault", "Final Resistance" };
        private static readonly BossPatternStyle[] climaxPatterns = { BossPatternStyle.Fan, BossPatternStyle.Cross,
            BossPatternStyle.SweepingFan, BossPatternStyle.RotatingRadial, BossPatternStyle.Radial, BossPatternStyle.Mixed };

        [MenuItem("Joseon/Apply Regular Campaign Stages")]
        public static void ApplyFromCommandLine()
        {
            ko = LoadAt<StringTable>("Assets/_Project/Localization/Prototype UI_ko.asset");
            en = LoadAt<StringTable>("Assets/_Project/Localization/Prototype UI_en.asset");
            var definitions = new List<ContentDefinition>();
            for (var chapter = 1; chapter <= 6; chapter++)
            {
                var story = CampaignStageCatalog.GetChapter(chapter);
                Local(CampaignStageCatalog.ChapterKey(chapter, "name"), story.Name, story.EnglishName);
                Local(CampaignStageCatalog.ChapterKey(chapter, "intro"), story.Narration, story.EnglishNarration);
                Local(CampaignStageCatalog.ChapterKey(chapter, "outro"), story.Outro, story.EnglishOutro);
                var troops = CreateTroops(chapter, definitions);
                for (var number = 1; number <= 5; number++)
                {
                    var spec = CampaignStageCatalog.Get(2 + (chapter - 1) * 5 + number - 1);
                    var stage = Load<PrototypeStageData>($"Stage_Chapter{chapter:00}_{number:00}.asset");
                    var wave = Load<WaveData>($"Wave_Chapter{chapter:00}_{number:00}.asset");
                    var environment = Load<StageEnvironmentData>($"Environment_{spec.Index:00}.asset");
                    var boss = MakeBoss(spec, 2, definitions);
                    var first = MakeBoss(spec, 0, definitions);
                    var second = MakeBoss(spec, 1, definitions);
                    ConfigureWave(wave, spec, troops, first, second, boss);
                    ConfigureEnvironment(environment, spec);
                    var so = new SerializedObject(stage);
                    SetIdentity(so, spec.Id);
                    so.FindProperty("wave").objectReferenceValue = wave;
                    so.FindProperty("environment").objectReferenceValue = environment;
                    so.FindProperty("infantry").objectReferenceValue = troops[0];
                    so.FindProperty("historicalScenario").objectReferenceValue = null;
                    var pool = so.FindProperty("enemyPool"); pool.arraySize = troops.Length;
                    for (var i = 0; i < troops.Length; i++) pool.GetArrayElementAtIndex(i).objectReferenceValue = troops[i];
                    so.FindProperty("chapterBossReward").boolValue = number == 5;
                    Save(so);
                    Local(spec.NameKey, spec.Title, spec.EnglishTitle);
                    Local(spec.DescriptionKey, spec.Description, spec.EnglishDescription);
                    definitions.Add(stage); definitions.Add(environment);
                    Validate(stage);
                }
            }
            Local("campaign.fiction_notice", CampaignStageCatalog.FictionNotice, CampaignStageCatalog.EnglishFictionNotice);
            Local("stage.header", "스테이지 · 숫자 1~8 · 좌우: 페이지 이동", "Stages · keys 1–8 · left/right: page");
            Local("stage.clear_notice", "클리어 저장 · 다음 스테이지 해금", "Clear saved · next stage unlocked");
            Local("environment.objective", "3분·6분 중간 보스 → 10분 최종 보스 처치", "Officers at 3/6 min → defeat the final boss at 10 min");
            MergeRegistry(definitions);
            EditorUtility.SetDirty(ko); EditorUtility.SetDirty(en); EditorUtility.SetDirty(ko.SharedData);
            AssetDatabase.SaveAssets(); PrototypeLocalization.ClearCache();
            WriteContentReport(); RenderPreview();
            Debug.Log("Regular campaign applied: 6 chapters, 30 distinct layouts/wave compositions, 60 officers, 30 final bosses. Existing saves and weapon/passive/tutorial data preserved.");
        }

        public static void ApplyAndBuildWindowsFromCommandLine()
        { ApplyFromCommandLine(); PrototypeWindowsBuild.BuildFromCommandLine(); }

        public static void RenderAndBuildWindowsFromCommandLine()
        { RenderPreview(); PrototypeWindowsBuild.BuildFromCommandLine(); }

        private static EnemyData[] CreateTroops(int chapter, List<ContentDefinition> definitions)
        {
            var result = new EnemyData[troopFiles.Length];
            for (var i = 0; i < result.Length; i++)
            {
                var data = Create<EnemyData>($"Enemy_Campaign{chapter:00}_{troopFiles[i]}.asset");
                EditorUtility.CopySerialized(Load<EnemyData>($"Enemy_{troopFiles[i]}.asset"), data);
                data.name = $"Enemy_Campaign{chapter:00}_{troopFiles[i]}";
                var so = new SerializedObject(data);
                var id = $"enemy.campaign{chapter:00}.{troopFiles[i].ToLowerInvariant()}";
                SetIdentity(so, id);
                so.FindProperty("spriteTint").colorValue = TroopTint(chapter);
                so.FindProperty("maxHealth").floatValue *= chapter == 1 ? .85f : 1f;
                so.FindProperty("contactDamage").floatValue *= chapter == 1 ? .85f : 1f;
                // Reapplying campaign content keeps the subsequently reviewed faction art.
                var type = (EnemyBehaviourType)so.FindProperty("behaviour").intValue;
                var factionPath = CampaignEnemyArtCatalog.Path(chapter, type);
                var hasFactionArt = Resources.LoadAll<Sprite>(factionPath).Length == 18;
                so.FindProperty("animationResource").stringValue = hasFactionArt ? factionPath : EnemyAnimationCatalog.Path(type);
                if (hasFactionArt) so.FindProperty("spriteTint").colorValue = Color.white;
                Save(so); definitions.Add(data); result[i] = data;
                Local(id + ".name", CampaignStageCatalog.GetChapter(chapter).Name + " · " + troopNames[i], troopEnglish[i]);
                Local(id + ".description", hasFactionArt ? "시대·진영별 자료를 참고한 게임용 병사 외형 · 공격 예고 후 타격" : "공통 프로토타입 병사 외형 · 사건별 최종 고증 아트는 후속 작업",
                    hasFactionArt ? "Faction/period-inspired game artwork · strikes after a visible windup" : "Shared prototype soldier art; event-specific historical uniforms are pending.");
            }
            return result;
        }

        private static EnemyData MakeBoss(CampaignStage spec, int encounter, List<ContentDefinition> definitions)
        {
            var final = encounter == 2;
            var file = $"Enemy_Campaign{spec.Chapter:00}_{spec.Number:00}_" + (final ? "Boss" : "Officer" + (encounter + 1)) + ".asset";
            var data = Create<EnemyData>(file);
            EditorUtility.CopySerialized(Load<EnemyData>(final ? "Enemy_MainBoss.asset" : "Enemy_MiniBoss.asset"), data);
            data.name = Path.GetFileNameWithoutExtension(file);
            var so = new SerializedObject(data);
            var id = $"enemy.campaign{spec.Chapter:00}.{spec.Number:00}." + (final ? "boss" : "officer" + (encounter + 1));
            SetIdentity(so, id);
            var type = final ? BossType(spec) : encounter == 0 ? EnemyBehaviourType.SpearThrust : EnemyBehaviourType.BurstArcher;
            so.FindProperty("behaviour").intValue = (int)type;
            so.FindProperty("animationResource").stringValue = final && spec.Number == 5 ? CampaignEnemyArtCatalog.FinalePath(spec.Chapter) : CampaignEnemyArtCatalog.OfficerPath(spec.Chapter, type);
            so.FindProperty("bossPatternStyle").intValue = (int)(spec.Number == 5 ? climaxPatterns[spec.Chapter - 1] : BossPatternStyle.Fan);
            var tier = (spec.Chapter - 1) * .2f + (spec.Number - 1) * .07f;
            so.FindProperty("maxHealth").floatValue = final ? (spec.Number == 5 ? 3200f : 2000f) * (1f + tier) : (encounter == 0 ? 450f : 700f) * (1f + tier);
            so.FindProperty("moveSpeed").floatValue = type == EnemyBehaviourType.Charger ? 1.8f : type == EnemyBehaviourType.BossCommander ? 1.1f : 1.35f;
            so.FindProperty("contactDamage").floatValue = (final ? 16f : 12f) * (1f + tier * .45f);
            so.FindProperty("experienceValue").intValue = final ? 100 : encounter == 0 ? 30 : 45;
            var ranged = type == EnemyBehaviourType.BossCommander || type == EnemyBehaviourType.ArcherProjectile || type == EnemyBehaviourType.BurstArcher;
            so.FindProperty("attackRange").floatValue = ranged ? 6.5f : type == EnemyBehaviourType.SpearThrust ? 2.2f : type == EnemyBehaviourType.Charger ? 3.2f : 1.05f;
            so.FindProperty("attackWidth").floatValue = ranged ? .2f : .62f;
            so.FindProperty("attackCooldown").floatValue = type == EnemyBehaviourType.Charger ? 2.6f : ranged ? 1.9f - spec.Chapter * .05f : 1.3f;
            so.FindProperty("attackWindup").floatValue = ranged ? .85f : type == EnemyBehaviourType.Charger ? .85f : .5f;
            so.FindProperty("projectileSpeed").floatValue = 5.5f + spec.Chapter * .25f;
            so.FindProperty("projectileLifetime").floatValue = 2.2f;
            so.FindProperty("prototypeSize").vector2Value = Vector2.one * (final ? 1.5f : 1.35f);
            so.FindProperty("spriteTint").colorValue = TroopTint(spec.Chapter);
            Save(so); definitions.Add(data);
            Local(id + ".name", final ? spec.BossName : encounter == 0 ? "전열 부장" : "지원 부장", final ? spec.EnglishBossName : encounter == 0 ? "Rank Officer" : "Support Officer");
            Local(id + ".description", "가상의 전장 지휘관 · 예고 동작 후 공격", "Fictional battlefield officer · attacks follow a visible windup");
            return data;
        }

        private static EnemyBehaviourType BossType(CampaignStage spec) => spec.Number == 5 ? EnemyBehaviourType.BossCommander : spec.Profile switch
        {
            CampaignCombatProfile.InfantryLine => EnemyBehaviourType.InfantryContact,
            CampaignCombatProfile.SpearLine => EnemyBehaviourType.SpearThrust,
            CampaignCombatProfile.RangedPressure => EnemyBehaviourType.BurstArcher,
            CampaignCombatProfile.MobileRaid => EnemyBehaviourType.Charger,
            _ => EnemyBehaviourType.BossCommander
        };

        private static void ConfigureWave(WaveData data, CampaignStage spec, EnemyData[] troops, EnemyData first, EnemyData second, EnemyData boss)
        {
            var so = new SerializedObject(data);
            so.FindProperty("durationSeconds").floatValue = 600f;
            so.FindProperty("initialEnemyCount").intValue = 6 + spec.Chapter + spec.Number;
            so.FindProperty("minimumSpawnDistance").floatValue = 9f;
            so.FindProperty("maximumSpawnDistance").floatValue = 12.5f;
            var segments = so.FindProperty("segments"); segments.arraySize = 10;
            var ordinal = StandardCampaignBalance.StageOrdinal(spec.Chapter, spec.Number);
            for (var minute = 0; minute < 10; minute++)
            {
                var segment = segments.GetArrayElementAtIndex(minute);
                var interval = Mathf.Lerp(1.65f, .38f, minute / 9f) / (1 + ordinal * .008f);
                var count = Mathf.Min(120, 22 + minute * 8 + Mathf.RoundToInt(ordinal * .8f));
                var damage = (.9f + minute * .055f) * (1 + ordinal * .02f);
                var speed = Mathf.Min(1.24f, .92f + minute * .024f + ordinal * .0028f);
                segment.FindPropertyRelative("debugName").stringValue = phaseNames[minute];
                segment.FindPropertyRelative("startSeconds").floatValue = minute * 60f;
                segment.FindPropertyRelative("spawnInterval").floatValue = WaveBalanceAnalyzer.SafeSpawnInterval(interval, count, damage, speed);
                segment.FindPropertyRelative("maximumAliveEnemies").intValue = count;
                segment.FindPropertyRelative("healthMultiplier").floatValue = StandardCampaignBalance.HealthMultiplier(spec.Chapter, spec.Number, minute);
                segment.FindPropertyRelative("damageMultiplier").floatValue = damage;
                segment.FindPropertyRelative("speedMultiplier").floatValue = speed;
                segment.FindPropertyRelative("experienceMultiplier").floatValue = 1f + minute * .08f;
                var weights = Weights(spec.Profile, minute);
                var array = segment.FindPropertyRelative("enemyWeights"); array.arraySize = troops.Length;
                for (var i = 0; i < troops.Length; i++)
                {
                    array.GetArrayElementAtIndex(i).FindPropertyRelative("enemy").objectReferenceValue = troops[i];
                    array.GetArrayElementAtIndex(i).FindPropertyRelative("weight").floatValue = weights[i];
                }
                Local(spec.Id + ".wave." + (minute + 1) + ".name", phaseNames[minute], phaseEnglish[minute]);
            }
            Event(so.FindProperty("miniBossEvent"), first, 180f);
            Event(so.FindProperty("secondMiniBossEvent"), second, 360f);
            Event(so.FindProperty("mainBossEvent"), boss, 600f);
            Save(so);
        }

        // No ranged swarm at spawn. Composition changes, not just enemy stat multipliers.
        public static float[] Weights(CampaignCombatProfile profile, int minute)
        {
            var infantry = profile == CampaignCombatProfile.InfantryLine ? 70f : 45f;
            var spear = profile == CampaignCombatProfile.SpearLine ? 65f : 25f;
            var archer = minute < 1 ? 0f : profile == CampaignCombatProfile.RangedPressure ? 42f : 15f;
            var charger = minute < 3 ? 0f : profile == CampaignCombatProfile.MobileRaid ? 42f : 12f;
            var volley = minute < 6 ? 0f : profile == CampaignCombatProfile.RangedPressure ? 20f : 8f;
            if (profile == CampaignCombatProfile.MixedSiege && minute >= 3) { infantry = 35f; spear = 30f; archer = 25f; charger = 22f; }
            return new[] { infantry, spear, archer, charger, volley };
        }

        private static void ConfigureEnvironment(StageEnvironmentData data, CampaignStage spec)
        {
            // Reapplying campaign waves must not replace the subsequently authored
            // district maps with the original four-hut prototype geometry.
            if (data.HasAuthoredScenery) return;
            var so = new SerializedObject(data);
            var id = "environment." + spec.Id; SetIdentity(so, id);
            so.FindProperty("theme").intValue = spec.Chapter - 1;
            so.FindProperty("layout").intValue = spec.Number - 1;
            so.FindProperty("worldMode").intValue = (int)(spec.Number == 5 ? StageWorldMode.BoundedArena : StageWorldMode.RepeatingTerrain);
            so.FindProperty("decorationSeed").intValue = 2501 + spec.Index * 101;
            var placements = MapObstacles(spec);
            var array = so.FindProperty("obstaclePlacements"); array.arraySize = placements.Count;
            for (var i = 0; i < placements.Count; i++)
            {
                var obstacle = placements[i].ToObstacle(); var entry = array.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("center").vector2Value = obstacle.Footprint.center;
                entry.FindPropertyRelative("size").vector2Value = obstacle.Footprint.size;
                entry.FindPropertyRelative("kind").intValue = (int)obstacle.Kind;
            }
            Save(so);
            Local(id + ".name", spec.Title, spec.EnglishTitle);
            Local(id + ".description", spec.Terrain + "\n건물은 이동과 직선 투사체를 막습니다. 열린 통로로 우회하세요.",
                spec.EnglishTerrain + "\nBuildings block movement and straight projectiles. Use the open routes.");
        }

        public static List<StageObstaclePlacement> MapObstacles(CampaignStage spec)
        {
            var list = new List<StageObstaclePlacement>();
            var kind = spec.Chapter == 4 ? StageObstacleKind.Tent : spec.Chapter == 5 ? StageObstacleKind.Ruin : StageObstacleKind.House;
            var shift = (spec.Chapter - 3.5f) * .35f;
            var width = 3.4f + spec.Chapter * .18f;
            Action<float, float, float> building = (x, y, w) => list.Add(new StageObstaclePlacement(new Vector2(x, y + shift), new Vector2(w, 1.7f), kind));
            switch (spec.Number)
            {
                case 1:
                    building(-10f, 10f, width); building(10f, -10f, width);
                    building(13f, 13f, width + .6f); building(-13f, -13f, width + .6f); break;
                case 2:
                    building(-9f, 7f, width); building(10f, -8f, width);
                    building(-14f, -12f, width); building(12f, 14f, width);
                    building(-14f, 17f, 3.1f); building(15f, -17f, 3.1f); break;
                case 3:
                    foreach (var x in new[] { -11f, 11f }) foreach (var y in new[] { -12f, 12f }) building(x, y, width + 1f);
                    building(-16f, 6.5f, 3f); building(16f, -6.5f, 3f); break;
                case 4:
                    foreach (var x in new[] { -11.5f, 11.5f }) foreach (var y in new[] { -16f, -7f, 7f, 16f }) building(x, y, width); break;
                case 5:
                    foreach (var x in new[] { -11f, 11f }) foreach (var y in new[] { -8f, 8f }) building(x, y, width + 1.4f);
                    building(-14f, -16f, 4f); building(14f, -16f, 4f);
                    if (spec.Chapter == 6)
                        foreach (var x in new[] { -12f, 12f }) list.Add(new StageObstaclePlacement(new Vector2(x, 15f), new Vector2(7f, 1.2f), StageObstacleKind.Wall));
                    break;
            }
            // Matching the roof location; seams and a broad central gate remain passable.
            foreach (var x in new[] { -4f, 4f }) list.Add(new StageObstaclePlacement(new Vector2(x, 21f), Vector2.one * 2.5f, StageObstacleKind.GatePier));
            foreach (var x in new[] { -18f, 18f })
                foreach (var y in new[] { -4.8f - spec.Number * .25f, 5.7f + spec.Number * .35f })
                    list.Add(new StageObstaclePlacement(new Vector2(x, y), new Vector2(.5f, .45f), StageObstacleKind.Tree));
            list.Add(new StageObstaclePlacement(new Vector2(-17f, -18.5f), new Vector2(1.8f, .85f), StageObstacleKind.Cart));
            return list;
        }

        private static Color TroopTint(int chapter) => chapter switch
        { 1 => new Color(.9f, .95f, 1f), 2 => new Color(.97f, 1f, .94f), 3 => new Color(.86f, .9f, 1f),
            4 => new Color(1f, .97f, .94f), 5 => new Color(.96f, .92f, .88f), _ => new Color(.94f, .98f, 1f) };
        private static void Event(SerializedProperty property, EnemyData enemy, float seconds)
        {
            property.FindPropertyRelative("debugName").stringValue = enemy.name;
            property.FindPropertyRelative("triggerSeconds").floatValue = seconds;
            property.FindPropertyRelative("enemy").objectReferenceValue = enemy;
            property.FindPropertyRelative("spawnDistance").floatValue = 10f;
            property.FindPropertyRelative("prototypeSize").vector2Value = enemy.PrototypeSize;
            property.FindPropertyRelative("prototypeColor").colorValue = enemy.PrototypeColor;
        }
        private static void SetIdentity(SerializedObject so, string id)
        { so.FindProperty("id").stringValue = id; so.FindProperty("nameLocalizationKey").stringValue = id + ".name"; so.FindProperty("descriptionLocalizationKey").stringValue = id + ".description"; }
        private static void Save(SerializedObject so) { so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(so.targetObject); }
        private static T Load<T>(string file) where T : Object => LoadAt<T>(Root + file);
        private static T LoadAt<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Required asset missing: " + path);
        private static T Create<T>(string file) where T : ScriptableObject
        { var path = Root + file; var data = AssetDatabase.LoadAssetAtPath<T>(path); if (data == null) { data = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(data, path); } return data; }
        private static void Local(string key, string korean, string english) { ko.AddEntry(key, korean); en.AddEntry(key, english); }
        private static void MergeRegistry(List<ContentDefinition> definitions)
        {
            var registry = Load<ContentRegistry>("ContentRegistry_Prototype.asset");
            var known = new HashSet<ContentDefinition>(registry.Definitions);
            var so = new SerializedObject(registry); var array = so.FindProperty("definitions");
            foreach (var definition in definitions)
            { if (!known.Add(definition)) continue; var index = array.arraySize++; array.GetArrayElementAtIndex(index).objectReferenceValue = definition; }
            Save(so); registry.Rebuild();
        }
        private static void Validate(PrototypeStageData data)
        {
            if (!data.IsConfigured || !WaveBalanceAnalyzer.Analyze(data.Wave.DurationSeconds, data.Wave.Segments).IsValid)
                throw new InvalidOperationException("Invalid campaign data: " + data.Id);
            var traversal = new StageTraversalMap(data.Environment);
            if (!traversal.IsWalkable(Vector2.zero, 1f)) throw new InvalidOperationException("Blocked spawn pad: " + data.Id);
            foreach (var segment in data.Wave.Segments)
                if (segment.EnemyWeights == null || segment.EnemyWeights.Any(entry => !data.EnemyPool.Contains(entry.Enemy)))
                    throw new InvalidOperationException("Composition references an enemy outside the pool: " + data.Id);
        }

        [Serializable] private sealed class StageReport
        { public string id, title, chapter, era, terrain, combatProfile, boss, bossBehaviour, bossPattern, historicalSource;
            public bool repeats, chapterReward; public int obstacles, initialEnemies; public float startPressure, finalPressure; }
        [Serializable] private sealed class CampaignReport
        { public string scope = "6 chapters × 5 regular stages; historical-event framing, fictional land-survival encounters";
            public string artScope = "Existing Korean-based prototype scenery/soldier art reused; no new generic East Asian ornament. Event-specific enemy uniform artwork is not final.";
            public string preserved = "Existing stage IDs/indexes/GUIDs, tutorial, weapons/passives/evolutions, collection balance and player save progression";
            public string manualQA = "Full real-time 10-minute runs, final difficulty tuning and visual acceptance remain user playtesting.";
            public StageReport[] stages; }
        private static void WriteContentReport()
        {
            var report = new CampaignReport { stages = Enumerable.Range(2, 30).Select(index =>
            {
                var spec = CampaignStageCatalog.Get(index); var story = CampaignStageCatalog.GetChapter(spec.Chapter);
                var stage = Load<PrototypeStageData>($"Stage_Chapter{spec.Chapter:00}_{spec.Number:00}.asset");
                return new StageReport { id = spec.Id, title = spec.Title, chapter = story.Name, era = story.Era, terrain = spec.Terrain,
                    combatProfile = spec.Profile.ToString(), boss = spec.BossName, bossBehaviour = stage.Wave.MainBossEvent.Enemy.Behaviour.ToString(),
                    bossPattern = stage.Wave.MainBossEvent.Enemy.BossPatternStyle.ToString(), historicalSource = story.Source,
                    repeats = stage.Environment.IsRepeating, chapterReward = stage.ChapterBossReward, obstacles = StageObstacleLayout.Create(stage.Environment).Length,
                    initialEnemies = stage.Wave.InitialEnemyCount, startPressure = WaveBalanceAnalyzer.CalculatePressureIndex(stage.Wave.Segments[0]),
                    finalPressure = WaveBalanceAnalyzer.CalculatePressureIndex(stage.Wave.Segments[9]) };
            }).ToArray() };
            Directory.CreateDirectory("Reports"); File.WriteAllText("Reports/Campaign_Stages_v1.json", JsonUtility.ToJson(report, true));
        }

        public static void RenderPreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Campaign Map Preview Camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 26f; camera.backgroundColor = new Color(.06f, .07f, .08f);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.transform.position = Vector3.back * 10f;
            var render = RenderTexture.GetTemporary(300, 300, 24); camera.targetTexture = render;
            var atlas = new Texture2D(1500, 1800, TextureFormat.RGB24, false); var tile = new Texture2D(300, 300, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                for (var chapter = 1; chapter <= 6; chapter++) for (var number = 1; number <= 5; number++)
                {
                    var actor = new GameObject("Campaign Map Preview");
                    try
                    {
                        var map = actor.AddComponent<PrototypeArenaPresentation>();
                        map.Build(Load<StageEnvironmentData>($"Environment_{2 + (chapter - 1) * 5 + number - 1:00}.asset"));
                        camera.Render(); RenderTexture.active = render; tile.ReadPixels(new Rect(0, 0, 300, 300), 0, 0); tile.Apply();
                        atlas.SetPixels((number - 1) * 300, (6 - chapter) * 300, 300, 300, tile.GetPixels());
                    }
                    finally { Object.DestroyImmediate(actor); }
                }
                atlas.Apply(); File.WriteAllBytes(PreviewPath, atlas.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; camera.targetTexture = null; RenderTexture.ReleaseTemporary(render);
                Object.DestroyImmediate(tile); Object.DestroyImmediate(atlas); Object.DestroyImmediate(cameraObject); }
        }
    }
}
