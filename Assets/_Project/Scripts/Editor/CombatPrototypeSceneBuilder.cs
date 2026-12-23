using System.IO;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Persistence;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Joseon.Editor
{
    public static class CombatPrototypeSceneBuilder
    {
        private const string SceneDirectory = "Assets/_Project/Scenes";
        private const string ScenePath = SceneDirectory + "/Sandbox_Combat.unity";
        private const string FrontendScenePath = SceneDirectory + "/Frontend_Prototype.unity";
        private const string DataDirectory = "Assets/_Project/Data/Prototype";
        private const string ArtDirectory = "Assets/_Project/Resources/PrototypeArt";

        [MenuItem("Joseon/Build Combat Prototype Scene")]
        public static void Build()
        {
            PrototypeLocalizationBuilder.Build();
            ConfigurePrototypeArt();
            ProductionArtBuilder.Configure();

            if (!Directory.Exists(SceneDirectory))
            {
                Directory.CreateDirectory(SceneDirectory);
            }

            if (!Directory.Exists(DataDirectory))
            {
                Directory.CreateDirectory(DataDirectory);
            }

            var stageOptions = BuildPrototypeData();
            PrototypeFusionRevisionBuilder.ConfigureAllData();
            SwordEvolutionBranchRevisionBuilder.ApplyData();
            WihwadoTutorialRevisionBuilder.ApplyData();
            TutorialPoisonShieldRevisionBuilder.ApplyData();
            TutorialPoisonShieldRevisionBuilder.ConfigureArtwork();
            WeaponCollectionRevisionBuilder.BuildCatalog();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6.5f;
            camera.backgroundColor = new Color(0.055f, 0.07f, 0.08f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            cameraObject.AddComponent<CameraFollow2D>();
            cameraObject.AddComponent<AudioListener>();

            var prototype = new GameObject("Combat Prototype");
            var controller = prototype.AddComponent<CombatPrototypeController>();
            var controllerObject = new SerializedObject(controller);
            controllerObject.FindProperty("stageData").objectReferenceValue = stageOptions[0];
            var serializedStageOptions = controllerObject.FindProperty("stageOptions");
            serializedStageOptions.arraySize = stageOptions.Length;
            for (var i = 0; i < stageOptions.Length; i++)
                serializedStageOptions.GetArrayElementAtIndex(i).objectReferenceValue = stageOptions[i];
            controllerObject.ApplyModifiedPropertiesWithoutUndo();
            prototype.AddComponent<CombatPrototypeHud>();
            prototype.AddComponent<PrototypeRunTelemetry>();
            prototype.AddComponent<PrototypeTutorialGuide>();
            prototype.AddComponent<PrototypeArenaPresentation>();
            prototype.AddComponent<PrototypeStageCinematics>();
            prototype.AddComponent<PrototypeFeedbackController>();
            prototype.AddComponent<PrototypeAmbientAudio>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            var frontendScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var frontendCameraObject = new GameObject("Main Camera");
            frontendCameraObject.tag = "MainCamera";
            var frontendCamera = frontendCameraObject.AddComponent<Camera>();
            frontendCamera.backgroundColor = new Color(0.035f, 0.045f, 0.055f);
            frontendCamera.clearFlags = CameraClearFlags.SolidColor;
            frontendCameraObject.transform.position = new Vector3(0f, 0f, -10f);
            frontendCameraObject.AddComponent<AudioListener>();
            var frontend = new GameObject("Temporary Frontend");
            frontend.AddComponent<PrototypeFrontendController>();
            frontend.AddComponent<PrototypeAmbientAudio>();
            EditorSceneManager.SaveScene(frontendScene, FrontendScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(FrontendScenePath, true),
                new EditorBuildSettingsScene(ScenePath, true)
            };
            AssetDatabase.SaveAssets();
            Debug.Log("Prototype frontend and combat scenes created.");
        }

        private static void ConfigurePrototypeArt()
        {
            AssetDatabase.Refresh();
            var fileNames = new[]
            {
                "Player_Sword.png",
                "Player_Spear.png",
                "Player_Bow.png",
                "Player_Rifle.png",
                "Passive_MaxHealth.png",
                "Passive_AttackPower.png",
                "Passive_AttackSpeed.png",
                "Passive_Area.png",
                "Passive_MoveSpeed.png",
                "Passive_Defense.png",
                "Passive_ExperienceGain.png",
                "Passive_Magnetism.png",
                "Passive_CurrencyGain.png",
                "Enemy_Infantry.png",
                "Enemy_Spearman.png",
                "Enemy_Archer.png",
                "Enemy_Boss.png",
                "Pickup_Experience.png",
                "Pickup_RewardChest.png"
            };

            foreach (var fileName in fileNames)
            {
                var path = ArtDirectory + "/" + fileName;
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    Debug.LogWarning("Prototype art could not be imported: " + path);
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.spritePixelsPerUnit = 100f;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }

            var walkSheets = new[]
            {
                "Player_Sword_WalkSheet_v1.png",
                "Player_Spear_WalkSheet_v1.png",
                "Player_Bow_WalkSheet_v1.png",
                "Player_Rifle_WalkSheet_v1.png"
            };
            foreach (var fileName in walkSheets) ConfigureWalkSheet(ArtDirectory + "/" + fileName);
            SwordTasselUniformityBuilder.Configure();
            ReviewedWalkPreviewBuilder.ConfigureGameplayTest();
            EnemyMotionPolishBuilder.Configure();
        }

        public static void ConfigureWalkSheet(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("Temporary walk sheet could not be imported: " + path);
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spritePixelsPerUnit = 25f;
            importer.maxTextureSize = 2048;

            const int columns = 4;
            const int rows = 3;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                Debug.LogWarning("Temporary walk sheet texture could not be loaded: " + path);
                return;
            }
            // These supplied sheets are not equal-height rows. Scan their existing alpha gaps
            // without changing PNG pixels, so one pose cannot contain the previous row's feet.
            var readable = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            readable.LoadImage(File.ReadAllBytes(path));
            // Fresh imports may still expose a downscaled default texture until SaveAndReimport.
            // Sprite rectangles and alpha-band coordinates must both use original PNG dimensions.
            var cellWidth = readable.width / columns;
            var pixels = readable.GetPixels32();
            var bands = new System.Collections.Generic.List<Vector2Int>();
            var start = -1; var lastOccupied = -1;
            for (var y = 0; y < readable.height; y++)
            {
                var count = 0;
                for (var x = 0; x < readable.width; x++) if (pixels[y * readable.width + x].a >= 128) count++;
                if (count >= 8) { if (start < 0) start = y; lastOccupied = y; }
                else if (start >= 0 && y - lastOccupied >= 4)
                {
                    if (lastOccupied - start > readable.height / 6) bands.Add(new Vector2Int(Mathf.Max(0,start-2),Mathf.Min(readable.height-1,lastOccupied+2)));
                    start = -1;
                }
            }
            if (start >= 0) bands.Add(new Vector2Int(Mathf.Max(0,start-2),Mathf.Min(readable.height-1,lastOccupied+2)));
            if (bands.Count != rows) { Object.DestroyImmediate(readable); throw new System.InvalidOperationException("Expected three separated walking rows: " + path + ", got " + bands.Count); }
            var sprites = new SpriteMetaData[columns * rows];
            var rowNames = new[] { "back", "side", "front" };
            var index = 0;
            for (var row = 0; row < rows; row++)
            {
                for (var column = 0; column < columns; column++)
                {
                    var band = bands[row]; var cellHeight = band.y - band.x + 1;
                    var sumX = 0f; var footPixels = 0;
                    for (var y = band.x; y < band.x + Mathf.Max(4,cellHeight / 12); y++)
                        for (var x = column * cellWidth; x < (column+1)*cellWidth; x++)
                            if (pixels[y*readable.width+x].a >= 128) { sumX += x-column*cellWidth+.5f; footPixels++; }
                    var bodyCenter = footPixels > 0 ? sumX / footPixels / cellWidth : .5f;
                    sprites[index++] = new SpriteMetaData
                    {
                        name = rowNames[row] + "_" + column,
                        rect = new Rect(column * cellWidth, band.x, cellWidth, cellHeight),
                        alignment = (int)SpriteAlignment.Custom,
                        pivot = new Vector2(bodyCenter, 0.08f)
                    };
                }
            }
            Object.DestroyImmediate(readable);
#pragma warning disable CS0618
            importer.spritesheet = sprites;
#pragma warning restore CS0618
            importer.SaveAndReimport();
        }

        public static void BuildFromCommandLine()
        {
            Build();
        }

        private static PrototypeStageData[] BuildPrototypeData()
        {
            var character = CreateOrLoad<CharacterData>(DataDirectory + "/Character_Swordsman.asset");
            ConfigureDefinition(character, "character.swordsman", "character.swordsman.name", "character.swordsman.description");
            SetFloat(character, "maxHealth", 100f);
            SetFloat(character, "moveSpeed", 5f);

            var sword = CreateOrLoad<WeaponData>(DataDirectory + "/Weapon_Sword.asset");
            ConfigureDefinition(sword, "weapon.sword", "weapon.sword.name", "weapon.sword.description");
            SetFloat(sword, "damage", 24f);
            SetFloat(sword, "cooldown", 0.65f);
            SetFloat(sword, "range", Joseon.Gameplay.Weapons.MeleeArcWeapon.InitialHwandoRange);
            SetFloat(sword, "arcDegrees", Joseon.Gameplay.Weapons.MeleeArcWeapon.InitialHwandoArc);
            SetInt(sword, "maxLevel", 5);
            SetInt(sword, "levelUpEffect", (int)UpgradeType.SwordDamage);
            SetFloat(sword, "levelUpEffectValue", 0.10f);
            SetString(sword, "debugDisplayName", "임시 도검");
            SetString(sword, "debugLevelUpDescription", "강화마다 피해량·범위·공격 속도 +10% (합산)");
            SetInt(sword, "behaviour", (int)WeaponBehaviourType.SwordArc);

            var spear = CreateOrLoad<WeaponData>(DataDirectory + "/Weapon_Spear.asset");
            ConfigureDefinition(spear, "weapon.spear", "weapon.spear.name", "weapon.spear.description");
            ConfigureWeapon(spear, 32f, 1.05f, 3.2f, 0f, 0.72f, 0f, 0f, 5,
                UpgradeType.SwordDamage, 0.22f, WeaponBehaviourType.SpearThrust,
                "임시 창", "임시 창 피해량 +22%");

            var bow = CreateOrLoad<WeaponData>(DataDirectory + "/Weapon_Bow.asset");
            ConfigureDefinition(bow, "weapon.bow", "weapon.bow.name", "weapon.bow.description");
            ConfigureWeapon(bow, 19f, 0.78f, 0.2f, 0f, 0.18f, 9.5f, 2f, 5,
                UpgradeType.ProjectileCount, 1f, WeaponBehaviourType.BowProjectile,
                "임시 활", "강화마다 화살 +1발 · 부채꼴 동시 발사");
            SetInt(bow, "projectileCount", 1);

            var matchlock = CreateOrLoad<WeaponData>(DataDirectory + "/Weapon_Matchlock.asset");
            ConfigureDefinition(matchlock, "weapon.matchlock", "weapon.matchlock.name", "weapon.matchlock.description");
            ConfigureWeapon(matchlock, 72f, 1.8f, 9f, 0f, 0.32f, 0f, 0f, 5,
                UpgradeType.SwordDamage, 0.10f, WeaponBehaviourType.MatchlockShot,
                "임시 조총", "강화마다 피해량 +10% (합산) · 관통 대상 +1명");
            SetInt(matchlock, "penetrationTargetCount", 1);

            var evolvedSword = CreateOrLoad<WeaponData>(DataDirectory + "/Weapon_SwordEvolved.asset");
            ConfigureDefinition(evolvedSword, "weapon.sword.evolved", "weapon.sword.evolved.name", "weapon.sword.evolved.description");
            ConfigureWeapon(evolvedSword, 85f, 0.5f, 2.8f, 200f, 0.65f, 0f, 0f, 1,
                UpgradeType.SwordDamage, 0f, WeaponBehaviourType.SwordArc,
                "진화 사인검", "2회 공격마다 푸른 관통 검기 / 전방 순차 낙뢰 교대 · 각 피해 100% · 사거리 1.5배");

            var evolvedSpear = CreateOrLoad<WeaponData>(DataDirectory + "/Weapon_SpearEvolved.asset");
            ConfigureDefinition(evolvedSpear, "weapon.spear.evolved", "weapon.spear.evolved.name", "weapon.spear.evolved.description");
            ConfigureWeapon(evolvedSpear, 58f, 0.72f, 4.4f, 0f, 1.05f, 0f, 0f, 1,
                UpgradeType.SwordDamage, 0f, WeaponBehaviourType.SpearThrust,
                "임시 진화 창", "더 넓고 빠른 직선 찌르기를 사용합니다");

            var evolvedBow = CreateOrLoad<WeaponData>(DataDirectory + "/Weapon_BowEvolved.asset");
            ConfigureDefinition(evolvedBow, "weapon.bow.evolved", "weapon.bow.evolved.name", "weapon.bow.evolved.description");
            ConfigureWeapon(evolvedBow, 34f, 0.42f, 0.2f, 0f, 0.25f, 12f, 2.4f, 1,
                UpgradeType.SwordDamage, 0f, WeaponBehaviourType.BowProjectile,
                "임시 진화 활", "더 빠르고 강한 화살을 연속 발사합니다");
            SetInt(evolvedBow, "projectileCount", 1);

            var evolvedMatchlock = CreateOrLoad<WeaponData>(DataDirectory + "/Weapon_MatchlockEvolved.asset");
            ConfigureDefinition(evolvedMatchlock, "weapon.matchlock.evolved", "weapon.matchlock.evolved.name", "weapon.matchlock.evolved.description");
            ConfigureWeapon(evolvedMatchlock, 132f, 1.1f, 11f, 0f, 0.55f, 0f, 0f, 1,
                UpgradeType.SwordDamage, 0f, WeaponBehaviourType.MatchlockShot,
                "임시 진화 조총", "사거리 9→11 · 강화된 관통 인원 유지");
            SetInt(evolvedMatchlock, "penetrationTargetCount", 5);

            var infantry = CreateOrLoad<EnemyData>(DataDirectory + "/Enemy_Infantry.asset");
            ConfigureDefinition(infantry, "enemy.infantry.prototype", "enemy.infantry.name", "enemy.infantry.description");
            ConfigureEnemy(infantry, 48f, 1.75f, 9f, 2, EnemyBehaviourType.InfantryContact,
                0.72f, 0.8f, 0f, 0.7f, 7.5f, 1.8f,
                new Color(0.88f, 0.25f, 0.2f), new Vector2(0.7f, 0.7f));

            var enemySpearman = CreateOrLoad<EnemyData>(DataDirectory + "/Enemy_Spearman.asset");
            ConfigureDefinition(enemySpearman, "enemy.spearman.prototype", "enemy.spearman.name", "enemy.spearman.description");
            ConfigureEnemy(enemySpearman, 70f, 1.55f, 14f, 3, EnemyBehaviourType.SpearThrust,
                1.35f, 1.35f, 0.55f, 0.55f, 7.5f, 1.8f,
                new Color(0.95f, 0.48f, 0.16f), new Vector2(0.76f, 0.82f));

            var enemyArcher = CreateOrLoad<EnemyData>(DataDirectory + "/Enemy_Archer.asset");
            ConfigureDefinition(enemyArcher, "enemy.archer.prototype", "enemy.archer.name", "enemy.archer.description");
            ConfigureEnemy(enemyArcher, 42f, 1.35f, 12f, 3, EnemyBehaviourType.ArcherProjectile,
                6f, 1.8f, 0.55f, 0.2f, 7.5f, 1.8f,
                new Color(0.92f, 0.75f, 0.18f), new Vector2(0.68f, 0.74f));

            var miniBoss = CreateOrLoad<EnemyData>(DataDirectory + "/Enemy_MiniBoss.asset");
            ConfigureDefinition(miniBoss, "enemy.miniboss.prototype", "enemy.miniboss.name", "enemy.miniboss.description");
            ConfigureEnemy(miniBoss, 650f, 1.2f, 24f, 35, EnemyBehaviourType.InfantryContact,
                1.05f, 0.8f, 0f, 1f, 7.5f, 1.8f,
                new Color(0.62f, 0.2f, 0.85f), new Vector2(1.35f, 1.35f));

            var mainBoss = CreateOrLoad<EnemyData>(DataDirectory + "/Enemy_MainBoss.asset");
            ConfigureDefinition(mainBoss, "enemy.main_boss.prototype", "enemy.main_boss.name", "enemy.main_boss.description");
            ConfigureEnemy(mainBoss, 4000f, 1f, 18f, 100, EnemyBehaviourType.BossCommander,
                7f, 1.5f, 0.75f, 0.28f, 6f, 2.5f,
                new Color(0.82f, 0.12f, 0.24f), new Vector2(1.9f, 1.9f));

            var curve = CreateOrLoad<ExperienceCurveData>(DataDirectory + "/ExperienceCurve_Prototype.asset");
            var curveObject = new SerializedObject(curve);
            var requirements = curveObject.FindProperty("levelRequirements");
            var values = new[] { 6, 10, 15, 21, 28, 36, 45, 55, 66, 78 };
            requirements.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
            {
                requirements.GetArrayElementAtIndex(i).intValue = values[i];
            }
            curveObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(curve);

            var passives = new[]
            {
                BuildPassive("Passive_AttackPower.asset", "passive.attack_power", "임시 공격력", "모든 무기 피해량 +15%", UpgradeType.SwordDamage, 0.15f),
                BuildPassive("Passive_AttackSpeed.asset", "passive.attack_speed", "임시 공격 속도", "모든 무기 공격 속도 +10% (합산)", UpgradeType.SwordCooldown, 0.10f),
                BuildPassive("Passive_Area.asset", "passive.area", "임시 공격 범위", "모든 무기 공격 범위 +12%", UpgradeType.SwordRange, 0.12f),
                BuildPassive("Passive_MoveSpeed.asset", "passive.move_speed", "임시 이동 속도", "이동 속도 +10%", UpgradeType.MoveSpeed, 0.10f),
                BuildPassive("Passive_Vitality.asset", "passive.vitality", "임시 체력", "최대 체력 +15, 즉시 회복", UpgradeType.MaxHealth, 15f),
                BuildPassive("Passive_Defense.asset", "passive.defense", "임시 방어", "받는 피해 -8%", UpgradeType.DamageReduction, 0.08f),
                BuildPassive("Passive_ExperienceGain.asset", "passive.experience_gain", "임시 경험치 획득", "경험치 획득 +12%", UpgradeType.ExperienceGain, 0.12f),
                BuildPassive("Passive_Magnetism.asset", "passive.magnetism", "임시 자력", "경험치 흡인 범위 +10% (합산)", UpgradeType.Magnetism, 0.10f),
                BuildPassive("Passive_CurrencyGain.asset", "passive.currency_gain", "임시 재화 획득", "필드 재화 획득 +15%", UpgradeType.CurrencyGain, 0.15f),
                BuildPassive("Passive_Luck.asset", "passive.luck", "임시 행운", "수집품 획득과 상자 다중 강화 확률 +10%", UpgradeType.Luck, 0.10f)
            };

            var wave = CreateOrLoad<WaveData>(DataDirectory + "/Wave_TenMinutePrototype.asset");
            wave.name = "Wave_TenMinutePrototype";
            var waveObject = new SerializedObject(wave);
            waveObject.FindProperty("durationSeconds").floatValue = 600f;
            waveObject.FindProperty("initialEnemyCount").intValue = 12;
            waveObject.FindProperty("minimumSpawnDistance").floatValue = 9f;
            waveObject.FindProperty("maximumSpawnDistance").floatValue = 12f;
            var segments = waveObject.FindProperty("segments");
            segments.arraySize = 10;
            ConfigureWaveSegment(segments.GetArrayElementAtIndex(0), "임시 구간 1", 0f, 1.0f, 20, 1f, 0.9f, 0.8f, 1f);
            ConfigureWaveSegment(segments.GetArrayElementAtIndex(1), "임시 구간 2", 60f, 0.75f, 30, 1.15f, 1f, 1f, 1f);
            ConfigureWaveSegment(segments.GetArrayElementAtIndex(2), "임시 구간 3", 120f, 0.55f, 40, 1.35f, 1.08f, 1.15f, 1.25f);
            ConfigureWaveSegment(segments.GetArrayElementAtIndex(3), "임시 구간 4", 180f, 0.38f, 55, 1.55f, 1.12f, 1.25f, 1.5f);
            ConfigureWaveSegment(segments.GetArrayElementAtIndex(4), "임시 구간 5", 240f, 0.27f, 70, 1.85f, 1.18f, 1.4f, 2f);
            ConfigureWaveSegment(segments.GetArrayElementAtIndex(5), "임시 구간 6", 300f, 0.24f, 78, 2.05f, 1.2f, 1.5f, 2.1f);
            ConfigureWaveSegment(segments.GetArrayElementAtIndex(6), "임시 구간 7", 360f, 0.21f, 86, 2.25f, 1.23f, 1.6f, 2.25f);
            ConfigureWaveSegment(segments.GetArrayElementAtIndex(7), "임시 구간 8", 420f, 0.18f, 94, 2.5f, 1.27f, 1.72f, 2.4f);
            ConfigureWaveSegment(segments.GetArrayElementAtIndex(8), "임시 구간 9", 480f, 0.16f, 102, 2.8f, 1.3f, 1.85f, 2.6f);
            ConfigureWaveSegment(segments.GetArrayElementAtIndex(9), "임시 구간 10", 540f, 0.14f, 110, 3.15f, 1.34f, 2f, 3f);
            var miniBossEvent = waveObject.FindProperty("miniBossEvent");
            miniBossEvent.FindPropertyRelative("debugName").stringValue = "임시 중간 보스";
            miniBossEvent.FindPropertyRelative("triggerSeconds").floatValue = 180f;
            miniBossEvent.FindPropertyRelative("enemy").objectReferenceValue = miniBoss;
            miniBossEvent.FindPropertyRelative("spawnDistance").floatValue = 10f;
            miniBossEvent.FindPropertyRelative("prototypeSize").vector2Value = new Vector2(1.35f, 1.35f);
            miniBossEvent.FindPropertyRelative("prototypeColor").colorValue = new Color(0.62f, 0.2f, 0.85f);
            var secondMiniBossEvent = waveObject.FindProperty("secondMiniBossEvent");
            secondMiniBossEvent.FindPropertyRelative("debugName").stringValue = "임시 2차 중간 보스";
            secondMiniBossEvent.FindPropertyRelative("triggerSeconds").floatValue = 360f;
            secondMiniBossEvent.FindPropertyRelative("enemy").objectReferenceValue = miniBoss;
            secondMiniBossEvent.FindPropertyRelative("spawnDistance").floatValue = 10f;
            secondMiniBossEvent.FindPropertyRelative("prototypeSize").vector2Value = new Vector2(1.35f, 1.35f);
            secondMiniBossEvent.FindPropertyRelative("prototypeColor").colorValue = new Color(0.85f, 0.25f, 0.7f);
            var mainBossEvent = waveObject.FindProperty("mainBossEvent");
            mainBossEvent.FindPropertyRelative("debugName").stringValue = "임시 메인 보스";
            mainBossEvent.FindPropertyRelative("triggerSeconds").floatValue = 600f;
            mainBossEvent.FindPropertyRelative("enemy").objectReferenceValue = mainBoss;
            mainBossEvent.FindPropertyRelative("spawnDistance").floatValue = 8f;
            mainBossEvent.FindPropertyRelative("prototypeSize").vector2Value = new Vector2(1.9f, 1.9f);
            mainBossEvent.FindPropertyRelative("prototypeColor").colorValue = new Color(0.82f, 0.12f, 0.24f);
            waveObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(wave);

            var tutorialWave = CreateOrLoad<WaveData>(DataDirectory + "/Wave_TutorialPrototype.asset");
            tutorialWave.name = "Wave_TutorialPrototype";
            var tutorialWaveObject = new SerializedObject(tutorialWave);
            tutorialWaveObject.FindProperty("durationSeconds").floatValue = 180f;
            tutorialWaveObject.FindProperty("initialEnemyCount").intValue = 6;
            tutorialWaveObject.FindProperty("minimumSpawnDistance").floatValue = 9f;
            tutorialWaveObject.FindProperty("maximumSpawnDistance").floatValue = 12f;
            var tutorialSegments = tutorialWaveObject.FindProperty("segments");
            tutorialSegments.arraySize = 3;
            ConfigureWaveSegment(tutorialSegments.GetArrayElementAtIndex(0), "임시 튜토리얼 구간 1", 0f, 1.2f, 14, 0.75f, 0.82f, 0.55f, 1.2f);
            ConfigureWaveSegment(tutorialSegments.GetArrayElementAtIndex(1), "임시 튜토리얼 구간 2", 60f, 0.85f, 22, 0.95f, 0.9f, 0.7f, 1.3f);
            ConfigureWaveSegment(tutorialSegments.GetArrayElementAtIndex(2), "임시 튜토리얼 구간 3", 120f, 0.62f, 30, 1.15f, 0.98f, 0.85f, 1.45f);
            var tutorialMiniBoss = tutorialWaveObject.FindProperty("miniBossEvent");
            tutorialMiniBoss.FindPropertyRelative("debugName").stringValue = "임시 튜토리얼 중간 보스";
            tutorialMiniBoss.FindPropertyRelative("triggerSeconds").floatValue = 90f;
            tutorialMiniBoss.FindPropertyRelative("enemy").objectReferenceValue = miniBoss;
            tutorialMiniBoss.FindPropertyRelative("spawnDistance").floatValue = 10f;
            tutorialMiniBoss.FindPropertyRelative("prototypeSize").vector2Value = new Vector2(1.2f, 1.2f);
            tutorialMiniBoss.FindPropertyRelative("prototypeColor").colorValue = new Color(0.62f, 0.2f, 0.85f);
            var tutorialMainBoss = tutorialWaveObject.FindProperty("mainBossEvent");
            tutorialMainBoss.FindPropertyRelative("debugName").stringValue = "임시 튜토리얼 최종 보스";
            tutorialMainBoss.FindPropertyRelative("triggerSeconds").floatValue = 180f;
            tutorialMainBoss.FindPropertyRelative("enemy").objectReferenceValue = mainBoss;
            tutorialMainBoss.FindPropertyRelative("spawnDistance").floatValue = 8f;
            tutorialMainBoss.FindPropertyRelative("prototypeSize").vector2Value = new Vector2(1.65f, 1.65f);
            tutorialMainBoss.FindPropertyRelative("prototypeColor").colorValue = new Color(0.82f, 0.12f, 0.24f);
            tutorialWaveObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tutorialWave);

            var swordEvolution = CreateOrLoad<WeaponEvolutionData>(DataDirectory + "/Evolution_SwordAttackPower.asset");
            ConfigureDefinition(swordEvolution, "evolution.sword.attack_power", "evolution.sword.attack_power.name", "evolution.sword.attack_power.description");
            var evolutionObject = new SerializedObject(swordEvolution);
            evolutionObject.FindProperty("sourceWeapon").objectReferenceValue = sword;
            evolutionObject.FindProperty("requiredWeaponLevel").intValue = WeaponEvolutionData.PrototypeRequiredWeaponLevel;
            evolutionObject.FindProperty("requiredPassive").objectReferenceValue = passives[0];
            evolutionObject.FindProperty("requiredPassiveLevel").intValue = WeaponEvolutionData.PrototypeRequiredPassiveLevel;
            evolutionObject.FindProperty("additionalRequiredPassive").objectReferenceValue = passives[9];
            evolutionObject.FindProperty("additionalRequiredPassiveLevel").intValue = 3;
            evolutionObject.FindProperty("evolvedWeapon").objectReferenceValue = evolvedSword;
            evolutionObject.FindProperty("debugDisplayName").stringValue = "임시 진화 도검";
            evolutionObject.FindProperty("debugDescription").stringValue = "환도 Lv5 + 공격력 Lv3 + 행운 Lv3 · 2회 공격마다 검기 / 순차 낙뢰 교대";
            evolutionObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(swordEvolution);

            var spearEvolution = CreateOrLoad<WeaponEvolutionData>(DataDirectory + "/Evolution_SpearArea.asset");
            ConfigureEvolution(spearEvolution, "evolution.spear.area", "evolution.spear.area.name",
                "evolution.spear.area.description", spear, 5, passives[2], 3, evolvedSpear,
                "임시 진화 창", "임시 창 Lv5 + 임시 공격 범위 Lv3 · 넓고 빠른 찌르기로 진화");

            var bowEvolution = CreateOrLoad<WeaponEvolutionData>(DataDirectory + "/Evolution_BowAttackSpeed.asset");
            ConfigureEvolution(bowEvolution, "evolution.bow.attack_speed", "evolution.bow.attack_speed.name",
                "evolution.bow.attack_speed.description", bow, 5, passives[1], 3, evolvedBow,
                "임시 진화 활", "임시 활 Lv5 + 임시 공격 속도 Lv3 · 빠른 부채꼴 사격으로 진화");

            var matchlockEvolution = CreateOrLoad<WeaponEvolutionData>(DataDirectory + "/Evolution_MatchlockMagnetism.asset");
            ConfigureEvolution(matchlockEvolution, "evolution.matchlock.magnetism", "evolution.matchlock.magnetism.name",
                "evolution.matchlock.magnetism.description", matchlock, 5, passives[7], 3, evolvedMatchlock,
                "임시 진화 조총", "임시 조총 Lv5 + 임시 자력 Lv3 · 긴 사거리의 강한 사격으로 진화");

            BuildExpansionWeapons(passives, out var extraWeapons, out var extraEvolved, out var extraEvolutions);

            var stage = CreateOrLoad<PrototypeStageData>(DataDirectory + "/Stage_CombatSandbox.asset");
            ConfigureDefinition(stage, "stage.prototype.combat", "stage.prototype.combat.name", "stage.prototype.combat.description");
            var stageObject = new SerializedObject(stage);
            stageObject.FindProperty("character").objectReferenceValue = character;
            stageObject.FindProperty("startingWeapon").objectReferenceValue = sword;
            var weaponPool = stageObject.FindProperty("weaponPool");
            weaponPool.arraySize = 3 + extraWeapons.Length;
            weaponPool.GetArrayElementAtIndex(0).objectReferenceValue = spear;
            weaponPool.GetArrayElementAtIndex(1).objectReferenceValue = bow;
            weaponPool.GetArrayElementAtIndex(2).objectReferenceValue = matchlock;
            for (var i = 0; i < extraWeapons.Length; i++) weaponPool.GetArrayElementAtIndex(3 + i).objectReferenceValue = extraWeapons[i];
            stageObject.FindProperty("infantry").objectReferenceValue = infantry;
            var enemyPool = stageObject.FindProperty("enemyPool");
            enemyPool.arraySize = 3;
            enemyPool.GetArrayElementAtIndex(0).objectReferenceValue = infantry;
            enemyPool.GetArrayElementAtIndex(1).objectReferenceValue = enemySpearman;
            enemyPool.GetArrayElementAtIndex(2).objectReferenceValue = enemyArcher;
            stageObject.FindProperty("experienceCurve").objectReferenceValue = curve;
            stageObject.FindProperty("wave").objectReferenceValue = wave;
            stageObject.FindProperty("chapterBossReward").boolValue = true;
            stageObject.FindProperty("representativeCollectibleId").stringValue = "heritage.1111100010000";
            var passivePool = stageObject.FindProperty("passivePool");
            passivePool.arraySize = passives.Length;
            for (var i = 0; i < passives.Length; i++)
            {
                passivePool.GetArrayElementAtIndex(i).objectReferenceValue = passives[i];
            }
            var evolutionPool = stageObject.FindProperty("evolutionPool");
            evolutionPool.arraySize = 4 + extraEvolutions.Length;
            evolutionPool.GetArrayElementAtIndex(0).objectReferenceValue = swordEvolution;
            evolutionPool.GetArrayElementAtIndex(1).objectReferenceValue = spearEvolution;
            evolutionPool.GetArrayElementAtIndex(2).objectReferenceValue = bowEvolution;
            evolutionPool.GetArrayElementAtIndex(3).objectReferenceValue = matchlockEvolution;
            for (var i = 0; i < extraEvolutions.Length; i++) evolutionPool.GetArrayElementAtIndex(4 + i).objectReferenceValue = extraEvolutions[i];
            stageObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(stage);

            var tutorialStage = CreateOrLoad<PrototypeStageData>(DataDirectory + "/Stage_TutorialPrototype.asset");
            ConfigureDefinition(tutorialStage, "stage.prototype.tutorial", "stage.prototype.tutorial.name", "stage.prototype.tutorial.description");
            var tutorialStageObject = new SerializedObject(tutorialStage);
            tutorialStageObject.FindProperty("character").objectReferenceValue = character;
            tutorialStageObject.FindProperty("startingWeapon").objectReferenceValue = sword;
            var tutorialWeaponPool = tutorialStageObject.FindProperty("weaponPool");
            tutorialWeaponPool.arraySize = 3 + extraWeapons.Length;
            tutorialWeaponPool.GetArrayElementAtIndex(0).objectReferenceValue = spear;
            tutorialWeaponPool.GetArrayElementAtIndex(1).objectReferenceValue = bow;
            tutorialWeaponPool.GetArrayElementAtIndex(2).objectReferenceValue = matchlock;
            for (var i = 0; i < extraWeapons.Length; i++) tutorialWeaponPool.GetArrayElementAtIndex(3 + i).objectReferenceValue = extraWeapons[i];
            tutorialStageObject.FindProperty("infantry").objectReferenceValue = infantry;
            var tutorialEnemyPool = tutorialStageObject.FindProperty("enemyPool");
            tutorialEnemyPool.arraySize = 3;
            tutorialEnemyPool.GetArrayElementAtIndex(0).objectReferenceValue = infantry;
            tutorialEnemyPool.GetArrayElementAtIndex(1).objectReferenceValue = enemySpearman;
            tutorialEnemyPool.GetArrayElementAtIndex(2).objectReferenceValue = enemyArcher;
            tutorialStageObject.FindProperty("experienceCurve").objectReferenceValue = curve;
            tutorialStageObject.FindProperty("wave").objectReferenceValue = tutorialWave;
            tutorialStageObject.FindProperty("chapterBossReward").boolValue = false;
            tutorialStageObject.FindProperty("representativeCollectibleId").stringValue = string.Empty;
            var tutorialPassivePool = tutorialStageObject.FindProperty("passivePool");
            tutorialPassivePool.arraySize = passives.Length;
            for (var i = 0; i < passives.Length; i++)
                tutorialPassivePool.GetArrayElementAtIndex(i).objectReferenceValue = passives[i];
            var tutorialEvolutionPool = tutorialStageObject.FindProperty("evolutionPool");
            tutorialEvolutionPool.arraySize = 4 + extraEvolutions.Length;
            tutorialEvolutionPool.GetArrayElementAtIndex(0).objectReferenceValue = swordEvolution;
            tutorialEvolutionPool.GetArrayElementAtIndex(1).objectReferenceValue = spearEvolution;
            tutorialEvolutionPool.GetArrayElementAtIndex(2).objectReferenceValue = bowEvolution;
            tutorialEvolutionPool.GetArrayElementAtIndex(3).objectReferenceValue = matchlockEvolution;
            for (var i = 0; i < extraEvolutions.Length; i++) tutorialEvolutionPool.GetArrayElementAtIndex(4 + i).objectReferenceValue = extraEvolutions[i];
            tutorialStageObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tutorialStage);

            var charger = CreateOrLoad<EnemyData>(DataDirectory + "/Enemy_Charger.asset");
            ConfigureDefinition(charger, "enemy.charger", "enemy.charger.name", "enemy.charger.description");
            ConfigureEnemy(charger, 65f, 2.0f, 14f, 4, EnemyBehaviourType.Charger, 3f, 2.2f, 0.7f, 0.9f, 7f, 1.8f,
                new Color(1f, 0.4f, 0.2f), new Vector2(0.8f, 0.8f));
            var burstArcher = CreateOrLoad<EnemyData>(DataDirectory + "/Enemy_BurstArcher.asset");
            ConfigureDefinition(burstArcher, "enemy.burst_archer", "enemy.burst_archer.name", "enemy.burst_archer.description");
            ConfigureEnemy(burstArcher, 45f, 1.6f, 8f, 4, EnemyBehaviourType.BurstArcher, 6f, 2.2f, 0.6f, 0.3f, 6f, 2f,
                new Color(0.65f, 0.4f, 1f), new Vector2(0.7f, 0.7f));
            var campaignStages = new PrototypeStageData[TemporaryStageCatalog.Count - 2];
            var campaignBosses = new EnemyData[TemporaryStageCatalog.ChapterCount * 2];
            for (var chapter = 1; chapter <= TemporaryStageCatalog.ChapterCount; chapter++)
            {
                var chapterBoss = CreateOrLoad<EnemyData>(DataDirectory + $"/Enemy_Chapter{chapter:00}_Boss.asset");
                EditorUtility.CopySerialized(mainBoss, chapterBoss);
                ConfigureDefinition(chapterBoss, $"enemy.chapter{chapter:00}.boss", "enemy.main_boss.name", "enemy.main_boss.description");
                SetFloat(chapterBoss, "maxHealth", mainBoss.MaxHealth * (1f + (chapter - 1) * 0.18f));
                SetFloat(chapterBoss, "attackCooldown", mainBoss.AttackCooldown / (1f + (chapter - 1) * 0.06f));
                SetInt(chapterBoss, "bossPatternStyle", (chapter - 1) % 3);
                var chapterMini = CreateOrLoad<EnemyData>(DataDirectory + $"/Enemy_Chapter{chapter:00}_MiniBoss.asset");
                EditorUtility.CopySerialized(chapter % 3 == 2 ? enemySpearman : chapter % 3 == 0 ? enemyArcher : miniBoss, chapterMini);
                ConfigureDefinition(chapterMini, $"enemy.chapter{chapter:00}.miniboss", "enemy.miniboss.name", "enemy.miniboss.description");
                SetFloat(chapterMini, "maxHealth", miniBoss.MaxHealth * (1f + (chapter - 1) * 0.12f));
                SetInt(chapterMini, "experienceValue", miniBoss.ExperienceValue);
                campaignBosses[(chapter - 1) * 2] = chapterBoss;
                campaignBosses[(chapter - 1) * 2 + 1] = chapterMini;
                for (var number = 1; number <= TemporaryStageCatalog.StagesPerChapter; number++)
                {
                    var index = 2 + (chapter - 1) * 5 + number - 1;
                    var campaignWave = CreateOrLoad<WaveData>(DataDirectory + $"/Wave_Chapter{chapter:00}_{number:00}.asset");
                    EditorUtility.CopySerialized(wave, campaignWave);
                    var campaignWaveObject = new SerializedObject(campaignWave);
                    var campaignSegments = campaignWaveObject.FindProperty("segments");
                    var difficulty = 1f + (chapter - 1) * 0.12f + (number - 1) * 0.06f;
                    for (var segment = 0; segment < campaignSegments.arraySize; segment++)
                    {
                        var item = campaignSegments.GetArrayElementAtIndex(segment);
                        item.FindPropertyRelative("healthMultiplier").floatValue *= difficulty;
                        item.FindPropertyRelative("damageMultiplier").floatValue *= difficulty;
                        item.FindPropertyRelative("spawnInterval").floatValue /= 1f + (number - 1) * 0.05f;
                        item.FindPropertyRelative("maximumAliveEnemies").intValue = Mathf.Min(120, item.FindPropertyRelative("maximumAliveEnemies").intValue + (number - 1) * 3);
                        item.FindPropertyRelative("spawnInterval").floatValue = Joseon.Gameplay.Stage.WaveBalanceAnalyzer.SafeSpawnInterval(
                            item.FindPropertyRelative("spawnInterval").floatValue,
                            item.FindPropertyRelative("maximumAliveEnemies").intValue,
                            item.FindPropertyRelative("damageMultiplier").floatValue,
                            item.FindPropertyRelative("speedMultiplier").floatValue);
                    }
                    foreach (var eventName in new[] { "miniBossEvent", "secondMiniBossEvent" })
                        campaignWaveObject.FindProperty(eventName).FindPropertyRelative("enemy").objectReferenceValue = chapterMini;
                    campaignWaveObject.FindProperty("mainBossEvent").FindPropertyRelative("enemy").objectReferenceValue = chapterBoss;
                    campaignWaveObject.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(campaignWave);
                    var campaignStage = CreateOrLoad<PrototypeStageData>(DataDirectory + $"/Stage_Chapter{chapter:00}_{number:00}.asset");
                    EditorUtility.CopySerialized(stage, campaignStage);
                    ConfigureDefinition(campaignStage, TemporaryStageCatalog.Id(index), "stage.campaign_title", "stage.campaign_description");
                    var campaignStageObject = new SerializedObject(campaignStage);
                    campaignStageObject.FindProperty("wave").objectReferenceValue = campaignWave;
                    campaignStageObject.FindProperty("chapterBossReward").boolValue = number == 5;
                    campaignStageObject.FindProperty("representativeCollectibleId").stringValue = number == 5
                        ? NationalTreasureCatalog.Get(NationalTreasureCatalog.Count * (chapter - 1) / TemporaryStageCatalog.ChapterCount).id : string.Empty;
                    var troops = new[] { infantry, enemySpearman, enemyArcher, charger, burstArcher };
                    campaignStageObject.FindProperty("enemyPool").arraySize = troops.Length;
                    for (var troop = 0; troop < troops.Length; troop++)
                        campaignStageObject.FindProperty("enemyPool").GetArrayElementAtIndex(troop).objectReferenceValue = troops[(troop + chapter - 1) % troops.Length];
                    campaignStageObject.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(campaignStage);
                    campaignStages[index - 2] = campaignStage;
                }
            }

            var allStages = new PrototypeStageData[TemporaryStageCatalog.Count];
            allStages[0] = stage;
            allStages[1] = tutorialStage;
            System.Array.Copy(campaignStages, 0, allStages, 2, campaignStages.Length);
            var environments = PrototypeEnvironmentBuilder.Configure(allStages);
            var registry = CreateOrLoad<ContentRegistry>(DataDirectory + "/ContentRegistry_Prototype.asset");
            var registryObject = new SerializedObject(registry);
            var definitions = registryObject.FindProperty("definitions");
            definitions.arraySize = 22 + passives.Length + campaignStages.Length + campaignBosses.Length + extraWeapons.Length * 3 + environments.Length;
            definitions.GetArrayElementAtIndex(0).objectReferenceValue = character;
            definitions.GetArrayElementAtIndex(1).objectReferenceValue = sword;
            definitions.GetArrayElementAtIndex(2).objectReferenceValue = spear;
            definitions.GetArrayElementAtIndex(3).objectReferenceValue = bow;
            definitions.GetArrayElementAtIndex(4).objectReferenceValue = infantry;
            definitions.GetArrayElementAtIndex(5).objectReferenceValue = stage;
            definitions.GetArrayElementAtIndex(6).objectReferenceValue = evolvedSword;
            definitions.GetArrayElementAtIndex(7).objectReferenceValue = swordEvolution;
            definitions.GetArrayElementAtIndex(8).objectReferenceValue = miniBoss;
            definitions.GetArrayElementAtIndex(9).objectReferenceValue = enemySpearman;
            definitions.GetArrayElementAtIndex(10).objectReferenceValue = enemyArcher;
            definitions.GetArrayElementAtIndex(11).objectReferenceValue = mainBoss;
            definitions.GetArrayElementAtIndex(12).objectReferenceValue = tutorialStage;
            definitions.GetArrayElementAtIndex(13).objectReferenceValue = evolvedSpear;
            definitions.GetArrayElementAtIndex(14).objectReferenceValue = spearEvolution;
            definitions.GetArrayElementAtIndex(15).objectReferenceValue = evolvedBow;
            definitions.GetArrayElementAtIndex(16).objectReferenceValue = bowEvolution;
            definitions.GetArrayElementAtIndex(17).objectReferenceValue = evolvedMatchlock;
            definitions.GetArrayElementAtIndex(18).objectReferenceValue = matchlockEvolution;
            for (var i = 0; i < passives.Length; i++)
            {
                definitions.GetArrayElementAtIndex(19 + i).objectReferenceValue = passives[i];
            }
            for (var i = 0; i < campaignStages.Length; i++) definitions.GetArrayElementAtIndex(19 + passives.Length + i).objectReferenceValue = campaignStages[i];
            for (var i = 0; i < campaignBosses.Length; i++) definitions.GetArrayElementAtIndex(19 + passives.Length + campaignStages.Length + i).objectReferenceValue = campaignBosses[i];
            var extraOffset = 19 + passives.Length + campaignStages.Length + campaignBosses.Length;
            definitions.GetArrayElementAtIndex(extraOffset++).objectReferenceValue = charger;
            definitions.GetArrayElementAtIndex(extraOffset++).objectReferenceValue = burstArcher;
            definitions.GetArrayElementAtIndex(extraOffset++).objectReferenceValue = matchlock;
            for (var i = 0; i < extraWeapons.Length; i++)
            {
                definitions.GetArrayElementAtIndex(extraOffset++).objectReferenceValue = extraWeapons[i];
                definitions.GetArrayElementAtIndex(extraOffset++).objectReferenceValue = extraEvolved[i];
                definitions.GetArrayElementAtIndex(extraOffset++).objectReferenceValue = extraEvolutions[i];
            }
            foreach (var environment in environments) definitions.GetArrayElementAtIndex(extraOffset++).objectReferenceValue = environment;
            registryObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(registry);
            registry.Rebuild();

            return allStages;
        }

        private static void BuildExpansionWeapons(PassiveData[] passives, out WeaponData[] weapons,
            out WeaponData[] evolved, out WeaponEvolutionData[] evolutions)
        {
            var ids = new[] { "coins", "fire", "explosive" };
            var names = new[] { "임시 도깨비불", "임시 화염 지대", "임시 폭발 투척" };
            var types = new[] { WeaponBehaviourType.OrbitCoins, WeaponBehaviourType.FireArea,
                WeaponBehaviourType.ThrownExplosion };
            var requirements = new[] { 8, 2, 0 };
            var damage = new[] { 14f, 12f, 45f };
            var cooldown = new[] { 0.45f, 3f, 2.6f };
            var range = new[] { 1.6f, 2.8f, 4f };
            var size = new[] { 0.32f, 1.3f, 1.6f };
            weapons = new WeaponData[ids.Length];
            evolved = new WeaponData[ids.Length];
            evolutions = new WeaponEvolutionData[ids.Length];
            for (var i = 0; i < ids.Length; i++)
            {
                var id = "weapon." + ids[i];
                weapons[i] = CreateOrLoad<WeaponData>(DataDirectory + "/Weapon_" + ids[i] + ".asset");
                ConfigureDefinition(weapons[i], id, id + ".name", id + ".description");
                ConfigureWeapon(weapons[i], damage[i], cooldown[i], range[i], 36f, size[i], 8f, 2f, 5,
                    UpgradeType.SwordDamage, i == 0 ? 0.2f : 0.1f, types[i], names[i],
                    i == 1 ? "강화마다 피해량·지속시간·범위 +10% (합산)" : "강화마다 피해량·범위 +10% (합산)");
                SetInt(weapons[i], "projectileCount", 3);
                SetInt(weapons[i], "orbitRings", 1);
                SetFloat(weapons[i], "orbitSpeed", 2.4f);
                SetFloat(weapons[i], "effectDuration", i == 2 ? 0.18f : 3f);
                SetFloat(weapons[i], "tickInterval", 0.5f);
                SetFloat(weapons[i], "activationDelay", 0.75f);
                evolved[i] = CreateOrLoad<WeaponData>(DataDirectory + "/Weapon_" + ids[i] + "Evolved.asset");
                EditorUtility.CopySerialized(weapons[i], evolved[i]);
                ConfigureDefinition(evolved[i], id + ".evolved", id + ".evolved.name", id + ".evolved.description");
                SetFloat(evolved[i], "damage", damage[i] * 2.2f);
                SetFloat(evolved[i], "cooldown", cooldown[i] * 0.75f);
                SetFloat(evolved[i], "secondarySize", size[i] * 1.5f);
                SetInt(evolved[i], "maxLevel", 1);
                SetInt(evolved[i], "projectileCount", 6);
                SetInt(evolved[i], "orbitRings", 2);
                SetFloat(evolved[i], "tickInterval", 0.35f);
                SetFloat(evolved[i], "effectDuration", i == 2 ? 0.18f : 4f);
                SetFloat(evolved[i], "projectileSpeed", 10f);
                SetFloat(evolved[i], "arcDegrees", 48f);
                SetString(evolved[i], "debugDisplayName", "임시 진화 " + names[i].Substring(3));
                evolutions[i] = CreateOrLoad<WeaponEvolutionData>(DataDirectory + "/Evolution_" + ids[i] + ".asset");
                ConfigureEvolution(evolutions[i], "evolution." + ids[i], "evolution." + ids[i] + ".name",
                    "evolution." + ids[i] + ".description", weapons[i], 5, passives[requirements[i]], 3, evolved[i],
                    "임시 진화 " + names[i].Substring(3), names[i] + " Lv5 + " + passives[requirements[i]].ToUpgradeDefinition().Title + " Lv3");
                if (i == 0)
                {
                    PrototypeSpiritFlameRevisionBuilder.ConfigureWisps(weapons[i], false);
                    PrototypeSpiritFlameRevisionBuilder.ConfigureWisps(evolved[i], true);
                }
            }
        }

        private static void ConfigureWaveSegment(
            SerializedProperty segment,
            string name,
            float startSeconds,
            float spawnInterval,
            int maximumAlive,
            float healthMultiplier,
            float speedMultiplier,
            float damageMultiplier,
            float experienceMultiplier)
        {
            segment.FindPropertyRelative("debugName").stringValue = name;
            segment.FindPropertyRelative("startSeconds").floatValue = startSeconds;
            segment.FindPropertyRelative("spawnInterval").floatValue = spawnInterval;
            segment.FindPropertyRelative("maximumAliveEnemies").intValue = maximumAlive;
            segment.FindPropertyRelative("healthMultiplier").floatValue = healthMultiplier;
            segment.FindPropertyRelative("speedMultiplier").floatValue = speedMultiplier;
            segment.FindPropertyRelative("damageMultiplier").floatValue = damageMultiplier;
            segment.FindPropertyRelative("experienceMultiplier").floatValue = experienceMultiplier;
        }

        private static void ConfigureWeapon(
            WeaponData weapon,
            float damage,
            float cooldown,
            float range,
            float arcDegrees,
            float secondarySize,
            float projectileSpeed,
            float projectileLifetime,
            int maxLevel,
            UpgradeType effect,
            float effectValue,
            WeaponBehaviourType behaviour,
            string displayName,
            string description)
        {
            SetFloat(weapon, "damage", damage);
            SetFloat(weapon, "cooldown", cooldown);
            SetFloat(weapon, "range", range);
            SetFloat(weapon, "arcDegrees", arcDegrees);
            SetFloat(weapon, "secondarySize", secondarySize);
            SetFloat(weapon, "projectileSpeed", projectileSpeed);
            SetFloat(weapon, "projectileLifetime", projectileLifetime);
            SetInt(weapon, "maxLevel", maxLevel);
            SetInt(weapon, "levelUpEffect", (int)effect);
            SetFloat(weapon, "levelUpEffectValue", effectValue);
            SetInt(weapon, "behaviour", (int)behaviour);
            SetString(weapon, "debugDisplayName", displayName);
            SetString(weapon, "debugLevelUpDescription", description);
        }

        private static void ConfigureEvolution(
            WeaponEvolutionData evolution,
            string id,
            string nameKey,
            string descriptionKey,
            WeaponData sourceWeapon,
            int requiredWeaponLevel,
            PassiveData requiredPassive,
            int requiredPassiveLevel,
            WeaponData evolvedWeapon,
            string debugDisplayName,
            string debugDescription)
        {
            ConfigureDefinition(evolution, id, nameKey, descriptionKey);
            var serialized = new SerializedObject(evolution);
            serialized.FindProperty("sourceWeapon").objectReferenceValue = sourceWeapon;
            serialized.FindProperty("requiredWeaponLevel").intValue = requiredWeaponLevel;
            serialized.FindProperty("requiredPassive").objectReferenceValue = requiredPassive;
            serialized.FindProperty("requiredPassiveLevel").intValue = requiredPassiveLevel;
            serialized.FindProperty("evolvedWeapon").objectReferenceValue = evolvedWeapon;
            serialized.FindProperty("debugDisplayName").stringValue = debugDisplayName;
            serialized.FindProperty("debugDescription").stringValue = debugDescription;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(evolution);
        }

        private static void ConfigureEnemy(
            EnemyData enemy,
            float health,
            float moveSpeed,
            float damage,
            int experience,
            EnemyBehaviourType behaviour,
            float attackRange,
            float attackCooldown,
            float attackWindup,
            float attackWidth,
            float projectileSpeed,
            float projectileLifetime,
            Color color,
            Vector2 size)
        {
            var serialized = new SerializedObject(enemy);
            serialized.FindProperty("maxHealth").floatValue = health;
            serialized.FindProperty("moveSpeed").floatValue = moveSpeed;
            serialized.FindProperty("contactDamage").floatValue = damage;
            serialized.FindProperty("experienceValue").intValue = experience;
            serialized.FindProperty("behaviour").intValue = (int)behaviour;
            serialized.FindProperty("attackRange").floatValue = attackRange;
            serialized.FindProperty("attackCooldown").floatValue = attackCooldown;
            serialized.FindProperty("attackWindup").floatValue = attackWindup;
            serialized.FindProperty("attackWidth").floatValue = attackWidth;
            serialized.FindProperty("projectileSpeed").floatValue = projectileSpeed;
            serialized.FindProperty("projectileLifetime").floatValue = projectileLifetime;
            serialized.FindProperty("prototypeColor").colorValue = color;
            serialized.FindProperty("prototypeSize").vector2Value = size;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(enemy);
        }

        private static PassiveData BuildPassive(
            string fileName,
            string id,
            string displayName,
            string description,
            UpgradeType effect,
            float value)
        {
            var passive = CreateOrLoad<PassiveData>(DataDirectory + "/" + fileName);
            ConfigureDefinition(passive, id, id + ".name", id + ".description");
            SetInt(passive, "maxLevel", 5);
            SetInt(passive, "effect", (int)effect);
            SetFloat(passive, "effectValue", value);
            SetString(passive, "debugDisplayName", displayName);
            SetString(passive, "debugDescription", description);
            return passive;
        }

        private static T CreateOrLoad<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void ConfigureDefinition(ContentDefinition definition, string id, string nameKey, string descriptionKey)
        {
            var serialized = new SerializedObject(definition);
            serialized.FindProperty("id").stringValue = id;
            serialized.FindProperty("nameLocalizationKey").stringValue = nameKey;
            serialized.FindProperty("descriptionLocalizationKey").stringValue = descriptionKey;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
        }

        private static void SetFloat(Object target, string propertyName, float value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static void SetInt(Object target, string propertyName, int value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static void SetString(Object target, string propertyName, string value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
