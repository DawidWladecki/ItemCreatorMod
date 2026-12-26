using System.Collections.Generic;
using Newtonsoft.Json;
using Terraria;
using Terraria.ModLoader;

namespace ItemCreatorMod
{
    public class RecipeIngredient
    {
        public int ItemId { get; set; }
        public int Stack { get; set; }
    }

    /// <summary>An NPC chosen by the player: a vanilla ID, or "ModName/NpcName" for a modded one.</summary>
    public class NpcTarget
    {
        /// <summary>Vanilla NPC ID, or -1 for "any boss". Modded NPCs are matched by NpcKey instead.</summary>
        public int NpcId { get; set; }

        /// <summary>
        /// "ModName/NpcName" for a modded NPC, empty otherwise. The number a modded NPC gets changes
        /// with the mods you have enabled, so the name is what gets saved. Older saves without this field still load.
        /// </summary>
        public string NpcKey { get; set; } = "";

        [JsonIgnore]
        public bool IsModded => !string.IsNullOrEmpty(NpcKey);

        [JsonIgnore]
        public bool IsAnyBoss => !IsModded && NpcId == -1;

        /// <summary>The NPC type right now, -1 for any boss, or 0 if the modded NPC's mod is not loaded.</summary>
        public int ResolveType()
        {
            if (IsAnyBoss)
                return -1;

            if (IsModded)
                return NpcKey.Contains('/') && ModContent.TryFind(NpcKey, out ModNPC modNpc) ? modNpc.Type : 0;

            return NpcId;
        }

        public bool Matches(NPC npc)
        {
            if (IsAnyBoss)
            {
                // Ignore the extra segments of worm-style bosses so "any boss" rolls once per kill.
                return npc.boss && (npc.realLife < 0 || npc.realLife == npc.whoAmI);
            }

            if (IsModded)
                return npc.ModNPC != null && npc.ModNPC.FullName == NpcKey;

            return npc.type == NpcId;
        }
    }

    public class NpcDrop : NpcTarget
    {
        public float Chance { get; set; } // 0.0 to 1.0 (e.g. 0.25 = 25%)
    }

    /// <summary>A town NPC (or any NPC with a shop) that sells the item.</summary>
    public class ShopEntry : NpcTarget
    {
        /// <summary>Price in copper coins (100 copper = 1 silver, 100 silver = 1 gold). 0 = the item's own value.</summary>
        public int Price { get; set; }

        /// <summary>When it's in stock: index into ShopConditions.Names (0 = always).</summary>
        public int Condition { get; set; }
    }

    /// <summary>When a shop item is in stock.</summary>
    public static class ShopConditions
    {
        public static readonly string[] Names =
        {
            "Always", "Before Hardmode", "In Hardmode", "During the day", "At night", "During a Blood Moon",
            "After Eye of Cthulhu", "After Skeletron", "After a mech boss", "After Plantera", "After Golem", "After Moon Lord",
        };

        public static bool Met(int condition)
        {
            switch (condition)
            {
                case 1: return !Main.hardMode;
                case 2: return Main.hardMode;
                case 3: return Main.dayTime;
                case 4: return !Main.dayTime;
                case 5: return Main.bloodMoon;
                case 6: return NPC.downedBoss1;
                case 7: return NPC.downedBoss3;
                case 8: return NPC.downedMechBossAny;
                case 9: return NPC.downedPlantBoss;
                case 10: return NPC.downedGolemBoss;
                case 11: return NPC.downedMoonlord;
                default: return true;
            }
        }
    }

    public class ItemDefinition
    {
        public string Name { get; set; } = "Unnamed Item";
        public string Tooltip { get; set; } = "";
        public string Kind { get; set; } = "Sword";
        public int Damage { get; set; } = 20;
        public int UseTime { get; set; } = 25;
        public float Knockback { get; set; } = 4f;
        public int CritChance { get; set; } = 4;
        public bool AutoReuse { get; set; } = true;
        public int Rarity { get; set; } = 1;
        public int Value { get; set; } = 1000;
        public int TextureItemId { get; set; } = 4;

