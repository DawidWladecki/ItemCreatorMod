using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace ItemCreatorMod
{
    /// <summary>Loads and caches the sprites projectiles use (a custom PNG, or a vanilla projectile's sprite).</summary>
    public static class ProjectileSprites
    {
        class Entry
        {
            public Texture2D Tex;
            public uint CheckedAt;
        }

        static readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>();

        /// <summary>The custom PNG at a path, or null. Always called from drawing code, so it runs on the main thread.</summary>
        public static Texture2D GetCustom(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || Main.dedServ)
                return null;

            if (cache.TryGetValue(path, out Entry entry))
            {
                // A failed load is only retried every few seconds, not every frame.
                if (entry.Tex != null || Main.GameUpdateCount - entry.CheckedAt < 300)
                    return entry.Tex;
            }
            else
            {
                entry = new Entry();
                cache[path] = entry;
            }

            entry.CheckedAt = Main.GameUpdateCount;
            entry.Tex = null;
            try
            {
                if (File.Exists(path))
                {
                    using (var fs = File.OpenRead(path))
                        entry.Tex = Texture2D.FromStream(Main.graphics.GraphicsDevice, fs);
                }
            }
            catch (Exception e)
            {
                ItemCreatorMod.Instance?.Logger.Error("Could not load projectile sprite " + path + ": " + e.Message);
            }
            return entry.Tex;
        }

        /// <summary>
        /// Extra scale for a custom PNG so its longest side is at most def.CustomSpriteMax pixels (1 for vanilla sprites
        /// and for PNGs already small enough). Multiply by Size to get the drawing scale.
        /// </summary>
        public static float FitScale(ProjectileDef def, Texture2D tex, Rectangle frame, string customPath)
        {
            if (def == null || tex == null || string.IsNullOrWhiteSpace(customPath) || tex != GetCustom(customPath))
                return 1f;
            float longest = Math.Max(1, Math.Max(frame.Width, frame.Height));
            float max = Math.Clamp(def.CustomSpriteMax, 8, 512);
            return longest > max ? max / longest : 1f;
        }

        /// <summary>Size x the custom-PNG fit: the scale a projectile's own sprite is drawn at.</summary>
        public static float DrawScale(ProjectileDef def, Texture2D tex, Rectangle frame) =>
            Math.Clamp(def.Size, 0.25f, 4f) * FitScale(def, tex, frame, def.CustomSpritePath);

        /// <summary>The texture and source frame to draw for a projectile definition.</summary>
        public static Texture2D Resolve(ProjectileDef def, out Rectangle frame)
        {
            Texture2D custom = GetCustom(def.CustomSpritePath);
            if (custom != null)
            {
                frame = custom.Bounds;
                return custom;
            }

            int id = Math.Clamp(def.SpriteId, 1, ProjectileID.Count - 1);
            Main.instance.LoadProjectile(id);
            Texture2D tex = TextureAssets.Projectile[id].Value;
            int frames = Math.Max(1, Main.projFrames[id]);
            frame = new Rectangle(0, 0, tex.Width, tex.Height / frames);
            return tex;
        }

        public static void Clear()
        {
            List<Texture2D> textures = cache.Values.Select(e => e.Tex).Where(t => t != null).ToList();
            cache.Clear();
            Main.QueueMainThreadAction(() =>
            {
                foreach (Texture2D t in textures)
                    t.Dispose();
            });
        }
    }

    /// <summary>Vanilla swords the Zenith-style swarm picks from.</summary>
    public static class SwarmSwords
    {
        static readonly string[] Names =
        {
            "CopperShortsword", "CopperBroadsword", "IronBroadsword", "SilverBroadsword", "GoldBroadsword",
            "Katana", "Cutlass", "LightsBane", "BloodButcherer", "Muramasa", "BladeofGrass", "FieryGreatsword",
            "NightsEdge", "Excalibur", "TrueExcalibur", "TrueNightsEdge", "TerraBlade", "Starfury", "IceBlade",
            "Frostbrand", "Seedler", "Meowmere", "StarWrath", "InfluxWaver", "Arkhalis", "BreakerBlade",
        };

        static int[] ids;

        public static int Count => Ids().Length;

        static int[] Ids()
        {
            if (ids != null) return ids;
            var list = new List<int>();
            foreach (string n in Names)
                if (ItemID.Search.TryGetId(n, out int id) && !list.Contains(id))
                    list.Add(id);
            if (list.Count == 0)
                list.Add(ItemID.IronBroadsword);
            return ids = list.ToArray();
        }

        public static int Pick(int index) => Ids()[Math.Abs(index) % Ids().Length];

        /// <summary>The default mix, as editable blades (used by "Add default mix" in the sword editor).</summary>
        public static List<SwarmBlade> DefaultBlades()
        {
            var list = new List<SwarmBlade>();
            foreach (int id in Ids())
                list.Add(new SwarmBlade { ItemId = id, Label = Terraria.Lang.GetItemNameValue(id) });
            return list;
        }

        /// <summary>
        /// The texture for a swarm blade: its custom PNG if that loads, otherwise its vanilla item.
        /// key identifies the picture (for the colour cache). Returns null if there's nothing to draw.
        /// </summary>
        public static Texture2D BladeTexture(SwarmBlade blade, out Rectangle frame, out string key)
        {
            frame = Rectangle.Empty;
            key = "";
            if (blade == null || Main.dedServ)
                return null;

            Texture2D custom = ProjectileSprites.GetCustom(blade.CustomSpritePath);
            if (custom != null)
            {
                frame = custom.Bounds;
                key = "png:" + blade.CustomSpritePath;
                return custom;
            }

            int id = Math.Clamp(blade.ItemId, 1, ItemID.Count - 1);
            return ItemTexture(id, out frame, out key);
        }

        public static Texture2D ItemTexture(int id, out Rectangle frame, out string key)
        {
            Main.instance.LoadItem(id);
            Texture2D tex = TextureAssets.Item[id].Value;
            frame = Main.itemAnimations[id] != null ? Main.itemAnimations[id].GetFrame(tex) : tex.Bounds;
            key = "item:" + id;
            return tex;
        }

        static readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();

        /// <summary>The sprite's main colour: the average of its most vivid pixels, brightened. Worked out once per sprite.</summary>
        public static Color ColorOf(string id, Texture2D tex)
        {
            if (colors.TryGetValue(id, out Color known))
                return known;

            Color result = new Color(170, 220, 255);
            try
            {
                var px = new Color[tex.Width * tex.Height];
                tex.GetData(px);
                float r = 0, g = 0, b = 0, weight = 0;
                foreach (Color c in px)
                {
                    if (c.A < 200) continue;
                    int max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B));
                    float w = (max - min) / 255f * (max / 255f);   // favour colourful, bright pixels over grey steel
                    w *= w;
                    r += c.R * w; g += c.G * w; b += c.B * w; weight += w;
                }
                if (weight > 0.01f)
                {
                    var avg = new Vector3(r, g, b) / weight / 255f;
                    float top = Math.Max(avg.X, Math.Max(avg.Y, avg.Z));
                    if (top > 0.01f) avg /= top;                    // full brightness, same hue
                    result = new Color(avg);
                }
            }
            catch
            {
                // Texture not readable: keep the default.
            }
            colors[id] = result;
            return result;
        }
    }

    /// <summary>
    /// The one projectile type every created sword fires. Which item it belongs to is stored in ai[0] (the item's slot),
    /// and everything else (sprite, speed, bouncing, homing...) is read from that item's definition.
    /// </summary>
    public class CustomProjectile : ModProjectile
    {
        // Placeholder only: PreDraw draws the real sprite.
        public override string Texture => "Terraria/Images/Projectile_1";

        int Slot => (int)Projectile.ai[0];

        ProjectileDef Def
        {
            get
            {
                int slot = Slot;
                if (slot < 0 || slot >= ItemStore.MaxSlots)
                    return null;
                return ItemStore.Slots[slot]?.Projectile;
            }
        }

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.aiStyle = -1;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 90;
            Projectile.tileCollide = true;
            Projectile.ignoreWater = true;
        }

        public override void OnSpawn(IEntitySource source)
        {
            ProjectileDef d = Def;
            if (d == null)
            {
                Projectile.Kill();
                return;
            }

            Projectile.timeLeft = Math.Clamp(d.Lifetime, 5, 1200);
            Projectile.penetrate = d.Hits <= 0 ? -1 : Math.Clamp(d.Hits, 1, 100);
            Projectile.tileCollide = !d.PassWalls;

            // A projectile that can hit several enemies needs a short per-enemy cooldown, or it hits one every frame.
            if (Projectile.penetrate != 1)
            {
                Projectile.usesLocalNPCImmunity = true;
                Projectile.localNPCHitCooldown = 10;
            }

            if (d.Swarm)
            {
                InitSwarm(d);
                return;
            }

            if (d.Returns)
                Projectile.timeLeft = Math.Clamp(d.Lifetime, 5, 1200) * 3 + 120;   // it dies when it gets back

            if (d.Slash)
            {
                int box = (int)Math.Clamp(SlashRadius(d) * 1.1f, 16f, 200f);
                Projectile.Resize(box, box);
                return;
            }

            // The hitbox follows the sprite's size.
            if (!Main.dedServ)
            {
                Texture2D tex = ProjectileSprites.Resolve(d, out Rectangle frame);
                if (tex != null)
                {
                    int side = (int)Math.Clamp(Math.Min(frame.Width, frame.Height) * ProjectileSprites.DrawScale(d, tex, frame), 8f, 64f);
                    Projectile.Resize(side, side);
                }
            }
        }

        public override void AI()
        {
            ProjectileDef d = Def;
            if (d == null)
            {
                Projectile.Kill();
                return;
            }

            if (d.Swarm && SwarmAI(d))
                return;

            ProjectileLook look = d.Look ?? new ProjectileLook();
            if (Projectile.localAI[0] == 0f)
                LaunchEffects(d, look);
            Projectile.localAI[0]++;   // frames alive (normal shots only; the swarm keeps its own count)

            if (d.Returns && BoomerangAI(d))
            {
                // Coming home: steering is handled.
            }
            else
            {
                if (d.Homing)
                    HomeIn(Math.Max(1f, d.Speed));

                if (d.Gravity > 0f)
                    Projectile.velocity.Y = Math.Min(Projectile.velocity.Y + d.Gravity, 16f);
            }

            Trail();

            if (d.Slash)
                Projectile.rotation = Projectile.velocity.ToRotation();
            else if (d.Spin)
                Projectile.rotation += 0.35f * (Projectile.velocity.X >= 0f ? 1f : -1f);
            else if (Projectile.velocity != Vector2.Zero)
                Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.ToRadians(d.SpriteAngle);

            RecordTrail();
        }

        static float SlashRadius(ProjectileDef d) => 64f * Math.Clamp(d.Size, 0.25f, 4f);

        void Trail() => Trail(Projectile.velocity);

        void Trail(Vector2 motion)
        {
            VfxDef vfx = VfxHelper.Get(Slot);
            if (vfx == null) return;

            VfxHelper.Spray(vfx, new Rectangle((int)Projectile.position.X, (int)Projectile.position.Y, Projectile.width, Projectile.height),
                vfx.TrailDensity, -motion);
            VfxHelper.Light(vfx, Projectile.Center);
        }

        // ---------- Zenith-style swarm ----------
        //
        // Like the real Zenith, every sword flies one loop: out from the player, through the point that was aimed at,
        // and back again, following the player as they move. The loop is an ellipse whose long axis runs from the
        // player to the target. Synced data:
        //   velocity = target offset from the player (set when fired; the projectile doesn't move by it)
        //   ai[1]    = how wide the loop is, as a fraction of its length; the sign picks which side it curls round
        //   ai[2]    = random sword sprite + 1000 x the frames to wait before launching (so a volley streams out)

        const int TrailLength = 14;          // swarm swords
        const int TrailCapacity = 32;        // normal shots: up to ProjectileLook.TrailLength
        readonly Vector2[] trailPos = new Vector2[TrailCapacity];
        readonly float[] trailRot = new float[TrailCapacity];
        int trailCount;

        /// <summary>Remember where the shot is now, for the afterimage trail. Runs every frame on every client.</summary>
        void RecordTrail()
        {
            if (Main.dedServ) return;
            for (int i = TrailCapacity - 1; i > 0; i--)
            {
                trailPos[i] = trailPos[i - 1];
                trailRot[i] = trailRot[i - 1];
            }
            trailPos[0] = Projectile.Center;
            trailRot[0] = Projectile.rotation;
            trailCount = Math.Min(TrailCapacity, trailCount + 1);
        }

        // ---------- boomerang ----------

        bool Returning => Projectile.localAI[1] >= 1f;
        bool Caught => Projectile.localAI[1] >= 2f;

        void StartReturn()
        {
            Projectile.localAI[1] = 1f;
            Projectile.tileCollide = false;
            Projectile.netUpdate = true;
        }

        /// <summary>Flies out for half its lifetime (or until it hits a wall), then curves back and is caught. True while returning.</summary>
        bool BoomerangAI(ProjectileDef d)
        {
            if (!Returning && Projectile.localAI[0] >= Math.Max(8, Math.Clamp(d.Lifetime, 5, 1200) / 2))
                StartReturn();
            if (!Returning)
                return false;

            Player owner = Main.player[Projectile.owner];
            if (!owner.active || owner.dead)
            {
                Projectile.Kill();
                return true;
            }

            Vector2 toOwner = owner.Center - Projectile.Center;
            float distance = toOwner.Length();
            float speed = Math.Max(6f, d.Speed) * 1.35f;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, toOwner.SafeNormalize(Vector2.Zero) * speed, 0.14f);
            if (Projectile.velocity.LengthSquared() > speed * speed)
                Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.Zero) * speed;

            Projectile.timeLeft = Math.Max(Projectile.timeLeft, 30);
            if (distance < 28f)
            {
                Projectile.localAI[1] = 2f;   // caught: no end flash or explosion
                Projectile.Kill();
            }
            return true;
        }

        // ---------- effects ----------

        Color ShotColor(ProjectileDef d, ProjectileLook look)
        {
            if (Main.dedServ) return Color.White;
            if (d.Slash && look.ColorMode == 0)
                return d.SlashRainbow
                    ? Main.hslToRgb((Main.GlobalTimeWrappedHourly * 0.5f + Projectile.whoAmI * 0.13f) % 1f, 1f, 0.6f)
                    : new Color(Math.Clamp(d.SlashR2, 0, 255), Math.Clamp(d.SlashG2, 0, 255), Math.Clamp(d.SlashB2, 0, 255));
            Texture2D tex = d.Slash ? null : ProjectileSprites.Resolve(d, out _);
            return ProjectileFx.LookColor(look, tex, SpriteKey(d), Projectile.whoAmI * 0.13f);
        }

        public static string SpriteKey(ProjectileDef d) =>
            !string.IsNullOrWhiteSpace(d.CustomSpritePath) ? "png:" + d.CustomSpritePath : "proj:" + d.SpriteId;

        void LaunchEffects(ProjectileDef d, ProjectileLook look)
        {
            if (Main.dedServ || look.LaunchFlash <= 0) return;
            Player owner = Main.player[Projectile.owner];
            owner.GetModPlayer<VfxPlayer>().AddFlash(Projectile.Center, look.LaunchFlash, 0.6f * Math.Clamp(d.Size, 0.5f, 2f),
                ShotColor(d, look), look.ColorMode == 2);
        }

        void EndEffects(ProjectileDef d, ProjectileLook look)
        {
            Color c = ShotColor(d, look);
            Player owner = Main.player[Projectile.owner];
            VfxPlayer fx = owner.GetModPlayer<VfxPlayer>();

            if (look.EndFlash > 0)
                fx.AddFlash(Projectile.Center, look.EndFlash, Math.Clamp(d.Size, 0.5f, 2f), c, look.ColorMode == 2);

            for (int i = 0; i < 10; i++)
            {
                int dust = Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.LastPrism,
                    0f, 0f, 0, c, Main.rand.NextFloat(0.8f, 1.3f));
                Main.dust[dust].velocity = Main.rand.NextVector2Circular(3f, 3f) + Projectile.velocity * 0.1f;
                Main.dust[dust].noGravity = true;
            }

            if (look.ExplodeRadius > 0)
            {
                float r = Math.Clamp(look.ExplodeRadius, 8, 400);
                // A bright burst and an expanding ring sized to the blast, plus a ring of sparks.
                fx.AddFlash(Projectile.Center, 2, r * 1.6f / VfxFlashLayer.BasePxOf(2), c, look.ColorMode == 2);
                fx.AddFlash(Projectile.Center, 3, r * 2f / (VfxFlashLayer.BasePxOf(3) * 1.3f), c, look.ColorMode == 2);
                for (int i = 0; i < 24; i++)
                {
                    Vector2 dir = (MathHelper.TwoPi * i / 24f).ToRotationVector2();
                    int dust = Dust.NewDust(Projectile.Center - new Vector2(4), 8, 8, DustID.LastPrism, 0f, 0f, 0, c, 1.4f);
                    Main.dust[dust].velocity = dir * r / 10f;
                    Main.dust[dust].noGravity = true;
                }
                Terraria.Audio.SoundEngine.PlaySound(SoundID.Item14, Projectile.Center);
            }
        }

        int SwarmDelay => (int)(Math.Abs(Projectile.ai[2]) / 1000f);
        int BladePick => (int)(Math.Abs(Projectile.ai[2]) % 1000f);

        /// <summary>This sword's entry in the item's chosen list, or null when the item uses the default mix.</summary>
        SwarmBlade BladeFor(ProjectileDef d)
        {
            List<SwarmBlade> list = d.SwarmBlades;
            return list == null || list.Count == 0 ? null : list[BladePick % list.Count];
        }

        float SwarmTurn(ProjectileDef d)
        {
            SwarmBlade blade = BladeFor(d);
            return blade != null ? MathHelper.ToRadians(blade.Angle) : SpriteTurn(d);
        }
        static int SwarmLap(ProjectileDef d) => Math.Clamp(d.Lifetime, 15, 180);

        public override bool ShouldUpdatePosition() => Def == null || !Def.Swarm;

        /// <summary>
        /// Blocks are checked with a small box (at most 16 px, about one tile) around the shot's centre, while enemies
        /// are still hit by the full size. Without this a big slash wave fired on the ground touches the floor the
        /// moment it appears and breaks at the player's feet. Shots also drop through platforms.
        /// </summary>
        public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 hitboxCenterFrac)
        {
            width = Math.Min(width, 16);
            height = Math.Min(height, 16);
            fallThrough = true;
            return true;
        }

        void InitSwarm(ProjectileDef d)
        {
            if (Projectile.localAI[1] > 0f)
                return;

            Projectile.localAI[1] = 1f;
            Projectile.timeLeft = SwarmDelay + SwarmLap(d) + 1;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.Opacity = 0f;
            // Each sword hits each enemy once per throw: its blade, or its sweep across the inside of its loop.
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
            int box = (int)Math.Clamp(36f * d.Size, 12f, 80f);
            Projectile.Resize(box, box);
        }

        /// <summary>Angle between how a sprite is drawn and the way it should point.</summary>
        float SpriteTurn(ProjectileDef d) =>
            string.IsNullOrWhiteSpace(d.CustomSpritePath) ? MathHelper.PiOver4 : MathHelper.ToRadians(d.SpriteAngle);

        /// <summary>Where on its loop the sword is (0-1), or -1 while still waiting to launch.</summary>
        float SwarmProgress(ProjectileDef d)
        {
            float t = Projectile.localAI[0] - SwarmDelay;
            return t < 0f ? -1f : Math.Clamp(t / SwarmLap(d), 0f, 1f);
        }

        /// <summary>The loop's direction (toward the target), its sideways axis, its length and its signed width.</summary>
        void LoopShape(Player owner, out Vector2 along, out Vector2 side, out float length, out float width)
        {
            Vector2 target = Projectile.velocity;
            if (target.LengthSquared() < 1f)
                target = Vector2.UnitX * owner.direction * 300f;
            along = target.SafeNormalize(Vector2.UnitX);
            side = along.RotatedBy(MathHelper.PiOver2);
            length = target.Length();
            width = length * Projectile.ai[1];
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            ProjectileDef d = Def;
            if (d == null || !d.Swarm)
                return null;   // normal hitbox collision
            if (projHitbox.Intersects(targetHitbox))
                return true;
            return SweepsOver(d, targetHitbox);
        }

        /// <summary>
        /// Swarm area damage: anything inside a sword's loop is hit as the sword sweeps past it, like a hand of a clock
        /// turning around the loop's middle. Each sword still hits each enemy only once per throw.
        /// </summary>
        bool SweepsOver(ProjectileDef d, Rectangle targetHitbox)
        {
            float t = SwarmProgress(d);
            if (t <= 0f)
                return false;

            Player owner = Main.player[Projectile.owner];
            LoopShape(owner, out Vector2 along, out Vector2 side, out float length, out float width);
            float halfL = length * 0.5f, halfW = Math.Abs(width) * 0.5f;
            if (halfL < 8f || halfW < 4f)
                return false;

            // The target's position in loop coordinates, where the loop is the unit circle and the sword sits at
            // (-cos theta, sin theta). The middle of the loop is halfway from the player to the target point.
            Vector2 middle = owner.MountedCenter + along * halfL;
            Vector2 rel = targetHitbox.Center.ToVector2() - middle;
            float u = Vector2.Dot(rel, along) / halfL;
            float v = Vector2.Dot(rel, side) / (width * 0.5f);   // signed, so loops curling either way line up

            // Inside the loop, with a margin for the enemy's size and the sword's own reach.
            float margin = (Math.Max(targetHitbox.Width, targetHitbox.Height) * 0.5f + Projectile.width * 0.5f) / Math.Min(halfL, halfW);
            if (u * u + v * v > (1f + margin) * (1f + margin))
                return false;

            // Has the sword's sweep passed the target's angle during this frame?
            float phi = (float)Math.Atan2(v, -u);
            if (phi < 0f) phi += MathHelper.TwoPi;
            float theta = t * MathHelper.TwoPi;
            float step = MathHelper.TwoPi / SwarmLap(d);
            float from = theta - step - 0.12f, to = theta + 0.06f;   // a little slack so fast enemies aren't skipped
            return (phi >= from && phi <= to) || (phi + MathHelper.TwoPi >= from && phi + MathHelper.TwoPi <= to);
        }

        /// <summary>Zenith-style behaviour. Returns true while it has handled this frame completely.</summary>
        bool SwarmAI(ProjectileDef d)
        {
            InitSwarm(d);
            Player owner = Main.player[Projectile.owner];
            if (!owner.active || owner.dead)
            {
                Projectile.Kill();
                return true;
            }

            Projectile.localAI[0]++;
            float t = SwarmProgress(d);
            Vector2 home = owner.MountedCenter;

            if (t < 0f)
            {
                // Waiting for its turn: hidden at the player's side.
                Projectile.Center = home;
                Projectile.friendly = false;
                Projectile.Opacity = 0f;
                return true;
            }

            LoopShape(owner, out Vector2 along, out Vector2 side, out float length, out float width);

            // theta 0 -> 2 pi: out along one side, through the target at pi, back along the other side.
            Vector2 previous = Projectile.Center;
            float theta = t * MathHelper.TwoPi;
            float outward = (1f - (float)Math.Cos(theta)) * 0.5f * length;
            float sideways = (float)Math.Sin(theta) * width * 0.5f;
            Projectile.Center = home + along * outward + side * sideways;

            // Point along the direction of travel.
            Vector2 heading = along * ((float)Math.Sin(theta) * 0.5f * length) + side * ((float)Math.Cos(theta) * width * 0.5f);
            if (heading.LengthSquared() > 0.01f)
                Projectile.rotation = heading.ToRotation() + SwarmTurn(d);

            // Pop in quickly, fade out on the way home.
            Projectile.Opacity = Math.Min(1f, t / 0.08f) * Math.Min(1f, (1f - t) / 0.15f);
            Projectile.friendly = t > 0.04f && t < 0.96f;

            // Remember recent positions for the afterimage smear.
            if (!Main.dedServ)
            {
                for (int i = TrailLength - 1; i > 0; i--)
                {
                    trailPos[i] = trailPos[i - 1];
                    trailRot[i] = trailRot[i - 1];
                }
                trailPos[0] = Projectile.Center;
                trailRot[0] = Projectile.rotation;
                trailCount = Math.Min(TrailLength, trailCount + 1);
            }

            // Dust follows the sword's real movement (velocity holds the aim point, not a speed).
            Trail(Projectile.Center - previous);
            return true;
        }

        void HomeIn(float speed, float turn = 0.08f, float range = 480f)
        {
            NPC best = null;
            float bestDistance = range;
            foreach (NPC npc in Main.npc)
            {
                if (!npc.active || !npc.CanBeChasedBy(Projectile))
                    continue;

                float distance = Vector2.Distance(Projectile.Center, npc.Center);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = npc;
                }
            }

            if (best == null)
                return;

            Vector2 want = (best.Center - Projectile.Center).SafeNormalize(Vector2.Zero) * speed;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, turn);
            Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.Zero) * speed;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            VfxDef vfx = VfxHelper.Get(Slot);
            if (vfx != null)
            {
                VfxHelper.Burst(vfx, target.Center, vfx.HitBurst);
                VanillaFx.SpawnSparkle(vfx, target.Hitbox, Projectile.owner);
                if (Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers && Main.player[Projectile.owner].active)
                    Main.player[Projectile.owner].GetModPlayer<VfxPlayer>().AddFlash(target.Center, vfx);
            }
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            ProjectileDef d = Def;
            bool canBounce = d != null && d.Bounces > 0 && Projectile.ai[1] < d.Bounces;
            if (d != null && d.Returns && !canBounce)
            {
                if (!Returning)
                    StartReturn();
                Projectile.velocity = -oldVelocity * 0.5f;
                return false;
            }
            if (!canBounce)
                return true;

            Projectile.ai[1]++;
            if (Projectile.velocity.X != oldVelocity.X)
                Projectile.velocity.X = -oldVelocity.X * 0.9f;
            if (Projectile.velocity.Y != oldVelocity.Y)
                Projectile.velocity.Y = -oldVelocity.Y * 0.9f;
            return false;
        }

        public override void OnKill(int timeLeft)
        {
            ProjectileDef d = Def;
            if (d == null || d.Swarm || Caught)
                return;   // swarm swords fade away; a caught boomerang just disappears

            ProjectileLook look = d.Look ?? new ProjectileLook();
            if (!Main.dedServ)
                EndEffects(d, look);

            // Explosion: hurt everything within the radius (the owner's client decides hits, as with vanilla rockets).
            if (look.ExplodeRadius > 0 && Projectile.owner == Main.myPlayer)
            {
                int size = (int)Math.Clamp(look.ExplodeRadius, 8, 400) * 2;
                Projectile.Resize(size, size);
                Projectile.penetrate = -1;
                Projectile.maxPenetrate = -1;
                Projectile.friendly = true;
                Projectile.usesLocalNPCImmunity = true;
                Projectile.localNPCHitCooldown = -1;
                Projectile.Damage();
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            ProjectileDef d = Def;
            if (d == null)
                return false;

            if (d.Swarm)
            {
                DrawSwarm(d);
                return false;
            }

            if (d.Slash)
            {
                // A glowing crescent wave, convex side leading, drawn as light.
                Texture2D body = VfxArcLayer.WaveTexture(false, d.SlashStyle);
                Texture2D core = VfxArcLayer.WaveTexture(true, d.SlashStyle);
                float fade = Math.Clamp(Projectile.timeLeft / 12f, 0f, 1f);

                Color outer = new Color(Math.Clamp(d.SlashR2, 0, 255), Math.Clamp(d.SlashG2, 0, 255), Math.Clamp(d.SlashB2, 0, 255));
                Color inner = new Color(Math.Clamp(d.SlashR1, 0, 255), Math.Clamp(d.SlashG1, 0, 255), Math.Clamp(d.SlashB1, 0, 255));
                if (d.SlashRainbow)
                {
                    float hue = (Main.GameUpdateCount * 0.02f) % 1f;
                    outer = Main.hslToRgb(hue, 1f, 0.55f);
                    inner = Main.hslToRgb((hue + 0.08f) % 1f, 0.7f, 0.85f);
                }

                Vector2 pos = Projectile.Center - Main.screenPosition;
                Vector2 origin = new Vector2(VfxArcLayer.TexSize / 2f + VfxArcLayer.TexRadius * 0.97f, VfxArcLayer.TexSize / 2f);

                // Grows in over the first few frames instead of popping into existence.
                float grow = MathHelper.SmoothStep(0.55f, 1f, Math.Min(1f, Projectile.localAI[0] / 8f));
                float scale = SlashRadius(d) / VfxArcLayer.TexRadius * grow;

                // Echoes: fading copies of the wave along the way it came.
                ProjectileLook slashLook = d.Look ?? new ProjectileLook();
                if (slashLook.Trail)
                {
                    int echoes = Math.Min(trailCount, Math.Clamp(slashLook.TrailLength, 2, TrailCapacity));
                    for (int i = echoes - 1; i >= 1; i -= 2)
                    {
                        float age = i / (float)echoes;
                        float a = (1f - age) * (1f - age) * fade * 0.4f;
                        Main.EntitySpriteDraw(body, trailPos[i] - Main.screenPosition, null, VfxArcLayer.Tinted(outer, a), trailRot[i],
                            origin, scale * (1f - age * 0.15f), SpriteEffects.None, 0);
                    }
                }

                Main.EntitySpriteDraw(body, pos, null, VfxArcLayer.Tinted(outer, fade), Projectile.rotation, origin, scale, SpriteEffects.None, 0);
                Main.EntitySpriteDraw(core, pos, null, VfxArcLayer.Tinted(inner, fade), Projectile.rotation, origin, scale, SpriteEffects.None, 0);
                return false;
            }

            Texture2D tex = ProjectileSprites.Resolve(d, out Rectangle frame);
            if (tex == null)
                return false;

            ProjectileLook look = d.Look ?? new ProjectileLook();
            Color glow = ProjectileFx.LookColor(look, tex, SpriteKey(d), Projectile.whoAmI * 0.13f);
            float size = ProjectileSprites.DrawScale(d, tex, frame);
            Vector2 here = Projectile.Center - Main.screenPosition;

            if (look.Trail)
                ProjectileFx.Trail(Main.spriteBatch, tex, frame, trailPos, trailRot,
                    Math.Min(trailCount, Math.Clamp(look.TrailLength, 2, TrailCapacity)), -Main.screenPosition, glow, size, Projectile.Opacity);
            if (look.Glow)
                ProjectileFx.Halo(Main.spriteBatch, here, glow, Math.Max(frame.Width, frame.Height) * size * 2.2f, 0.45f * Projectile.Opacity);

            Main.EntitySpriteDraw(tex, here, frame, Color.White * Projectile.Opacity, Projectile.rotation,
                frame.Size() / 2f, size, SpriteEffects.None, 0);
            return false;
        }

        void DrawSwarm(ProjectileDef d)
        {
            if (Projectile.Opacity <= 0f || SwarmProgress(d) < 0f)
                return;

            // Which sprite: one from the item's own sword list, else the projectile's custom PNG, else a random
            // vanilla sword. Each trails its own colour, like the real Zenith.
            Texture2D tex;
            Rectangle frame;
            string key;
            SwarmBlade blade = BladeFor(d);
            if (blade != null)
                tex = SwarmSwords.BladeTexture(blade, out frame, out key);
            else if (!string.IsNullOrWhiteSpace(d.CustomSpritePath))
            {
                tex = ProjectileSprites.Resolve(d, out frame);
                key = "png:" + d.CustomSpritePath;
            }
            else
                tex = SwarmSwords.ItemTexture(SwarmSwords.Pick(BladePick), out frame, out key);

            if (tex == null) return;
            Color glow = SwarmSwords.ColorOf(key, tex);

            // The item's slash arc colours win over the sword's own colour (unless the arc is set to rainbow).
            VfxDef vfx = VfxHelper.Get(Slot);
            if (vfx != null && vfx.Arc && !vfx.ArcRainbow)
                glow = new Color(Math.Clamp(vfx.ArcR2, 0, 255), Math.Clamp(vfx.ArcG2, 0, 255), Math.Clamp(vfx.ArcB2, 0, 255));

            Vector2 origin = frame.Size() / 2f;
            string customPath = blade != null ? blade.CustomSpritePath : d.CustomSpritePath;
            float scale = Math.Clamp(d.Size, 0.25f, 4f) * ProjectileSprites.FitScale(d, tex, frame, customPath);
            float opacity = Projectile.Opacity;

            // Afterimage smear: in-between copies so fast swords leave a smooth streak instead of separate ghosts.
            float spriteLen = Math.Max(4f, Math.Max(frame.Width, frame.Height) * scale);
            for (int i = trailCount - 1; i >= 1; i--)
            {
                // Enough in-between copies that small or fast sprites leave a smooth streak, not a row of beads.
                float gap = Vector2.Distance(trailPos[i - 1], trailPos[i]);
                int steps = Math.Clamp((int)Math.Ceiling(gap / (spriteLen * 0.25f)), 1, 10);
                for (int k = steps - 1; k >= 0; k--)
                {
                    float f = k / (float)steps;
                    Vector2 pos = Vector2.Lerp(trailPos[i - 1], trailPos[i], f);
                    float rot = trailRot[i - 1] + MathHelper.WrapAngle(trailRot[i] - trailRot[i - 1]) * f;
                    float age = (i - 1 + f) / TrailLength;           // 0 newest -> 1 oldest
                    float fade = (1f - age) * (1f - age) * opacity * Math.Min(1f, 3f / steps);   // more copies, each fainter
                    Main.EntitySpriteDraw(tex, pos - Main.screenPosition, frame, VfxArcLayer.Tinted(glow, fade * 0.45f), rot,
                        origin, scale * (1f - age * 0.25f), SpriteEffects.None, 0);
                }
            }

            Vector2 here = Projectile.Center - Main.screenPosition;

            // A soft halo behind the sword, and a brief star flare as it launches.
            Texture2D halo = VfxArcLayer.BundledTexture("Flash/Glow");
            if (halo != null)
                Main.EntitySpriteDraw(halo, here, null, VfxArcLayer.Tinted(glow, 0.35f * opacity), 0f, halo.Size() / 2f,
                    Math.Max(frame.Width, frame.Height) * scale * 1.6f / halo.Width, SpriteEffects.None, 0);

            float launch = 1f - SwarmProgress(d) / 0.12f;
            Texture2D star = launch > 0f ? VfxArcLayer.BundledTexture("Flash/Star") : null;
            if (star != null)
                Main.EntitySpriteDraw(star, here, null, VfxArcLayer.Tinted(Color.Lerp(glow, Color.White, 0.5f), launch), 0f,
                    star.Size() / 2f, 90f * scale * (0.5f + launch * 0.5f) / star.Width, SpriteEffects.None, 0);

            // The sword itself, full bright like the vanilla Zenith swords.
            Main.EntitySpriteDraw(tex, here, frame, Color.White * opacity, Projectile.rotation, origin, scale, SpriteEffects.None, 0);
        }

        public override void Unload()
        {
            ProjectileSprites.Clear();
            VfxArcLayer.Unload();
            VfxFlashLayer.ClearCache();
        }
    }
}
