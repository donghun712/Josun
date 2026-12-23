using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using Object = UnityEngine.Object;

namespace Joseon.Editor
{
    // Map-only migration: never rerun the campaign/content/weapon builders here.
    public static class CampaignMapPolishBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private const string Atlas = "Assets/_Project/Resources/ProductionArt/Campaign_Structures_v2.png";
        public static readonly string[] SpriteNames = { "ThatchedHouse", "Warehouse", "Palisade", "Watchtower", "CourtyardWall", "Hall", "Well", "SupplyStack", "Jetty", "CharredStorehouse", "Granite", "GuardHut" };
        private sealed class Plan
        {
            public string identity;
            public readonly List<StageObstaclePlacement> obstacles = new List<StageObstaclePlacement>();
            public readonly List<StageSurfacePlacement> surfaces = new List<StageSurfacePlacement>();
            public readonly List<StageSceneryPlacement> scenery = new List<StageSceneryPlacement>();
            public void Solid(StageObstacleKind kind, float x, float y, float w, float h) => obstacles.Add(new StageObstaclePlacement(new Vector2(x, y), new Vector2(w, h), kind));
            public void Prop(StageSceneryKind kind, float x, float y, float w, float h, float angle = 0) => scenery.Add(new StageSceneryPlacement(new Vector2(x, y), new Vector2(w, h), kind, angle));
            public bool TryTree(Vector2 point)
            {
                var area = new Rect(point - Vector2.one * 1.6f, Vector2.one * 3.2f);
                if (obstacles.Any(o => o.ToObstacle().Footprint.Overlaps(area))) return false;
                Solid(StageObstacleKind.Tree, point.x, point.y, .6f, .5f); return true;
            }
            public void Patch(StageSurfaceKind kind, float x, float y, float w, float h, float rotation = 0) => surfaces.Add(new StageSurfacePlacement(new Vector2(x, y), new Vector2(w, h), kind, rotation, Tint(kind)));
            public void Route(float width, params Vector2[] points)
            {
                for (var i = 1; i < points.Length; i++)
                {
                    var delta = points[i] - points[i - 1];
                    Patch(StageSurfaceKind.Road, (points[i].x + points[i - 1].x) * .5f, (points[i].y + points[i - 1].y) * .5f,
                        delta.magnitude + .6f, width, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                }
            }
            public void Hamlet(float x, float y, bool burned = false)
            {
                Solid(burned ? StageObstacleKind.CharredStorehouse : StageObstacleKind.ThatchedHouse, x, y, 6, 2.8f);
                Solid(burned ? StageObstacleKind.Ruin : StageObstacleKind.House, x + (x > 0 ? -1 : 1), y - 6, 5, 2.5f);
                Solid(StageObstacleKind.Well, x + (x > 0 ? -3.5f : 3.5f), y - 3, 1.3f, 1.2f);
                Patch(burned ? StageSurfaceKind.Ash : StageSurfaceKind.Dirt, x, y - 2.5f, 9, 10);
                if (burned) Prop(StageSceneryKind.Rubble, x + 2, y - 4, 2.7f, 1.6f);
            }
            public void Camp(float x, float y)
            {
                Solid(StageObstacleKind.Tent, x, y, 5.4f, 2.8f);
                Solid(StageObstacleKind.SupplyStack, x + (x > 0 ? -3 : 3), y - 4, 2.4f, 1.7f);
                Prop(StageSceneryKind.Banner, x - 3, y, .8f, 2.4f);
                Patch(StageSurfaceKind.Dirt, x, y - 1, 9, 8);
            }
            public void Court(float x, float y, bool hall)
            {
                Patch(StageSurfaceKind.Paving, x, y - 2.5f, 12, 11);
                Solid(hall ? StageObstacleKind.Hall : StageObstacleKind.House, x, y + 1, hall ? 10.5f : 7f, 3.5f);
                Solid(StageObstacleKind.CourtyardWall, x, y - 7, 8, .7f);
                Solid(StageObstacleKind.Well, x + (x > 0 ? -3 : 3), y - 3.8f, 1.4f, 1.25f);
                Prop(StageSceneryKind.Lantern, x - 4, y - 2, .65f, 1.5f);
                Prop(StageSceneryKind.Lantern, x + 4, y - 2, .65f, 1.5f);
            }
        }
        private static Vector2 V(float x, float y) => new Vector2(x, y);
        private static Color Tint(StageSurfaceKind kind) => kind switch {
            StageSurfaceKind.Dirt => new Color(.74f, .7f, .58f, .58f), StageSurfaceKind.Grass => new Color(.73f, .82f, .59f, .4f),
            StageSurfaceKind.Paving => new Color(.91f, .91f, .83f), StageSurfaceKind.Sand => new Color(.96f, .88f, .67f, .88f),
            StageSurfaceKind.Ash => new Color(.74f, .72f, .69f, .92f), StageSurfaceKind.Snow => new Color(.95f, .96f, 1f, .92f),
            StageSurfaceKind.Water => new Color(.62f, .77f, .86f), _ => Color.white };

