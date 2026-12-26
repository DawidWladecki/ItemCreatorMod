using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Drawing;
using Terraria.ID;
using Terraria.ModLoader;

namespace ItemCreatorMod
{
    /// <summary>
    /// Effects borrowed straight from vanilla Terraria 1.4.4:
    ///  - swing effects: the big glowing arcs the Night's Edge, Excalibur, Terra Blade etc. draw while swinging.
    ///    The real vanilla projectile is spawned, so it looks and sounds exactly like vanilla, but it is made harmless
    ///    (it only adds the visuals; the sword's own hits still do the damage).
    ///  - "Energy": the same Excalibur-style arc, re-created (see EnergySwing) so it can take the item's own colours.
    ///  - hit sparkles: vanilla's particle bursts (ParticleOrchestrator), looked up by name so an entry that a game
    ///    version doesn't have is simply skipped.
    /// </summary>
    public static class VanillaFx
    {
        public static readonly string[] SwingNames =
        {
            "None", "Night's Edge", "Excalibur", "True Excalibur", "Terra Blade", "Horseman's Blade", "Energy (your colours)",
        };

        public const int EnergyIndex = 6;

        static int SwingProjectile(int index)
        {
            switch (index)
            {
                case 1: return ProjectileID.NightsEdge;
                case 2: return ProjectileID.Excalibur;
                case 3: return ProjectileID.TrueExcalibur;
                case 4: return ProjectileID.TerraBlade2;
                case 5: return ProjectileID.TheHorsemansBlade;
                case EnergyIndex: return ModContent.ProjectileType<EnergySwing>();
                default: return -1;
            }
        }

        /// <summary>Labels shown in the editor, and the vanilla ParticleOrchestraType names they map to.</summary>
        public static readonly (string Label, string TypeName)[] Sparkles =
        {
            ("None", ""),
            ("Excalibur", "Excalibur"),
            ("True Excalibur", "TrueExcalibur"),
            ("Night's Edge", "NightsEdge"),
            ("True Night's Edge", "TrueNightsEdge"),
            ("Terra Blade", "TerraBlade"),
            ("Keybrand", "Keybrand"),
            ("Black lightning", "BlackLightningHit"),
            ("Rainbow Rod", "RainbowRodHit"),
            ("Stardust punch", "StardustPunch"),
            ("Paladin's Hammer", "PaladinsHammer"),
            ("Silver sparkle", "SilverBulletSparkle"),
        };

        /// <summary>
        /// Spawns the swing effect, the way vanilla does for those swords: from the player's centre, with their
        /// direction, the length of the swing and the item's scale. Only the owner spawns it; the game syncs it.
        /// </summary>
        public static void SpawnSwing(Player player, Item item, VfxDef v, int slot)
        {
            if (v == null || player.whoAmI != Main.myPlayer) return;
            int type = SwingProjectile(Math.Clamp(v.SwingEffect, 0, SwingNames.Length - 1));
            if (type <= 0) return;

            float scale = player.GetAdjustedItemScale(item);
            // The Energy swing needs to know whose colours to use; the item slot rides in the knockback field,
            // which is synced and unused because the effect never hits anything.
            float carry = v.SwingEffect == EnergyIndex ? slot : 0f;
            int index = Projectile.NewProjectile(player.GetSource_ItemUse(item), player.MountedCenter, new Vector2(player.direction, 0f),
                type, 0, carry, player.whoAmI, player.direction * player.gravDir, Math.Max(2, player.itemAnimationMax), scale);

            if (index >= 0 && index < Main.maxProjectiles)
            {
                // Visual only: the sword's own swing already deals the damage.
                Projectile p = Main.projectile[index];
                p.friendly = false;
                p.hostile = false;
                p.damage = 0;
            }
        }

        public static void SpawnSparkle(VfxDef v, Rectangle target, int owner)
        {
            if (v == null || v.HitSparkle <= 0 || v.HitSparkle >= Sparkles.Length) return;
            if (!Enum.TryParse(Sparkles[v.HitSparkle].TypeName, out ParticleOrchestraType type)) return;

            ParticleOrchestrator.RequestParticleSpawn(clientOnly: false, type,
                new ParticleOrchestraSettings { PositionInWorld = Main.rand.NextVector2FromRectangle(target) }, owner);
        }
    }

    /// <summary>
    /// The Excalibur's swing arc, re-created so it can use the item's slash colours (or rainbow).
    /// Based on ExampleMod's ExampleSwingingEnergySwordProjectile, with the hit detection removed: it's visual only.
    /// ai[0] = direction, ai[1] = swing length in frames, ai[2] = item scale, knockBack = the item's slot.
    /// </summary>
    public class EnergySwing : ModProjectile
    {
        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.Excalibur;

