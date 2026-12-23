using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public sealed class ReviewedWalkReviewWindow : EditorWindow
    {
        private Sprite[] frames;
        private bool playing = true;
        private bool mirror;
        private float framesPerSecond = 10f;
        private int selected;
        private double lastUpdate;
        private double accumulator;

        [MenuItem("Joseon/Art Review/Preview Sword Side Walk Loop")]
        public static void Open()
        {
            ReviewedWalkPreviewBuilder.ConfigureCandidate();
            GetWindow<ReviewedWalkReviewWindow>("Side Walk - REVIEW ONLY").Show();
        }

        private void OnEnable()
        {
            frames = AssetDatabase.LoadAllAssetsAtPath(ReviewedWalkPreviewBuilder.CandidatePath).OfType<Sprite>().OrderBy(s => s.name).ToArray();
            lastUpdate = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        private void OnDisable() => EditorApplication.update -= Tick;

        private void Tick()
        {
            var now = EditorApplication.timeSinceStartup;
            if (playing && frames != null && frames.Length == 8)
            {
                accumulator += System.Math.Min(now - lastUpdate, .1);
                while (accumulator >= 1d / framesPerSecond)
                { accumulator -= 1d / framesPerSecond; selected = (selected + 1) % frames.Length; }
                Repaint();
            }
            lastUpdate = now;
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("검수 후보 — 게임에는 적용되지 않았습니다. 반대쪽 발 방향·다리 겹침·팔 움직임 추가 수정 필요.", MessageType.Warning);
            playing = EditorGUILayout.Toggle("반복 재생", playing);
            mirror = EditorGUILayout.Toggle("왼쪽 반전", mirror);
            framesPerSecond = EditorGUILayout.Slider("재생 속도 (FPS)", framesPerSecond, 4f, 16f);
            if (!playing) selected = EditorGUILayout.IntSlider("프레임", selected, 0, 7);
            if (frames == null || frames.Length != 8) { EditorGUILayout.HelpBox("먼저 후보 시트를 가져오세요.", MessageType.Error); return; }
            EditorGUILayout.LabelField("프레임", $"{selected + 1}/8 — {frames[selected].name}");
            var available = GUILayoutUtility.GetRect(position.width - 20f, Mathf.Max(150f, position.height - 175f));
            EditorGUI.DrawRect(available, new Color(.08f, .11f, .15f));
            var sprite = frames[selected];
            var scale = Mathf.Min(available.width / sprite.rect.width, available.height / sprite.rect.height) * .9f;
            var size = sprite.rect.size * scale;
            var target = new Rect(available.center - size * .5f, size);
            var uv = new Rect(sprite.rect.x / sprite.texture.width, sprite.rect.y / sprite.texture.height,
                sprite.rect.width / sprite.texture.width, sprite.rect.height / sprite.texture.height);
            if (mirror) { uv.x += uv.width; uv.width = -uv.width; }
            GUI.DrawTextureWithTexCoords(target, sprite.texture, uv, true);
        }
    }
}