        [MenuItem("Joseon/Polish Non-Final Campaign Maps")]
        public static void ApplyFromCommandLine()
        {
            ConfigureAtlas();
            var ko = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_ko.asset");
            var en = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_en.asset");
            var report = new List<MapReport>();
            for (var chapter = 1; chapter <= 6; chapter++) for (var number = 1; number <= 4; number++)
            {
                var index = 2 + (chapter - 1) * 5 + number - 1; var spec = CampaignStageCatalog.Get(index); var plan = Design(chapter, number);
                var data = AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(Root + $"Environment_{index:00}.asset");
                var so = new SerializedObject(data);
                so.FindProperty("mapIdentity").stringValue = plan.identity;
                WriteObstacles(so.FindProperty("obstaclePlacements"), plan.obstacles);
                WriteSurfaces(so.FindProperty("surfacePlacements"), plan.surfaces);
                WriteScenery(so.FindProperty("sceneryPlacements"), plan.scenery);
                so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(data);
                var description = plan.identity + " · 구조물을 돌아 이동하는 열린 순환 동선 · 48m 반복 지형";
                ko.AddEntry(data.DescriptionLocalizationKey, description);
                en.AddEntry(data.DescriptionLocalizationKey, "Distinct battlefield structures, open looping paths and repeating 48m terrain.");
                Validate(data);
                report.Add(new MapReport { chapter = chapter, number = number, title = spec.Title, identity = plan.identity,
                    obstacles = plan.obstacles.Count, surfaces = plan.surfaces.Count, props = plan.scenery.Count });
            }
            EditorUtility.SetDirty(ko); EditorUtility.SetDirty(en); EditorUtility.SetDirty(ko.SharedData);
            AssetDatabase.SaveAssets(); PrototypeLocalization.ClearCache();
            Directory.CreateDirectory("Reports");
            File.WriteAllText("Reports/Campaign_Map_Polish_v2.json", JsonUtility.ToJson(new Report { maps = report.ToArray() }, true));
            RenderPreview(); Debug.Log("Map polish applied to 24 non-final maps. All six chapter-final maps and combat data left untouched.");
        }
        public static void BuildWindowsFromCommandLine()
        { RenderPreview(); PrototypeWindowsBuild.BuildFromCommandLine(); }