        public float Scale { get; set; } = 1f;

        /// <summary>Absolute file path to a custom PNG on the user's computer.</summary>
        public string CustomSpritePath { get; set; } = "";

        // Crafting & Drops
        public List<RecipeIngredient> RecipeIngredients { get; set; } = new List<RecipeIngredient>();
        public int RecipeTileId { get; set; } = Terraria.ID.TileID.WorkBenches;
        public List<NpcDrop> NpcDrops { get; set; } = new List<NpcDrop>();

        /// <summary>NPCs that sell this item in their shop.</summary>
        public List<ShopEntry> ShopEntries { get; set; } = new List<ShopEntry>();

        /// <summary>Which item pack this belongs to. Items in a pack that is switched off are inert.</summary>
        public string Pack { get; set; } = "Default";

        /// <summary>Swing size multiplier (1 = normal). Swords only.</summary>
        public float Reach { get; set; } = 1f;

        /// <summary>Turn the player toward the cursor at the start of every swing (so auto-swing follows the mouse).</summary>
        public bool FaceMouse { get; set; } = true;

        /// <summary>Name of the vanilla sound played when the sword is used (a SoundID field, e.g. "Item1").</summary>
        public string SoundName { get; set; } = "Item1";

        /// <summary>Optional projectile fired when the sword is swung. Swords only.</summary>
        public ProjectileDef Projectile { get; set; } = new ProjectileDef();

        /// <summary>Optional visual effects (dust, light). Swords only.</summary>
        public VfxDef Vfx { get; set; } = new VfxDef();

        /// <summary>Defense, worn look and bonuses; used when Kind is Helmet, Chestplate or Leggings.</summary>
        public ArmorDef Armor { get; set; } = new ArmorDef();
    }

    public class VfxDef
    {
        public bool Enabled { get; set; }
        public int DustId { get; set; } = Terraria.ID.DustID.Torch;
        public int SwingDensity { get; set; } = 4;
        public int TrailDensity { get; set; } = 3;
        public int HitBurst { get; set; } = 8;
        public float DustScale { get; set; } = 1f;
        public bool NoGravity { get; set; } = true;
        public bool TintDust { get; set; }
        public int LightR { get; set; } = 255;
        public int LightG { get; set; } = 255;
        public int LightB { get; set; } = 255;
        public int LightStrength { get; set; } = 100;
        public bool HeldGlow { get; set; }

        // Slash arc: a glowing crescent that follows the blade during a swing.
        public bool Arc { get; set; }
        public int ArcR1 { get; set; } = 255;
        public int ArcG1 { get; set; } = 255;
        public int ArcB1 { get; set; } = 255;
        public int ArcR2 { get; set; } = 120;
        public int ArcG2 { get; set; } = 120;
        public int ArcB2 { get; set; } = 255;
        public bool ArcRainbow { get; set; }
        public int ArcLength { get; set; } = 14;
        public int ArcThickness { get; set; } = 45;

        /// <summary>Index into VfxArcLayer.StyleNames: 0 smooth, 1-2 the game's smoke streaks, 3+ bundled textures.</summary>
        public int ArcStyle { get; set; } = 1;

        /// <summary>Flash of light where a hit lands. Index into VfxFlashLayer.FlashNames; 0 = none.</summary>
        public int HitFlash { get; set; }
        public int HitFlashSize { get; set; } = 100;

        /// <summary>Vanilla swing effect drawn with every swing (index into VanillaFx.SwingNames, 0 = none).</summary>
        public int SwingEffect { get; set; }

        /// <summary>Vanilla particle burst where a hit lands (index into VanillaFx.Sparkles, 0 = none).</summary>
        public int HitSparkle { get; set; }
    }

