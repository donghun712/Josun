using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PrototypeVisual : MonoBehaviour
    {
        private static Sprite squareSprite;

        public void Initialize(Color color, Vector2 size, int sortingOrder)
        {
            var renderer = GetComponent<SpriteRenderer>();
            renderer.sprite = GetSquareSprite();
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            transform.localScale = new Vector3(size.x, size.y, 1f);
            ConfigureDepth(sortingOrder, size.y);
        }

        public void Initialize(Sprite sprite, Color color, float targetHeight, int sortingOrder)
        {
            if (sprite == null)
            {
                Initialize(color, new Vector2(targetHeight, targetHeight), sortingOrder);
                return;
            }

            var renderer = GetComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            var sourceHeight = Mathf.Max(0.001f, sprite.bounds.size.y);
            var uniformScale = targetHeight / sourceHeight;
            transform.localScale = new Vector3(uniformScale, uniformScale, 1f);
            ConfigureDepth(sortingOrder, targetHeight);
        }

        private void ConfigureDepth(int order, float height)
        {
            if (order < 0) return; // Terrain stays behind independently depth-sorted world objects.
            for (var parent = transform.parent; parent != null; parent = parent.parent)
                if (parent.GetComponent<SpriteDepthVisual>() != null) return;
            SpriteDepthVisual.Configure(gameObject, -height * .42f);
        }

        internal static Sprite GetSquareSprite()
        {
            if (squareSprite != null)
            {
                return squareSprite;
            }

            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.name = "Prototype White Pixel";
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            squareSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            squareSprite.name = "Prototype Square";
            return squareSprite;
        }
    }
}
