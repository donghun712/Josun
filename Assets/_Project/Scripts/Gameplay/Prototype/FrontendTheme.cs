using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // Presentation only. The same logical canvas fits 16:9, 16:10 and ultrawide windows.
    public sealed partial class FrontendTheme : System.IDisposable
    {
        public const float Width = 1280, Height = 720;
        public static readonly Color Paper = new Color(.93f, .90f, .80f);
        public static readonly Color Muted = new Color(.65f, .70f, .67f);
        public static readonly Color Ink = new Color(.055f, .085f, .09f, .96f);
        public static readonly Color Panel = new Color(.08f, .12f, .125f, .96f);
        public static readonly Color Line = new Color(.47f, .53f, .47f, .35f);
        public static readonly Color Brass = new Color(.76f, .65f, .43f);
        public static readonly Color Red = new Color(.54f, .18f, .14f);
        public static int TextOverflowCount { get; private set; }
        public static string LastOverflow { get; private set; }
        public GUISkin Skin { get; }
        private readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private static Font windowsUiFont, headingFont;
        private static bool checkedWindowsFont;
        // The legacy IMGUI font needs OS fallbacks for almost every glyph in a Korean briefing.
        // Share one atlas across both scenes and retain the default on systems without this font.
        private static Font WindowsUiFont()
        {
            if (checkedWindowsFont) return windowsUiFont;
            checkedWindowsFont = true;
            var display = Font.CreateDynamicFontFromOSFont(new[] {"Gungsuh","궁서","Batang","바탕"}, 32);
            if (display != null && display.HasCharacter('조') && display.HasCharacter('선')) headingFont = display;
            else if (display != null) Object.Destroy(display);
            var font = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 18);
            if (font != null && font.HasCharacter('한')) windowsUiFont = font;
            else if (font != null) Object.Destroy(font);
            return windowsUiFont;
        }
