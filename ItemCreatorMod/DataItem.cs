using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace ItemCreatorMod
{
    [Autoload(false)]
    public class DataItem : ModItem
    {
        public int Slot { get; }
        int appliedVersion = -1;

        public DataItem(int slot)
        {
            Slot = slot;
        }

        protected override bool CloneNewInstances => true;
        public override string Name => $"CreatedItem{Slot}";
        public override string Texture => "Terraria/Images/Item_4";

        public override void SetStaticDefaults()
        {
            // Only record the type here. SetStaticDefaults runs on the mod-loading thread, where the
            // game cannot create textures, so sprites are applied later on the main thread
            // (see ItemCreatorMod.PostSetupContent).
            ItemStore.Types[Slot] = Type;
        }

        public override void SetDefaults() => Apply();

        public override void UpdateInventory(Player player)
        {
            if (appliedVersion != ItemStore.Version)
                Apply();
            RetrySpriteIfNeeded();
        }

        // Same retry for copies lying in the world.
        public override void Update(ref float gravity, ref float maxFallSpeed) => RetrySpriteIfNeeded();

        /// <summary>
        /// If this item should show a custom PNG but doesn't yet, try again from the main thread, a few times.
        /// Loading during startup can fail; loading while the item is actually in use is reliable.
        /// </summary>
        void RetrySpriteIfNeeded()
        {
            if (Main.dedServ || ItemStore.Types[Slot] <= 0 || !NeedsCustomSprite(Slot))
                return;
            if (ItemStore.SpriteAttempts[Slot] >= 5 || (Main.GameUpdateCount + (uint)Slot) % 120 != 0)
                return;

            ItemStore.SpriteAttempts[Slot]++;
            RefreshSprite(Slot, true);
        }

        /// <summary>True if the slot should show a custom PNG but has not managed to load it yet.</summary>
        public static bool NeedsCustomSprite(int slot)
        {
            var def = ItemStore.Slots[slot];
            return def != null
                && !string.IsNullOrWhiteSpace(def.CustomSpritePath)
                && !ItemStore.SpriteLoaded[slot]
                && PackStore.IsSlotActive(slot);
        }

        /// <summary>Loads any custom sprites that are still missing. Called when a world loads.</summary>
        public static void RefreshMissingSprites()
        {
            if (Main.dedServ)
                return;

            for (int i = 0; i < ItemStore.MaxSlots; i++)
                if (ItemStore.Types[i] > 0 && NeedsCustomSprite(i))
                    RefreshSprite(i);
        }

        static void ReportSpriteProblem(int slot, string itemName, string problem)
        {
            ItemCreatorMod.Instance?.Logger.Error($"Could not load the custom sprite for \"{itemName}\": {problem}");

            // Tell the player once per item, and only when they are in a world and can see the chat.
            if (!ItemStore.SpriteErrorShown[slot] && !Main.gameMenu)
            {
                ItemStore.SpriteErrorShown[slot] = true;
                Main.NewText($"[Item Creator] Couldn't load the sprite for \"{itemName}\": {problem}", Color.OrangeRed);
            }
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            var def = ItemStore.Slots[Slot];
            ProjectileDef p = def?.Projectile;
            if (p == null || !p.Enabled || !PackStore.IsSlotActive(Slot))
                return false;

            int count = Math.Clamp(p.Count, 1, 8);
            int dmg = Math.Max(1, damage * Math.Clamp(p.DamagePercent, 1, 1000) / 100);
            float speed = Math.Max(0.1f, p.Speed);
            float spreadRad = MathHelper.ToRadians(Math.Clamp(p.Spread, 0f, 120f));

            // "Real AI": fire the vanilla projectile itself, so it behaves exactly like vanilla.
            bool vanilla = p.UseVanillaAI && !p.Swarm && !p.Slash && p.SpriteId > 0 && p.SpriteId < ProjectileID.Count;

            for (int i = 0; i < count; i++)
            {
                Vector2 pos = position;
                Vector2 vel = velocity.SafeNormalize(Vector2.UnitX * player.direction) * speed;

                if (p.Swarm)
                {
                    // Zenith-style: each sword loops out from the player, through a point near the cursor, and back.
                    // velocity carries that point (relative to the player); see CustomProjectile's swarm notes.
                    Vector2 aim = Main.MouseWorld - player.MountedCenter;
                    aim += Main.rand.NextVector2Circular(40f, 40f);
                    float reach = MathHelper.Clamp(aim.Length(), 120f, 1000f) * Main.rand.NextFloat(0.85f, 1.1f);
                    aim = aim.SafeNormalize(Vector2.UnitX * player.direction) * reach;

                    float widthRatio = Main.rand.NextFloat(0.25f, 0.6f) * (Main.rand.NextBool() ? 1f : -1f);
                    int delay = i * Math.Max(2, Math.Max(1, def.UseTime) / Math.Max(1, count));   // a stream, not a clump
                    float spriteAndDelay = Main.rand.Next(1000) + delay * 1000f;

                    Projectile.NewProjectile(source, player.MountedCenter, aim, type, dmg, knockback, player.whoAmI, Slot, widthRatio, spriteAndDelay);
                    continue;
                }

                if (p.FromSky)
                {
                    pos = new Vector2(Main.MouseWorld.X + Main.rand.Next(-120, 121),
                        player.Center.Y - 600 - Main.rand.Next(0, 151));
                    vel = (Main.MouseWorld - pos).SafeNormalize(Vector2.UnitY) * speed;
                }

                float angle;
                if (count == 1)
                    angle = spreadRad > 0f ? Main.rand.NextFloat(-spreadRad / 2f, spreadRad / 2f) : 0f;
                else
                    angle = -spreadRad / 2f + spreadRad * i / (count - 1);

                vel = vel.RotatedBy(angle);
                if (vanilla)
                {
                    // The 1.4.4 sword-energy family (Night's Edge, Excalibur, Terra Blade swings: AI style 190; the True
                    // Night's Edge and Terra Blade crescent shots: AI style 191) expects what vanilla gives it: the
                    // player's direction, the swing's length and the item's scale. Without these the crescent would be
                    // zero-sized. Swings also start at the player's centre, the way vanilla spawns them.
                    int aiStyle = ContentSamples.ProjectilesByType.TryGetValue(p.SpriteId, out Projectile sample) && sample != null ? sample.aiStyle : 0;
                    int lifetime = Math.Clamp(p.Lifetime, 5, 1200);
                    if (aiStyle == 190 || aiStyle == 191)
                    {
                        bool swingStyle = aiStyle == 190;

                        // The crescent shots time themselves from this value rather than from timeLeft, so Lifetime
                        // goes here: about 65 frames of fading in and out are added on top. It never drops below the
                        // swing length vanilla would use, so short Lifetimes keep the vanilla look.
                        float timing = swingStyle ? Math.Max(2, player.itemAnimationMax) : Math.Max(Math.Max(2, player.itemAnimationMax), lifetime - 65);
                        int shot = Projectile.NewProjectile(source, swingStyle ? player.MountedCenter : pos, swingStyle ? new Vector2(player.direction, 0f) : vel,
                            p.SpriteId, dmg, knockback, player.whoAmI, player.direction * player.gravDir, timing,
                            player.GetAdjustedItemScale(Item));
                        if (swingStyle) break;   // one swing is enough, whatever Count says
                        ExtendLife(shot, lifetime);
                        continue;
                    }

                    // Vanilla falling stars (Starfury, Star Wrath) pass through blocks until they reach ai[1]'s height,
                    // so give them the cursor's height, as vanilla does. Other projectiles ignore it.
                    int fired = Projectile.NewProjectile(source, pos, vel, p.SpriteId, dmg, knockback, player.whoAmI, 0f, p.FromSky ? Main.MouseWorld.Y : 0f);
                    ExtendLife(fired, lifetime);
                    continue;
                }
                Projectile.NewProjectile(source, pos, vel, type, dmg, knockback, player.whoAmI, Slot);
            }
            return false;
        }

        /// <summary>
        /// Real AI shots: Lifetime can make a vanilla projectile last longer (and so fly further) than vanilla's own
        /// timer, never shorter, so the vanilla behaviour is kept unless you ask for more.
        /// </summary>
        static void ExtendLife(int index, int lifetime)
        {
            if (index < 0 || index >= Main.maxProjectiles) return;
            Projectile shot = Main.projectile[index];
            if (shot.active && shot.timeLeft < lifetime)
            {
                shot.timeLeft = lifetime;
                shot.netUpdate = true;
            }
        }

        public override bool? UseItem(Player player)
        {
            var def = ItemStore.Slots[Slot];
            if (def != null && def.FaceMouse && PackStore.IsSlotActive(Slot)
                && ItemKinds.IsWeapon(def.Kind)
                && player.whoAmI == Main.myPlayer)
            {
                int dir = Main.MouseWorld.X >= player.Center.X ? 1 : -1;
                if (player.direction != dir)
                    player.ChangeDir(dir);
            }
            return null;
        }

        public override void MeleeEffects(Player player, Rectangle hitbox)
        {
            VfxDef v = VfxHelper.Get(Slot);
            if (v == null) return;
            VfxHelper.Spray(v, hitbox, v.SwingDensity, player.velocity);
            VfxHelper.Light(v, hitbox.Center.ToVector2());
            if (v.Arc)
                player.GetModPlayer<VfxPlayer>().AddArc(hitbox, v);
        }

        public override void OnHitNPC(Player player, NPC target, NPC.HitInfo hit, int damageDone)
        {
            VfxDef v = VfxHelper.Get(Slot);
            if (v != null)
            {
                VfxHelper.Burst(v, target.Center, v.HitBurst);
                player.GetModPlayer<VfxPlayer>().AddFlash(target.Center, v);
                VanillaFx.SpawnSparkle(v, target.Hitbox, player.whoAmI);
            }
        }

        public override void HoldItem(Player player)
        {
            VfxDef v = VfxHelper.Get(Slot);
            if (v != null && v.HeldGlow)
                VfxHelper.Light(v, player.Center);

            // A new swing has started when the swing timer jumps up: add the vanilla swing effect, once per swing.
            VfxPlayer fx = player.GetModPlayer<VfxPlayer>();
            if (v != null && v.SwingEffect > 0 && player.itemAnimation > fx.LastItemAnimation && player.itemAnimation > 0)
                VanillaFx.SpawnSwing(player, Item, v, Slot);
            fx.LastItemAnimation = player.itemAnimation;
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            var def = ItemStore.Slots[Slot];
            if (def == null || !PackStore.IsSlotActive(Slot))
                return;

            // Armour, laid out like vanilla: defense, this piece's own bonuses, then the set bonus (the game adds that
            // line itself while the full set is worn), then which set it belongs to.
            if (ItemKinds.IsWearable(def.Kind) && def.Armor != null)
            {
                int at = tooltips.FindIndex(t => t.Name == "SetBonus");
                if (at < 0)
                {
                    int defense = tooltips.FindIndex(t => t.Name == "Defense");
                    at = defense >= 0 ? defense + 1 : tooltips.Count;
                }

                Item copied = ItemKinds.IsAccessory(def.Kind) ? AccessoryCopy.Sample(def.Armor) : null;
                if (copied != null)
                {
                    tooltips.Insert(at++, new TooltipLine(Mod, "WorksLike", "Works like: " + Lang.GetItemNameValue(copied.type)) { OverrideColor = new Color(170, 200, 255) });
                    int n = 0;
                    foreach (string line in AccessoryCopy.TooltipOf(copied))
                        tooltips.Insert(at++, new TooltipLine(Mod, "WorksLike" + n++, line));
                }

                foreach (StatBonus b in ArmorStats.Merge(def.Armor.Bonuses))
                    tooltips.Insert(at++, new TooltipLine(Mod, "ArmorBonus", ArmorStats.Describe(b)));

                if (!string.IsNullOrWhiteSpace(def.Armor.SetName))
                {
                    // When the set isn't complete, show what it would give, so players know what they're collecting.
                    bool setActive = tooltips.Exists(t => t.Name == "SetBonus");
                    tooltips.Add(new TooltipLine(Mod, "ArmorSetName", $"Part of the {def.Armor.SetName.Trim()} set")
                    {
                        OverrideColor = new Color(170, 200, 255),
                    });
                    if (!setActive)
                    {
                        string preview = ArmorStats.SetBonusLines(def.Armor);
                        if (preview.Length > 0)
                            foreach (string line in preview.Split('\n'))
                                tooltips.Add(new TooltipLine(Mod, "ArmorSetPreview", "  " + line) { OverrideColor = new Color(130, 140, 160) });
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(def.Tooltip))
                return;

            foreach (string line in def.Tooltip.Split('\n'))
                tooltips.Add(new TooltipLine(Mod, "CreatedTooltip", line));
        }

        // ---------- armour ----------

        void ApplyArmor(ItemDefinition def)
        {
            ArmorDef a = def.Armor ?? (def.Armor = new ArmorDef());

            Item.maxStack = 1;
            Item.damage = -1;
            Item.DamageType = DamageClass.Default;
            Item.useStyle = ItemUseStyleID.None;
            Item.useTime = 0;
            Item.useAnimation = 0;
            Item.autoReuse = false;
            Item.UseSound = null;
            Item.knockBack = 0;
            Item.crit = 0;
            Item.shoot = ProjectileID.None;
            Item.shootSpeed = 0f;
            Item.noMelee = true;
            Item.noUseGraphic = false;
            Item.defense = Math.Clamp(a.Defense, 0, 999);

            // Borrow the worn look of a vanilla piece of the same kind.
            int look = a.LookItemId > 0 && a.LookItemId < ItemID.Count ? a.LookItemId : ItemKinds.DefaultLook(def.Kind);
            Item sample = null;
            if (ContentSamples.ItemsByType == null || !ContentSamples.ItemsByType.TryGetValue(look, out sample) || sample == null)
                ContentSamples.ItemsByType?.TryGetValue(ItemKinds.DefaultLook(def.Kind), out sample);

            if (ItemKinds.IsHelmet(def.Kind))
                Item.headSlot = sample != null && sample.headSlot > 0 ? sample.headSlot : 1;
            else if (ItemKinds.IsChest(def.Kind))
                Item.bodySlot = sample != null && sample.bodySlot > 0 ? sample.bodySlot : 1;
            else
                Item.legSlot = sample != null && sample.legSlot > 0 ? sample.legSlot : 1;
        }

        /// <summary>An accessory's effects, while it's in an accessory slot.</summary>
        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            if (appliedVersion != ItemStore.Version)
                Apply();

            var def = ItemStore.Slots[Slot];
            if (def?.Armor == null || !PackStore.IsSlotActive(Slot) || !ItemKinds.IsAccessory(def.Kind))
                return;
            AccessoryCopy.Apply(player, def.Armor, hideVisual);
            if (def.Armor.Bonuses == null)
                return;
            foreach (StatBonus b in def.Armor.Bonuses)
                if (b != null)
                    ArmorStats.Apply(player, b);
        }

        public override void UpdateEquip(Player player)
        {
            // Equipped armour doesn't get UpdateInventory, so pick up edits made in the creator here.
            if (appliedVersion != ItemStore.Version)
                Apply();

            var def = ItemStore.Slots[Slot];
            if (def?.Armor?.Bonuses == null || !PackStore.IsSlotActive(Slot) || !ItemKinds.IsArmor(def.Kind))
                return;
            foreach (StatBonus b in def.Armor.Bonuses)
                if (b != null)
                    ArmorStats.Apply(player, b);
        }

        /// <summary>
        /// A full set is a created helmet, chestplate and leggings sharing a set name. The game asks every worn
        /// piece; only the helmet answers yes, so the bonus is applied once rather than three times.
        /// </summary>
        public override bool IsArmorSet(Item head, Item body, Item legs)
        {
            if (!ReferenceEquals(head, Item))
                return false;
            var h = ArmorSets.DefOf(head, ItemKinds.Helmet);
            var b = ArmorSets.DefOf(body, ItemKinds.Chestplate);
            var l = ArmorSets.DefOf(legs, ItemKinds.Leggings);
            return h != null && b != null && l != null
                && ArmorSets.SameSet(h.Armor.SetName, b.Armor.SetName)
                && ArmorSets.SameSet(h.Armor.SetName, l.Armor.SetName);
        }

        public override void UpdateArmorSet(Player player)
        {
            var def = ItemStore.Slots[Slot];
            ArmorDef a = def?.Armor;
            if (a == null) return;

            player.setBonus = ArmorStats.SetBonusLines(a);
            foreach (StatBonus b in a.SetBonuses ?? new List<StatBonus>())
                if (b != null)
                    ArmorStats.Apply(player, b);
        }



        public static void RefreshSprite(int slot, bool isRetry = false)
        {
            if (Main.dedServ || ItemStore.Types[slot] <= 0)
                return;

            var def = ItemStore.Slots[slot];
            int itemType = ItemStore.Types[slot];

            // Assume a vanilla sprite until a custom one loads successfully.
            ItemStore.SpriteSizes[slot] = Point.Zero;
            ItemStore.SpriteLoaded[slot] = false;
            if (!isRetry)
                ItemStore.SpriteAttempts[slot] = 0;

            if (def != null && PackStore.IsSlotActive(slot) && !string.IsNullOrWhiteSpace(def.CustomSpritePath))
            {
                string spritePath = def.CustomSpritePath;
                string problem = null;

                if (!File.Exists(spritePath))
                {
                    problem = "the file was not found at " + spritePath;
                }
                else
                {
                    try
                    {
                        using (var stream = File.OpenRead(spritePath))
                        {
                            Texture2D originalTex = Texture2D.FromStream(Main.graphics.GraphicsDevice, stream);

                            // 1) cut away transparent borders, 2) resize the image itself to the chosen scale.
                            // The scale is baked into the texture (instead of using Item.scale) because
                            // Terraria's swing maths places the sword using the item's unscaled width.
                            Texture2D trimmed = TrimTexture(originalTex);
                            if (trimmed != originalTex)
                                originalTex.Dispose();

                            Texture2D finalTex = ResizeTexture(trimmed, def.Scale);
                            if (finalTex != trimmed)
                                trimmed.Dispose();

                            var memStream = new MemoryStream();
                            finalTex.SaveAsPng(memStream, finalTex.Width, finalTex.Height);
                            memStream.Position = 0;

                            string assetName = $"CustomSprite_{slot}.png";
                            // ImmediateLoad ensures the texture is ready before we try to draw it
                            TextureAssets.Item[itemType] = Main.Assets.CreateUntracked<Texture2D>(memStream, assetName, AssetRequestMode.ImmediateLoad);

                            // Hitbox = the real drawn size, exactly like a vanilla item.
                            ItemStore.SpriteSizes[slot] = new Point(finalTex.Width, finalTex.Height);
                            ItemStore.SpriteLoaded[slot] = true;
                            ItemStore.SpriteErrorShown[slot] = false;

                            // Make existing copies of the item re-run Apply() with the new size.
                            ItemStore.Version++;
                            return;
                        }
                    }
                    catch (Exception e)
                    {
                        problem = e.Message;
                    }
                }

                ReportSpriteProblem(slot, def.Name, problem);
            }

            int id = def?.TextureItemId ?? ItemID.IronBroadsword;
            id = Math.Clamp(id, 1, ItemID.Count - 1);

            Main.instance.LoadItem(id);
            TextureAssets.Item[itemType] = TextureAssets.Item[id];
            ItemStore.Version++;
        }

        private static Texture2D TrimTexture(Texture2D original)
        {
            Color[] data = new Color[original.Width * original.Height];
            original.GetData(data);

            int minX = original.Width, minY = original.Height, maxX = 0, maxY = 0;
            bool foundPixel = false;

            for (int y = 0; y < original.Height; y++)
            {
                for (int x = 0; x < original.Width; x++)
                {
                    if (data[y * original.Width + x].A > 0)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                        foundPixel = true;
                    }
                }
            }

            if (!foundPixel) return original;

            int width = maxX - minX + 1;
            int height = maxY - minY + 1;

            if (width == original.Width && height == original.Height) return original;

            Color[] croppedData = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    croppedData[y * width + x] = data[(y + minY) * original.Width + (x + minX)];
                }
            }

            Texture2D cropped = new Texture2D(original.GraphicsDevice, width, height);
            cropped.SetData(croppedData);
            return cropped;
        }

        /// <summary>
        /// Resizes a texture by a scale factor. Shrinking averages the source pixels (smooth);
        /// enlarging uses nearest-neighbour so pixel art stays crisp.
        /// </summary>
        private static Texture2D ResizeTexture(Texture2D src, float scale)
        {
            if (scale <= 0f || Math.Abs(scale - 1f) < 0.001f)
                return src;

            int srcW = src.Width, srcH = src.Height;
            int newW = Math.Max(1, (int)Math.Round(srcW * scale));
            int newH = Math.Max(1, (int)Math.Round(srcH * scale));

            Color[] srcData = new Color[srcW * srcH];
            src.GetData(srcData);
            Color[] outData = new Color[newW * newH];

            for (int y = 0; y < newH; y++)
            {
                for (int x = 0; x < newW; x++)
                {
                    if (scale >= 1f)
                    {
                        int sx = Math.Min(srcW - 1, (int)(x / scale));
                        int sy = Math.Min(srcH - 1, (int)(y / scale));
                        outData[y * newW + x] = srcData[sy * srcW + sx];
                        continue;
                    }

                    // Average every source pixel that falls inside this destination pixel.
                    int x0 = Math.Min(srcW - 1, (int)(x / scale));
                    int x1 = Math.Min(srcW - 1, Math.Max(x0, (int)Math.Ceiling((x + 1) / scale) - 1));
                    int y0 = Math.Min(srcH - 1, (int)(y / scale));
                    int y1 = Math.Min(srcH - 1, Math.Max(y0, (int)Math.Ceiling((y + 1) / scale) - 1));

                    long r = 0, g = 0, b = 0, a = 0;
                    int count = 0;
                    for (int sy = y0; sy <= y1; sy++)
                    {
                        for (int sx = x0; sx <= x1; sx++)
                        {
                            Color c = srcData[sy * srcW + sx];
                            r += c.R; g += c.G; b += c.B; a += c.A;
                            count++;
                        }
                    }

                    outData[y * newW + x] = new Color((int)(r / count), (int)(g / count), (int)(b / count), (int)(a / count));
                }
            }

            Texture2D result = new Texture2D(src.GraphicsDevice, newW, newH);
            result.SetData(outData);
            return result;
        }

        void Apply()
        {
            appliedVersion = ItemStore.Version;
            var def = ItemStore.Slots[Slot];

            // Only armour pieces can be worn; an item that stops being armour must lose its slots.
            Item.headSlot = -1;
            Item.bodySlot = -1;
            Item.legSlot = -1;
            Item.defense = 0;
            Item.accessory = false;

            if (def == null || !PackStore.IsSlotActive(Slot))
            {
                // Unused slot, or an item whose pack is switched off: present but completely inert.
                Item.SetNameOverride(def == null ? "Unused Item Slot" : $"{def.Name} (pack off)");
                Item.width = Item.height = 32;
                Item.maxStack = Math.Max(1, Item.stack);
                Item.damage = -1;
                Item.DamageType = DamageClass.Default;
                Item.useStyle = ItemUseStyleID.None;
                Item.useTime = 0;
                Item.useAnimation = 0;
                Item.autoReuse = false;
                Item.UseSound = null;
                Item.knockBack = 0;
                Item.crit = 0;
                Item.value = 0;
                Item.rare = ItemRarityID.White;
                Item.scale = 1f;
                Item.shoot = ProjectileID.None;
                Item.shootSpeed = 0f;
                return;
            }

            int texId = Math.Clamp(def.TextureItemId, 1, ItemID.Count - 1);
            Item.SetNameOverride(def.Name);

            // Item.width/height MUST match the sprite that is drawn. Terraria uses the unscaled
            // width to work out where the sword is during a swing.
            Point customSize = ItemStore.SpriteSizes[Slot];
            if (customSize.X > 0 && customSize.Y > 0)
            {
                // Custom PNG: its scale is already baked into the texture, so Item.scale stays 1.
                Item.width = customSize.X;
                Item.height = customSize.Y;
                Item.scale = 1f;
            }
            else
            {
                if (ContentSamples.ItemsByType != null && ContentSamples.ItemsByType.TryGetValue(texId, out Item sample))
                {
                    // Vanilla sprite: borrow the hitbox from the vanilla item it came from.
                    Item.width = sample.width;
                    Item.height = sample.height;
                }
                else
                {
                    Item.width = Item.height = 32;
                }
                Item.scale = def.Scale;
            }

            Item.value = def.Value;
            Item.rare = def.Rarity;

            if (ItemKinds.IsArmor(def.Kind))
            {
                ApplyArmor(def);
            }
            else if (ItemKinds.IsAccessory(def.Kind))
            {
                ApplyArmor(def);   // same "worn item" setup (no use, no attack, defense)...
                Item.headSlot = Item.bodySlot = Item.legSlot = -1;   // ...but it goes in an accessory slot, not an armour one
                Item.accessory = true;
                // A copied accessory's defense counts too (the game adds Item.defense itself).
                Item copied = AccessoryCopy.Sample(def.Armor);
                if (copied != null)
                    Item.defense += copied.defense;
            }
            else if (string.Equals(def.Kind, "Material", StringComparison.OrdinalIgnoreCase))
            {
                Item.maxStack = 999;
                Item.damage = -1;
                Item.DamageType = DamageClass.Default;
                Item.useStyle = ItemUseStyleID.None;
                Item.useTime = 0;
                Item.useAnimation = 0;
                Item.autoReuse = false;
                Item.UseSound = null;
                Item.knockBack = 0;
                Item.crit = 0;
                Item.shoot = ProjectileID.None;
                Item.shootSpeed = 0f;
            }
            else
            {
                Item.maxStack = 1;
                Item.DamageType = DamageClass.Melee;
                Item.damage = def.Damage;
                Item.crit = def.CritChance;
                Item.knockBack = def.Knockback;
                Item.useTime = Math.Max(1, def.UseTime);
                Item.useAnimation = Math.Max(1, def.UseTime);
                Item.useStyle = ItemUseStyleID.Swing;
                Item.autoReuse = def.AutoReuse;
                Item.UseSound = SoundCatalog.TryGet(def.SoundName, out SoundStyle useSound) ? useSound : SoundID.Item1;

                Item.scale *= Math.Clamp(def.Reach, 0.25f, 4f);

                ProjectileDef proj = def.Projectile;

                // Like the real Zenith, a swarm weapon isn't swung: only the flying swords hit.
                bool swarm = proj != null && proj.Enabled && proj.Swarm;

                // A real vanilla swing arc (Night's Edge, Excalibur, Terra Blade...) does the hitting, as in vanilla,
                // so the blade itself doesn't also hit: otherwise every enemy would be hit twice.
                bool realSwing = proj != null && proj.Enabled && proj.UseVanillaAI && !swarm && !proj.Slash
                    && ContentSamples.ProjectilesByType != null
                    && ContentSamples.ProjectilesByType.TryGetValue(proj.SpriteId, out Projectile swingSample)
                    && swingSample != null && swingSample.aiStyle == 190;
                Item.noMelee = swarm || realSwing;
                Item.noUseGraphic = swarm;
                if (proj != null && proj.Enabled)
                {
                    Item.shoot = ModContent.ProjectileType<CustomProjectile>();
                    Item.shootSpeed = Math.Max(0.1f, proj.Speed);
                }
                else
                {
                    Item.shoot = ProjectileID.None;
                    Item.shootSpeed = 0f;
                }
            }

            Item.stack = Math.Min(Item.stack, Item.maxStack);
        }
    }
}