        private static Plan Design(int chapter, int number)
        {
            var p = new Plan();
            // Every district has its own landmark and a genuinely different arrangement.
            // Avoid a uniform gate, four huts and giant cross on every battlefield.
            switch (chapter * 10 + number)
            {
                case 11:
                    p.identity = "압록강 둔영 · 목책 야영지와 군량 창고";
                    p.Camp(-9, 9); p.Camp(11, -11); p.Solid(StageObstacleKind.Warehouse, 9, 9, 9, 3.5f);
                    p.Solid(StageObstacleKind.Palisade, -10, 18, 10, .8f); p.Solid(StageObstacleKind.Watchtower, -18, 14, 2.4f, 2);
                    p.Solid(StageObstacleKind.Well, -5, -5, 1.4f, 1.3f); p.Solid(StageObstacleKind.Cart, 6, -5, 2.6f, 1.4f);
                    p.Route(3.8f, V(-24, 0), V(-5, -2), V(0, 0), V(14, 2), V(24, 0));
                    p.Route(3.2f, V(0, -24), V(-2, -13), V(0, 0), V(2, 16), V(0, 24));
                    p.Patch(StageSurfaceKind.Dirt, 9, 7, 13, 11); break;
                case 12:
                    p.identity = "장마 속 행군 · 바위 능선과 길가 쉼터";
                    p.Solid(StageObstacleKind.ThatchedHouse, -11, 8, 6, 3); p.Camp(12, -13);
                    p.Solid(StageObstacleKind.Cart, -7, -7, 2.8f, 1.4f); p.Solid(StageObstacleKind.Well, 6, 6, 1.4f, 1.3f);
                    foreach (var point in new[] { V(-16, 17), V(-10, 15), V(7, -6), V(16, 7), V(15, 15) }) p.Solid(StageObstacleKind.Granite, point.x, point.y, 3.5f, 2.1f);
                    p.Route(4.3f, V(-24, 0), V(-14, -4), V(-4, -3), V(0, 0), V(8, 2), V(24, 0));
                    p.Route(3, V(0, -24), V(3, -18), V(0, 0), V(-3, 11), V(0, 24));
                    p.Patch(StageSurfaceKind.Dirt, -3, -9, 9, 7, 24); p.Patch(StageSurfaceKind.Grass, 11, 13, 13, 11); break;
                case 13:
                    p.identity = "회군로 · 군량 수레와 길목 목책";
                    p.Solid(StageObstacleKind.Warehouse, -11, 10, 9, 3.5f); p.Hamlet(12, -8);
                    p.Solid(StageObstacleKind.Palisade, 10, 13, 8, .7f); p.Solid(StageObstacleKind.Watchtower, 16, 15, 2.5f, 2);
                    p.Solid(StageObstacleKind.Cart, -8, -7, 2.6f, 1.4f); p.Solid(StageObstacleKind.Cart, -12, -10, 2.6f, 1.4f);
                    p.Solid(StageObstacleKind.SupplyStack, -15, 6, 2.6f, 1.8f);
                    p.Route(4, V(-24, 0), V(0, 0), V(11, 4), V(24, 0));
                    p.Route(3.7f, V(0, -24), V(2, -17), V(0, 0), V(-3, 6), V(0, 24));
                    p.Patch(StageSurfaceKind.Dirt, -10, -8, 13, 9); break;
                case 14:
                    p.identity = "개경 외곽 · 초가 마을과 돌담 샛길";
                    p.Hamlet(-12, 12); p.Hamlet(12, -9); p.Solid(StageObstacleKind.House, 11, 11, 7, 3);
                    p.Solid(StageObstacleKind.CourtyardWall, 10, 5, 7, .7f); p.Solid(StageObstacleKind.CourtyardWall, -11, -8, 9, .7f);
                    p.Solid(StageObstacleKind.ThatchedHouse, -12, -15, 6, 3);
                    p.Route(3.4f, V(-24, 0), V(-5, 2), V(0, 0), V(24, 0));
                    p.Route(3.2f, V(0, -24), V(-3, -10), V(0, 0), V(3, 14), V(0, 24)); break;
                case 21:
                    p.identity = "궁궐 밖 집결 · 관청 마당과 담장 길목";
                    p.Court(10, 11, true); p.Solid(StageObstacleKind.Warehouse, -11, 10, 9, 3);
                    p.Camp(-12, -10); p.Solid(StageObstacleKind.CourtyardWall, 11, -10, 10, .8f); p.Solid(StageObstacleKind.House, 12, -16, 7, 3);
                    p.Route(4.5f, V(-24, 0), V(0, 0), V(24, 0)); p.Route(4.2f, V(0, -24), V(-2, -12), V(0, 0), V(0, 24));
                    p.Patch(StageSurfaceKind.Paving, -10, 4, 14, 5); break;
                case 22:
                    p.identity = "골목의 충돌 · 기와집 군락과 열린 샛골목";
                    foreach (var point in new[] { V(-13, 15), V(-13, 7), V(12, 13), V(12, 5), V(-11, -7), V(-11, -16), V(12, -13) }) p.Solid(StageObstacleKind.House, point.x, point.y, 7, 3.2f);
                    p.Solid(StageObstacleKind.Well, 5, -6, 1.5f, 1.3f); p.Solid(StageObstacleKind.CourtyardWall, 11, -6, 6, .7f);
                    p.Solid(StageObstacleKind.SupplyStack, -6, 4, 2.2f, 1.5f); p.Solid(StageObstacleKind.CourtyardWall, -12, -21, 7, .7f);
                    p.Route(3.4f, V(-24, 0), V(-5, -2), V(0, 0), V(24, 0));
                    p.Route(3, V(0, -24), V(3, -13), V(0, 0), V(-4, 13), V(0, 24));
                    p.Patch(StageSurfaceKind.Dirt, -11, 10, 12, 14); p.Patch(StageSurfaceKind.Dirt, 12, -10, 11, 10); break;
                case 23:
                    p.identity = "전각 앞마당 · 큰 전각과 두 개의 석조 마당";
                    p.Court(10, 10, true); p.Court(-11, -9, true);
                    p.Solid(StageObstacleKind.Warehouse, -12, 13, 8, 3.2f); p.Solid(StageObstacleKind.House, 12, -14, 8, 3);
                    p.Solid(StageObstacleKind.CourtyardWall, -11, 6, 9, .8f); p.Solid(StageObstacleKind.CourtyardWall, 11, -7, 8, .8f);
                    p.Patch(StageSurfaceKind.Paving, 0, 0, 10, 10);
                    p.Route(4, V(-24, 0), V(0, 0), V(24, 0)); p.Route(4, V(0, -24), V(0, 24)); break;
                case 24:
                    p.identity = "궁문 접근로 · 호위 초소와 담장 사이 대로";
                    p.Solid(StageObstacleKind.Hall, -11, 12, 10, 3.5f); p.Solid(StageObstacleKind.Hall, 11, 12, 10, 3.5f);
                    foreach (var point in new[] { V(-9, 5), V(9, 5), V(-12, -10), V(12, -10) }) p.Solid(StageObstacleKind.CourtyardWall, point.x, point.y, 7, .8f);
                    p.Solid(StageObstacleKind.House, -12, -16, 7, 3); p.Solid(StageObstacleKind.Warehouse, 12, -17, 8, 3);
                    p.Solid(StageObstacleKind.Well, -5, -5, 1.5f, 1.3f);
                    p.Route(5, V(0, -24), V(0, 24)); p.Route(3.5f, V(-24, 0), V(-12, -2), V(0, 0), V(12, -2), V(24, 0));
                    p.Patch(StageSurfaceKind.Paving, 0, 10, 9, 14); break;
                case 31:
                    p.identity = "한밤의 저택 · 등불 저택과 우물 안뜰";
                    p.Court(10, 9, false); p.Solid(StageObstacleKind.Warehouse, 12, -14, 7, 3);
                    p.Hamlet(-12, -8); p.Solid(StageObstacleKind.CourtyardWall, -11, 12, 10, .8f);
                    p.Solid(StageObstacleKind.House, -11, 17, 8, 3.2f); p.Solid(StageObstacleKind.SupplyStack, -5, 6, 2.2f, 1.7f);
                    p.Route(3.5f, V(-24, 0), V(0, 0), V(14, 1), V(24, 0));
                    p.Route(3, V(0, -24), V(-3, -12), V(0, 0), V(-2, 13), V(0, 24)); break;
                case 32:
                    p.identity = "그늘진 골목 · 담장 미로와 등불 삼거리";
                    p.Solid(StageObstacleKind.House, -12, 14, 8, 3.3f); p.Solid(StageObstacleKind.House, 12, -14, 8, 3.3f);
                    p.Solid(StageObstacleKind.House, -12, -9, 6, 3); p.Solid(StageObstacleKind.Warehouse, 11, 11, 9, 3);
                    foreach (var point in new[] { V(-10, 7), V(12, 5), V(-10, -16), V(10, -7) }) p.Solid(StageObstacleKind.CourtyardWall, point.x, point.y, 9, .8f);
                    p.Solid(StageObstacleKind.Well, -5, -4, 1.4f, 1.3f);
                    p.Route(3.1f, V(-24, 0), V(-6, -2), V(0, 0), V(5, 2), V(24, 0));
                    p.Route(3.2f, V(0, -24), V(3, -11), V(0, 0), V(-3, 11), V(0, 24)); break;
                case 33:
                    p.identity = "관아 앞마당 · 관아 전각과 창고 뒤뜰";
                    p.Court(10, 10, true); p.Solid(StageObstacleKind.Warehouse, -12, 12, 9, 3.5f);
                    p.Solid(StageObstacleKind.Warehouse, -12, -12, 8, 3); p.Solid(StageObstacleKind.SupplyStack, -12, -6, 3, 2);
                    p.Solid(StageObstacleKind.CourtyardWall, 11, -8, 10, .8f); p.Solid(StageObstacleKind.House, 11, -15, 8, 3.5f);
                    p.Patch(StageSurfaceKind.Paving, 0, 0, 11, 9); p.Patch(StageSurfaceKind.Dirt, -12, -10, 13, 13);
                    p.Route(4, V(-24, 0), V(24, 0)); p.Route(3.8f, V(0, -24), V(0, 24)); break;
                case 34:
                    p.identity = "궁궐로 향하는 길 · 야간 검문소와 우회 골목";
                    p.Solid(StageObstacleKind.Watchtower, -6, 10, 2.4f, 2); p.Solid(StageObstacleKind.Palisade, -13, 9, 8, .8f);
                    p.Solid(StageObstacleKind.Watchtower, 6, -10, 2.4f, 2); p.Solid(StageObstacleKind.Palisade, 13, -9, 8, .8f);
                    p.Solid(StageObstacleKind.Hall, 12, 13, 9, 3.5f); p.Solid(StageObstacleKind.House, -12, -15, 8, 3);
                    p.Solid(StageObstacleKind.House, -12, 16, 7, 3); p.Solid(StageObstacleKind.Well, 12, -15, 1.5f, 1.3f);
                    p.Route(4.4f, V(0, -24), V(-2, -14), V(0, 0), V(2, 14), V(0, 24));
                    p.Route(3.2f, V(-24, 0), V(0, 0), V(24, 0)); break;
                case 41:
                    p.identity = "해안 경계선 · 망루와 해안 목책 초소";
                    p.Solid(StageObstacleKind.Watchtower, 9, 8, 2.8f, 2.3f); p.Solid(StageObstacleKind.Palisade, 13, 14, 10, .9f);
                    p.Camp(-11, 10); p.Camp(-11, -12); p.Solid(StageObstacleKind.SupplyStack, 10, -8, 3, 2);
                    p.Solid(StageObstacleKind.Granite, 16, -14, 4, 2.5f); p.Solid(StageObstacleKind.Well, -5, -5, 1.5f, 1.4f);
                    p.Route(3.7f, V(-24, 0), V(0, 0), V(24, 0)); p.Route(3.5f, V(0, -24), V(-2, -13), V(0, 0), V(0, 24));
                    Coast(p, true); break;
                case 42:
                    p.identity = "상륙지 접근로 · 바위 해변과 분산 방어진지";
                    p.Solid(StageObstacleKind.Granite, 12, 12, 5, 3); p.Solid(StageObstacleKind.Granite, 14, -13, 5, 3);
                    p.Solid(StageObstacleKind.Granite, -13, -14, 4, 2.8f); p.Camp(-11, 10);
                    p.Solid(StageObstacleKind.Palisade, 8, 6, 7, .8f); p.Solid(StageObstacleKind.Palisade, -10, -7, 8, .8f);
                    p.Solid(StageObstacleKind.Watchtower, -17, 16, 2.8f, 2); p.Solid(StageObstacleKind.Cart, -6, 5, 2.6f, 1.4f);
                    p.Route(4.2f, V(-24, 0), V(-8, -2), V(0, 0), V(9, 2), V(24, 0)); p.Route(3.2f, V(0, -24), V(0, 24));
                    Coast(p, false); break;
                case 43:
                    p.identity = "의병 집결지 · 초가 마을의 군량 집결 마당";
                    p.Hamlet(-12, 12); p.Hamlet(12, -9); p.Solid(StageObstacleKind.Warehouse, 11, 12, 9, 3.5f);
                    p.Camp(-11, -14); p.Solid(StageObstacleKind.SupplyStack, 7, 5, 3.2f, 2.2f);
                    p.Patch(StageSurfaceKind.Dirt, 0, 0, 14, 11); p.Patch(StageSurfaceKind.Grass, -11, -10, 13, 14);
                    p.Route(3.7f, V(-24, 0), V(24, 0)); p.Route(3.8f, V(0, -24), V(-2, -10), V(0, 0), V(0, 24)); break;
                case 44:
                    p.identity = "수군 보급진 · 군량 창고와 목조 선착장";
                    p.Solid(StageObstacleKind.Warehouse, -11, 12, 10, 4); p.Solid(StageObstacleKind.Warehouse, 10, -12, 10, 4);
                    p.Solid(StageObstacleKind.SupplyStack, -10, 5, 3.2f, 2); p.Solid(StageObstacleKind.Cart, -13, -10, 3, 1.6f);
                    p.Solid(StageObstacleKind.Watchtower, 10, 9, 2.8f, 2.2f); p.Camp(-10, -17);
                    p.Solid(StageObstacleKind.SupplyStack, 6, -5, 3, 2);
                    p.Route(4.5f, V(-24, 0), V(0, 0), V(24, 0)); p.Route(3.8f, V(0, -24), V(2, -17), V(0, 0), V(-2, 15), V(0, 24));
                    Coast(p, true); p.Prop(StageSceneryKind.Jetty, 17, 6, 7, 2.6f); p.Prop(StageSceneryKind.Boat, 19, 10, 2.3f, 5.2f); break;
                case 51:
                    p.identity = "남부 재침 전선 · 무너진 목책과 응급 야영지";
                    p.Camp(-11, 10); p.Camp(11, -11); p.Solid(StageObstacleKind.CharredStorehouse, 11, 12, 8, 3.5f);
                    p.Solid(StageObstacleKind.Palisade, -10, -10, 7, .7f); p.Solid(StageObstacleKind.Granite, -15, -15, 4, 2.5f);
                    p.Solid(StageObstacleKind.Watchtower, -17, 17, 2.6f, 2); p.Solid(StageObstacleKind.SupplyStack, -5, -5, 2.7f, 1.8f);
                    p.Patch(StageSurfaceKind.Ash, 11, 10, 14, 13); p.Patch(StageSurfaceKind.Dirt, -9, -12, 14, 9);
                    p.Route(3.7f, V(-24, 0), V(-4, -2), V(0, 0), V(24, 0)); p.Route(3.2f, V(0, -24), V(0, 0), V(3, 13), V(0, 24)); break;
                case 52:
                    p.identity = "불탄 마을 · 무너진 초가와 검게 탄 우물터";
                    p.Hamlet(-12, 12, true); p.Hamlet(12, -9, true);
                    p.Solid(StageObstacleKind.CharredStorehouse, 12, 12, 8, 3.5f); p.Solid(StageObstacleKind.Ruin, -12, -14, 7, 3.5f);
                    p.Solid(StageObstacleKind.Well, 7, 5, 1.8f, 1.5f);
                    p.Patch(StageSurfaceKind.Ash, -12, -14, 12, 9); p.Patch(StageSurfaceKind.Ash, 12, 11, 12, 11);
                    p.Route(3.5f, V(-24, 0), V(-7, 2), V(0, 0), V(7, -2), V(24, 0)); p.Route(3, V(0, -24), V(0, 24)); break;
                case 53:
                    p.identity = "끊긴 보급로 · 버려진 수레와 창고 잔해";
                    p.Solid(StageObstacleKind.CharredStorehouse, -12, 12, 10, 3.5f); p.Solid(StageObstacleKind.Ruin, 12, -14, 8, 3.5f);
                    foreach (var point in new[] { V(-6, -6), V(-11, -9), V(7, 6), V(12, 9) }) p.Solid(StageObstacleKind.Cart, point.x, point.y, 3, 1.6f);
                    p.Solid(StageObstacleKind.Palisade, 11, 15, 8, .7f); p.Solid(StageObstacleKind.SupplyStack, -13, -15, 3, 2);
                    p.Solid(StageObstacleKind.Well, 6, -6, 1.4f, 1.3f);
                    p.Route(4.3f, V(-24, 0), V(-7, 2), V(0, 0), V(7, -2), V(24, 0));
                    p.Route(3.2f, V(0, -24), V(2, -11), V(0, 0), V(-2, 11), V(0, 24)); p.Patch(StageSurfaceKind.Ash, -11, 10, 14, 12); break;
                case 54:
                    p.identity = "해안 재집결 · 수리 야영지와 불탄 선착장 주변";
                    p.Solid(StageObstacleKind.Warehouse, -11, 12, 9, 3.5f); p.Camp(-12, -11); p.Camp(10, -14);
                    p.Solid(StageObstacleKind.CharredStorehouse, 10, 10, 8, 3.5f); p.Solid(StageObstacleKind.Cart, -7, -5, 2.8f, 1.4f);
                    p.Solid(StageObstacleKind.SupplyStack, 6, -6, 2.7f, 1.8f);
                    p.Route(4.3f, V(-24, 0), V(24, 0)); p.Route(3.5f, V(0, -24), V(0, 0), V(-2, 14), V(0, 24));
                    Coast(p, false); p.Prop(StageSceneryKind.Jetty, 17, -7, 6, 2.5f); p.Prop(StageSceneryKind.Boat, 20, -11, 2.2f, 5); break;
                case 61:
                    p.identity = "북방 초소 · 눈 덮인 망루와 목책 숙영지";
                    p.Solid(StageObstacleKind.Watchtower, 7, 8, 2.8f, 2.2f); p.Solid(StageObstacleKind.Palisade, 13, 13, 10, .9f);
                    p.Solid(StageObstacleKind.GuardHut, -11, 11, 7, 3.5f); p.Solid(StageObstacleKind.GuardHut, 11, -13, 7, 3.5f);
                    p.Solid(StageObstacleKind.Warehouse, -11, -13, 8, 3.2f); p.Solid(StageObstacleKind.SupplyStack, -7, -6, 2.6f, 1.8f);
                    p.Solid(StageObstacleKind.Well, -5, 5, 1.5f, 1.3f);
                    p.Route(3.8f, V(-24, 0), V(0, 0), V(24, 0)); p.Route(3.3f, V(0, -24), V(2, -11), V(0, 0), V(-2, 14), V(0, 24)); break;
                case 62:
                    p.identity = "눈 덮인 길 · 설원 바위 협로와 대피 초가";
                    p.Solid(StageObstacleKind.GuardHut, -12, 12, 7, 3.5f); p.Solid(StageObstacleKind.GuardHut, 12, -13, 7, 3.5f);
                    foreach (var point in new[] { V(-13, -12), V(-8, -6), V(9, 7), V(16, 12), V(-14, 18) }) p.Solid(StageObstacleKind.Granite, point.x, point.y, 4, 2.7f);
                    p.Solid(StageObstacleKind.Cart, -6, 6, 2.6f, 1.4f);
                    p.Route(4.2f, V(-24, 0), V(-12, -2), V(0, 0), V(12, 2), V(24, 0));
                    p.Route(3, V(0, -24), V(2, -12), V(0, 0), V(-3, 13), V(0, 24)); p.Patch(StageSurfaceKind.Snow, 13, 12, 14, 12); break;
                case 63:
                    p.identity = "산성 외곽 · 돌 성벽 구간과 눈 덮인 보급 초소";
                    foreach (var point in new[] { V(-12, 12), V(12, 12), V(-12, -12), V(12, -12) }) p.Solid(StageObstacleKind.Wall, point.x, point.y, 10, 1);
                    p.Solid(StageObstacleKind.Watchtower, -7, 8, 2.8f, 2.2f); p.Solid(StageObstacleKind.Watchtower, 7, -8, 2.8f, 2.2f);
                    p.Solid(StageObstacleKind.GuardHut, 12, 18, 7, 3); p.Solid(StageObstacleKind.GuardHut, -12, -18, 7, 3);
                    p.Solid(StageObstacleKind.SupplyStack, -12, 6, 3, 2); p.Solid(StageObstacleKind.Granite, 15, -18, 4, 2.5f);
                    p.Route(4.7f, V(0, -24), V(0, 24)); p.Route(3.4f, V(-24, 0), V(24, 0)); break;
                case 64:
                    p.identity = "행궁 접근로 · 눈 덮인 전각과 돌담 뜰";
                    p.Court(10, 10, true); p.Solid(StageObstacleKind.GuardHut, -12, 12, 7, 3.5f);
                    p.Solid(StageObstacleKind.Warehouse, 11, -14, 9, 3.5f); p.Solid(StageObstacleKind.GuardHut, -12, -15, 7, 3.5f);
                    p.Solid(StageObstacleKind.CourtyardWall, -10, -8, 8, .9f); p.Solid(StageObstacleKind.Well, -5, 5, 1.6f, 1.4f);
                    p.Patch(StageSurfaceKind.Paving, 0, 8, 8, 14); p.Patch(StageSurfaceKind.Snow, 11, -14, 13, 10);
                    p.Route(4.5f, V(0, -24), V(0, 24)); p.Route(3.5f, V(-24, 0), V(-8, -2), V(0, 0), V(24, 0)); break;
                default: throw new ArgumentOutOfRangeException();
            }
            Dress(p, chapter, number); return p;
        }
        private static void Coast(Plan p, bool dock)
        {
            // Real blocked water basins with dry shore exits between them. The same
            // footprint drives rendering, movement, AI and spawns; shots cross water.
            p.Solid(StageObstacleKind.WaterBasin, 19, 15, 6, 11);
            p.Solid(StageObstacleKind.WaterBasin, 19, -15, 6, 11);
            p.Patch(StageSurfaceKind.Sand, 19, 12, 9, 19); p.Patch(StageSurfaceKind.Sand, 19, -13, 9, 18);
            p.Patch(StageSurfaceKind.Dirt, 18, 11, 5, 16); p.Patch(StageSurfaceKind.Dirt, 18, -12, 5, 15);
            p.Prop(StageSceneryKind.Boat, 20, 17, 2, 4.5f); p.Prop(StageSceneryKind.Boat, 20, -17, 2.1f, 4.8f);
            foreach (var y in new[] { 11f, 15f, 19f, -11f, -15f, -19f }) p.Prop(StageSceneryKind.Rock, 15.6f, y, 1.8f, 1.15f);
            if (dock) p.Prop(StageSceneryKind.Jetty, 18, -5, 7, 2.5f);
        }
        private static void Dress(Plan p, int chapter, int number)
        {
            // Vegetated buffers and utility objects fill empty corners, not the central escape lanes.
            var shift = number * .35f;
            foreach (var point in new[] { V(-19, -19), V(19, -19), V(-19, 19), V(19, 19) })
                p.TryTree(point);
            var xs = new[] { -18f, 18f };
            foreach (var x in xs)
            {
                p.TryTree(V(x, 4.5f + shift));
                p.TryTree(V(x, -5.5f - shift));
            }
            // Small groves follow the district's empty margins rather than identical
            // four-corner pin decorations. Keep ample clearance from every structure.
            var groveCount = 0;
            var candidates = new[] { V(-15, -19), V(-19, -15), V(15, 19), V(19, 15), V(-19, 9), V(19, -9),
                V(-8, 19), V(8, -19), V(-17, 2.7f), V(17, -2.7f), V(-6, 16), V(6, -16), V(-19, -9), V(19, 9) };
            foreach (var original in candidates.Skip(number - 1).Concat(candidates.Take(number - 1)))
            {
                if (!p.TryTree(original)) continue;
                if (++groveCount == 6) break;
            }
            if (chapter == 2 || chapter == 3)
            {
                foreach (var point in new[] { V(-4, 4), V(4, -4), V(-4, -18), V(4, 18) }) p.Prop(StageSceneryKind.Lantern, point.x, point.y, .65f, 1.6f);
                p.Patch(StageSurfaceKind.Grass, -17, 12, 8, 8); p.Patch(StageSurfaceKind.Grass, 17, -12, 8, 8);
            }
            else
            {
                var kind = chapter == 5 ? StageSceneryKind.Rubble : StageSceneryKind.Rock;
                foreach (var point in new[] { V(-18, -12), V(18, 7), V(-7, 20), V(8, -20) }) p.Prop(kind, point.x, point.y, 2, 1.3f);
                p.Patch(chapter == 6 ? StageSurfaceKind.Snow : chapter == 5 ? StageSurfaceKind.Ash : StageSurfaceKind.Grass, -17, -15, 9, 11, -12);
                p.Patch(chapter == 6 ? StageSurfaceKind.Snow : chapter == 5 ? StageSurfaceKind.Ash : StageSurfaceKind.Grass, 15, 16, 10, 10, 15);
                p.Prop(StageSceneryKind.Banner, -4, 6, .8f, 2.2f); p.Prop(StageSceneryKind.Banner, 4, -7, .8f, 2.2f);
            }
            // Identical short exits meet their opposite edge; no seams through buildings.
            p.Patch(StageSurfaceKind.Road, -23, 0, 2, 3.3f); p.Patch(StageSurfaceKind.Road, 23, 0, 2, 3.3f);
            p.Patch(StageSurfaceKind.Road, 0, -23, 3.3f, 2); p.Patch(StageSurfaceKind.Road, 0, 23, 3.3f, 2);
        }

