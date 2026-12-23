using System;
using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public static class QualityIconFraming
    {
        [Serializable] private sealed class BoundsEntry { public string resource; public float x,y,width,height; }
        [Serializable] private sealed class BoundsList { public BoundsEntry[] entries; }
        private static Dictionary<string, Rect> bounds;
        public static Rect Source(string path)
        {
            if (bounds == null)
            {
                bounds = new Dictionary<string, Rect>();
                var file = Resources.Load<TextAsset>("Presentation/IconBounds");
                if (file != null) foreach (var e in JsonUtility.FromJson<BoundsList>(file.text).entries)
                    bounds[e.resource] = new Rect(e.x,e.y,e.width,e.height);
            }
            return bounds.TryGetValue(path, out var rect) ? rect : new Rect(0,0,1,1);
        }
        public static void Draw(Rect target, Texture2D texture, string path)
        {
            var source = Source(path);
            var aspect = texture.width * source.width / (texture.height * source.height);
            var width = Mathf.Min(target.width, target.height * aspect);
            var height = width / aspect;
            GUI.DrawTextureWithTexCoords(new Rect(target.center.x-width*.5f,target.center.y-height*.5f,width,height), texture, source, true);
        }
    }
}