        public override void SetStaticDefaults() => Main.projFrames[Type] = 4;

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.aiStyle = -1;
            Projectile.noEnchantmentVisuals = true;
            Projectile.timeLeft = 600;
        }

        public override bool? CanCutTiles() => false;
        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) => false;

        int Slot => (int)Math.Round(Projectile.knockBack);

        /// <summary>Back (dark), middle and front (light) colours of the arc.</summary>
        void Colors(out Color back, out Color middle, out Color front)
        {
            VfxDef v = Slot >= 0 && Slot < ItemStore.MaxSlots ? ItemStore.Slots[Slot]?.Vfx : null;
            Color c1, c2;
            if (v == null || v.ArcRainbow)
            {
                float hue = (Main.GlobalTimeWrappedHourly * 0.5f + Projectile.whoAmI * 0.1f) % 1f;
                c1 = Main.hslToRgb((hue + 0.08f) % 1f, 0.8f, 0.8f);
                c2 = Main.hslToRgb(hue, 1f, 0.55f);
            }
            else
            {
                c1 = new Color(Math.Clamp(v.ArcR1, 0, 255), Math.Clamp(v.ArcG1, 0, 255), Math.Clamp(v.ArcB1, 0, 255));
                c2 = new Color(Math.Clamp(v.ArcR2, 0, 255), Math.Clamp(v.ArcG2, 0, 255), Math.Clamp(v.ArcB2, 0, 255));
            }
            back = Color.Lerp(c2, Color.Black, 0.3f);
            middle = c2;
            front = Color.Lerp(c1, Color.White, 0.2f);
        }

        public override void AI()
        {
            Projectile.localAI[0]++;
            Player player = Main.player[Projectile.owner];
            float life = Projectile.localAI[0] / Math.Max(1f, Projectile.ai[1]);
            float direction = Projectile.ai[0];
            Projectile.rotation = MathHelper.Pi * direction * life + Projectile.velocity.ToRotation() + direction * MathHelper.Pi + player.fullRotation;
            Projectile.Center = player.RotatedRelativePoint(player.MountedCenter) - Projectile.velocity;
            Projectile.scale = (1f + life * 0.6f) * Math.Max(0.1f, Projectile.ai[2]);

            if (!Main.dedServ)
            {
                Colors(out _, out Color middle, out Color front);
                float dustRotation = Projectile.rotation + Main.rand.NextFloatDirection() * MathHelper.PiOver2 * 0.7f;
                Vector2 dustVelocity = (dustRotation + direction * MathHelper.PiOver2).ToRotationVector2();
                if (Main.rand.NextFloat() * 2f < Projectile.Opacity)
                {
                    Dust d = Dust.NewDustPerfect(Projectile.Center + dustRotation.ToRotationVector2() * (Main.rand.NextFloat() * 80f * Projectile.scale + 20f * Projectile.scale),
                        DustID.FireworksRGB, dustVelocity, 100, Color.Lerp(middle, Color.White, Main.rand.NextFloat() * 0.3f), 0.4f);
                    d.fadeIn = 0.4f + Main.rand.NextFloat() * 0.15f;
                    d.noGravity = true;
                }
                if (Main.rand.NextFloat() * 1.5f < Projectile.Opacity)
                    Dust.NewDustPerfect(Projectile.Center + dustRotation.ToRotationVector2() * 84f * Projectile.scale, DustID.TintableDustLighted,
                        dustVelocity, 100, front * Projectile.Opacity, 1.2f * Projectile.Opacity);
            }

            if (Projectile.localAI[0] >= Projectile.ai[1])
                Projectile.Kill();
        }

        // Drawn the way vanilla draws the Excalibur arc (Main.DrawProj_Excalibur), in this item's colours.
        public override bool PreDraw(ref Color lightColor)
        {
            Colors(out Color backDark, out Color middleMedium, out Color frontLight);

            Vector2 position = Projectile.Center - Main.screenPosition;
            Texture2D texture = TextureAssets.Projectile[Type].Value;
            Rectangle source = texture.Frame(1, 4);
            Vector2 origin = source.Size() / 2f;
            float scale = Projectile.scale * 1.1f;
            SpriteEffects effects = Projectile.ai[0] >= 0f ? SpriteEffects.None : SpriteEffects.FlipVertically;
            float life = Projectile.localAI[0] / Math.Max(1f, Projectile.ai[1]);
            float lerp = Utils.Remap(life, 0f, 0.6f, 0f, 1f) * Utils.Remap(life, 0.6f, 1f, 1f, 0f);
            float light = Lighting.GetColor(Projectile.Center.ToTileCoordinates()).ToVector3().Length() / (float)Math.Sqrt(3.0);
            light = Utils.Remap(light, 0.2f, 1f, 0f, 1f);

            Color faint = Color.White * lerp * 0.5f;
            faint.A = (byte)(faint.A * (1f - light));
            faint = faint * light * 0.5f;

            float dir = Projectile.ai[0];
            Main.EntitySpriteDraw(texture, position, source, backDark * light * lerp, Projectile.rotation + dir * MathHelper.PiOver4 * -1f * (1f - life), origin, scale, effects, 0f);
            Main.EntitySpriteDraw(texture, position, source, faint * 0.15f, Projectile.rotation + dir * 0.01f, origin, scale, effects, 0f);
            Main.EntitySpriteDraw(texture, position, source, middleMedium * light * lerp * 0.3f, Projectile.rotation, origin, scale, effects, 0f);
            Main.EntitySpriteDraw(texture, position, source, frontLight * light * lerp * 0.5f, Projectile.rotation, origin, scale * 0.975f, effects, 0f);
            Rectangle edge = texture.Frame(1, 4, 0, 3);
            Main.EntitySpriteDraw(texture, position, edge, Color.White * 0.6f * lerp, Projectile.rotation + dir * 0.01f, origin, scale, effects, 0f);
            Main.EntitySpriteDraw(texture, position, edge, Color.White * 0.5f * lerp, Projectile.rotation + dir * -0.05f, origin, scale * 0.8f, effects, 0f);
            Main.EntitySpriteDraw(texture, position, edge, Color.White * 0.4f * lerp, Projectile.rotation + dir * -0.1f, origin, scale * 0.6f, effects, 0f);

            // Sparkles round the edge, and a large one at the front.
            for (float i = 0f; i < 8f; i += 1f)
            {
                float edgeRotation = Projectile.rotation + dir * i * (MathHelper.Pi * -2f) * 0.025f + Utils.Remap(life, 0f, 1f, 0f, MathHelper.PiOver4) * dir;
                Vector2 at = position + edgeRotation.ToRotationVector2() * (texture.Width * 0.5f - 6f) * scale;
                Sparkle(Projectile.Opacity, at, new Color(255, 255, 255, 0) * lerp * (i / 9f), middleMedium, life, edgeRotation,
                    new Vector2(0f, Utils.Remap(life, 0f, 1f, 3f, 0f)) * scale, Vector2.One * scale);
            }
            Vector2 front = position + (Projectile.rotation + Utils.Remap(life, 0f, 1f, 0f, MathHelper.PiOver4) * dir).ToRotationVector2() * (texture.Width * 0.5f - 4f) * scale;
            Sparkle(Projectile.Opacity, front, new Color(255, 255, 255, 0) * lerp * 0.5f, middleMedium, life, 0f,
                new Vector2(2f, Utils.Remap(life, 0f, 1f, 4f, 1f)) * scale, Vector2.One * scale);
            return false;
        }

        // Main.DrawPrettyStarSparkle (private in vanilla), as copied in ExampleMod.
        static void Sparkle(float opacity, Vector2 drawPos, Color drawColor, Color shineColor, float flareCounter, float rotation, Vector2 scale, Vector2 fatness)
        {
            Texture2D tex = TextureAssets.Extra[ExtrasID.SharpTears].Value;
            Color big = shineColor * opacity * 0.5f;
            big.A = 0;
            Vector2 origin = tex.Size() / 2f;
            Color small = drawColor * 0.5f;
            float fade = Utils.GetLerpValue(0f, 0.5f, flareCounter, clamped: true) * Utils.GetLerpValue(1f, 0.5f, flareCounter, clamped: true);
            Vector2 sideways = new Vector2(fatness.X * 0.5f, scale.X) * fade;
            Vector2 upright = new Vector2(fatness.Y * 0.5f, scale.Y) * fade;
            big *= fade;
            small *= fade;
            Main.EntitySpriteDraw(tex, drawPos, null, big, MathHelper.PiOver2 + rotation, origin, sideways, SpriteEffects.None);
            Main.EntitySpriteDraw(tex, drawPos, null, big, rotation, origin, upright, SpriteEffects.None);
            Main.EntitySpriteDraw(tex, drawPos, null, small, MathHelper.PiOver2 + rotation, origin, sideways * 0.6f, SpriteEffects.None);
            Main.EntitySpriteDraw(tex, drawPos, null, small, rotation, origin, upright * 0.6f, SpriteEffects.None);
        }
    }
}
