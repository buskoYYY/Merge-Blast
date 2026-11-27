using System;
using UnityEngine;

namespace MergeBlast
{
    /// <summary>Procedurally generated sprites, palette and font — the prototype needs no imported art.</summary>
    public static class Art
    {
        static Font _font;
        static Sprite _circle, _glow, _ring, _uiRounded, _worldRounded, _capsule, _coin, _star, _square;
        static Material _spriteMat;

        public static Font Font => _font ??= Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        public static Sprite Circle => _circle ??= Make(256, 256, 256, (x, y) => Disc(x, y, 128f, 127f));
        public static Sprite Glow => _glow ??= Make(128, 128, 128, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(64f, 64f)) / 64f;
            return Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
        });
        public static Sprite Ring => _ring ??= Make(256, 256, 256, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(128f, 128f));
            return Mathf.Clamp01(1f - Mathf.Abs(d - 118f) / 9f);
        });
        public static Sprite Square => _square ??= Make(8, 8, 8, (x, y) => 1f);
        public static Sprite UIRounded => _uiRounded ??= MakeRounded(64, 28, 64f);
        public static Sprite WorldRounded => _worldRounded ??= MakeRounded(64, 28, 220f);
        public static Sprite Capsule => _capsule ??= Make(32, 64, 64, (x, y) => RoundedRect(x, y, 32, 64, 16f));
        public static Sprite Coin => _coin ??= MakeCoin();
        public static Sprite Star => _star ??= MakeStar();

        public static Material SpriteMat
        {
            get
            {
                if (_spriteMat == null)
                {
                    var go = new GameObject("tmp");
                    _spriteMat = go.AddComponent<SpriteRenderer>().sharedMaterial;
                    UnityEngine.Object.Destroy(go);
                }
                return _spriteMat;
            }
        }

        public static readonly Color Bg = Hex("1C1842");
        public static readonly Color BgBottom = Hex("3A2A7A");
        public static readonly Color Floor = Hex("140F33");
        public static readonly Color Gold = Hex("FFC83D");
        public static readonly Color GoldDark = Hex("D98A00");
        public static readonly Color Green = Hex("3DDC84");
        public static readonly Color Blue = Hex("4C8DFF");
        public static readonly Color Red = Hex("FF4D6A");
        public static readonly Color Panel = Hex("2D2766");
        public static readonly Color PanelDark = Hex("1A1545");
        public static readonly Color Text = Hex("FFFFFF");
        public static readonly Color TextDim = Hex("A9A3E0");

        static readonly Color[] BallColors =
        {
            Hex("3DC6F2"), // 2
            Hex("4FD66B"), // 4
            Hex("FFC93C"), // 8
            Hex("FF8A3D"), // 16
            Hex("FF4F6D"), // 32
            Hex("B455F5"), // 64
            Hex("4F6BFF"), // 128
            Hex("1EE0B0"), // 256
            Hex("FF4FD8"), // 512
            Hex("FFFFFF"), // 1024+
        };

        public static Color BallColor(int rank) => BallColors[Mathf.Clamp(rank - 1, 0, BallColors.Length - 1)];

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }

        public static Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
        public static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

        public static Sprite Gradient(Color top, Color bottom)
        {
            var tex = NewTex(4, 256);
            var px = new Color[4 * 256];
            for (int y = 0; y < 256; y++)
            {
                var c = Color.Lerp(bottom, top, y / 255f);
                for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, 256), new Vector2(0.5f, 0.5f), 4f);
        }

        static Texture2D NewTex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
        }

        static float Disc(float x, float y, float c, float r)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
            return Mathf.Clamp01(r - d + 0.5f);
        }

        static float RoundedRect(float x, float y, int w, int h, float r)
        {
            float px = x + 0.5f, py = y + 0.5f;
            float dx = Mathf.Max(Mathf.Abs(px - w * 0.5f) - (w * 0.5f - r), 0f);
            float dy = Mathf.Max(Mathf.Abs(py - h * 0.5f) - (h * 0.5f - r), 0f);
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01(r - d + 0.5f);
        }

        static Sprite Make(int w, int h, float ppu, Func<int, int, float> alpha)
        {
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x, y)) * 255f));
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
        }

        static Sprite MakeRounded(int size, int radius, float ppu)
        {
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = new Color32(255, 255, 255, (byte)(RoundedRect(x, y, size, size, radius) * 255f));
            tex.SetPixels32(px);
            tex.Apply();
            float b = radius + 2;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        static Sprite MakeCoin()
        {
            const int s = 128;
            var tex = NewTex(s, s);
            var px = new Color[s * s];
            var rim = GoldDark;
            var face = Gold;
            var inner = Hex("FFE07A");
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float outer = Disc(x, y, 64f, 62f);
                float mid = Disc(x, y, 64f, 52f);
                float core = Disc(x, y, 64f, 36f);
                var c = Color.Lerp(rim, face, mid);
                c = Color.Lerp(c, inner, core * 0.7f);
                float hl = Disc(x - 18, y - 22, 64f, 14f) * 0.55f;
                c = Color.Lerp(c, Color.white, hl);
                c.a = outer;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        }

        static Sprite MakeStar()
        {
            const int s = 128;
            return Make(s, s, s, (x, y) =>
            {
                // Supersampled point-in-star test for smooth edges.
                float acc = 0f;
                for (int sy = 0; sy < 3; sy++)
                for (int sx = 0; sx < 3; sx++)
                {
                    float px = (x + (sx + 0.5f) / 3f - 64f) / 60f;
                    float py = (y + (sy + 0.5f) / 3f - 64f) / 60f;
                    float ang = Mathf.Atan2(py, px) - Mathf.PI / 2f;
                    float r = Mathf.Sqrt(px * px + py * py);
                    float seg = Mathf.PI * 2f / 5f;
                    float a = Mathf.Repeat(ang + seg / 2f, seg) - seg / 2f;
                    float edge = Mathf.Lerp(0.45f, 1f, Mathf.Pow(1f - Mathf.Abs(a) / (seg / 2f), 1.6f));
                    if (r < edge) acc += 1f;
                }
                return acc / 9f;
            });
        }
    }
}
