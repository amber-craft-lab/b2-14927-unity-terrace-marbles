using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Marble.EditorTools
{
    /// <summary>Deterministic procedural textures and sound effects. Unity writes the matching .meta files.</summary>
    public static class ArtGenerator
    {
        const string ArtFolder = "Assets/Resources/Art";
        const string AudioFolder = "Assets/Resources/Audio";

        [MenuItem("Terrace/Generate Art And Audio")]
        public static void Generate()
        {
            Directory.CreateDirectory(ArtFolder);
            Directory.CreateDirectory(AudioFolder);

            Texture("dusk", 640, 360, Dusk);
            Texture("marble", 128, 128, Glass);
            Texture("plank", 256, 32, (u, v) => Outline(Wood(u, v, new Color(0.76f, 0.5f, 0.27f)), u, v, 256, 32));
            Texture("beam", 256, 24, (u, v) => Outline(Wood(u, v, new Color(0.55f, 0.32f, 0.2f)), u, v, 256, 24));
            Texture("spring", 192, 40, Spring);
            Texture("stone", 128, 32, (u, v) => Outline(Speckle(u, v, new Color(0.62f, 0.52f, 0.5f)), u, v, 128, 32, 2));
            Texture("plate", 256, 32, (u, v) => Outline(Speckle(u, v, v > 0.6f ? new Color(0.95f, 0.75f, 0.32f) : new Color(0.5f, 0.38f, 0.3f)), u, v, 256, 32));
            Texture("gate", 32, 128, (u, v) => Outline(Mathf.Repeat(u * 2f, 1f) < 0.55f || Mathf.Repeat(v * 4f, 1f) < 0.16f
                ? new Color(0.32f, 0.36f, 0.4f) : new Color(0.14f, 0.15f, 0.18f), u, v, 32, 128, 2));
            Texture("clay", 32, 32, (u, v) => Speckle(u, v, new Color(0.82f, 0.4f, 0.26f)));
            Texture("post", 64, 64, (u, v) => v < 1f - Mathf.Abs(u - 0.5f) * 2f ? new Color(0.36f, 0.24f, 0.2f) : Color.clear);
            Texture("weight1", 64, 64, (u, v) => Weight(u, v, 1));
            Texture("weight2", 64, 64, (u, v) => Weight(u, v, 2));
            Texture("weight4", 64, 64, (u, v) => Weight(u, v, 4));
            Texture("pot", 128, 160, Pot);
            Texture("dot", 32, 32, (u, v) => new Color(1f, 1f, 1f, Mathf.Clamp01((0.5f - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f))) * 16f)));

            Sound("place", 0.09f, t => Mathf.Sin(2f * Mathf.PI * 420f * t) * Mathf.Exp(-40f * t));
            Sound("bounce", 0.25f, t => Mathf.Sin(2f * Mathf.PI * (220f + 900f * t) * t) * Mathf.Exp(-9f * t));
            Sound("gate", 0.5f, t => (Mathf.Sin(2f * Mathf.PI * 110f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 165f * t)) * Mathf.Exp(-5f * t) * 0.7f);
            Sound("win", 0.8f, t =>
            {
                float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                int i = Mathf.Min(3, (int)(t / 0.14f));
                return Mathf.Sin(2f * Mathf.PI * notes[i] * t) * Mathf.Exp(-6f * (t - i * 0.14f));
            });
            Sound("fail", 0.5f, t => Mathf.Sin(2f * Mathf.PI * (330f - 200f * t) * t) * Mathf.Exp(-5f * t));

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static float Noise(float u, float v)
        {
            float n = Mathf.Sin(u * 127.1f + v * 311.7f) * 43758.5453f;
            return n - Mathf.Floor(n);
        }

        static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        static Color Outline(Color c, float u, float v, int w, int h, int width = 3)
        {
            bool edge = u * w < width || (1f - u) * w < width || v * h < width || (1f - v) * h < width;
            return edge ? new Color(0.17f, 0.08f, 0.08f, 1f) : c;
        }

        static Color Wood(float u, float v, Color tone)
        {
            float grain = Mathf.Sin(v * 38f + Mathf.Sin(u * 11f) * 3f) * 0.08f + Noise(Mathf.Floor(u * 64f), Mathf.Floor(v * 16f)) * 0.06f;
            return Shade(tone, 0.96f + grain);
        }

        static Color Speckle(float u, float v, Color tone) =>
            Shade(tone, 0.9f + Noise(Mathf.Floor(u * 48f), Mathf.Floor(v * 12f)) * 0.2f);

        static Color Dusk(float u, float v)
        {
            Color low = new Color(0.98f, 0.62f, 0.4f), mid = new Color(0.62f, 0.33f, 0.44f), high = new Color(0.2f, 0.16f, 0.33f);
            Color sky = v < 0.45f ? Color.Lerp(low, mid, v / 0.45f) : Color.Lerp(mid, high, (v - 0.45f) / 0.55f);
            float sun = Vector2.Distance(new Vector2(u * 16f / 9f, v), new Vector2(0.78f * 16f / 9f, 0.4f));
            if (sun < 0.085f) sky = new Color(1f, 0.85f, 0.56f);
            else sky = Color.Lerp(sky, new Color(1f, 0.72f, 0.45f), Mathf.Clamp01(1f - (sun - 0.085f) / 0.2f) * 0.5f);
            float hill = 0.25f + Mathf.Sin(u * 7f) * 0.035f + Mathf.Sin(u * 19f + 1f) * 0.012f;
            if (v < hill) sky = Color.Lerp(new Color(0.27f, 0.16f, 0.27f), new Color(0.38f, 0.21f, 0.31f), v / hill);
            bool rail = (v > 0.17f && v < 0.185f) || (v > 0.06f && v < 0.175f && Mathf.Repeat(u * 28f, 1f) < 0.14f);
            if (rail) sky = new Color(0.2f, 0.11f, 0.16f);
            if (v < 0.065f) sky = Mathf.Repeat(u * 14f, 1f) < 0.025f ? new Color(0.24f, 0.13f, 0.13f) : new Color(0.38f, 0.21f, 0.18f);
            return sky;
        }

        static Color Glass(float u, float v)
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            if (d > 1f) return Color.clear;
            if (d > 0.86f) return new Color(0.06f, 0.2f, 0.26f, 1f);
            Color c = Color.Lerp(new Color(0.72f, 0.97f, 0.95f), new Color(0.16f, 0.55f, 0.66f), d);
            if (Mathf.Abs(Mathf.Sin((u - v) * 9f)) < 0.18f && d < 0.7f) c = Color.Lerp(c, new Color(0.96f, 0.7f, 0.3f), 0.7f);
            if (Vector2.Distance(new Vector2(u, v), new Vector2(0.34f, 0.68f)) < 0.11f) c = Color.white;
            return c;
        }

        static Color Spring(float u, float v)
        {
            if (v > 0.68f) return Outline(new Color(0.93f, 0.31f, 0.27f), u, (v - 0.68f) / 0.32f, 192, 13, 2);
            if (v < 0.22f) return Outline(new Color(0.4f, 0.27f, 0.25f), u, v / 0.22f, 192, 9, 2);
            float zig = Mathf.PingPong(u * 14f, 1f);
            float y = (v - 0.22f) / 0.46f;
            return Mathf.Abs(y - zig) < 0.24f ? new Color(0.86f, 0.87f, 0.9f) : Color.clear;
        }

        static Color Weight(float u, float v, int pips)
        {
            Color body = pips == 1 ? new Color(0.72f, 0.6f, 0.34f) : pips == 2 ? new Color(0.55f, 0.58f, 0.64f) : new Color(0.34f, 0.32f, 0.38f);
            Vector2[] spots = pips == 1 ? new[] { new Vector2(0.5f, 0.5f) }
                : pips == 2 ? new[] { new Vector2(0.33f, 0.5f), new Vector2(0.67f, 0.5f) }
                : new[] { new Vector2(0.32f, 0.32f), new Vector2(0.68f, 0.32f), new Vector2(0.32f, 0.68f), new Vector2(0.68f, 0.68f) };
            foreach (var s in spots)
                if (Vector2.Distance(new Vector2(u, v), s) < 0.11f) return new Color(1f, 0.95f, 0.82f);
            return Outline(Shade(body, 0.85f + v * 0.3f), u, v, 64, 64, 5);
        }

        static Color Pot(float u, float v)
        {
            if (v < 0.42f)
            {
                float half = 0.24f + v * 0.4f;
                if (v > 0.34f) half = 0.46f;
                return Mathf.Abs(u - 0.5f) < half ? Shade(new Color(0.72f, 0.34f, 0.24f), 0.85f + u * 0.25f) : Color.clear;
            }
            Vector2[] blooms = { new Vector2(0.28f, 0.72f), new Vector2(0.55f, 0.86f), new Vector2(0.75f, 0.68f) };
            var p = new Vector2(u * 0.8f, v);
            foreach (var b in blooms)
            {
                float d = Vector2.Distance(p, new Vector2(b.x * 0.8f, b.y));
                if (d < 0.035f) return new Color(1f, 0.85f, 0.4f);
                if (d < 0.1f) return new Color(0.95f, 0.5f, 0.55f);
                if (Mathf.Abs(u - Mathf.Lerp(0.5f, b.x, (v - 0.42f) / (b.y - 0.42f))) < 0.025f && v < b.y) return new Color(0.27f, 0.45f, 0.28f);
            }
            return Vector2.Distance(p, new Vector2(0.4f, 0.48f)) < 0.17f ? new Color(0.3f, 0.5f, 0.3f) : Color.clear;
        }

        static void Texture(string name, int width, int height, Func<float, float, Color> paint)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = paint((x + 0.5f) / width, (y + 0.5f) / height);
            texture.SetPixels32(pixels);
            string path = ArtFolder + "/" + name + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        static void Sound(string name, float seconds, Func<float, float> wave)
        {
            const int rate = 22050;
            int count = (int)(rate * seconds);
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + count * 2);
                writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(rate);
                writer.Write(rate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(count * 2);
                for (int i = 0; i < count; i++)
                {
                    float fade = Mathf.Min(1f, (count - i) / 200f);
                    writer.Write((short)(Mathf.Clamp(wave((float)i / rate) * fade * 0.6f, -1f, 1f) * short.MaxValue));
                }
                writer.Flush();
                string path = AudioFolder + "/" + name + ".wav";
                File.WriteAllBytes(path, stream.ToArray());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
        }
    }
}