    public class ProjectileDef
    {
        public bool Enabled { get; set; }
        public int DamagePercent { get; set; } = 100;
        public float Speed { get; set; } = 10f;
        public int Lifetime { get; set; } = 90;
        /// <summary>How many enemies it can hit. 0 = unlimited.</summary>
        public int Hits { get; set; } = 1;
        public float Gravity { get; set; }
        public int Bounces { get; set; }
        public int Count { get; set; } = 1;
        public float Spread { get; set; }
        public float Size { get; set; } = 1f;
        public float SpriteAngle { get; set; } = 90f;
        public bool Homing { get; set; }
        public bool FromSky { get; set; }
        public bool PassWalls { get; set; }
        public bool Spin { get; set; }

        /// <summary>Zenith-style: swords appear around the player, hover, then all dash at the cursor.</summary>
        public bool Swarm { get; set; }

        /// <summary>The projectile is a glowing crescent wave instead of a sprite.</summary>
        public bool Slash { get; set; }
        public int SlashR1 { get; set; } = 200;
        public int SlashG1 { get; set; } = 255;
        public int SlashB1 { get; set; } = 255;
        public int SlashR2 { get; set; } = 60;
        public int SlashG2 { get; set; } = 140;
        public int SlashB2 { get; set; } = 255;
        public bool SlashRainbow { get; set; }
        public int SlashStyle { get; set; } = 1;
        public int SpriteId { get; set; } = 1;

        /// <summary>
        /// Fire the real vanilla projectile chosen as the sprite, with vanilla's own behaviour, instead of this mod's
        /// projectile wearing its picture. Speed, Count, Spread, From sky and Damage % still apply; the rest is vanilla.
        /// </summary>
        public bool UseVanillaAI { get; set; }
        public string CustomSpritePath { get; set; } = "";

        /// <summary>
        /// Custom PNGs (the projectile's own, and swarm swords) bigger than this many pixels on their longest side are
        /// shrunk to fit, so a large uploaded image doesn't fill the screen. Size still scales on top of this.
        /// </summary>
        public int CustomSpriteMax { get; set; } = 48;

        /// <summary>
        /// The swords a Zenith-style swarm throws; each sword in a volley picks one at random.
        /// Empty means the default mix of vanilla swords.
        /// </summary>
        public List<SwarmBlade> SwarmBlades { get; set; } = new List<SwarmBlade>();

        /// <summary>Boomerang: flies out, then turns round and comes back to the player.</summary>
        public bool Returns { get; set; }

        /// <summary>How the shot looks: trail, glow, flashes, explosion.</summary>
        public ProjectileLook Look { get; set; } = new ProjectileLook();
    }

    /// <summary>The visual side of a projectile (and its optional explosion).</summary>
    public class ProjectileLook
    {
        /// <summary>A glowing afterimage streak behind the shot.</summary>
        public bool Trail { get; set; } = true;

        /// <summary>How many frames of afterimage to draw (2-30).</summary>
        public int TrailLength { get; set; } = 10;

        /// <summary>0 = worked out from the sprite, 1 = the colour below, 2 = rainbow.</summary>
        public int ColorMode { get; set; }
        public int R { get; set; } = 150;
        public int G { get; set; } = 220;
        public int B { get; set; } = 255;

        /// <summary>A soft halo of light around the shot.</summary>
        public bool Glow { get; set; } = true;

        /// <summary>Flash where the shot appears / where it ends. Index into VfxFlashLayer.FlashNames, 0 = none.</summary>
        public int LaunchFlash { get; set; }
        public int EndFlash { get; set; }

        /// <summary>When the shot ends it explodes, hurting everything within this many pixels. 0 = no explosion.</summary>
        public int ExplodeRadius { get; set; }

        public ProjectileLook Clone() => (ProjectileLook)MemberwiseClone();
    }

    /// <summary>One sword sprite in a swarm: a custom PNG, or else a vanilla item's sprite.</summary>
    public class SwarmBlade
    {
        public int ItemId { get; set; } = 1;
        public string CustomSpritePath { get; set; } = "";

        /// <summary>Shown in the editor.</summary>
        public string Label { get; set; } = "";

        /// <summary>Where the sprite's tip points, in degrees: 45 for swords drawn pointing up-right (vanilla style), 0 = right, 90 = up.</summary>
        public float Angle { get; set; } = 45f;
    }
}
