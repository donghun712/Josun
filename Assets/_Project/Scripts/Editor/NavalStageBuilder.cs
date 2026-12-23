using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Editor
{
    // Scoped migration: modify only the existing 4-5 stage/environment, add naval definitions.
    public static class NavalStageBuilder
    {
        public const string Root = "Assets/_Project/Data/Naval/";
        private static StringTable ko, en;
        private static bool suppressPreview;
        private static readonly List<ContentDefinition> added = new List<ContentDefinition>();
        [MenuItem("Joseon/Apply Naval Stage 4-5")]
        public static void ApplyFromCommandLine()
        {
            var protectedFiles = ProtectedHashes(); added.Clear();
            ko = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_ko.asset");
            en = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_en.asset");
            ImportArt();
            var character = Create<CharacterData>("Character_YiSunsin", "character.naval.yisunsin", "이순신", "Yi Sun-sin");
            var c = new SerializedObject(character); F(c, "maxHealth", 250); F(c, "moveSpeed", 4.6f); Save(c);
            var cannon = Weapon("Cannon", "cannon", "현자총통", "Hyeonja Chongtong", WeaponBehaviourType.NavalCannon, 36, 1.8f, 10,
                "피해 +10% · 관통 +1척 · Lv1 전방 / Lv2 전후 / 거북선 전후좌우", "Damage +10%, pierce +1 ship. Lv1 forward; Lv2 bow+stern; Turtle all four banks.");
            var archers = Weapon("Archers", "archers", "갑판 궁수", "Deck Archers", WeaponBehaviourType.NavalArchers, 12, 1.2f, 10,
                "방향마다 3발 시작 · 강화마다 +1발 (Lv5 7발) · Lv2 전후 / 거북선 전후좌우", "Three arrows per bank; +1 per rank, seven at Lv5. Lv2 bow+stern; Turtle all four banks.");
            var scatter = Weapon("Scatter", "scatter", "조란환 사격", "Scatter Shot", WeaponBehaviourType.NavalScatter, 21, 2f, 4.5f,
                "강화마다 피해와 사거리 +10% · 접근선 대응", "Each rank: +10% damage and range. Short-range defense.");
            var flame = Weapon("Flame", "flame", "용머리 화염", "Dragon-Mouth Flame", WeaponBehaviourType.NavalMouthFlame, 20, 5, 4,
                "거북선 고유무장 Lv1 · 전방 60도 · 0.8초 분사 · 0.2초마다 최대 4회", "Turtle-only innate Lv1: forward 60-degree cone, 0.8 seconds, at most four ticks.", 1);
            var passives = new[] {
                Passive("Hull", "hull", "선체 보강", "Hull Reinforcement", UpgradeType.MaxHealth, .1f, "최대 선체 내구도 +10% (증가분만 수리)", "+10% maximum hull HP; repair only the added amount"),
                Passive("Firepower", "firepower", "화력", "Firepower", UpgradeType.SwordDamage, .1f, "해상 무장 피해 +10%", "+10% naval weapon damage"),
                Passive("Reload", "reload", "재장전", "Reload", UpgradeType.SwordCooldown, .1f, "해상 무장 공격속도 +10%", "+10% naval attack rate"),
                Passive("Oars", "oars", "노군 숙련", "Rowing Proficiency", UpgradeType.MoveSpeed, .05f, "항해 속도 +5% · 말 진화 없음", "+5% sailing speed; no horse evolution"),
                Passive("Range", "range", "사거리", "Range", UpgradeType.SwordRange, .1f, "해상 무장 사거리 +10%", "+10% naval weapon range") };
            var enemies = new[] {
                Enemy("Small", "enemy.naval.small", "일본 소형 사격선", "Japanese Small Archer Ship", EnemyBehaviourType.ArcherProjectile, 52, 2.1f, 8, 10),
                Enemy("Medium", "enemy.naval.medium", "일본 중형 접근선", "Japanese Medium Approach Ship", EnemyBehaviourType.InfantryContact, 100, 1.7f, 12, 15),
                Enemy("Archer", "enemy.naval.archer", "일본 궁수 사격선", "Japanese Archer Ship", EnemyBehaviourType.ArcherProjectile, 75, 1.5f, 10, 15),
                Enemy("Musket", "enemy.naval.musket", "일본 조총 사격선", "Japanese Musket Ship", EnemyBehaviourType.BurstArcher, 110, 1.4f, 12, 18),
                Enemy("Assault", "enemy.naval.assault", "일본 돌격선", "Japanese Assault Ship", EnemyBehaviourType.InfantryContact, 150, 2.2f, 16, 24) };
            var first = Enemy("Officer1", "enemy.campaign04.05.naval.officer1", "선봉 지휘선", "Vanguard Command Ship", EnemyBehaviourType.BossCommander, 1500, 1.4f, 14, 60);
            var second = Enemy("Officer2", "enemy.campaign04.05.naval.officer2", "증원 지휘선", "Reinforcement Command Ship", EnemyBehaviourType.BossCommander, 2400, 1.5f, 17, 80);
            var boss = Enemy("Flagship", "enemy.campaign04.05.naval.flagship", "일본 함대 지휘선", "Japanese Fleet Flagship", EnemyBehaviourType.BossCommander, 7000, 1.45f, 21, 150);
            var b = new SerializedObject(boss); b.FindProperty("prototypeSize").vector2Value = new Vector2(4.5f, 2.5f);
            b.FindProperty("bossPatternStyle").intValue = (int)BossPatternStyle.RotatingRadial; Save(b);
            var wave = CreateAsset<WaveData>("Wave_Hansan"); var w = new SerializedObject(wave);
            F(w, "durationSeconds", 600); w.FindProperty("initialEnemyCount").intValue = 6; F(w, "minimumSpawnDistance", 12); F(w, "maximumSpawnDistance", 17);
            var segments = w.FindProperty("segments"); segments.arraySize = 10;
            for (var i = 0; i < 10; i++)
            {
                var s = segments.GetArrayElementAtIndex(i); s.FindPropertyRelative("debugName").stringValue = "해상 교전 " + (i + 1);
                s.FindPropertyRelative("startSeconds").floatValue = i * 60; s.FindPropertyRelative("spawnInterval").floatValue = 1.6f - i * .08f;
                s.FindPropertyRelative("maximumAliveEnemies").intValue = 20 + i;
                s.FindPropertyRelative("healthMultiplier").floatValue = 1 + i * .12f; s.FindPropertyRelative("speedMultiplier").floatValue = 1 + i * .015f;
                s.FindPropertyRelative("damageMultiplier").floatValue = 1 + i * .045f; s.FindPropertyRelative("experienceMultiplier").floatValue = 1 + i * .12f;
                var weights = s.FindPropertyRelative("enemyWeights"); weights.arraySize = 5;
                for (var j = 0; j < 5; j++)
                { var e = weights.GetArrayElementAtIndex(j); e.FindPropertyRelative("enemy").objectReferenceValue = enemies[j];
                    e.FindPropertyRelative("weight").floatValue = j < 2 ? (j == 0 ? 5 : 2) : i < 3 || j == 4 && i < 6 ? 0 : 1 + i * .1f; }
                Local("stage.chapter04.05.wave." + (i + 1) + ".name", i < 3 ? "접근선 저지" : i < 6 ? "원거리 사격선" : "함대 혼성 공세", i < 3 ? "Approach Ships" : i < 6 ? "Ranged Ships" : "Mixed Fleet Assault");
            }
            Event(w.FindProperty("miniBossEvent"), first, 180, 3.5f);
            Event(w.FindProperty("secondMiniBossEvent"), second, 360, 3.5f);
            Event(w.FindProperty("mainBossEvent"), boss, 600, 4.5f); Save(w);
            var environment = AssetDatabase.LoadAssetAtPath<StageEnvironmentData>("Assets/_Project/Data/Prototype/Environment_21.asset");
            ConfigureSea(environment);
            var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>("Assets/_Project/Data/Prototype/Stage_Chapter04_05.asset");
            var stageSo = new SerializedObject(stage); stageSo.FindProperty("navalStage").boolValue = true;
            Ref(stageSo, "shipInnateWeapon", flame); Ref(stageSo, "character", character); Ref(stageSo, "startingWeapon", cannon);
            Refs(stageSo, "weaponPool", new[] { cannon, archers, scatter }); Refs(stageSo, "passivePool", passives);
            Refs(stageSo, "enemyPool", enemies); Refs(stageSo, "evolutionPool", Array.Empty<WeaponEvolutionData>());
            Ref(stageSo, "infantry", enemies[0]); Ref(stageSo, "wave", wave); Ref(stageSo, "historicalScenario", null); Save(stageSo);
            Local("stage.chapter04.05.name", "4-5 · 한산도 해상전", "4-5 · Hansan Naval Battle");
            Local("stage.chapter04.05.description", "이순신 · 판옥선으로 출항 · 선박 패시브 5종 Lv3 → 거북선\n10분 생존 후 일본 함대 지휘선 격침", "Yi Sun-sin · Panokseon · all five naval passives Lv3 → Turtle Ship\nSurvive 10 minutes, then sink the flagship");
            Local(environment.NameLocalizationKey, "한산도 앞바다", "Waters off Hansan Island");
            Local(environment.DescriptionLocalizationKey, "넓은 수로와 섬·암초 · 바다는 항해 가능 · 섬과 암초는 통과 불가", "Open channels with islands and reefs; water is navigable, land blocks ships and fire");
            Local("hero.yisunsin.name", "이순신", "Yi Sun-sin");
            Local("naval.intro", "1592년, 이순신이 이끄는 조선 수군은 한산도 앞바다에서 일본 함대와 맞섰습니다. 판옥선을 조작해 수로를 확보하고 적 지휘선을 격침하세요.", "In 1592, Yi Sun-sin's Joseon fleet faced Japanese ships off Hansan. Sail the Panokseon, secure open channels and sink the enemy flagship.");
            Local("naval.controls", "이동: 방향키 / WASD / 게임패드 · 공격: 자동\n현자총통 · 갑판 궁수 · 조란환 사격 Lv1로 출항합니다.", "Move: arrows / WASD / gamepad; automatic attacks.\nStart with Chongtong, Deck Archers and Scatter Shot at Lv1.");
            Local("naval.evolution_hint", "선박 패시브 5종 모두 Lv3 이상 → 거북선 개조\n3분·6분 중간 지휘선 / 10분 최종 지휘선", "All five naval passives Lv3+ → Turtle Ship refit\nCommand ships at 3/6 min; flagship at 10 min");
            Local("naval.fiction", "반복 해역·함선 진화·용머리 화염은 게임 각색이며 역사 복원이 아닙니다.", "Repeating seas, ship evolution and mouth flame are fictional gameplay, not a historical reconstruction.");
            Local("naval.begin", "출항 (Enter / A)", "Set sail (Enter / A)");
            MergeRegistry();
            EditorUtility.SetDirty(ko); EditorUtility.SetDirty(en); EditorUtility.SetDirty(ko.SharedData);
            AssetDatabase.SaveAssets(); PrototypeLocalization.ClearCache();
            if (!stage.IsConfigured || !WaveBalanceAnalyzer.Analyze(600, wave.Segments).IsValid) throw new InvalidOperationException("Naval configuration invalid.");
            var changed = protectedFiles.Where(pair => !File.Exists(pair.Key) || Hash(pair.Key) != pair.Value).Select(pair => pair.Key).ToArray();
            File.WriteAllText("Reports/Naval_Preservation_Check.json", JsonUtility.ToJson(new Preservation { protectedCount = protectedFiles.Count, changedProtectedFiles = changed }, true));
            if (changed.Length > 0) throw new InvalidOperationException("Unrelated assets changed: " + string.Join(",", changed));
            File.WriteAllText("Reports/Naval_Implementation_v1.json", JsonUtility.ToJson(new Implementation(), true));
            if (!suppressPreview) { if (Application.isBatchMode) RenderVisualRevisionPreviewFromCommandLine(); else RenderPreview(); }
            Debug.Log("Naval 4-5 applied; editor-only preview scheduled. No Play Mode/gameplay test performed.");
        }
        private static void ImportArt()
        {
            foreach (var name in new[] { "Ships_v1", "EnemyShips_v3", "Icons_v2", "SeaTerrain_v2" })
            {
                var path = "Assets/_Project/Resources/NavalArt/" + name + ".png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path); importer.textureType = TextureImporterType.Default;
                importer.alphaSource = TextureImporterAlphaSource.FromInput; importer.alphaIsTransparency = true; importer.isReadable = true;
                importer.mipmapEnabled = false; importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 2048;
                importer.filterMode = FilterMode.Point; importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            }
        }
        private static void ConfigureSea(StageEnvironmentData env)
        {
            var s = new SerializedObject(env); s.FindProperty("theme").intValue = (int)TemporaryEnvironmentTheme.NavalSea;
            s.FindProperty("worldMode").intValue = (int)StageWorldMode.RepeatingTerrain;
            s.FindProperty("mapIdentity").stringValue = "HansanOpenSea"; s.FindProperty("weather").intValue = 0; s.FindProperty("warmthSources").arraySize = 0;
            s.FindProperty("groundColor").colorValue = new Color(.08f, .28f, .36f); s.FindProperty("pathColor").colorValue = new Color(.1f, .3f, .38f);
            var surfaces = s.FindProperty("surfacePlacements"); surfaces.arraySize = 1; var water = surfaces.GetArrayElementAtIndex(0);
            water.FindPropertyRelative("center").vector2Value = Vector2.zero; water.FindPropertyRelative("size").vector2Value = Vector2.one * 48;
            water.FindPropertyRelative("kind").intValue = (int)StageSurfaceKind.Water; water.FindPropertyRelative("rotation").floatValue = 0;
            water.FindPropertyRelative("tint").colorValue = new Color(.68f, .82f, .91f);
            s.FindProperty("sceneryPlacements").arraySize = 0;
            var obstacles = s.FindProperty("obstaclePlacements"); obstacles.arraySize = 12; var n = 0;
            foreach (var x in new[] { -1, 1 }) foreach (var y in new[] { -1, 1 })
            {
                var island = obstacles.GetArrayElementAtIndex(n++);
                Place(island, new Vector2(x * 11, y * 11), new Vector2(6, 4), StageObstacleKind.NavalIsland);
                island.FindPropertyRelative("landmark").objectReferenceValue = x == -1 && y == 1
                    ? AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Resources/Presentation/Landmark_HansanPine.png") : null;
                Place(obstacles.GetArrayElementAtIndex(n++), new Vector2(x * 18, y * 6), new Vector2(2.6f, 2), StageObstacleKind.NavalReef);
                Place(obstacles.GetArrayElementAtIndex(n++), new Vector2(x * 7, y * 19), new Vector2(3, 2.2f), StageObstacleKind.NavalReef);
            }
            Save(s);
        }
        private static void Place(SerializedProperty p, Vector2 center, Vector2 size, StageObstacleKind kind)
        { p.FindPropertyRelative("center").vector2Value = center; p.FindPropertyRelative("size").vector2Value = size; p.FindPropertyRelative("kind").intValue = (int)kind; }
        private static WeaponData Weapon(string file, string id, string name, string english, WeaponBehaviourType type, float damage, float cooldown, float range, string desc, string enDesc, int max = 5)
        {
            var data = Create<WeaponData>("Weapon_" + file, "weapon.naval." + id, name, english); var s = new SerializedObject(data);
            F(s, "damage", damage); F(s, "cooldown", cooldown); F(s, "range", range); F(s, "arcDegrees", type == WeaponBehaviourType.NavalMouthFlame ? 60 : 90);
            s.FindProperty("behaviour").intValue = (int)type; s.FindProperty("maxLevel").intValue = max;
            s.FindProperty("debugDisplayName").stringValue = name; s.FindProperty("debugLevelUpDescription").stringValue = desc;
            s.FindProperty("levelUpEffect").intValue = (int)(type == WeaponBehaviourType.NavalArchers ? UpgradeType.ProjectileCount : UpgradeType.SwordDamage);
            if (type == WeaponBehaviourType.NavalMouthFlame) { F(s, "effectDuration", .8f); F(s, "tickInterval", .2f); }
            F(s, "levelUpEffectValue", type == WeaponBehaviourType.NavalArchers ? 1 : .1f); Save(s); Local(data.DescriptionLocalizationKey, desc, enDesc); return data;
        }
        private static PassiveData Passive(string file, string id, string name, string english, UpgradeType type, float value, string desc, string enDesc)
        {
            var data = Create<PassiveData>("Passive_" + file, "passive.naval." + id, name, english); var s = new SerializedObject(data);
            s.FindProperty("effect").intValue = (int)type; F(s, "effectValue", value); s.FindProperty("maxLevel").intValue = 5;
            s.FindProperty("debugDisplayName").stringValue = name; s.FindProperty("debugDescription").stringValue = desc; Save(s); Local(data.DescriptionLocalizationKey, desc, enDesc); return data;
        }
        private static EnemyData Enemy(string file, string id, string name, string english, EnemyBehaviourType type, float hp, float speed, float damage, int xp)
        {
            var data = Create<EnemyData>("Enemy_" + file, id, name, english); var s = new SerializedObject(data);
            F(s, "maxHealth", hp); F(s, "moveSpeed", speed); F(s, "contactDamage", damage); s.FindProperty("experienceValue").intValue = xp;
            s.FindProperty("behaviour").intValue = (int)type; F(s, "attackRange", type == EnemyBehaviourType.InfantryContact ? 1.45f : 8);
            F(s, "attackCooldown", type == EnemyBehaviourType.InfantryContact ? 1.2f : 2.6f); F(s, "attackWindup", .65f); F(s, "attackWidth", .24f);
            F(s, "projectileSpeed", 7); F(s, "projectileLifetime", 3);
            if (id == "enemy.naval.small") { F(s, "attackRange", 11f); F(s, "attackCooldown", 2.2f); F(s, "attackWindup", .45f); }
            s.FindProperty("prototypeSize").vector2Value = new Vector2(type == EnemyBehaviourType.BossCommander ? 3.5f : 2.2f, 1.8f);
            s.FindProperty("animationResource").stringValue = "NavalArt/EnemyShips_v3"; Save(s); return data;
        }
        private static void Event(SerializedProperty p, EnemyData data, float seconds, float size)
        { p.FindPropertyRelative("debugName").stringValue = data.RawId; p.FindPropertyRelative("enemy").objectReferenceValue = data;
            p.FindPropertyRelative("triggerSeconds").floatValue = seconds; p.FindPropertyRelative("spawnDistance").floatValue = 14;
            p.FindPropertyRelative("prototypeSize").vector2Value = new Vector2(size, 2); p.FindPropertyRelative("prototypeColor").colorValue = Color.white; }
        private static T CreateAsset<T>(string file) where T : ScriptableObject
        { var path = Root + file + ".asset"; var data = AssetDatabase.LoadAssetAtPath<T>(path); if (data == null) { data = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(data, path); } return data; }
        private static T Create<T>(string file, string id, string name, string english) where T : ContentDefinition
        { var d = CreateAsset<T>(file); var s = new SerializedObject(d); s.FindProperty("id").stringValue = id;
            s.FindProperty("nameLocalizationKey").stringValue = id + ".name"; s.FindProperty("descriptionLocalizationKey").stringValue = id + ".description";
            Save(s); added.Add(d); Local(id + ".name", name, english); Local(id + ".description", name, english); return d; }
        private static void F(SerializedObject s, string field, float value) => s.FindProperty(field).floatValue = value;
        private static void Ref(SerializedObject s, string field, UnityEngine.Object value) => s.FindProperty(field).objectReferenceValue = value;
        private static void Refs<T>(SerializedObject s, string field, T[] values) where T : UnityEngine.Object
        { var p = s.FindProperty(field); p.arraySize = values.Length; for (var i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i]; }
        private static void Save(SerializedObject s) { s.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(s.targetObject); }
        private static void Local(string key, string korean, string english) { ko.AddEntry(key, korean); en.AddEntry(key, english); }
        private static void MergeRegistry()
        {
            var r = AssetDatabase.LoadAssetAtPath<ContentRegistry>("Assets/_Project/Data/Prototype/ContentRegistry_Prototype.asset");
            var set = new HashSet<ContentDefinition>(r.Definitions); var s = new SerializedObject(r); var a = s.FindProperty("definitions");
            foreach (var d in added) if (set.Add(d)) a.GetArrayElementAtIndex(a.arraySize++).objectReferenceValue = d;
            Save(s); r.Rebuild();
        }
        private static Dictionary<string, string> ProtectedHashes() => Directory.GetFiles("Assets/_Project/Data/Prototype", "*.asset", SearchOption.AllDirectories)
            .Where(p => !p.EndsWith("Stage_Chapter04_05.asset") && !p.EndsWith("Environment_21.asset") && !p.EndsWith("ContentRegistry_Prototype.asset"))
            .ToDictionary(p => p, Hash);
        private static string Hash(string p) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(p))).Replace("-", ""); }
        [Serializable] private sealed class Preservation { public int protectedCount; public string[] changedProtectedFiles; }
        [Serializable] private sealed class Implementation
        {
            public string stage = "stage.chapter04.05 / index21 / Hansan";
            public string scope = "Only 4-5; land weapons, tutorial, other maps, national treasures and existing player saves preserved";
            public string art = "Original player hulls/colors preserved. Directional projected hull coverage matched with uniform scaling and hull-centered anchors; sockets follow the scaled sprite. All ships have no visible oars. EnemyShips_v3: sekibune-inspired fighting boats and atakebune-inspired command ships based on museum exhibits; game adaptation, not exact reconstruction.";
            public string evolution = "All five current-run naval passives Lv3+; first eligible normal offer guaranteed once, later random; never chest; preserve gear/XP/hull; innate flame exactly once outside slots";
            public string flame = "Lv1 fixed; periodic breath independent of enemies; mouth socket by actual bow; 4m/60deg/.8s/5s/four .2s ticks; no trail/burn/heal; damage blocked by islands; alpha<=.55; simulation timers freeze on pause";
            public string balance = "Per-projectile damage unchanged; each active bank fires full per-projectile damage. Cannon/archers: Lv1 forward, Lv2+ bow+stern, Turtle all four. Archers 3..7 per bank. Flame tick damage = ideal total main salvo DPS at current ranks/banks * .25 * base flame cooldown / 4 * common damage factor. Reload applies once. Ideal extra flame DPS 25%, not measured live DPS.";
            public string verification = "EditMode regression checks, focused component-only PlayMode enemy firing/damage/pause tests (no profile or game scene), static editor renders, Windows build. No manual full-run gameplay session performed.";
            public string[] sources = { "https://encykorea.aks.ac.kr/Article/E0001833", "https://contents.history.go.kr/mobile/km/view.do?levelId=km_014_0050_0030_0010_0010", "https://jinju.museum.go.kr/kor/html/sub02/020401.html", "https://saga-museum.jp/nagoya/exhibition/permanent/02.html", "https://www.waterfront.or.jp/portmuseum/topics/view/31", "https://www.verkehr-museum.jp/exhibition/ex2016.html" };
        }
        public static void RenderPreview()
        { StartPreview(() => { }); }
        public static void RenderVisualRevisionPreviewFromCommandLine()
        { StartPreview(() => EditorApplication.Exit(0)); }
        private static void StartPreview(Action completed)
        {
            var steps = PreviewSteps().GetEnumerator(); var frames = 0;
            EditorApplication.CallbackFunction tick = null;
            tick = () =>
            {
                if (frames-- > 0) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                try
                {
                    if (steps.MoveNext()) { frames = 4; EditorApplication.QueuePlayerLoopUpdate(); return; }
                    EditorApplication.update -= tick; steps.Dispose(); completed();
                }
                catch (Exception error)
                { EditorApplication.update -= tick; steps.Dispose(); Debug.LogException(error); EditorApplication.Exit(1); }
            };
            EditorApplication.update += tick;
        }
        private static IEnumerable<int> PreviewSteps()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Naval static editor camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 6.7f; camera.aspect = 1.6f; camera.transform.position = Vector3.back * 10;
            camera.backgroundColor = new Color(.055f, .20f, .27f); camera.clearFlags = CameraClearFlags.SolidColor;
            var render = RenderTexture.GetTemporary(1440, 900, 24); camera.targetTexture = render;
            var image = new Texture2D(1440, 900, TextureFormat.RGB24, false); var previous = RenderTexture.active;
            var board = new GameObject("Naval direction inspection board");
            try
            {
                for (var row = 0; row < 4; row++) for (var direction = 0; direction < 4; direction++)
                {
                    var g = new GameObject("Ship row " + row + " direction " + direction); g.transform.SetParent(board.transform);
                    g.transform.position = new Vector2(-7.35f + direction * 4.9f, 4.5f - row * 2.95f);
                    var ship = g.AddComponent<NavalShipVisual>(); ship.Configure(row >= 2, row == 3, 2.8f); if (row == 1) ship.SetTurtle();
                    ship.RenderPose(direction, .45f, true);
                }
                // SpriteRenderer uploads its new mesh/texture/transform on the next editor
                // loop. Command-line visual QA must allow those updates before capture.
                yield return 0;
                Render(camera, render, image, "Reports/Naval_Ship_Directions_Editor.png");
                UnityEngine.Object.DestroyImmediate(board); board = new GameObject("Static mouth flame/socket inspection");
                camera.orthographicSize = 9;
                var flameData = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Flame.asset");
                for (var direction = 0; direction < 4; direction++)
                {
                    var g = new GameObject("Mouth direction " + direction); g.transform.SetParent(board.transform);
                    g.transform.position = new Vector2(direction % 2 == 0 ? -6 : 6, direction < 2 ? 4.5f : -4.5f);
                    g.AddComponent<Joseon.Gameplay.Combat.Health>().Initialize(Joseon.Gameplay.Combat.CombatTeam.Player, 250);
                    var ship = g.AddComponent<NavalShipVisual>(); ship.Configure(); ship.SetTurtle(); ship.RenderPose(direction, .45f, false);
                    var flame = g.AddComponent<NavalWeapon>(); flame.Initialize(flameData);
                    typeof(NavalWeapon).GetMethod("DrawFlame", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(flame, null);
                    foreach (var socket in new[] { ship.Mouth, ship.Port(true), ship.Port(false) })
                    {
                        var dot = new GameObject("Inspection-only socket marker"); dot.transform.SetParent(board.transform); dot.transform.position = socket;
                        dot.transform.localScale = Vector3.one * .08f; var sprite = dot.AddComponent<SpriteRenderer>(); sprite.sprite = WeaponEffectVisual.DiscSprite;
                        sprite.color = socket == ship.Mouth ? Color.cyan : Color.yellow; sprite.sortingOrder = 30007;
                    }
                }
                yield return 0;
                Render(camera, render, image, "Reports/Naval_Mouth_Flame_Editor.png");
                UnityEngine.Object.DestroyImmediate(board); board = new GameObject("Naval simultaneous batteries inspection");
                camera.orthographicSize = 7;
                for (var mode = 0; mode < 3; mode++)
                {
                    var g = new GameObject("Salvo " + mode); g.transform.SetParent(board.transform); g.transform.position = new Vector2(-7 + mode * 7, 1.5f);
                    g.AddComponent<Joseon.Gameplay.Combat.Health>().Initialize(Joseon.Gameplay.Combat.CombatTeam.Player, 250);
                    var ship = g.AddComponent<NavalShipVisual>(); ship.Configure(); if (mode == 2) ship.SetTurtle(); ship.RenderPose(2, 0, false);
                    var target = new GameObject("Static salvo target"); target.transform.SetParent(board.transform); target.transform.position = g.transform.position + Vector3.up * 4;
                    target.AddComponent<CircleCollider2D>().radius = .2f; target.AddComponent<Joseon.Gameplay.Combat.Health>().Initialize(Joseon.Gameplay.Combat.CombatTeam.Enemy, 10000);
                    Physics2D.SyncTransforms();
                    foreach (var file in new[] { "Cannon", "Archers" })
                    {
                        var weapon = g.AddComponent<NavalWeapon>(); weapon.Initialize(AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_" + file + ".asset"));
                        weapon.SetLevel(mode == 0 ? 1 : mode == 1 ? 2 : 5); weapon.Advance(.01f);
                    }
                }
                foreach (var shot in UnityEngine.Object.FindObjectsByType<NavalProjectile>(FindObjectsSortMode.None)) if (shot.Active) shot.Advance(.11f);
                NavalCombatEffects.Impact(new Vector2(-4, -4), Vector2.right); NavalCombatEffects.Splash(new Vector2(0, -4)); NavalCombatEffects.Ram(new Vector2(4, -4), Vector2.left);
                NavalCombatEffects.Current.Advance(.045f);
                yield return 0;
                Render(camera, render, image, "Reports/Naval_Combat_Salvos_Editor_v3.png");
                if (NavalCombatEffects.Current != null) UnityEngine.Object.DestroyImmediate(NavalCombatEffects.Current.gameObject);
                DestroyPreviewWeapons(board); UnityEngine.Object.DestroyImmediate(board); board = new GameObject("Naval static sea map");
                board.AddComponent<PrototypeArenaPresentation>().Build(AssetDatabase.LoadAssetAtPath<StageEnvironmentData>("Assets/_Project/Data/Prototype/Environment_21.asset"));
                camera.orthographicSize = 16; yield return 0; Render(camera, render, image, "Reports/Naval_Sea_Map_Editor.png");
            }
            finally
            { RenderTexture.active = previous; camera.targetTexture = null; RenderTexture.ReleaseTemporary(render); UnityEngine.Object.DestroyImmediate(image);
                if (NavalCombatEffects.Current != null) UnityEngine.Object.DestroyImmediate(NavalCombatEffects.Current.gameObject);
                DestroyPreviewWeapons(board); UnityEngine.Object.DestroyImmediate(board); UnityEngine.Object.DestroyImmediate(cameraObject); }
        }
        private static void DestroyPreviewWeapons(GameObject board)
        {
            if (board == null) return;
            foreach (var weapon in board.GetComponentsInChildren<NavalWeapon>())
            {
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(NavalWeapon).GetMethod("OnDisable", flags).Invoke(weapon, null);
                typeof(NavalWeapon).GetMethod("OnDestroy", flags).Invoke(weapon, null);
            }
        }
        private static void Render(Camera camera, RenderTexture render, Texture2D image, string path)
        {
            camera.Render(); RenderTexture.active = render; image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0); image.Apply();
            if (path.EndsWith("Naval_Ship_Directions_Editor.png"))
            {
                var brownPixels = 0;
                foreach (var pixel in image.GetPixels32()) if (pixel.r > pixel.b * 1.12f && pixel.r > 16 && pixel.g < pixel.r * 1.1f) brownPixels++;
                if (brownPixels < 1000) throw new InvalidOperationException("Ship renderer capture is not ready. Use the asynchronous editor preview entry point without -quit.");
            }
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        public static void BuildWindowsFromCommandLine()
        {
            // Omit -quit: complete editor-only visual frames, then build and exit explicitly.
            StartPreview(() => {
                File.WriteAllText("Reports/Naval_Implementation_v1.json", JsonUtility.ToJson(new Implementation(), true));
                PrototypeWindowsBuild.BuildFromCommandLine(); EditorApplication.Exit(0);
            });
        }
        // Visual-only revision: no stage/gear/wave regeneration, no save access.
        public static void ApplyShipVisualRevisionFromCommandLine()
        {
            var protectedFiles = Directory.GetFiles("Assets/_Project/Data", "*.asset", SearchOption.AllDirectories)
                .Where(p => !p.Replace('\\', '/').StartsWith(Root + "Enemy_")).ToDictionary(p => p, Hash);
            ImportArt();
            foreach (var guid in AssetDatabase.FindAssets("t:EnemyData", new[] { Root.TrimEnd('/') }))
            {
                var data = AssetDatabase.LoadAssetAtPath<EnemyData>(AssetDatabase.GUIDToAssetPath(guid));
                var s = new SerializedObject(data); s.FindProperty("animationResource").stringValue = "NavalArt/EnemyShips_v3"; Save(s);
            }
            AssetDatabase.SaveAssets();
            var changed = protectedFiles.Where(p => !File.Exists(p.Key) || Hash(p.Key) != p.Value).Select(p => p.Key).ToArray();
            File.WriteAllText("Reports/Naval_Ship_Visual_Preservation_v2.json", JsonUtility.ToJson(new Preservation { protectedCount = protectedFiles.Count, changedProtectedFiles = changed }, true));
            if (changed.Length > 0) throw new InvalidOperationException("Visual revision changed unrelated data: " + string.Join(",", changed));
            var samples = new List<ShipSample>();
            for (var kind = 0; kind < 4; kind++) for (var direction = 0; direction < 4; direction++)
            {
                var g = new GameObject("Ship metrics");
                try
                {
                    var ship = g.AddComponent<NavalShipVisual>(); ship.Configure(kind >= 2, kind == 3, 2.8f); if (kind == 1) ship.SetTurtle();
                    ship.RenderPose(direction, 0, true);
                    samples.Add(new ShipSample { kind = new[] { "Panokseon", "Geobukseon", "Sekibune-inspired", "Atakebune-inspired" }[kind], direction = direction,
                        projectedHullArea = ship.ProjectedHullArea, hullSize = ship.HullWorldBounds.size, visibleOars = ship.OarCount,
                        mouth = ship.Mouth, portLeft = ship.Port(true), portRight = ship.Port(false) });
                }
                finally { UnityEngine.Object.DestroyImmediate(g); }
            }
            File.WriteAllText("Reports/Naval_Ship_Projection_Metrics_v2.json", JsonUtility.ToJson(new ShipSamples { samples = samples.ToArray() }, true));
            File.WriteAllText("Reports/Naval_Implementation_v1.json", JsonUtility.ToJson(new Implementation(), true));
            Debug.Log("Naval visual-only revision applied. All data outside naval enemy image resource paths preserved. No gameplay executed. Run the asynchronous preview/build entry point for captures.");
        }
        [Serializable] private sealed class ShipSample
        { public string kind; public int direction; public float projectedHullArea; public Vector3 hullSize; public int visibleOars; public Vector2 mouth, portLeft, portRight; }
        [Serializable] private sealed class ShipSamples { public ShipSample[] samples; }
        public static void ApplyCombatRevisionFromCommandLine()
        {
            var allowed = new[] { Root + "Enemy_Small.asset", Root + "Weapon_Cannon.asset", Root + "Weapon_Archers.asset" };
            var protectedFiles = Directory.GetFiles("Assets/_Project/Data", "*.asset", SearchOption.AllDirectories)
                .Where(p => !allowed.Contains(p.Replace('\\', '/'))).ToDictionary(p => p, Hash);
            ko = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_ko.asset");
            en = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_en.asset");
            foreach (var entry in new[] {
                new[] { "Cannon", "피해 +10% · 관통 +1척 · Lv1 전방 / Lv2 전후 / 거북선 전후좌우", "Damage +10%, pierce +1 ship. Lv1 forward; Lv2 bow+stern; Turtle all four banks." },
                new[] { "Archers", "방향마다 3발 시작 · 강화마다 +1발 (Lv5 7발) · Lv2 전후 / 거북선 전후좌우", "Three arrows per bank; +1 per rank, seven at Lv5. Lv2 bow+stern; Turtle all four banks." } })
            {
                var data = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_" + entry[0] + ".asset"); var s = new SerializedObject(data);
                s.FindProperty("debugLevelUpDescription").stringValue = entry[1]; Save(s); Local(data.DescriptionLocalizationKey, entry[1], entry[2]);
            }
            var small = AssetDatabase.LoadAssetAtPath<EnemyData>(Root + "Enemy_Small.asset"); var smallSo = new SerializedObject(small);
            smallSo.FindProperty("behaviour").intValue = (int)EnemyBehaviourType.ArcherProjectile;
            F(smallSo, "attackRange", 11f); F(smallSo, "attackCooldown", 2.2f); F(smallSo, "attackWindup", .45f); Save(smallSo);
            Local(small.NameLocalizationKey, "일본 소형 사격선", "Japanese Small Archer Ship");
            Local(small.DescriptionLocalizationKey, "초반 화살 사격 · 사거리 11m · 예고 0.45초 · 재사용 2.2초", "Early arrow fire: range 11m, windup .45s, cooldown 2.2s.");
            EditorUtility.SetDirty(ko); EditorUtility.SetDirty(en); EditorUtility.SetDirty(ko.SharedData); AssetDatabase.SaveAssets(); PrototypeLocalization.ClearCache();
            var changed = protectedFiles.Where(p => Hash(p.Key) != p.Value).Select(p => p.Key).ToArray();
            File.WriteAllText("Reports/Naval_Combat_Preservation_v3.json", JsonUtility.ToJson(new Preservation { protectedCount = protectedFiles.Count, changedProtectedFiles = changed }, true));
            if (changed.Length != 0) throw new InvalidOperationException("Combat revision changed unrelated data.");
            File.WriteAllText("Reports/Naval_Implementation_v1.json", JsonUtility.ToJson(new Implementation(), true));
            Debug.Log("Naval combat revision applied without stage/wave regeneration or save access.");
        }
        public static void ApplyCombatRevisionAndBuildWindowsFromCommandLine()
        { ApplyCombatRevisionFromCommandLine(); BuildWindowsFromCommandLine(); }
        public static void ApplyAndBuildWindowsFromCommandLine()
        {
            // Omit -quit for this entry point as well; the preview/build driver exits.
            suppressPreview = true;
            try { ApplyFromCommandLine(); } finally { suppressPreview = false; }
            BuildWindowsFromCommandLine();
        }
    }
}
