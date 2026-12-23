using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public readonly struct BossMapMarker
    {
        public BossMapMarker(Vector2 position, bool mainBoss) { Position = position; IsMainBoss = mainBoss; }
        public Vector2 Position { get; }
        public bool IsMainBoss { get; }
    }

    // Shared HUD radar for every stage, including unbounded/repeating worlds. North stays up.
    public static class BossMinimap
    {
        public const float WorldHalfExtent = 24f;
        public static Rect PanelRect(Vector2 screen)
        {
            var size=Persistence.PrototypeAccessibilitySettings.MinimapSize;
            var height=size==1?140f:size==2?Mathf.Min(204f,screen.y*.45f):Mathf.Clamp(screen.y*.285f,140f,188f);
            var width=size==0?Mathf.Min(height,166f):height;
            var rect = new Rect(screen.x-width-18f,screen.y-height-18f,width,height);
            if (rect.Overlaps(CombatPrototypeHud.LoadoutPanelRect(screen))) rect.y = Mathf.Max(0,rect.y-142f);
            return rect;
        }
        public static Rect MapRect(Rect panel)
        {
            var size = Mathf.Min(panel.width - 24f, panel.height - 68f);
            return new Rect(panel.center.x - size * .5f, panel.y + 28f, size, size);
        }

        public static Vector2 Project(Vector2 player, Vector2 target, Rect map, out bool outside)
        {
            var offset = target - player;
            var scale = Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) / WorldHalfExtent;
            outside = scale > 1f;
            if (outside) offset /= scale; // Preserve direction at the edge, not a distorted corner clamp.
            return map.center + new Vector2(offset.x, -offset.y) / WorldHalfExtent * (map.width * .5f - 7f);
        }

        public static void Draw(Rect panel, Vector2 player, Vector2 facing, IReadOnlyList<BossMapMarker> bosses, GUIStyle style,
            IReadOnlyList<Vector2> warmthSources = null, float visibility = 1f)
        {
            var initial = GUI.color;
            GUI.color = new Color(initial.r,initial.g,initial.b,initial.a*visibility);
            Paint(panel, new Color(.025f, .045f, .055f, .92f));
            var map = MapRect(panel);
            if (visibility>.25f) DrawLabel(0, panel, map, style, warmthSources != null, float.PositiveInfinity, float.PositiveInfinity);
            Paint(map, new Color(.1f, .16f, .17f, .94f));
            for (var i = 1; i < 4; i++)
            {
                Paint(new Rect(map.x + map.width * i / 4f, map.y, 1f, map.height), new Color(.24f, .31f, .31f, .35f));
                Paint(new Rect(map.x, map.y + map.height * i / 4f, map.width, 1f), new Color(.24f, .31f, .31f, .35f));
            }
            GUI.color = initial;
            FrontendTheme.Frame(panel,new Color(.92f,.8f,.51f,.46f));
            var outline = new Color(.045f,.043f,.058f,.94f);
            var cyan = new Color(.35f, .95f, 1f);
            var nearestWarmth = float.PositiveInfinity;
            if (warmthSources != null) foreach (var source in warmthSources)
            {
                var point = Project(player, source, map, out var outside);
                if (outside) continue;
                Paint(new Rect(point.x - 2.5f, point.y - 2.5f, 5f, 5f), new Color(1f, .72f, .28f));
                nearestWarmth = Mathf.Min(nearestWarmth, Vector2.Distance(player, source));
            }
            Paint(new Rect(map.center.x-4,map.center.y-4,8,8),outline);
            Paint(new Rect(map.center.x - 3f, map.center.y - 3f, 6f, 6f), cyan);
            Arrow(map.center, new Vector2(facing.x, -facing.y).normalized, cyan, 9f);
            var nearest = float.PositiveInfinity;
            foreach (var boss in bosses)
            {
                var point = Project(player, boss.Position, map, out var outside);
                var color = boss.IsMainBoss ? new Color(1f, .26f, .3f) : new Color(1f, .68f, .2f);
                Paint(new Rect(point.x-5, point.y-5,10,10),outline);
                Paint(new Rect(point.x - 4f, point.y - 4f, 8f, 8f), color);
                if (outside) Arrow(point, (point - map.center).normalized, color, 6f);
                var tag = new Rect(point.x - 7f, point.y < map.y + 18f ? point.y + 5f : point.y - 20f, 14f, 15f);
                Paint(tag,outline);
                GUI.Label(tag, boss.IsMainBoss ? "B" : "M", style);
                nearest = Mathf.Min(nearest, Vector2.Distance(player, boss.Position));
            }
            GUI.color = new Color(initial.r,initial.g,initial.b,initial.a*visibility);
            if (visibility>.25f && panel.width>=164f) DrawLabel(1, panel, map, style, warmthSources != null, nearestWarmth, nearest);
            if (visibility>.25f) DrawLabel(2, panel, map, style, warmthSources != null, nearestWarmth, nearest);
            GUI.color = initial;
        }

        internal static void WarmBriefingLabel(int line, GUIStyle style, bool hasWarmth)
        {
            var panel = PanelRect(new Vector2(Screen.width, Screen.height));
            var original = GUI.color;
            try
            {
                GUI.color = Color.clear;
                DrawLabel(line, panel, MapRect(panel), style, hasWarmth, float.PositiveInfinity, float.PositiveInfinity);
            }
            finally { GUI.color = original; }
        }

        private static void DrawLabel(int line, Rect panel, Rect map, GUIStyle style, bool hasWarmth, float nearestWarmth, float nearest)
        {
            if (line == 0)
                GUI.Label(new Rect(panel.x + 12f, panel.y + 4f, panel.width - 24f, 23f),
                    PrototypeLocalization.Get("hud.minimap.title", "미니맵 · 북 ↑"), style);
            else if (line == 1)
                GUI.Label(new Rect(panel.x + 12f, map.yMax + 3f, panel.width - 24f, 18f),
                    hasWarmth ? PrototypeLocalization.Get("cold.minimap.legend", "M·B: 보스 · 주황: 횃불") :
                    PrototypeLocalization.Get("hud.minimap.legend", "M 중간 · B 보스 · 청록: 나"), style);
            else GUI.Label(new Rect(panel.x + 12f, map.yMax + 21f, panel.width - 24f, 18f),
                float.IsInfinity(nearest) ? (!float.IsInfinity(nearestWarmth) ?
                    PrototypeLocalization.Format("cold.minimap.distance", "가까운 횃불 {0:0}m", nearestWarmth) :
                    PrototypeLocalization.Get("hud.minimap.empty", "현재 보스 없음"))
                    : PrototypeLocalization.Format("hud.minimap.distance", "가까운 보스 {0:0}m", nearest), style);
        }
        public static void DrawOffscreen(IReadOnlyList<BossMapMarker> bosses,Camera camera,Rect panel)
        {
            if(camera==null) return;
            foreach(var boss in bosses)
            {
                if(!boss.IsMainBoss) continue;
                var p=camera.WorldToViewportPoint(boss.Position);
                if(p.x>=0 && p.x<=1 && p.y>=0 && p.y<=1) continue;
                var half=new Vector2(Screen.width*.5f,Screen.height*.5f);
                var d=new Vector2((p.x-.5f)*Screen.width,(.5f-p.y)*Screen.height).normalized;
                var t=Mathf.Min((half.x-24)/Mathf.Max(.001f,Mathf.Abs(d.x)),(half.y-24)/Mathf.Max(.001f,Mathf.Abs(d.y)));
                var center=half+d*t;
                if(panel.Contains(center)) center.x=panel.xMin-20;
                if(center.y<110) center.y=128;
                if(center.y>Screen.height-130 && Mathf.Abs(center.x-half.x)<210) center.y=Screen.height-150;
                Paint(new Rect(center.x-12,center.y-12,24,24),new Color(.11f,.055f,.025f,.90f));
                Arrow(center-d*7,d,new Color(1,.79f,.32f),14);
            }
        }
        private static void Arrow(Vector2 center, Vector2 direction, Color color, float length)
        {
            var tip = center + direction * length;
            var side = new Vector2(-direction.y, direction.x) * 3f;
            Line(center, tip, color);
            Line(tip, tip - direction * 4f + side, color);
            Line(tip, tip - direction * 4f - side, color);
        }
        private static void Line(Vector2 start, Vector2 end, Color color)
        {
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(end.y - start.y, end.x - start.x) * Mathf.Rad2Deg, start);
            Paint(new Rect(start.x, start.y - 1f, Vector2.Distance(start, end), 2f), color);
            GUI.matrix = matrix;
        }
        private static void Paint(Rect rect, Color color)
        {
            var old = GUI.color; GUI.color *= color; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = old;
        }
    }
}
