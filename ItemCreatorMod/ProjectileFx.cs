using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace ItemCreatorMod
{
    /// <summary>
    /// Drawing shared by projectiles in the world and the preview in the Look window, so both look the same.
    /// Everything here is drawn as light (zero-alpha colours add to the scene instead of covering it).
    /// </summary>
    public static class ProjectileFx
    {
        /// <summary>The colour a shot glows: from its sprite, a chosen colour, or cycling rainbow.</summary>
        public static Color LookColor(ProjectileLook look, Texture2D tex, string key, float rainbowSeed)
        {
            if (look == null) return Color.White;
            switch (look.ColorMode)
            {
                case 1:
                    return new Color(Math.Clamp(look.R, 0, 255), Math.Clamp(look.G, 0, 255), Math.Clamp(look.B, 0, 255));
                case 2:
                    return Main.hslToRgb((Main.GlobalTimeWrappedHourly * 0.5f + rainbowSeed) % 1f, 1f, 0.6f);
                default:
                    return tex != null ? SwarmSwords.ColorOf(key, tex) : new Color(150, 220, 255);
            }
        }

        /// <summary>
        /// Afterimage streak. pos/rot hold recent positions (index 0 newest) in the same space as offset is added to
        /// (world positions with -screenPosition, or preview positions with the preview's corner).
        /// </summary>
        public static void Trail(SpriteBatch sb, Texture2D tex, Rectangle frame, Vector2[] pos, float[] rot, int count,
            Vector2 offset, Color color, float scale, float opacity, float strength = 0.45f)
        {
            if (tex == null || count < 2 || opacity <= 0f) return;

            Vector2 origin = frame.Size() / 2f;
            float spriteLen = Math.Max(4f, Math.Max(frame.Width, frame.Height) * scale);

            for (int i = count - 1; i >= 1; i--)
            {
                // Enough in-between copies that small or fast sprites leave a smooth streak, not a row of beads.
                float gap = Vector2.Distance(pos[i - 1], pos[i]);
                if (gap > 400f) continue;   // a teleport (e.g. the first frame): don't smear across the screen
                int steps = Math.Clamp((int)Math.Ceiling(gap / (spriteLen * 0.25f)), 1, 10);
                for (int k = steps - 1; k >= 0; k--)
                {
                    float f = k / (float)steps;
                    Vector2 p = Vector2.Lerp(pos[i - 1], pos[i], f);
                    float r = rot[i - 1] + MathHelper.WrapAngle(rot[i] - rot[i - 1]) * f;
                    float age = (i - 1 + f) / count;                       // 0 newest -> 1 oldest
                    float fade = (1f - age) * (1f - age) * opacity * Math.Min(1f, 3f / steps);
                    sb.Draw(tex, p + offset, frame, VfxArcLayer.Tinted(color, fade * strength), r, origin,
                        scale * (1f - age * 0.25f), SpriteEffects.None, 0f);
                }
            }
        }

        /// <summary>A soft round halo, sizePx across.</summary>
        public static void Halo(SpriteBatch sb, Vector2 center, Color color, float sizePx, float alpha)
        {
            Texture2D halo = VfxArcLayer.BundledTexture("Flash/Glow");
            if (halo == null || alpha <= 0f) return;
            sb.Draw(halo, center, null, VfxArcLayer.Tinted(color, alpha), 0f, halo.Size() / 2f, sizePx / halo.Width,
                SpriteEffects.None, 0f);
        }
    }
}
