using UnityEngine;

namespace HK416Simulator.Model
{
    /// <summary>
    /// Runtime procedural texture and 9-slice UI sprite generator for anodized metal grain,
    /// knurled polymer, workbench schematic mat, EOTech 65-MOA reticle, and clean rounded UI cards.
    /// </summary>
    public static class HK416ProceduralTextures
    {
        private static Texture2D _metalGrainTex;
        private static Texture2D _metalBumpTex;
        private static Texture2D _knurlTex;
        private static Texture2D _knurlBumpTex;
        private static Texture2D _workbenchTex;
        private static Texture2D _reticleTex;
        private static Sprite _roundedPanelSprite;

        public static Texture2D GetMetalGrainTexture()
        {
            if (_metalGrainTex != null) return _metalGrainTex;
            const int size = 256;
            _metalGrainTex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            _metalGrainTex.wrapMode = TextureWrapMode.Repeat;
            _metalGrainTex.filterMode = FilterMode.Bilinear;

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float streak = Mathf.PerlinNoise(0.37f, y * 0.42f);
                for (int x = 0; x < size; x++)
                {
                    float fine = Mathf.PerlinNoise(x * 0.14f, y * 0.65f);
                    float micro = Mathf.PerlinNoise(x * 0.85f + 13.1f, y * 0.85f + 7.7f);
                    float v = 0.90f + (streak * 0.05f + fine * 0.03f + micro * 0.02f);
                    byte c = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(c, c, c, 255);
                }
            }
            _metalGrainTex.SetPixels32(pixels);
            _metalGrainTex.Apply(true);
            return _metalGrainTex;
        }

        public static Texture2D GetMetalBumpTexture()
        {
            if (_metalBumpTex != null) return _metalBumpTex;
            const int size = 256;
            _metalBumpTex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            _metalBumpTex.wrapMode = TextureWrapMode.Repeat;
            _metalBumpTex.filterMode = FilterMode.Bilinear;

            var height = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float h = Mathf.PerlinNoise(x * 0.18f, y * 0.78f) * 0.65f +
                              Mathf.PerlinNoise(x * 0.92f + 4.3f, y * 0.92f) * 0.35f;
                    height[y * size + x] = h;
                }
            }
            BakeNormalMap(_metalBumpTex, height, size, 1.4f);
            return _metalBumpTex;
        }

        public static Texture2D GetKnurlTexture()
        {
            if (_knurlTex != null) return _knurlTex;
            const int size = 128;
            _knurlTex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            _knurlTex.wrapMode = TextureWrapMode.Repeat;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d1 = Mathf.Abs(Mathf.Sin((x + y) * 0.39f));
                    float d2 = Mathf.Abs(Mathf.Sin((x - y) * 0.39f));
                    float k = 0.78f + 0.22f * Mathf.Min(d1, d2);
                    byte c = (byte)Mathf.Clamp(Mathf.RoundToInt(k * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(c, c, c, 255);
                }
            }
            _knurlTex.SetPixels32(pixels);
            _knurlTex.Apply(true);
            return _knurlTex;
        }

        public static Texture2D GetKnurlBumpTexture()
        {
            if (_knurlBumpTex != null) return _knurlBumpTex;
            const int size = 128;
            _knurlBumpTex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            _knurlBumpTex.wrapMode = TextureWrapMode.Repeat;
            var height = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d1 = Mathf.Abs(Mathf.Sin((x + y) * 0.39f));
                    float d2 = Mathf.Abs(Mathf.Sin((x - y) * 0.39f));
                    height[y * size + x] = Mathf.Min(d1, d2);
                }
            }
            BakeNormalMap(_knurlBumpTex, height, size, 2.8f);
            return _knurlBumpTex;
        }

        public static Texture2D GetWorkbenchMatTexture()
        {
            if (_workbenchTex != null) return _workbenchTex;
            const int w = 1024;
            const int h = 512;
            _workbenchTex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            _workbenchTex.wrapMode = TextureWrapMode.Clamp;
            _workbenchTex.filterMode = FilterMode.Bilinear;
            _workbenchTex.anisoLevel = 8;

            var pixels = new Color32[w * h];
            Color32 bg = new Color32(23, 27, 34, 255);
            Color32 minor = new Color32(36, 43, 54, 255);
            Color32 major = new Color32(58, 70, 88, 255);
            Color32 accent = new Color32(198, 128, 38, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color32 col = bg;
                    bool border = x < 8 || x >= w - 8 || y < 8 || y >= h - 8;
                    if (border)
                    {
                        col = accent;
                    }
                    else
                    {
                        bool majX = (x % 64) == 0;
                        bool majY = (y % 64) == 0;
                        bool minX = (x % 16) == 0;
                        bool minY = (y % 16) == 0;
                        if (majX || majY) col = major;
                        else if (minX || minY) col = minor;
                    }
                    // Subtle tray divider lines along bottom section for disassembled parts
                    if (y == 148 && x > 24 && x < w - 24)
                        col = accent;
                    pixels[y * w + x] = col;
                }
            }
            _workbenchTex.SetPixels32(pixels);
            _workbenchTex.Apply(true);
            return _workbenchTex;
        }

        public static Texture2D GetHoloReticleTexture()
        {
            if (_reticleTex != null) return _reticleTex;
            const int size = 256;
            _reticleTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _reticleTex.wrapMode = TextureWrapMode.Clamp;
            _reticleTex.filterMode = FilterMode.Bilinear;

            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle = Mathf.Atan2(dy, dx);

                    // 65-MOA segmented ring + 4 cardinal ticks + 1-MOA center dot
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.54f) / 0.032f, 2f));
                    float tickMask = (Mathf.Abs(Mathf.Cos(angle * 2f)) > 0.97f && r > 0.42f && r < 0.66f) ? 1f : 0f;
                    float dot = Mathf.Exp(-Mathf.Pow(r / 0.045f, 2f));
                    float a = Mathf.Clamp01(ring * 0.92f + tickMask * 0.85f + dot);
                    byte alpha = (byte)Mathf.RoundToInt(a * 255f);
                    pixels[y * size + x] = new Color32(255, 48, 36, alpha);
                }
            }
            _reticleTex.SetPixels32(pixels);
            _reticleTex.Apply(false);
            return _reticleTex;
        }

        public static Sprite GetRoundedPanelSprite()
        {
            if (_roundedPanelSprite != null) return _roundedPanelSprite;
            const int size = 48;
            const float radius = 12f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    byte alpha = (byte)Mathf.RoundToInt(a * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false);
            _roundedPanelSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(14f, 14f, 14f, 14f));
            return _roundedPanelSprite;
        }

        private static void BakeNormalMap(Texture2D dst, float[] height, int size, float strength)
        {
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int ym = (y - 1 + size) % size;
                int yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;
                    float dx = (height[y * size + xp] - height[y * size + xm]) * strength;
                    float dy = (height[yp * size + x] - height[ym * size + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1.0f).normalized;
                    pixels[y * size + x] = new Color32(
                        (byte)Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f),
                        (byte)Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f),
                        (byte)Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f),
                        255);
                }
            }
            dst.SetPixels32(pixels);
            dst.Apply(true);
        }
    }
}