        private static void WriteObstacles(SerializedProperty property, List<StageObstaclePlacement> values)
        {
            property.arraySize = values.Count;
            for (var i = 0; i < values.Count; i++)
            {
                var value = values[i].ToObstacle(); var item = property.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("center").vector2Value = value.Footprint.center; item.FindPropertyRelative("size").vector2Value = value.Footprint.size;
                item.FindPropertyRelative("kind").intValue = (int)value.Kind;
            }
        }
        private static void WriteSurfaces(SerializedProperty property, List<StageSurfacePlacement> values)
        {
            property.arraySize = values.Count;
            for (var i = 0; i < values.Count; i++)
            {
                var value = values[i]; var item = property.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("center").vector2Value = value.Center; item.FindPropertyRelative("size").vector2Value = value.Size;
                item.FindPropertyRelative("kind").intValue = (int)value.Kind; item.FindPropertyRelative("rotation").floatValue = value.Rotation; item.FindPropertyRelative("tint").colorValue = value.Tint;
            }
        }
        private static void WriteScenery(SerializedProperty property, List<StageSceneryPlacement> values)
        {
            property.arraySize = values.Count;
            for (var i = 0; i < values.Count; i++)
            {
                var value = values[i]; var item = property.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("center").vector2Value = value.Center; item.FindPropertyRelative("size").vector2Value = value.Size;
                item.FindPropertyRelative("kind").intValue = (int)value.Kind; item.FindPropertyRelative("rotation").floatValue = value.Rotation;
            }
        }
        private static void Validate(StageEnvironmentData data)
        {
            var map = new StageTraversalMap(data);
            if (!data.IsRepeating || !map.IsWalkable(Vector2.zero, 1f)) throw new InvalidDataException(data.name + " spawn/world mode");
            for (var i = -24; i <= 24; i++) if (!map.IsWalkable(V(i, 0), .85f) || !map.IsWalkable(V(0, i), .85f)) throw new InvalidDataException(data.name + " axial escape lane");
            foreach (var obstacle in map.Obstacles)
                if (obstacle.Footprint.xMin < -22 || obstacle.Footprint.xMax > 22 || obstacle.Footprint.yMin < -22 || obstacle.Footprint.yMax > 22)
                    throw new InvalidDataException(data.name + " obstacle on seam");
        }

