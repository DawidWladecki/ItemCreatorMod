using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace ItemCreatorMod
{
    /// <summary>
    /// Draws the hit flashes stored on VfxPlayer: a short burst of light (a star, a ring, a rune circle...) where a hit landed.
    /// The textures live in Asset/Flash and are white on black, so they are drawn additively and tinted with the light colour.
    /// </summary>
    public class VfxFlashLayer : PlayerDrawLayer
    {
        public static readonly string[] FlashNames = { "None", "Star", "Burst", "Ring", "Glow", "Sparkle", "Runes" };
        public static readonly int FlashCount = FlashNames.Length;

        // Per style: frames it lasts, size at the start and end (x the base size), and spin per frame.
        static readonly int[] Life        = { 0, 14,    12,    18,    16,   14,    30 };
        static readonly float[] GrowFrom  = { 0, 1.35f, 0.5f,  0.25f, 0.6f, 1.2f,  0.6f };
        static readonly float[] GrowTo    = { 0, 0.5f,  1.15f, 1.3f,  1.2f, 0.3f,  1f };
        static readonly float[] Spin      = { 0, 0.02f, 0.05f, 0f,    0f,   0.12f, 0.04f };
        static readonly float[] BasePx    = { 0, 150f,  110f,  130f,  120f, 70f,   120f };   // drawn width in pixels at size 100%

        static readonly Texture2D[] textures = new Texture2D[FlashNames.Length];
        static readonly bool[] tried = new bool[FlashNames.Length];

        public static int LifeOf(int style) => Life[Math.Clamp(style, 0, FlashCount - 1)];
        public static float SpinOf(int style) => Spin[Math.Clamp(style, 0, FlashCount - 1)];
        public static float BasePxOf(int style) => BasePx[Math.Clamp(style, 0, FlashCount - 1)];

        static Texture2D TextureOf(int style)
        {
            if (!tried[style])
            {
                tried[style] = true;
                try { textures[style] = VfxArcLayer.BundledTexture("Flash/" + FlashNames[style]); }
                catch { textures[style] = null; }
            }
            return textures[style];
        }

        public static void ClearCache()
        {
            Array.Clear(textures, 0, textures.Length);   // owned by the asset system, so no Dispose here
            Array.Clear(tried, 0, tried.Length);
        }

        public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
            drawInfo.drawPlayer.GetModPlayer<VfxPlayer>().Flashes.Count > 0;

        protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            var flashes = drawInfo.drawPlayer.GetModPlayer<VfxPlayer>().Flashes;

            foreach (VfxPlayer.Flash f in flashes)
            {
                Texture2D tex = TextureOf(f.Style);
                if (tex == null || f.Life <= 0) continue;

                float t = f.Age / (float)f.Life;                       // 0 -> 1 over the flash's life
                float ease = 1f - (1f - t) * (1f - t);                 // fast start, slow finish
                float grow = MathHelper.Lerp(GrowFrom[f.Style], GrowTo[f.Style], ease);
                float fade = t < 0.15f ? t / 0.15f * 0.4f + 0.6f : 1f - (t - 0.15f) / 0.85f;
                if (fade <= 0f) continue;

                Color body = f.Rainbow ? Main.hslToRgb((Main.GlobalTimeWrappedHourly * 0.6f + f.Age * 0.02f) % 1f, 1f, 0.6f) : f.Color;
                float scale = BasePx[f.Style] * f.Size * grow / Math.Max(1, tex.Width);
                Vector2 pos = f.Position - Main.screenPosition;
                Vector2 origin = tex.Size() / 2f;

                // Coloured glow, then a smaller white-hot centre. Zero alpha makes both add light rather than cover.
                drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, VfxArcLayer.Tinted(body, fade), f.Rotation, origin, scale, SpriteEffects.None, 0));
                drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, VfxArcLayer.Tinted(Color.White, fade * 0.55f), -f.Rotation * 0.5f, origin, scale * 0.55f, SpriteEffects.None, 0));
            }
        }
    }
}
