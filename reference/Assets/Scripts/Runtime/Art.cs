using System.Collections.Generic;
using UnityEngine;

namespace Marble
{
    /// <summary>Creates sprites from the generated textures under Resources/Art.</summary>
    public static class Art
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string name)
        {
            if (Cache.TryGetValue(name, out var sprite) && sprite != null) return sprite;
            var texture = Resources.Load<Texture2D>("Art/" + name);
            if (texture == null) return null;
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.width);
            Cache[name] = sprite;
            return sprite;
        }

        /// <summary>Adds a child sprite stretched to the given world size.</summary>
        public static SpriteRenderer Attach(Transform parent, string name, Vector2 size, Vector2 offset, int order)
        {
            var sprite = Get(name);
            if (sprite == null) return null;
            var go = new GameObject("art " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(offset.x, offset.y, 0f);
            Vector2 native = sprite.bounds.size;
            go.transform.localScale = new Vector3(size.x / native.x, size.y / native.y, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }
    }
}
