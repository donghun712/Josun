using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Editor
{
    // Read-only content inspection. Never runs a content migration or edits player saves.
    public static class ContentVisualAuditBuilder
    {
        public const string Root = "Reports/ContentVisualAudit_20261023";
        private static string outputRoot = Root;
        public static void CaptureQualityFromCommandLine()
        {
            outputRoot = "Reports/QualityPass_20261103/Content";
            try { CaptureFromCommandLine(); } finally { outputRoot = Root; }
        }
        [Serializable] private sealed class Entry { public string id, name, path, kind, hash; public int width, height; }
        [Serializable] private sealed class Snapshot { public Entry[] treasures, icons; public string[] issues; public int enemySets, enemySamples; }
        public static void CaptureFromCommandLine()
        {
            Directory.CreateDirectory(outputRoot);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Content visual review camera"); var camera = go.AddComponent<Camera>();
            camera.orthographic = true; camera.transform.position = Vector3.back * 10;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.10f, .13f, .16f);
            var issues = new List<string>(); var treasureRows = new List<Entry>(); var iconRows = new List<Entry>();
            try
            {
                foreach (var id in MotionSoundPolishBuilder.Ids) CaptureEnemy(camera, id);
                var ids = HistoricalItemIconCatalog.Entries.Select(e => e.Id).Concat(NavalArtCatalog.IconIds).ToArray();
                foreach (var id in ids)
                {
                    var texture = PrototypeItemIcons.Get(id);
                    iconRows.Add(Describe(id, id, texture, "icon"));
                    if (texture == null || texture.name.StartsWith("Temporary Icon")) issues.Add("Missing authored icon: " + id);
                }
                CaptureIcons(camera, ids);
                for (var i = 0; i < NationalTreasureCatalog.Count; i++)
                {
                    var item = NationalTreasureCatalog.Get(i); var art = NationalTreasureArtCatalog.Get(item.id);
                    var texture = NationalTreasureArtCatalog.LoadTexture(item.id);
                    treasureRows.Add(Describe(item.id, item.DisplayName, texture, art == null ? "missing" : art.artKind));
                    if (art == null || texture == null) issues.Add("Missing treasure art: " + item.id);
                    else if (art.officialName != item.officialName) issues.Add("Treasure name mismatch: " + item.id);
                }
                foreach (var group in treasureRows.Where(e => !string.IsNullOrEmpty(e.hash)).GroupBy(e => e.hash).Where(g => g.Count() > 1))
                    issues.Add("Identical treasure files: " + string.Join(", ", group.Select(e => e.id)));
                CaptureTreasures(camera);
                CaptureEffects(camera);
                CaptureEnemyShips(camera);
                for (var i = 0; i < WeaponCollectionCatalog.Count; i++)
                {
                    var item = WeaponCollectionCatalog.Get(i);
                    if (!HistoricalItemIconCatalog.TryGetPath(item.iconId, out _)) issues.Add("Weapon collection icon missing: " + item.id);
                }
                File.WriteAllText(outputRoot + "/Inventory.json", JsonUtility.ToJson(new Snapshot { treasures = treasureRows.ToArray(), icons = iconRows.ToArray(), issues = issues.ToArray(), enemySets = 20, enemySamples = 720 }, true));
                Debug.Log("Content visual audit: " + treasureRows.Count + " treasures, " + iconRows.Count + " icons, " + issues.Count + " inventory issues.");
            }
            finally { Object.DestroyImmediate(go); NationalTreasureArtCatalog.ReleaseTextures(); }
        }
        private static Entry Describe(string id, string name, Texture2D texture, string kind)
        {
            var path = texture == null ? "" : AssetDatabase.GetAssetPath(texture);
            return new Entry { id = id, name = name, path = path, kind = kind, width = texture == null ? 0 : texture.width,
                height = texture == null ? 0 : texture.height,
                hash = File.Exists(path) ? BitConverter.ToString(SHA256.Create().ComputeHash(File.ReadAllBytes(path))).Replace("-", "") : "" };
        }
        private static void CaptureEnemy(Camera camera, string id)
        {
            var sheet = new Texture2D(1800, 600, TextureFormat.RGB24, false);
            var actor = new GameObject(id); actor.AddComponent<SpriteRenderer>();
            var fallback = ProductionArtCatalog.Enemy(EnemyBehaviourType.InfantryContact, false);
            actor.AddComponent<PrototypeVisual>().Initialize(fallback, Color.white, 1, 5);
            var animation = actor.AddComponent<EnemySpriteAnimation>(); animation.Configure(EnemyBehaviourType.InfantryContact, false, fallback, MotionSoundPolishBuilder.AttackPath(id));
            camera.orthographicSize = .9f;
            try
            {
                for (var view = 0; view < 3; view++)
                {
                    var direction = view == 0 ? Vector2.down : view == 1 ? Vector2.right : Vector2.up;
                    animation.Cancel(); animation.Face(direction); animation.AdvanceGait(0, .2f);
                    for (var frame = 0; frame < 6; frame++)
                    {
                        animation.AdvanceGait(frame == 0 ? .001f : EnemySpriteAnimation.StrideDistance / 6, .1f); animation.Apply();
                        PlayerMotionAssetBuilder.Capture(camera, sheet, frame * 150, (2-view)*200, 150,200);
                    }
                    animation.Cancel(); animation.Prepare(direction, .3f);
                    for (var frame = 0; frame < 6; frame++)
                    {
                        if (frame == 3) animation.Strike(direction);
                        else if (frame > 0) animation.Advance(frame < 3 ? .1f : .081f);
                        animation.Apply(); PlayerMotionAssetBuilder.Capture(camera, sheet, (frame+6)*150, (2-view)*200,150,200);
                    }
                }
                Save(sheet, "Enemy_" + id);
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(sheet); }
        }
        private static void Tile(Camera camera, Texture2D sheet, Texture2D texture, int index, int columns, int rows, int cell)
        {
            if (texture == null) return;
            var go = new GameObject("Review tile"); var sprite = Sprite.Create(texture, new Rect(0,0,texture.width,texture.height), Vector2.one*.5f, Mathf.Max(texture.width,texture.height));
            go.AddComponent<SpriteRenderer>().sprite = sprite; camera.orthographicSize = .55f;
            try { PlayerMotionAssetBuilder.Capture(camera, sheet, index%columns*cell,(rows-1-index/columns)*cell,cell,cell); }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(sprite); }
        }
        private static void CaptureIcons(Camera camera, string[] ids)
        {
            var rows = Mathf.CeilToInt(ids.Length/8f); var sheet = new Texture2D(1280, rows*160, TextureFormat.RGB24,false);
            try { for(var i=0;i<ids.Length;i++) Tile(camera,sheet,PrototypeItemIcons.Get(ids[i]),i,8,rows,160); Save(sheet,"Icons"); }
            finally { Object.DestroyImmediate(sheet); }
        }
        private static void CaptureTreasures(Camera camera)
        {
            for(var start=0;start<NationalTreasureCatalog.Count;start+=30)
            {
                var sheet = new Texture2D(1200,1000,TextureFormat.RGB24,false);
                try { for(var i=start;i<Mathf.Min(start+30,NationalTreasureCatalog.Count);i++) Tile(camera,sheet,NationalTreasureArtCatalog.LoadTexture(NationalTreasureCatalog.Get(i).id),i-start,6,5,200); Save(sheet,$"Treasures_{start+1:000}_{Mathf.Min(start+30,NationalTreasureCatalog.Count):000}"); }
                finally { Object.DestroyImmediate(sheet); }
            }
        }
        private static void CaptureEffects(Camera camera)
        {
            var sheet = new Texture2D(1200,400,TextureFormat.RGB24,false); camera.orthographicSize=1.8f;
            try {
                for(var i=0;i<4;i++) {
                    var go=new GameObject("Area review"); var fx=go.AddComponent<WeaponEffectVisual>(); fx.Configure(1.2f,i>=2,i==1); fx.Advance(i==2?.05f:.2f,0,i>=2?.35f:3,i>=2);
                    try { PlayerMotionAssetBuilder.Capture(camera,sheet,i*300,0,300,400); } finally { Object.DestroyImmediate(go); }
                } Save(sheet,"AreaEffects");
            } finally { Object.DestroyImmediate(sheet); }
        }
        private static void CaptureEnemyShips(Camera camera)
        {
            var sheet=new Texture2D(1200,600,TextureFormat.RGB24,false); camera.orthographicSize=2.2f;
            try {
                for(var boss=0;boss<2;boss++) for(var view=0;view<4;view++) {
                    var go=new GameObject("Enemy ship review"); var r=go.AddComponent<SpriteRenderer>(); r.sprite=NavalArtCatalog.EnemyHull(boss==1,view);
                    go.transform.localScale=Vector3.one*NavalArtCatalog.HullScale(true,boss==1,false,view,1);
                    try { PlayerMotionAssetBuilder.Capture(camera,sheet,view*300,(1-boss)*300,300,300); } finally { Object.DestroyImmediate(go); }
                } Save(sheet,"EnemyShips");
            } finally { Object.DestroyImmediate(sheet); }
        }
        private static void Save(Texture2D sheet,string name) { sheet.Apply(); File.WriteAllBytes(outputRoot+"/"+name+".png",sheet.EncodeToPNG()); }
    }
}
