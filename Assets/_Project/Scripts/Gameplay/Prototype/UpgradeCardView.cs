using Joseon.Gameplay.Progression;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // The preview and live HUD share this renderer and its measured text regions.
    public static class UpgradeCardView
    {
        private static GUIStyle title, body, meta, number, caption, hintTitle, hintBody;
        public static int TextOverflowCount { get; private set; }
        public static string LastOverflowText { get; private set; }
        public static void ResetReviewMetrics() { TextOverflowCount = 0; LastOverflowText = null; }
        public static float CanvasScale(Vector2 screen) => Mathf.Min(1f, screen.x / 1200f, screen.y / 720f);
        private static int Columns(int count) => count>6?4:3;
        public static float GridScale(Vector2 screen,int count) => count>6?Mathf.Min(CanvasScale(screen),screen.x/1500f):CanvasScale(screen);
        public static Rect PanelRect(Vector2 screen, int count)
        {
            var scale = GridScale(screen,count);
            var panel = LogicalPanelRect(screen / scale, count);
            return new Rect(panel.x * scale, panel.y * scale, panel.width * scale, panel.height * scale);
        }
        private static Rect LogicalPanelRect(Vector2 screen, int count)
        {
            var rows = Mathf.Max(1, Mathf.CeilToInt((float)count/Columns(count)));
            var cardHeight = Mathf.Min(286f, (screen.y - 136f - (rows - 1) * 14f) / rows);
            var height = 96f + rows * cardHeight + (rows - 1) * 14f;
            var width = Mathf.Min(count>6?1458f:1100f, screen.x - 32f);
            return new Rect((screen.x - width) * .5f, (screen.y - height) * .5f, width, height);
        }
        public static Rect CardRect(Vector2 screen, int index, int count)
        {
            var scale = GridScale(screen,count);
            var panel = LogicalPanelRect(screen / scale, count);
            var rows = Mathf.Max(1, Mathf.CeilToInt((float)count/Columns(count)));
            var height = (panel.height - 96f - (rows - 1) * 14f) / rows;
            int columns=Columns(count);
            var width = (panel.width - 40f - (columns-1)*14f) / columns;
            return new Rect((panel.x + 20f + index % columns * (width + 14f)) * scale,
                (panel.y + 60f + index / columns * (height + 14f)) * scale, width * scale, height * scale);
        }
        private static float HeaderSize(Rect card) => Mathf.Min(92, card.height * .32f);
        public static Rect TitleRect(Rect card) => Region(card, HeaderSize(card) + 26, 20, card.width - HeaderSize(card) - 42, HeaderSize(card) - 6);
        public static Rect DescriptionRect(Rect card, bool numericOnly) => Region(card, 18, HeaderSize(card) + 26, card.width - 36, card.height - HeaderSize(card) - (numericOnly ? 52 : 88));
        public static Rect HintRect(Rect card, int index, int count)
        {
            var height = (card.height - 198f) / Mathf.Max(1, count);
            return Region(card, 14, 186f + index * height, card.width - 28, height);
        }
        private static Rect Region(Rect card, float x, float y, float width, float height) => new Rect(card.x + x, card.y + y, width, height);
        public static bool Draw(Rect rect, UpgradeChoice choice, UpgradeCardPresentation content, bool selected, int index, bool english, int count=3,bool recipes=false)
        {
            var scale = GridScale(new Vector2(Screen.width, Screen.height),count);
            var previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.TRS(new Vector3(rect.x, rect.y, 0), Quaternion.identity, Vector3.one * scale);
            try { return DrawLogical(new Rect(0, 0, rect.width / scale, rect.height / scale), choice, content, selected, index, english,recipes); }
            finally { GUI.matrix = previous; }
        }
        private static bool DrawLogical(Rect rect, UpgradeChoice choice, UpgradeCardPresentation content, bool selected, int index, bool english,bool recipes)
        {
            EnsureStyles();
            var clicked = GUI.Button(rect, GUIContent.none);
            var accent = choice.IsEvolution ? new Color(.08f,.245f,.43f) : content.NumericOnly ? new Color(.09f,.30f,.2f) : FrontendTheme.Stamp;
            FrontendTheme.Leaf(rect,selected);
            Paint(Region(rect, 8, 8, rect.width - 16, HeaderSize(rect) + 12), new Color(.35f,.2f,.10f,.09f));
            Paint(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, selected ? 4 : 2), accent);
            if (selected)
            {
                Paint(new Rect(rect.x, rect.y, 2, rect.height), accent);
                Paint(new Rect(rect.xMax - 2, rect.y, 2, rect.height), accent);
                Paint(new Rect(rect.x, rect.yMax - 2, rect.width, 2), accent);
            }
            var iconSize = HeaderSize(rect);
            FrontendTheme.Sign(Region(rect,rect.width-36,rect.height-36,30,30),10,new Color(.42f,.24f,.12f,.08f));
            if (content.NumericOnly)
            {
                Paint(Region(rect,18,rect.height-49,rect.width-36,1),FrontendTheme.Rule);
                FrontendTheme.Sign(Region(rect,rect.width/2-16,rect.height-65,32,32),10,accent);
            }
            PrototypeItemIcons.Draw(Region(rect, 15, 15, iconSize - 6, iconSize - 6), choice.IconId);
            var nameBox=TitleRect(rect);
            var kind=AttackKind(choice.Definition.Id.Value,english);
            var state=choice.IsEvolution?(english?"Evolve":"진화"):choice.IsNew?(english?"New":"신규"):"Lv "+choice.CurrentLevel+" → "+choice.NextLevel;
            if(!content.NumericOnly && kind.Length>0) state+=" · "+kind;
            Label(new Rect(nameBox.x,nameBox.y-5,nameBox.width,20),state,meta,10,accent);
            nameBox.y+=15;nameBox.height-=13;
            Label(nameBox,choice.DisplayTitle,title,14,FrontendTheme.Soot);
            if(recipes && !content.NumericOnly && content.Hints.Count>0)
            {
                var info=DescriptionRect(rect,false);
                info.height=rect.height-info.y-14;
                var lines="";
                foreach(var hint in content.Hints)
                    lines+=(lines.Length==0?"":"\n")+hint.Title+"\n"+hint.Requirements;
                Label(info,lines,body,10,FrontendTheme.Soot);
                return clicked;
            }
            var description = DescriptionRect(rect, content.NumericOnly);
            if (content.NumericOnly && content.EffectCaption.Length > 0)
            {
                // Leave the decorative rule clear, including in the compact two-row grid.
                var available = rect.height - 66f - description.y;
                var height = Mathf.Min(70f, available);
                var top = description.y + (available - height) * .5f;
                var capHeight = Mathf.Min(30f, height * .45f);
                Label(new Rect(description.x, top, description.width, capHeight), content.EffectCaption, caption, 11, FrontendTheme.Soot);
                description = new Rect(description.x, top + capHeight, description.width, height - capHeight);
            }
            Label(description, content.Description, content.NumericOnly ? number : body, content.NumericOnly ? 18 : 12,
                content.NumericOnly ? accent : FrontendTheme.Soot);
            if (!content.NumericOnly)
            {
                Paint(Region(rect, 14, rect.height - 64, rect.width - 28, 1), new Color(.29f, .36f, .39f));
                var recommendation = (english ? "Recommended: " : "추천: ") + (string.IsNullOrEmpty(content.RecommendedPassives) ? "—" : content.RecommendedPassives);
                if(choice.IsEvolution && choice.Definition.Id.Value=="weapon.bow.evolved")
                    recommendation=english?"Keeps Fire Zone · locks Jujakung":"화염지대 유지 · 주작궁 불가";
                if(choice.IsEvolution && choice.Definition.Id.Value=="weapon.jujakung")
                    recommendation=english?"Consumes Fire Zone · frees 1 slot":"화염지대 소모 · 무기 칸 +1";
                Label(Region(rect, 18, rect.height - 54, rect.width - 36, 44), recommendation, body, 11, accent);
            }
            return clicked;
        }
        private static string AttackKind(string id,bool en)
        {
            if(string.IsNullOrEmpty(id))return "";
            if(id.Contains("naval"))return id.Contains("flame")?(en?"Forward flame":"전방 화염"):(en?"Ship salvo":"함선 일제 사격");
            if(id.Contains("jujakung"))return en?"Fire trail":"관통 · 불길";
            if(id.Contains("sword"))return en?"Melee arc":"전방 베기";
            if(id.Contains("spear"))return en?"Line thrust":"직선 찌르기";
            if(id.Contains("bow"))return en?"Arrow fan":"부채꼴 사격";
            if(id.Contains("shield"))return en?"Block one hit":"피격 1회 방어";
            if(id.Contains("coins"))return en?"Orbit":"주변 회전";
            if(id.Contains("matchlock"))return en?"Piercing shot":"직선 관통";
            if(id.Contains("fire"))return en?"Ground field":"지속 장판";
            if(id.Contains("gonryongpo"))return en?"Aura":"주변 지속형";
            if(id.Contains("explosive"))return en?"Blast":"범위 폭발";
            if(id.Contains("singijeon"))return en?"Volley":"연속 사격";
            if(id.Contains("eobo"))return en?"Area slow":"범위 둔화";
            return "";
        }
        private static void EnsureStyles()
        {
            if (title != null && title.font == GUI.skin.label.font) return;
            title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, wordWrap = true, padding = new RectOffset() };
            body = new GUIStyle(title) { fontSize = 15, fontStyle = FontStyle.Normal };
            meta = new GUIStyle(body) { fontSize = 12 };
            caption = new GUIStyle(body) { fontSize = 16 };
            number = new GUIStyle(title) { fontSize = 24, alignment = TextAnchor.UpperLeft };
            hintTitle = new GUIStyle(body) { fontSize = 12, fontStyle = FontStyle.Bold };
            hintBody = new GUIStyle(body) { fontSize = 12 };
        }
        private static void Label(Rect rect, string text, GUIStyle template, int minimum, Color color)
        {
            // Measure each localized string; never let a fixed-height label silently crop it.
            var style = template;
            var originalSize=style.fontSize;
            style.normal.textColor = color;
            style.alignment = (template == number || template == caption) ? TextAnchor.MiddleCenter : template == title ? TextAnchor.MiddleLeft : TextAnchor.UpperLeft;
            var content = new GUIContent(text);
            while (style.fontSize > minimum && style.CalcHeight(content, rect.width) > rect.height) style.fontSize--;
            if (style.CalcHeight(content, rect.width) > rect.height + .1f) { TextOverflowCount++; LastOverflowText = text; }
            GUI.Label(rect, content, style);
            style.fontSize=originalSize;
        }
        private static void Paint(Rect rect, Color color)
        { var previous = GUI.color; GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = previous; }
    }
}
