using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // One cached catalog for selection cards, loadout slots and account upgrades.
    // Historical revision art is used in every UI. Legacy sprites remain intact for combat visuals.
    public static class PrototypeItemIcons
    {
        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        private static readonly HashSet<Texture2D> generated = new HashSet<Texture2D>();
        private static readonly Dictionary<string, string> historicalPaths = new Dictionary<string, string>();
        public static readonly string[] PassiveIds = { "attack_power", "attack_speed", "area", "move_speed", "vitality", "defense", "experience_gain", "magnetism", "currency_gain", "luck", "duration", "projectile_speed", "phoenix", "regeneration" };
        public static readonly string[] WeaponIds = { "sword", "spear", "bow", "matchlock", "coins", "fire", "explosive", "shield", "gonryongpo", "singijeon", "eobo" };
        private static readonly string[] accountIds = { "vitality", "move_speed", "attack_power", "defense", "experience_gain", "magnetism", "currency_gain", "luck" };
        public static string AccountId(int index) => "passive." + accountIds[Mathf.Clamp(index, 0, 7)];
        public static void ClearCache()
        {
            foreach (var texture in generated) if (texture != null)
            { if (Application.isPlaying) Object.Destroy(texture); else Object.DestroyImmediate(texture); }
            generated.Clear(); cache.Clear(); historicalPaths.Clear();
        }
        public static void Prewarm()
        {
            foreach (var entry in HistoricalItemIconCatalog.Entries) Get(entry.Id);
            foreach(var id in WeaponIds) { Get("weapon."+id); Get("weapon."+id+".evolved"); }
            foreach(var id in PassiveIds) Get("passive."+id);
            Get("weapon.jujakung");
            Get("weapon.sword.saingeom"); Get("weapon.sword.long"); Get("weapon.shield.dokkaebi");
        }

        internal static System.Collections.IEnumerator WarmStartingIcons(Progression.PlayerProgression progression)
        {
            if (progression == null || progression.IsNaval || progression.Loadout == null) yield break;
            var startingIds = new List<string>();
            foreach (var weapon in progression.Loadout.Weapons) startingIds.Add(weapon.IconId);
            foreach (var passive in progression.Loadout.Passives) startingIds.Add(passive.IconId);
            // Continue across frames after the starting kit. No synchronous atlas sweep on level-up.
            foreach (var entry in HistoricalItemIconCatalog.Entries)
                if (entry.Id.StartsWith("passive.") || (entry.Id.StartsWith("weapon.") && !entry.Id.EndsWith(".evolved")))
                    startingIds.Add(entry.Id);
            foreach (var id in startingIds)
            {
                if (cache.ContainsKey(id) || !HistoricalItemIconCatalog.TryGetPath(id, out var path)) continue;
                var request = Resources.LoadAsync<Texture2D>(path);
                yield return request;
                if (!(request.asset is Texture2D texture)) continue;
                cache[id] = texture;
                historicalPaths[id] = path;
                QualityIconFraming.Source(path);
            }
        }

        public static Texture2D Get(string id)
        {
            if (string.IsNullOrEmpty(id)) id = "unknown";
            if (cache.TryGetValue(id, out var cached)) return cached;
            var naval = NavalArtCatalog.Icon(id);
            if (naval != null)
            {
                var r = naval.rect; var iconTexture = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
                if (naval.texture.isReadable)
                {
                    iconTexture.SetPixels(naval.texture.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height));
                    iconTexture.Apply(false, true);
                }
                else
                {
                    iconTexture.Apply(false, true);
                    Graphics.CopyTexture(naval.texture, 0, 0, (int)r.x, (int)r.y, (int)r.width, (int)r.height, iconTexture, 0, 0, 0, 0);
                }
                generated.Add(iconTexture); cache[id] = iconTexture; return iconTexture;
            }
            if (HistoricalItemIconCatalog.TryGetPath(id, out var revisedPath))
            {
                var revisedIcon = Resources.Load<Texture2D>(revisedPath);
                if (revisedIcon != null) { cache[id] = revisedIcon; historicalPaths[id] = revisedPath; return revisedIcon; }
            }
            var path = id switch
            {
                "weapon.sword.saingeom" => "Weapon_Saingeom_v1", "weapon.sword.evolved" => "Weapon_Saingeom_v1",
                "weapon.sword.long" => "Weapon_Ssangryonggeom_Single_v1",
                "weapon.coins" => "Weapon_SpiritFlame_v1", "weapon.coins.evolved" => "Weapon_SpiritFlame_v1",
                "weapon.shield.dokkaebi" => "Weapon_DokkaebiShield_v1",
                "weapon.shield.evolved" => "Weapon_DokkaebiShield_v1",
                "passive.attack_power" => "Passive_AttackPower", "passive.attack_speed" => "Passive_AttackSpeed",
                "passive.move_speed" => "Passive_MoveSpeed",
                "passive.vitality" => "Passive_MaxHealth", "passive.defense" => "Passive_Defense",
                "passive.experience_gain" => "Passive_ExperienceGain", "passive.magnetism" => "Passive_Magnetism",
                "passive.currency_gain" => "Passive_CurrencyGain", _ => null
            };
            var icon = id == "passive.move_speed.mounted"
                ? Resources.Load<Texture2D>(Joseon.Gameplay.Player.MountedAnimationCatalog.Path(0))
                : path == null ? null : Resources.Load<Texture2D>("PrototypeArt/" + path);
            if (icon == null) { icon = MakeSymbol(id); generated.Add(icon); }
            cache[id] = icon;
            return icon;
        }

        public static void Draw(Rect rect, string id)
        {
            var inset=Mathf.Min(rect.width,rect.height)*.048f;
            rect=new Rect(rect.x+inset,rect.y+inset,rect.width-2*inset,rect.height-2*inset);
            if (NavalArtCatalog.Icon(id) != null) { NavalArtCatalog.DrawIcon(rect, id); return; }
            var icon = Get(id);
            if (id != null && historicalPaths.TryGetValue(id, out var revisedPath))
            {
                QualityIconFraming.Draw(rect, icon, revisedPath);
                return;
            }
            if (id == "weapon.sword.long" && Joseon.Gameplay.Player.PlayerSpriteFacingVisual.LongSwordSprite != null)
            {
                // The held-sword PNG has wide transparent margins. Fit its sprite region diagonally
                // rather than sampling the whole canvas down to an almost invisible single pixel.
                var sprite = Joseon.Gameplay.Player.PlayerSpriteFacingVisual.LongSwordSprite;
                var source = sprite.rect; var texture = sprite.texture;
                const float angle = 40f;
                var c = Mathf.Cos(angle * Mathf.Deg2Rad); var s = Mathf.Sin(angle * Mathf.Deg2Rad);
                var scale = Mathf.Min(rect.width / (source.width * c + source.height * s),
                    rect.height / (source.width * s + source.height * c));
                var fitted = new Rect(rect.center.x - source.width * scale * .5f, rect.center.y - source.height * scale * .5f,
                    source.width * scale, source.height * scale);
                var matrix = GUI.matrix; GUIUtility.RotateAroundPivot(angle, rect.center);
                GUI.DrawTextureWithTexCoords(fitted, texture, new Rect(source.x / texture.width, source.y / texture.height,
                    source.width / texture.width, source.height / texture.height), true);
                GUI.matrix = matrix;
                return;
            }
            if (id == "passive.move_speed.mounted")
            {
                var sprite = Joseon.Gameplay.Player.MountedAnimationCatalog.Get(0).Walk[0][0];
                var texture = sprite.texture; var source = sprite.rect;
                var scale = Mathf.Min(rect.width / source.width, rect.height / source.height);
                var fitted = new Rect(rect.center.x - source.width * scale * .5f, rect.center.y - source.height * scale * .5f, source.width * scale, source.height * scale);
                GUI.DrawTextureWithTexCoords(fitted, texture, new Rect(source.x / texture.width, source.y / texture.height, source.width / texture.width, source.height / texture.height), true);
                return;
            }
            GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit, true);
        }

        private static Texture2D MakeSymbol(string id)
        {
            const int size = 64;
            var pixels = new Color[size * size];
            var gold = new Color(.96f, .72f, .25f); var steel = new Color(.82f, .91f, 1f);
            var wood = new Color(.65f, .4f, .2f); var red = new Color(1f, .36f, .18f);
            void Line(float x, float y, float xx, float yy, float width, Color color)
            {
                var a = new Vector2(x, y); var d = new Vector2(xx - x, yy - y);
                for (var py = 0; py < size; py++) for (var px = 0; px < size; px++)
                {
                    var p = new Vector2(px + .5f, py + .5f);
                    var t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(.001f, d.sqrMagnitude));
                    if ((p - a - d * t).sqrMagnitude <= width * width * .25f) pixels[py * size + px] = color;
                }
            }
            void Ring(float x, float y, float radius, float width, Color color)
            {
                for (var py = 0; py < size; py++) for (var px = 0; px < size; px++)
                    if (Mathf.Abs(Vector2.Distance(new Vector2(px + .5f, py + .5f), new Vector2(x, y)) - radius) < width * .5f) pixels[py * size + px] = color;
            }
            var kind = id == "weapon.fire.evolved" ? "garlic" : id.Replace("weapon.", "").Replace("passive.", "").Replace(".evolved", "");
            switch (kind)
            {
                case "garlic":
                    var ivory = new Color(.94f, .91f, .81f); var lavender = new Color(.73f, .62f, .85f);
                    Ring(32, 28, 20, 5, lavender); Ring(24, 26, 10, 17, ivory); Ring(40, 26, 10, 17, ivory);
                    Line(32, 10, 32, 38, 15, ivory); Line(32, 35, 32, 54, 9, ivory);
                    Line(29, 51, 26, 58, 3, lavender); Line(34, 51, 38, 57, 3, lavender);
                    Line(23, 16, 26, 36, 2, lavender); Line(40, 16, 38, 36, 2, lavender); break;
                case "shield":
                    Ring(32, 32, 24, 7, gold); Ring(32, 32, 17, 20, wood);
                    Line(10, 32, 54, 32, 5, steel); Line(32, 10, 32, 54, 5, steel); Ring(32, 32, 6, 9, gold); break;
                case "sword.long":
                    Line(16, 10, 23, 19, 6, wood); Line(15, 24, 29, 14, 3, gold); Line(24, 21, 49, 56, 5, steel);
                    Line(34, 18, 55, 46, 2, new Color(.8f, .8f, .8f, .5f)); break;
                case "duration":
                    Line(17, 54, 47, 54, 5, gold); Line(17, 10, 47, 10, 5, gold);
                    Line(20, 50, 44, 14, 3, steel); Line(44, 50, 20, 14, 3, steel);
                    Line(23, 46, 41, 46, 5, gold); Line(26, 18, 38, 18, 7, gold); break;
                case "sword": Line(14, 12, 49, 51, 7, steel); Line(12, 25, 27, 12, 5, gold); Line(9, 7, 19, 18, 6, wood); break;
                case "spear": Line(10, 9, 46, 47, 4, wood); Line(40, 42, 53, 55, 8, steel); Line(43, 51, 53, 55, 3, steel); break;
                case "bow": Line(18, 10, 18, 54, 2, steel); Line(18, 10, 34, 22, 5, wood); Line(34, 22, 37, 32, 5, wood); Line(37, 32, 34, 43, 5, wood); Line(34, 43, 18, 54, 5, wood); Line(9, 32, 53, 32, 3, gold); Line(44, 39, 53, 32, 3, steel); Line(44, 25, 53, 32, 3, steel); break;
                case "matchlock": Line(11, 15, 29, 27, 10, wood); Line(25, 27, 54, 47, 5, steel); Line(29, 26, 33, 19, 4, gold); break;
                case "coins": // Legacy ID: code-native spirit-flame fallback if the raster is unavailable.
                    var mint = new Color(.2f, 1f, .8f);
                    Line(20, 13, 13, 27, 10, mint); Line(13, 27, 31, 55, 10, mint);
                    Line(31, 55, 35, 29, 9, mint); Line(35, 29, 50, 43, 9, mint);
                    Line(50, 43, 46, 16, 10, mint); Line(20, 13, 46, 16, 12, mint);
                    Line(29, 16, 33, 34, 9, steel); break;
                case "fire": Line(19, 13, 12, 28, 8, red); Line(12, 28, 27, 49, 8, red); Line(27, 49, 32, 57, 6, gold); Line(32, 57, 37, 33, 10, red); Line(37, 33, 50, 43, 8, red); Line(50, 43, 47, 17, 10, red); Line(19, 13, 47, 17, 10, red); Line(29, 17, 34, 36, 8, gold); break;
                case "explosive": Ring(30, 26, 18, 12, steel); Line(39, 44, 42, 51, 4, wood); Line(42, 51, 50, 55, 3, red); Line(47, 49, 54, 56, 3, gold); break;
                case "luck": Ring(26, 43, 10, 5, gold); Line(34, 39, 46, 10, 13, gold); Line(35, 30, 46, 31, 3, red); Line(38, 21, 49, 22, 3, red); Line(22, 32, 20, 10, 3, red); Ring(20, 8, 3, 3, steel); break;
                case "area": Ring(32,32,20,3,steel); Ring(32,32,7,4,gold); for(var i=0;i<4;i++) { var d=new Vector2(Mathf.Cos(i*Mathf.PI*.5f),Mathf.Sin(i*Mathf.PI*.5f)); var a=new Vector2(32,32)+d*12; var b=new Vector2(32,32)+d*27; Line(a.x,a.y,b.x,b.y,3,gold); } break;
                default: Ring(32, 32, 20, 5, gold); Line(32, 20, 32, 44, 5, steel); Line(20, 32, 44, 32, 5, steel); break;
            }
            if (id.EndsWith(".evolved", System.StringComparison.Ordinal))
            { Line(47, 57, 57, 57, 3, gold); Line(52, 52, 52, 62, 3, gold); }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Temporary Icon " + id, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            texture.SetPixels(pixels); texture.Apply(false, true); return texture;
        }
    }
}
