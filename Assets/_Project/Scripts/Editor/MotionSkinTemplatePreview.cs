using System;
using System.Linq;
using System.Collections.Generic;
using Joseon.Gameplay.Player;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public sealed class MotionSkinTemplatePreview : EditorWindow
    {
        private MotionSkinTemplate template;
        private CosmeticSkinProfile profile;
        private int clipIndex, frameIndex;
        private bool playing = true, mirror;
        private double started;
        private Vector2 scroll;
        private static readonly Dictionary<string, Texture2D> previews = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<(CosmeticSkinProfile, Texture2D, Color), Texture2D> skinPreviews = new Dictionary<(CosmeticSkinProfile, Texture2D, Color), Texture2D>();
        [Serializable] private sealed class VisualMask { public string[] names; public int[] runOffsets, runs; }

        [MenuItem("Joseon/Cosmetics/Motion Template Preview")]
        public static void Open() => GetWindow<MotionSkinTemplatePreview>("Motion / Skin Templates");
        private void OnEnable() { started = EditorApplication.timeSinceStartup; EditorApplication.update += Tick; }
        private void OnDisable() { EditorApplication.update -= Tick; ClearPreviews(); }
        public static void InvalidatePreviews()
        { ClearPreviews(); foreach (var window in Resources.FindObjectsOfTypeAll<MotionSkinTemplatePreview>()) window.Repaint(); }
        public static Color PreviewTint(CosmeticSkinProfile skin, CosmeticMotionClip clip)
        {
            if (skin == null) return Color.white;
            var renderer = clip.id.StartsWith("mounted.") || clip.id.StartsWith("yiseonggye.") || skin.Template.Kind == MotionTemplateKind.MountedCharacter ? "Mounted rider" :
                skin.Template.Kind == MotionTemplateKind.Ship ? "Ship hull" : skin.Template.Kind == MotionTemplateKind.Enemy ? "Enemy Motion Silhouette" : "Player Motion Silhouette";
            return skin.ColorForRenderer(renderer);
        }
        private void Tick() { if (playing) Repaint(); }
        private void OnGUI()
        {
            var catalog = MotionSkinTemplateCatalog.Load();
            if (catalog == null) { EditorGUILayout.HelpBox("Build Motion Skin Templates를 먼저 실행하세요.", MessageType.Info); return; }
            if (template == null) template = catalog.Templates[0];
            var options = catalog.Templates.ToArray();
            var selected = Array.IndexOf(options, template);
            var next = EditorGUILayout.Popup("템플릿", Mathf.Max(0, selected), options.Select(t => t.DisplayName + " — " + t.Id).ToArray());
            if (next != selected) { template = options[next]; clipIndex = frameIndex = 0; started = EditorApplication.timeSinceStartup; }
            EditorGUILayout.LabelField("기존 모션", template.PlaybackDriver);
            if (!string.IsNullOrEmpty(template.SharedMotionId)) EditorGUILayout.LabelField("공유 규격", template.SharedMotionId);
            EditorGUILayout.HelpBox("외형 전용: 전투 범위·피격 판정·공격 타이밍·능력치를 변경하지 않습니다.", MessageType.Info);
            profile = (CosmeticSkinProfile)EditorGUILayout.ObjectField("스킨 미리보기", profile, typeof(CosmeticSkinProfile), false);
            if (profile != null && profile.Template != template) EditorGUILayout.HelpBox("선택한 템플릿의 스킨을 지정하세요.", MessageType.Warning);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (template.Clips.Count > 0)
            {
                var newClip = EditorGUILayout.Popup("모션 / 방향", Mathf.Clamp(clipIndex, 0, template.Clips.Count - 1), template.Clips.Select(c => c.id).ToArray());
                if (newClip != clipIndex) { clipIndex = newClip; frameIndex = 0; started = EditorApplication.timeSinceStartup; }
                var clip = template.Clips[clipIndex];
                playing = EditorGUILayout.Toggle("반복 미리보기", playing);
                if (clip.mirrorForLeft) mirror = EditorGUILayout.Toggle("좌향 미러링", mirror); else mirror = false;
                if (playing)
                {
                    var phase = (float)((EditorApplication.timeSinceStartup - started) % clip.previewSeconds / clip.previewSeconds);
                    frameIndex = 0;
                    for (var i = 1; i < clip.frames.Length; i++) if (phase >= clip.frames[i].normalizedTime) frameIndex = i;
                }
                var manual = EditorGUILayout.IntSlider("프레임", frameIndex, 0, clip.frames.Length - 1);
                if (manual != frameIndex) { playing = false; frameIndex = manual; }
                var frame = clip.frames[frameIndex];
                if (frame.texture.name == "Mounted_YiSeongGye_v4" && frame.name.StartsWith("attack") && frame.name.EndsWith("_2"))
                {
                    var reviewed = clip.frames.FirstOrDefault(f => f.name == frame.name.Substring(0, frame.name.Length-1)+"1");
                    if (reviewed != null) { frame = reviewed; EditorGUILayout.HelpBox("기본 이성계 준비 단계 2: 칼날 조각이 없는 인접 포즈를 유지합니다. 판정 시간은 동일합니다.", MessageType.None); }
                }
                var area = GUILayoutUtility.GetRect(280, 340, GUILayout.ExpandWidth(true));
                var matchingProfile = profile != null && profile.Template == template ? profile : null;
                DrawFrame(area, frame, PreviewTexture(matchingProfile, clip, frame.texture), mirror, Color.white);
                EditorGUILayout.LabelField(frame.name + " · " + frame.rect.width + " × " + frame.rect.height + " px · PPU " + frame.pixelsPerUnit.ToString("0.##"));
                EditorGUILayout.LabelField("기준점", "노랑: 피벗 / 청록: 기존 손잡이 기준점(있는 프레임만)");
                EditorGUILayout.HelpBox(clip.phaseLayout, MessageType.None);
            }
            else
            {
                EditorGUILayout.HelpBox("몸체 프레임 없이 기존 이펙트 드라이버를 공유하는 무기입니다. 아래 상태와 참조 이미지를 사용하세요.", MessageType.Info);
                var source = template.TextureSlots.FirstOrDefault();
                if (source != null) GUI.DrawTexture(GUILayoutUtility.GetRect(260, 260), source.source, ScaleMode.ScaleToFit, true);
            }
            foreach (var track in template.EffectTracks) EditorGUILayout.HelpBox(track.name + "\n" + track.states + "\n" + track.reuseRule, MessageType.None);
            if (profile != null && profile.Template == template) foreach (var color in profile.Tints)
                EditorGUILayout.ColorField("색상 / " + color.rendererPrefix, color.tint);
            EditorGUILayout.HelpBox(template.ApplicationNote, MessageType.None);
            foreach (var slot in template.TextureSlots) EditorGUILayout.ObjectField(slot.role + " / " + slot.runtimeTextureName, slot.source, typeof(Texture2D), false);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("템플릿 선택")) Selection.activeObject = template;
            if (GUILayout.Button("빈 스킨 프로필 생성")) CreateProfile();
            if (GUILayout.Button("전체 스킨 생성/등록")) profile = CosmeticSkinLibraryBuilder.CreateSkin(template).ForTemplate(template.Id);
            if (GUILayout.Button("스킨 검증") && profile != null)
            {
                try { CosmeticSkinProfileValidator.Validate(profile); EditorUtility.DisplayDialog("검증 완료", "규격과 원본 알파 마스크가 일치합니다. 전투 데이터는 스킨에 포함되지 않습니다.", "확인"); }
                catch (Exception e) { EditorUtility.DisplayDialog("검증 실패", e.Message, "확인"); }
            }
            EditorGUILayout.EndHorizontal();
        }
        public static Texture2D PreviewTexture(CosmeticSkinProfile skin, CosmeticMotionClip clip, Texture2D source)
        {
            if (skin == null) return source;
            var mapping = skin.MappingFor(source); var tint = PreviewTint(skin, clip);
            if (mapping == null && tint == Color.white) return source;
            var key = (skin, source, tint);
            if (skinPreviews.TryGetValue(key, out var result)) return result;
            var weapon = skin.Template.Kind == MotionTemplateKind.Weapon;
            result = CosmeticAtlasComposer.Compose(source, weapon ? null : mapping?.replacement, weapon ? mapping?.replacement : null,
                weapon ? mapping?.overlayMask : null, weapon ? Color.white : tint, weapon ? tint : Color.white,
                weapon ? null : mapping?.overlayMask);
            skinPreviews[key] = result; return result;
        }
        private void CreateProfile()
        {
            const string root = "Assets/_Project/Skins";
            if (!AssetDatabase.IsValidFolder(root)) AssetDatabase.CreateFolder("Assets/_Project", "Skins");
            profile = CreateInstance<CosmeticSkinProfile>(); profile.Configure(template, Array.Empty<CosmeticTextureReplacement>());
            AssetDatabase.CreateAsset(profile, AssetDatabase.GenerateUniqueAssetPath(root + "/" + template.Id.Replace('.', '_') + "_Skin.asset"));
            AssetDatabase.SaveAssets(); Selection.activeObject = profile;
        }
        public static void DrawFrame(Rect area, CosmeticFrameTemplate frame, Texture2D replacement = null, bool mirror = false, Color? tint = null)
        {
            EditorGUI.DrawRect(area, new Color(.12f, .14f, .16f));
            var texture = replacement != null ? replacement : frame.texture;
            var scale = Mathf.Min((area.width - 32) / frame.rect.width, (area.height - 32) / frame.rect.height);
            var rect = new Rect(area.center.x - frame.rect.width * scale / 2, area.center.y - frame.rect.height * scale / 2, frame.rect.width * scale, frame.rect.height * scale);
            var uv = new Rect(frame.rect.x / texture.width, frame.rect.y / texture.height, frame.rect.width / texture.width, frame.rect.height / texture.height);
            var masked = MaskedPreview(frame, texture);
            if (masked != null) { texture = masked; uv = new Rect(0, 0, 1, 1); }
            if (mirror) { uv.x += uv.width; uv.width = -uv.width; }
            var previousColor = GUI.color; GUI.color *= tint ?? Color.white;
            GUI.DrawTextureWithTexCoords(rect, texture, uv, true); GUI.color = previousColor;
            Vector2 Point(Vector2 pixel) => new Vector2(rect.x + (mirror ? frame.rect.width - pixel.x : pixel.x) * scale, rect.yMax - pixel.y * scale);
            Cross(Point(frame.pivotPixels), Color.yellow);
            if (frame.hasWeaponSocket) Cross(Point(frame.weaponGripPixels), Color.cyan);
        }
        private static void Cross(Vector2 point, Color color)
        { EditorGUI.DrawRect(new Rect(point.x - 5, point.y - 1, 10, 2), color); EditorGUI.DrawRect(new Rect(point.x - 1, point.y - 5, 2, 10), color); }
        private static Texture2D MaskedPreview(CosmeticFrameTemplate frame, Texture2D texture)
        {
            var key = frame.texture.GetInstanceID() + ":" + frame.name + ":" + texture.GetInstanceID();
            if (previews.TryGetValue(key, out var preview)) return preview;
            var name = frame.texture.name;
            var root = name.StartsWith("Mounted_") ? "MountedMotion/" : name.StartsWith("Enemy_") ? "EnemyMotion/" : "PlayerMotion/";
            var json = Resources.Load<TextAsset>(root + name + "_Metrics");
            if (json == null) return null; // Transparent side/ship sheets need no silhouette masking.
            var mask = JsonUtility.FromJson<VisualMask>(json.text); var index = Array.IndexOf(mask.names, frame.name);
            if (index < 0 || mask.runs == null || mask.runOffsets == null) return null;
            if (previews.Count >= 64) ClearPreviews();
            var width = Mathf.RoundToInt(frame.rect.width); var height = Mathf.RoundToInt(frame.rect.height);
            var pixels = CosmeticSkinProfileValidator.ReadPixels(texture); var output = new Color32[width * height];
            for (var i = mask.runOffsets[index]; i < mask.runOffsets[index + 1]; i += 3)
            {
                var y = mask.runs[i]; if (y < 0 || y >= height) continue;
                for (var x = Mathf.Max(0, mask.runs[i + 1]); x < Mathf.Min(width, mask.runs[i + 2]); x++)
                {
                    var source = (Mathf.RoundToInt(frame.rect.y) + y) * texture.width + Mathf.RoundToInt(frame.rect.x) + x;
                    if (source >= 0 && source < pixels.Length) output[y * width + x] = pixels[source];
                }
            }
            preview = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Motion template preview", filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            preview.SetPixels32(output); preview.Apply(false, true); previews[key] = preview; return preview;
        }
        private static void ClearPreviews()
        {
            foreach (var texture in previews.Values) if (texture != null) UnityEngine.Object.DestroyImmediate(texture); previews.Clear();
            foreach (var texture in skinPreviews.Values) if (texture != null) UnityEngine.Object.DestroyImmediate(texture); skinPreviews.Clear();
        }
    }
}
