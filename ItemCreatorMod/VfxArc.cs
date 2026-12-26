using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace ItemCreatorMod
{
    /// <summary>Remembers where the blade has been during a swing so a clean crescent can be drawn at the blade.</summary>
    public class VfxPlayer : ModPlayer
    {
        /// <summary>The swing timer last frame, to spot a new swing starting (it jumps back up).</summary>
        public int LastItemAnimation;

        public class ArcPoint
        {
            public Vector2 Origin;        // where the player was
            public float Angle;           // direction of the blade from the origin
            public float Outer;           // distance to the blade tip
            public float Thick;           // 0.1 - 1: how far in from the tip the crescent reaches
            public int Age, Life;
            public uint Born;
            public int Direction;         // which way the player faced
            public int Spin = 1;          // +1 swinging clockwise on screen, -1 counter-clockwise
            public bool Break;            // first point of a new swing
            public Color C1, C2;
            public bool Rainbow;
            public int Style;
        }

        public readonly List<ArcPoint> Points = new List<ArcPoint>();
        uint lastAdded;

        /// <summary>A short flash of light where a hit landed (see VfxFlashLayer).</summary>
        public class Flash
        {
            public Vector2 Position;
            public int Style;
            public float Size;
            public float Rotation;
            public float Spin;
            public int Age, Life;
            public Color Color;
            public bool Rainbow;
        }

        public readonly List<Flash> Flashes = new List<Flash>();

        public void AddFlash(Vector2 worldPos, VfxDef v)
        {
            if (v == null || v.HitFlash <= 0) return;
            AddFlash(worldPos, v.HitFlash, Math.Clamp(v.HitFlashSize, 25, 300) / 100f,
                new Color(Math.Clamp(v.LightR, 0, 255), Math.Clamp(v.LightG, 0, 255), Math.Clamp(v.LightB, 0, 255)), v.ArcRainbow);
        }

        /// <summary>A flash of the given style (VfxFlashLayer.FlashNames), size (1 = normal) and colour.</summary>
        public void AddFlash(Vector2 worldPos, int flashStyle, float size, Color color, bool rainbow)
        {
            if (Main.dedServ || flashStyle <= 0) return;
            int style = Math.Clamp(flashStyle, 1, VfxFlashLayer.FlashCount - 1);

            // A sword hitting several enemies at once shouldn't stack dozens of flashes.
            if (Flashes.Count >= 24)
                Flashes.RemoveAt(0);

            Flashes.Add(new Flash
            {
                Position = worldPos,
                Style = style,
                Size = Math.Clamp(size, 0.1f, 6f),
                Rotation = Main.rand.NextFloat(MathHelper.TwoPi),
                Spin = VfxFlashLayer.SpinOf(style) * (Main.rand.NextBool() ? 1f : -1f),
                Life = VfxFlashLayer.LifeOf(style),
                Color = color,
                Rainbow = rainbow,
            });
        }

        public void AddArc(Rectangle hitbox, VfxDef v)
        {
            if (Main.dedServ) return;

            Vector2 centre = Player.Center;
            Vector2 toBlade = hitbox.Center.ToVector2() - centre;
            if (toBlade.LengthSquared() < 1f) return;

            float outer = 0f;
            foreach (Vector2 corner in new[] { hitbox.TopLeft(), hitbox.TopRight(), hitbox.BottomLeft(), hitbox.BottomRight() })
                outer = Math.Max(outer, Vector2.Distance(corner, centre));
            outer *= 1.05f;

            float angle = toBlade.ToRotation();

            // A new swing starts after a pause, when the player turns round, or when the blade jumps far in one step.
            bool split = Points.Count == 0 || Main.GameUpdateCount - lastAdded > 8;
            int spin = Player.direction >= 0 ? 1 : -1;
            if (!split)
            {
                ArcPoint last = Points[Points.Count - 1];
                float delta = MathHelper.WrapAngle(angle - last.Angle);
                split = last.Direction != Player.direction || Math.Abs(delta) > 1.0f;
                spin = Math.Abs(delta) > 0.01f ? Math.Sign(delta) : last.Spin;
            }

            Points.Add(new ArcPoint
            {
                Origin = centre,
                Angle = angle,
                Outer = outer,
                Thick = Math.Clamp(v.ArcThickness, 10, 100) / 100f,
                Life = Math.Clamp(v.ArcLength, 4, 30),
                Born = Main.GameUpdateCount,
                Direction = Player.direction,
                Spin = spin,
                Break = split,
                C1 = new Color(Math.Clamp(v.ArcR1, 0, 255), Math.Clamp(v.ArcG1, 0, 255), Math.Clamp(v.ArcB1, 0, 255)),
                C2 = new Color(Math.Clamp(v.ArcR2, 0, 255), Math.Clamp(v.ArcG2, 0, 255), Math.Clamp(v.ArcB2, 0, 255)),
                Rainbow = v.ArcRainbow,
                Style = Math.Clamp(v.ArcStyle, 0, VfxArcLayer.StyleCount - 1),
            });
            lastAdded = Main.GameUpdateCount;

            if (Points.Count > 200)
                Points.RemoveRange(0, Points.Count - 200);
        }

        public override void PostUpdate()
        {
            for (int i = Points.Count - 1; i >= 0; i--)
            {
                Points[i].Age++;
                if (Points[i].Age >= Points[i].Life)
                    Points.RemoveAt(i);
            }
            for (int i = Flashes.Count - 1; i >= 0; i--)
            {
                Flashes[i].Age++;
                Flashes[i].Rotation += Flashes[i].Spin;
                if (Flashes[i].Age >= Flashes[i].Life)
                    Flashes.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Draws the slash as one smooth crescent sprite at the blade: bright at the blade, tapering to a point behind it.
    /// Colours with zero alpha add light to the scene instead of covering it.
    /// </summary>
    public class VfxArcLayer : PlayerDrawLayer
    {
        const int Size = 384;
        const float Radius = Size / 2f - 0.5f;

        public const int TexSize = Size;
        public const float TexRadius = Radius;

        static readonly float[] Spans = { 1.0f, 1.6f, 2.2f };          // how far behind the blade the tail reaches (radians)
        static readonly float[] Thicks = { 0.30f, 0.50f, 0.75f };     // how far in from the tip it reaches

        static readonly Dictionary<int, Texture2D> cache = new Dictionary<int, Texture2D>();

        public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
            drawInfo.drawPlayer.GetModPlayer<VfxPlayer>().Points.Count > 0;

        static int Nearest(float[] options, float value)
        {
            int best = 0;
            for (int i = 1; i < options.Length; i++)
                if (Math.Abs(options[i] - value) < Math.Abs(options[best] - value))
                    best = i;
            return best;
        }

        /// <summary>A crescent texture: blade direction is +x, the tail trails toward negative angles.</summary>
        static Texture2D Crescent(int spanIndex, int thickIndex, bool core, int style)
        {
            int key = (spanIndex * 10 + thickIndex) * 2 + (core ? 1 : 0) + style * 200;
            if (cache.TryGetValue(key, out Texture2D existing) && !existing.IsDisposed)
                return existing;

            float span = Spans[spanIndex] * (core ? 0.55f : 1f);
            float thick = Thicks[thickIndex] * (core ? 0.6f : 1f);
            float inner = 1f - thick;

            var tex = new Texture2D(Main.graphics.GraphicsDevice, Size, Size);
            var data = new Color[Size * Size];

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = x - Radius, dy = y - Radius;
                    float r = (float)Math.Sqrt(dx * dx + dy * dy) / Radius;
                    float intensity = 0f;

                    if (r <= 1f && r > 0.02f)
                    {
                        float back = -(float)Math.Atan2(dy, dx);             // 0 at the blade, grows along the tail
                        float t = back / span;

                        if (t >= -0.04f && t <= 1f)
                        {
                            // Tail brightness, with a short soft edge on the blade side.
                            float tail = t < 0f ? 1f + t / 0.04f : (float)Math.Pow(1f - t, TailPow[Math.Clamp(style, 0, StyleCount - 1)]);

                            // The crescent narrows to a point along the tail.
                            float innerAt = inner + (1f - inner) * Math.Clamp(t, 0f, 1f) * 0.85f;
                            float radial = Math.Clamp((r - innerAt) / Math.Max(0.01f, 1f - innerAt), 0f, 1f);
                            float rp = radial;
                            radial = radial * radial * (3f - 2f * radial);   // smoothstep

                            float rim = 1f - Math.Clamp((r - 0.95f) / 0.05f, 0f, 1f);   // soft outer edge
                            intensity = tail * radial * rim * Wisp(style, t, rp, core);
                        }
                    }

                    int v = (int)Math.Clamp(255f * intensity, 0f, 255f);
                    data[y * Size + x] = new Color(v, v, v, 0);
                }
            }

            tex.SetData(data);
            cache[key] = tex;
            return tex;
        }

        // ---- streak textures that give the slash its look ----
        // 1-2 use the game's own smoke streaks; 3 and up use textures bundled in Asset/Slash.

        public static readonly string[] StyleNames =
        {
            "Smooth", "Wispy", "Streaky", "Tail A", "Tail B", "Tail C", "Smoke",
            "Ember", "Razor", "Flare", "Silk", "Energy", "Lightning", "Glitch", "Inferno",
        };
        public static readonly int StyleCount = StyleNames.Length;

        static readonly string[] StyleAsset =
        {
            null, null, null, "TailA", "TailB", "TailC", "Smoke",
            "Ember", "Razor", "Flare", "Silk", "Energy", "Lightning", "Glitch", "Inferno",
        };

        // How strongly each texture shapes the slash (0 = not at all, 1 = only the texture), how bright it is overall,
        // and how quickly the tail fades. The first seven keep their original look; the newer textures carry their
        // own shape, so they get a stronger mix and a gentler fade so that shape is visible.
        static readonly float[] Mix     = { 0f,   0.7f,  0.7f,  0.7f,  0.7f,  0.7f,  0.7f,  1f,   1f,   1f,   0.9f, 1f,   1f,   0.85f, 0.9f };
        static readonly float[] Gain    = { 1f,   1.25f, 1.25f, 1.25f, 1.25f, 1.25f, 1.25f, 1.7f, 1.5f, 1.8f, 1.3f, 1.9f, 1.5f, 1.5f,  1.7f };
        static readonly float[] TailPow = { 1.6f, 1.6f,  1.6f,  1.6f,  1.6f,  1.6f,  1.6f,  0.8f, 0.9f, 0.7f, 0.9f, 0.8f, 1f,   1.2f,  1f };

        static readonly float[][] noise = new float[StyleNames.Length][];
        static readonly int[] noiseW = new int[StyleNames.Length], noiseH = new int[StyleNames.Length];

        /// <summary>
        /// A texture bundled with the mod, e.g. "Slash/TailA". Looks in Asset/ and Assets/ so either folder name works.
        /// Returns null when the file is missing.
        /// </summary>
        public static Texture2D BundledTexture(string name)
        {
            foreach (string folder in new[] { "Asset/", "Assets/" })
                if (ModContent.RequestIfExists("ItemCreatorMod/" + folder + name, out Asset<Texture2D> asset, AssetRequestMode.ImmediateLoad))
                    return asset.Value;
            return null;
        }

        static void LoadNoise(int style)
        {
            if (noise[style] != null) return;

            // Style 1 uses Extra_189 (long wisps), style 2 uses Extra_196 (denser streaks).
            int id = style == 1 ? 189 : 196;
            bool bundled = style >= 3;
            try
            {
                Texture2D t = bundled
                    ? BundledTexture("Slash/" + StyleAsset[style])
                    : Main.Assets.Request<Texture2D>($"Images/Extra_{id}", AssetRequestMode.ImmediateLoad).Value;
                if (t == null)
                {
                    noise[style] = new float[0];   // texture missing: fall back to the smooth look
                    return;
                }
                var px = new Color[t.Width * t.Height];
                t.GetData(px);
                var lum = new float[px.Length];
                for (int i = 0; i < px.Length; i++)
                    lum[i] = Math.Min(1f, px[i].R / 255f * (bundled ? 1.4f : 5f));   // the game's streaks are faint, so boost them
                noise[style] = lum;
                noiseW[style] = t.Width;
                noiseH[style] = t.Height;
            }
            catch
            {
                noise[style] = new float[0];
            }
        }

        /// <summary>u runs along the streaks, v across them (both 0-1). Returns a brightness multiplier.</summary>
        static float Wisp(int style, float u, float v, bool core)
        {
            if (style <= 0 || style >= StyleCount) return 1f;
            LoadNoise(style);

            float[] lum = noise[style];
            if (lum.Length == 0) return 1f;

            int x = Math.Clamp((int)(u * (noiseW[style] - 1)), 0, noiseW[style] - 1);
            int y = Math.Clamp((int)(v * (noiseH[style] - 1)), 0, noiseH[style] - 1);
            float n = lum[y * noiseW[style] + x];

            // The core keeps a little more of the plain crescent so the bright edge stays readable.
            float mix = Mix[style] * (core ? 0.65f : 1f);
            return ((1f - mix) + mix * n) * Gain[style];
        }

        public static void Unload()
        {
            var textures = new List<Texture2D>(cache.Values);
            cache.Clear();
            Main.QueueMainThreadAction(() =>
            {
                foreach (Texture2D t in textures)
                    t.Dispose();
            });
        }

        /// <summary>
        /// A symmetric crescent wave for slash projectiles. The rim point straight ahead (+x) is at distance
        /// TexRadius from the centre; the wave narrows to points on both sides.
        /// </summary>
        public static Texture2D WaveTexture(bool core, int style = 0)
        {
            int key = 100000 + style * 10 + (core ? 1 : 0);
            if (cache.TryGetValue(key, out Texture2D existing) && !existing.IsDisposed)
                return existing;

            float half = core ? 0.65f : 0.95f;
            float inner = 1f - (core ? 0.28f : 0.5f);

            var tex = new Texture2D(Main.graphics.GraphicsDevice, Size, Size);
            var data = new Color[Size * Size];

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = x - Radius, dy = y - Radius;
                    float r = (float)Math.Sqrt(dx * dx + dy * dy) / Radius;
                    float intensity = 0f;

                    if (r <= 1f && r > 0.02f)
                    {
                        float signed = (float)Math.Atan2(dy, dx);
                        float t = Math.Abs(signed) / half;
                        if (t <= 1f)
                        {
                            float tail = (float)Math.Pow(1f - t, 1.3);
                            float innerAt = inner + (1f - inner) * t * 0.9f;
                            float radial = Math.Clamp((r - innerAt) / Math.Max(0.01f, 1f - innerAt), 0f, 1f);
                            float rp = radial;
                            radial = radial * radial * (3f - 2f * radial);
                            float rim = 1f - Math.Clamp((r - 0.95f) / 0.05f, 0f, 1f);
                            // Streaks run from the rim back toward the middle of the wave.
                            float wisp = Wisp(style, 1f - rp, (signed / half + 1f) * 0.5f, core);
                            intensity = tail * radial * rim * wisp;
                        }
                    }

                    int v = (int)Math.Clamp(255f * intensity, 0f, 255f);
                    data[y * Size + x] = new Color(v, v, v, 0);
                }
            }

            tex.SetData(data);
            cache[key] = tex;
            return tex;
        }

        public static Color Tinted(Color c, float amount)
        {
            const float boost = 1.5f;
            return new Color(Math.Min(255, (int)(c.R * amount * boost)), Math.Min(255, (int)(c.G * amount * boost)),
                Math.Min(255, (int)(c.B * amount * boost)), 0);
        }

        protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            List<VfxPlayer.ArcPoint> pts = drawInfo.drawPlayer.GetModPlayer<VfxPlayer>().Points;

            for (int i = 0; i < pts.Count; i++)
            {
                // One crescent per swing: the newest point of each run of points.
                bool newest = i == pts.Count - 1 || pts[i + 1].Break;
                if (!newest) continue;

                VfxPlayer.ArcPoint p = pts[i];
                int fadeFrames = Math.Max(5, (int)(p.Life * 0.6f));
                float fade = 1f - p.Age / (float)fadeFrames;
                if (fade <= 0f) continue;

                int spanIndex = Nearest(Spans, 0.5f + p.Life * 0.06f);
                int thickIndex = Nearest(Thicks, p.Thick);
                Texture2D body = Crescent(spanIndex, thickIndex, false, p.Style);
                Texture2D core = Crescent(spanIndex, thickIndex, true, p.Style);

                Color bodyColor, coreColor;
                if (p.Rainbow)
                {
                    float hue = (p.Born * 0.02f) % 1f;
                    bodyColor = Main.hslToRgb(hue, 1f, 0.55f);
                    coreColor = Main.hslToRgb((hue + 0.08f) % 1f, 0.7f, 0.85f);
                }
                else
                {
                    bodyColor = p.C2;
                    coreColor = p.C1;
                }

                // Follow the player while the swing is live; stay where the swing ended while it fades.
                Vector2 origin = p.Age <= 1 ? drawInfo.drawPlayer.Center : p.Origin;
                Vector2 pos = origin - Main.screenPosition;
                float scale = p.Outer / Radius;
                SpriteEffects flip = p.Spin >= 0 ? SpriteEffects.None : SpriteEffects.FlipVertically;
                var centre = new Vector2(Size / 2f);

                drawInfo.DrawDataCache.Add(new DrawData(body, pos, null, Tinted(bodyColor, fade), p.Angle, centre, scale, flip, 0));
                drawInfo.DrawDataCache.Add(new DrawData(core, pos, null, Tinted(coreColor, fade), p.Angle, centre, scale, flip, 0));
            }
        }
    }
}