        private static void ConfigureAtlas()
        {
            AssetDatabase.Refresh(); var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(Atlas))) throw new InvalidDataException(Atlas);
                var pixels = texture.GetPixels32(); var metadata = new SpriteMetaData[12];
                for (var row = 0; row < 3; row++)
                {
                    var y0 = texture.height * (2 - row) / 3; var y1 = texture.height * (3 - row) / 3;
                    var cuts = new int[5]; cuts[4] = texture.width;
                    for (var c = 1; c < 4; c++) cuts[c] = Gutter(pixels, texture.width, y0, y1, texture.width * c / 4, texture.width / 12);
                    for (var c = 0; c < 4; c++)
                    {
                        var minX = cuts[c + 1]; var maxX = cuts[c]; var minY = y1; var maxY = y0;
                        for (var y = y0; y < y1; y++) for (var x = cuts[c]; x < cuts[c + 1]; x++) if (pixels[y * texture.width + x].a > 8)
                        { minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); }
                        if (minX > maxX || minY > maxY) throw new InvalidDataException("Empty atlas sprite");
                        metadata[row * 4 + c] = new SpriteMetaData { name = SpriteNames[row * 4 + c], rect = new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1),
                            alignment = (int)SpriteAlignment.Center, pivot = Vector2.one * .5f };
                    }
                }
                var importer = (TextureImporter)AssetImporter.GetAtPath(Atlas);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.alphaIsTransparency = true; importer.filterMode = FilterMode.Point; importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 2048;
                importer.spritePixelsPerUnit = 100; importer.wrapMode = TextureWrapMode.Clamp;
                var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings); settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