#endif

        public FrontendTheme(GUISkin source)
        {
            Skin = Object.Instantiate(source);
            Skin.name = "Joseon frontend skin"; Skin.hideFlags = HideFlags.DontSave;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (WindowsUiFont() != null)
            {
                Skin.font = windowsUiFont;
                Skin.label.font = windowsUiFont;
            }
#endif
            Skin.button = Flat(source.button, Paper);
            Skin.button.alignment = TextAnchor.MiddleCenter; Skin.button.fontSize = 18;
            Skin.textField = Flat(source.textField, Soot);
            Skin.textField.fontSize = 17; Skin.textField.padding = new RectOffset(12, 12, 6, 6);
            Skin.textField.normal.background = Texture2D.whiteTexture;
            Skin.textField.normal.textColor = Soot;
            Skin.textField.hover.background = Texture2D.whiteTexture;
            Skin.textField.active.background = Texture2D.whiteTexture;
            Skin.textField.focused.background = Texture2D.whiteTexture;
            Skin.textField.focused.textColor = Soot;
            Skin.settings.cursorColor = Soot; Skin.settings.selectionColor = new Color(.69f,.42f,.18f,.46f);
            Skin.verticalScrollbar.fixedWidth = 10;
        }
        private static GUIStyle Flat(GUIStyle source, Color color)
        {
            var result = new GUIStyle(source) { border = new RectOffset(), margin = new RectOffset(), padding = new RectOffset(8, 8, 4, 4) };
            foreach (var state in new[] { result.normal, result.hover, result.active, result.focused, result.onNormal, result.onHover, result.onActive, result.onFocused })
            { state.background = null; state.textColor = color; }
            return result;
        }
        public static Matrix4x4 CanvasMatrix(int width, int height)
        {
            var scale = Mathf.Min(width / Width, height / Height);
            return Matrix4x4.TRS(new Vector3((width - Width * scale) * .5f, (height - Height * scale) * .5f), Quaternion.identity, Vector3.one * scale);
        }
        public static void ResetReviewMetrics() { TextOverflowCount = 0; LastOverflow = string.Empty; }
        public static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color; GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = previous;
        }
        public static void Frame(Rect rect, Color color, float thickness = 1)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.y, thickness, rect.height), color);
            Fill(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }
        public static void Box(Rect rect, bool selected = false)
        {
            if (OnPaper) { Leaf(rect,selected); return; }
            Lacquer(rect,selected);
        }

        public static void Corners(Rect rect, Color accent)
        {
            for (int i = 0; i < 4; i++)
            {
                var x = (i & 1) == 0 ? rect.x : rect.xMax;
                var y = i < 2 ? rect.y : rect.yMax;
                var dx = (i & 1) == 0 ? 1 : -1;
                var dy = i < 2 ? 1 : -1;
                Fill(new Rect(x + dx * 10 - 8, y + dy * 3 - 1,16,2),accent);
                Fill(new Rect(x + dx * 3 - 1, y + dy * 10 - 8,2,16),accent);
                Fill(new Rect(x + dx * 9 - 2, y + dy * 9 - 2,4,4),accent);
            }
        }

        public static void ModalSurface(Rect rect, Color accent)
        {
            Fill(new Rect(rect.x + 4f, rect.y + 7f, rect.width, rect.height), new Color(.012f, .021f, .024f, .55f));
            if (OnPaper) { Scroll(rect); return; }
            Lacquer(rect);
            Frame(rect, Line);
            Corners(rect, accent);
            Fill(new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, 2f), accent);
        }

        public GUIStyle Style(int size, bool bold = false, TextAnchor alignment = TextAnchor.UpperLeft, bool wrap = true)
        {
            var key = size + (bold ? 128 : 0) + (int)alignment * 256 + (wrap ? 4096 : 0);
            if (styles.TryGetValue(key, out var style)) return style;
            style = new GUIStyle(Skin.label) { fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                alignment = alignment, wordWrap = wrap, padding = new RectOffset(), margin = new RectOffset(), richText = false };
            #if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (bold && size >= 23 && headingFont != null) { style.font = headingFont; style.fontStyle = FontStyle.Normal; }
#endif
            style.normal.textColor = Color.white; styles[key] = style; return style;
        }
        public void Text(Rect rect, string text, int size = 18, Color? color = null, bool bold = false,
            TextAnchor alignment = TextAnchor.UpperLeft, bool truncate = false)
        {
            text ??= string.Empty;
            var content = new GUIContent(text);
            var style = Style(size, bold, alignment);
            // Positions are explicit. Only the repaint pass uses fitted text and its tooltip.
            if (Event.current.type != EventType.Repaint)
            {
                GUI.Label(rect, content, style);
                return;
            }
            while (size > 14 && style.CalcHeight(content, rect.width) > rect.height + 1)
                style = Style(--size, bold, alignment);
            if (style.CalcHeight(content, rect.width) > rect.height + 1)
            {
                if (!truncate && Event.current.type == EventType.Repaint) { TextOverflowCount++; LastOverflow = text; }
                var length = text.Length;
                while (length > 0 && style.CalcHeight(new GUIContent(text.Substring(0, length) + "…"), rect.width) > rect.height + 1) length--;
                content.text = text.Substring(0, length) + "…";
                content.tooltip = text;
            }
            var tint = color ?? Paper;
            if (OnPaper && tint != Color.white)
                tint = tint == Brass || tint == Red ? Stamp : tint == Muted ? new Color(.275f,.205f,.13f) : Soot;
            var previous = GUI.color; GUI.color *= tint; GUI.Label(rect, content, style); GUI.color = previous;
        }
        public bool Button(Rect rect, string label, bool selected = false, bool primary = false, bool enabled = true, int size = 18,
            TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var previousEnabled = GUI.enabled; GUI.enabled = previousEnabled && enabled;
            var hover = rect.Contains(Event.current.mousePosition) && GUI.enabled;
            var stamped = GUI.enabled && (primary || selected);
            if (stamped)
            {
                Fill(new Rect(rect.x,rect.y+2,rect.width,rect.height),Walnut);
                Grain(rect,hover ? new Color(.73f,.268f,.15f) : new Color(.565f,.15f,.094f));
                Frame(rect,Walnut);
                Frame(new Rect(rect.x+3,rect.y+3,rect.width-6,rect.height-6),new Color(1,.83f,.52f,.71f));
                Fill(new Rect(rect.x+4,rect.y+4,rect.width-8,1),new Color(1,.92f,.71f,.24f));
            }
            else if (OnPaper)
            {
                Grain(rect,hover ? new Color(1,.93f,.76f) : new Color(.938f,.869f,.74f));
                Fill(new Rect(rect.x+1,rect.y+1,rect.width-2,1),new Color(1,.97f,.86f,.9f));
                Fill(new Rect(rect.x,rect.yMax-2,rect.width,2),Rule);
                Frame(rect,hover ? Stamp : new Color(.32f,.18f,.095f,.62f));
            }
            else
            {
                Lacquer(rect,hover);
            }
            var clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            var inset = alignment == TextAnchor.MiddleLeft ? 16f : 10f;
            Text(new Rect(rect.x + inset, rect.y + 3, rect.width - inset - 10f, rect.height - 6), label, size,
                stamped ? Color.white : enabled ? Paper : Muted, primary || selected, alignment);
            GUI.enabled = previousEnabled; return clicked;
        }
        public static void Sprite(Rect rect, Sprite sprite)
        {
            if (sprite == null) return;
            var source = sprite.rect; var texture = sprite.texture;
            var scale = Mathf.Min(rect.width / source.width, rect.height / source.height);
            var target = new Rect(rect.center.x - source.width * scale * .5f, rect.center.y - source.height * scale * .5f, source.width * scale, source.height * scale);
            GUI.DrawTextureWithTexCoords(target, texture, new Rect(source.x / texture.width, source.y / texture.height, source.width / texture.width, source.height / texture.height));
        }
        public void Dispose() { if (Skin != null) Object.Destroy(Skin); styles.Clear(); }
    }
}