#pragma warning disable CS0618
                importer.spritesheet = metadata;
#pragma warning restore CS0618
                importer.SaveAndReimport();
            }
            finally { Object.DestroyImmediate(texture); }
        }
        private static int Gutter(Color32[] pixels, int width, int y0, int y1, int expected, int radius)
        {
            for (var distance = 0; distance <= radius; distance++) foreach (var x in new[] { expected - distance, expected + distance })
            {
                var empty = true;
                // A completely empty column is a safe import boundary, even where
                // neighboring soft contact shadows leave only a one-pixel gutter.
                for (var y = y0; y < y1 && empty; y++) if (pixels[y * width + x].a > 8) { empty = false; break; }
                if (empty) return x;
            }
            throw new InvalidDataException("No transparent gutter near " + expected);
        }
        [Serializable] private sealed class MapReport { public int chapter, number, obstacles, surfaces, props; public string title, identity; }
        [Serializable] private sealed class Report
        {
            public string scope = "24 regular non-final maps. Six chapter-final maps unchanged.";
            public string art = "12 generated Korean-inspired modular sprites, verified transparent alpha, imported without pixel edits; functional timber structures and restrained Korean domestic/public roof forms, no invented inscriptions.";
            public string historicalLimit = "Playable districts, not exact reconstructions of named sites. Later surviving monuments are morphology references, not claimed 1388/1398 original buildings. Existing soldier/weapon/collection/save data preserved.";
            public string[] sources = { "https://encykorea.aks.ac.kr/Article/E0041013", "https://encykorea.aks.ac.kr/Article/E0039885", "https://encykorea.aks.ac.kr/Article/E0029803", "https://gnews.gg.go.kr/news/news_detail.do?number=201405281809422545C083" };
            public MapReport[] maps;
        }

        public static void RenderPreview() => RenderPreview(false);
        public static void RenderFinalePreview() => RenderPreview(true);
        private static void RenderPreview(bool finales)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Polished Map Preview Camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 25; camera.backgroundColor = new Color(.05f, .07f, .08f);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.transform.position = Vector3.back * 10;
            var render = RenderTexture.GetTemporary(400, 400, 24); camera.targetTexture = render;
            var atlas = new Texture2D(finales ? 1200 : 1600, finales ? 800 : 2400, TextureFormat.RGB24, false); var tile = new Texture2D(400, 400, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                for (var chapter = 1; chapter <= 6; chapter++) for (var number = finales ? 5 : 1; number <= (finales ? 5 : 4); number++)
                {
                    var actor = new GameObject("Authored Map Preview");
                    try
                    {
                        var map = actor.AddComponent<PrototypeArenaPresentation>();
                        map.Build(AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(Root + $"Environment_{2 + (chapter - 1) * 5 + number - 1:00}.asset"));
                        camera.Render(); RenderTexture.active = render; tile.ReadPixels(new Rect(0, 0, 400, 400), 0, 0); tile.Apply();
                        if (!finales) File.WriteAllBytes($"Reports/Map_{chapter:00}_{number:00}_Overview.png", tile.EncodeToPNG());
                        var column = finales ? (chapter - 1) % 3 : number - 1;
                        var row = finales ? 1 - (chapter - 1) / 3 : 6 - chapter;
                        atlas.SetPixels(column * 400, row * 400, 400, 400, tile.GetPixels());
                    }
                    finally { Object.DestroyImmediate(actor); }
                }
                atlas.Apply(); File.WriteAllBytes(finales ? "Reports/Campaign_Finale_Preview.png" : "Reports/Campaign_Maps_Preview_v2.png", atlas.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous; camera.targetTexture = null; RenderTexture.ReleaseTemporary(render);
                Object.DestroyImmediate(tile); Object.DestroyImmediate(atlas); Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
