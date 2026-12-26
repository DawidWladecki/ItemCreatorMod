using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace ItemCreatorMod
{
    /// <summary>A ready-made visual style. Applying one fills in the effects form.</summary>
    public class VfxPreset
    {
        public string Name;
        public string Blurb;
        public string IconItem;
        public string DustName;
        public bool Enabled = true;
        public int Swing = 4, Trail = 3, Hit = 8;
        public float Scale = 1f;
        public bool NoGravity = true;
        public bool Tint;
        public int R = 255, G = 255, B = 255, Strength = 100;
        public bool Held;

        // Slash arc
        public bool Arc;
        public int[] C1 = { 255, 255, 255 };
        public int[] C2 = { 120, 120, 255 };
        public bool Rainbow;
        public int ArcLen = 14;
        public int ArcThick = 45;
        public int ArcStyle = 1;   // index into VfxArcLayer.StyleNames

        // Hit flash: index into VfxFlashLayer.FlashNames (0 = none), size in percent.
        public int Flash;
        public int FlashSize = 100;

        // Vanilla effects: swing effect (VanillaFx.SwingNames) and hit sparkle (VanillaFx.Sparkles); 0 = none.
        // (Swing above is the amount of dust while swinging.)
        public int SwingFx;
        public int Sparkle;
    }

    public static class VfxPresets
    {
        /// <summary>Dust by name. Several candidate names can be given, separated by '|'; the first that exists is used.</summary>
        public static int DustIdByName(string names, int fallback = DustID.Torch)
        {
            if (names == null)
                return fallback;
            foreach (string name in names.Split('|'))
                if (DustID.Search.TryGetId(name.Trim(), out int id))
                    return id;
            return fallback;
        }

        // Arc style and hit flash indices, matching VfxArcLayer.StyleNames and VfxFlashLayer.FlashNames.
        const int S_Smooth = 0, S_Wispy = 1, S_Streaky = 2, S_TailA = 3, S_TailB = 4, S_TailC = 5, S_Smoke = 6,
                  S_Ember = 7, S_Razor = 8, S_Flare = 9, S_Silk = 10, S_Energy = 11, S_Lightning = 12, S_Glitch = 13, S_Inferno = 14;
        const int F_None = 0, F_Star = 1, F_Burst = 2, F_Ring = 3, F_Glow = 4, F_Sparkle = 5, F_Runes = 6;

        // Each preset copies the look of a vanilla weapon: its dust, its colour of light, and whether it glows.
        // Slash arcs are off in these (vanilla swords don't have them); only the Terra Blade and Night's Edge ones have a slash,
        // and any preset can have one added on the Slash arc page.
        public static readonly VfxPreset[] All =
        {
            new VfxPreset { Name = "No Effects", Blurb = "Turns all effects off.", IconItem = "IronBroadsword", DustName = "Torch", Enabled = false },
            new VfxPreset { Name = "Fiery Greatsword", Blurb = "Orange flames off the blade, like the Fiery Greatsword.", IconItem = "FieryGreatsword",
                DustName = "Torch", Swing = 6, Trail = 4, Hit = 10, Scale = 1.8f, R = 255, G = 130, B = 30, Strength = 90,
                SwingFx = 6, C1 = new[] { 255, 220, 120 }, C2 = new[] { 230, 90, 10 } },
            new VfxPreset { Name = "Ice Blade", Blurb = "Frost sparkles, like the Ice Blade.", IconItem = "IceBlade",
                DustName = "Frost|IceTorch", Swing = 5, Trail = 3, Hit = 8, Scale = 1.4f, R = 120, G = 210, B = 255, Strength = 80,
                SwingFx = 6, C1 = new[] { 225, 250, 255 }, C2 = new[] { 60, 170, 255 } },
            new VfxPreset { Name = "Blade of Grass", Blurb = "Poison spores, like the Blade of Grass.", IconItem = "BladeofGrass",
                DustName = "Poisoned|JungleSpore|GreenTorch", Swing = 4, Trail = 3, Hit = 8, Scale = 1.2f, R = 90, G = 220, B = 70, Strength = 60,
                SwingFx = 6, C1 = new[] { 210, 255, 150 }, C2 = new[] { 40, 160, 40 } },
            new VfxPreset { Name = "Night's Edge", Blurb = "Dark purple flames and a violet slash.", IconItem = "NightsEdge",
                DustName = "Shadowflame|PurpleTorch", Swing = 5, Trail = 4, Hit = 10, Scale = 1.4f, R = 160, G = 70, B = 255, Strength = 80,
                Arc = false, C1 = new[] { 225, 150, 255 }, C2 = new[] { 80, 20, 170 }, ArcLen = 18, ArcThick = 55,
                SwingFx = 1, Sparkle = 3 },
            new VfxPreset { Name = "Terra Blade", Blurb = "Green sparks and a bright green slash.", IconItem = "TerraBlade",
                DustName = "TerraBlade|GreenTorch", Swing = 5, Trail = 4, Hit = 10, Scale = 1.3f, R = 90, G = 255, B = 130, Strength = 110,
                Arc = false, C1 = new[] { 200, 255, 140 }, C2 = new[] { 30, 200, 190 }, ArcLen = 18, ArcThick = 55, Flash = F_None,
                SwingFx = 4, Sparkle = 5 },
            new VfxPreset { Name = "Excalibur", Blurb = "Golden sparkles, like Excalibur.", IconItem = "Excalibur",
                DustName = "GoldFlame|Enchanted_Gold", Swing = 5, Trail = 3, Hit = 10, Scale = 1.2f, R = 255, G = 225, B = 120, Strength = 100,
                Flash = F_None,
                SwingFx = 2, Sparkle = 1 },
            new VfxPreset { Name = "Blood Butcherer", Blurb = "Blood splatter, like the Blood Butcherer.", IconItem = "BloodButcherer",
                DustName = "Blood", Swing = 4, Trail = 3, Hit = 12, Scale = 1.3f, NoGravity = false, R = 200, G = 20, B = 20, Strength = 40,
                SwingFx = 6, C1 = new[] { 255, 130, 130 }, C2 = new[] { 150, 10, 25 } },
            new VfxPreset { Name = "Influx Waver", Blurb = "Electric sparks, like the Influx Waver.", IconItem = "InfluxWaver",
                DustName = "Electric|BlueTorch", Swing = 6, Trail = 5, Hit = 14, Scale = 1f, R = 90, G = 170, B = 255, Strength = 130,
                Flash = F_Glow, FlashSize = 80,
                SwingFx = 6, C1 = new[] { 200, 240, 255 }, C2 = new[] { 40, 120, 255 } },
            new VfxPreset { Name = "Muramasa", Blurb = "Blue magic sparkles, like the Muramasa.", IconItem = "Muramasa",
                DustName = "MagicMirror|BlueTorch", Swing = 5, Trail = 3, Hit = 8, Scale = 1.2f, R = 80, G = 150, B = 255, Strength = 70,
                SwingFx = 6, C1 = new[] { 180, 205, 255 }, C2 = new[] { 40, 80, 220 } },
            new VfxPreset { Name = "Starfury", Blurb = "Yellow star sparkles, like the Starfury.", IconItem = "Starfury",
                DustName = "YellowStarDust|Enchanted_Gold|YellowTorch", Swing = 5, Trail = 4, Hit = 10, Scale = 1.1f, R = 255, G = 230, B = 90, Strength = 100,
                Flash = F_Star, FlashSize = 80,
                SwingFx = 6, C1 = new[] { 255, 250, 190 }, C2 = new[] { 255, 180, 40 } },
            new VfxPreset { Name = "Meowmere", Blurb = "Rainbow sparkles, like the Meowmere.", IconItem = "Meowmere",
                DustName = "RainbowMk2|RainbowTorch", Swing = 7, Trail = 5, Hit = 14, Scale = 1.2f, R = 255, G = 255, B = 255, Strength = 100,
                SwingFx = 6, Rainbow = true },
            new VfxPreset { Name = "Star Wrath", Blurb = "Pink stardust, like the Star Wrath.", IconItem = "StarWrath",
                DustName = "Enchanted_Pink|PinkTorch", Swing = 6, Trail = 5, Hit = 12, Scale = 1.1f, R = 255, G = 130, B = 220, Strength = 100,
                SwingFx = 6, C1 = new[] { 255, 205, 240 }, C2 = new[] { 220, 60, 180 } },
            new VfxPreset { Name = "Zenith", Blurb = "Rainbow sparkles and a rainbow slash, like the Zenith.", IconItem = "Zenith",
                DustName = "RainbowMk2|RainbowTorch", Swing = 7, Trail = 6, Hit = 14, Scale = 1.2f, R = 255, G = 255, B = 255, Strength = 120,
                Arc = true, Rainbow = true, ArcLen = 22, ArcThick = 55, ArcStyle = 2, Flash = F_Star, FlashSize = 110 },
            new VfxPreset { Name = "Bladetongue", Blurb = "Dripping golden ichor, like the Bladetongue.", IconItem = "Bladetongue",
                DustName = "Ichor|YellowTorch", Swing = 5, Trail = 3, Hit = 10, Scale = 1.2f, NoGravity = false, R = 255, G = 210, B = 60, Strength = 70,
                SwingFx = 6, C1 = new[] { 255, 240, 150 }, C2 = new[] { 220, 160, 20 } },

            // ---- Page 2: styles built on the streak, halo and flash textures from AfterYM ----

            new VfxPreset { Name = "Inferno Edge", Blurb = "A roiling fire slash that bursts into flame on hit.", IconItem = "DD2SquireBetsySword",
                DustName = "InfernoFork|Torch", Swing = 6, Trail = 4, Hit = 12, Scale = 1.6f, R = 255, G = 120, B = 30, Strength = 120,
                Arc = true, C1 = new[] { 255, 225, 130 }, C2 = new[] { 230, 50, 10 }, ArcLen = 18, ArcThick = 60, ArcStyle = S_Inferno,
                Flash = F_Burst, FlashSize = 120 },
            new VfxPreset { Name = "Thunderclap", Blurb = "A crackling lightning arc with a star flash on every hit.", IconItem = "MonkStaffT3",
                DustName = "Electric|BlueTorch", Swing = 7, Trail = 5, Hit = 14, Scale = 0.9f, R = 130, G = 190, B = 255, Strength = 150,
                Arc = true, C1 = new[] { 235, 245, 255 }, C2 = new[] { 60, 120, 255 }, ArcLen = 12, ArcThick = 50, ArcStyle = S_Lightning,
                Flash = F_Star, FlashSize = 120 },
            new VfxPreset { Name = "Data Rift", Blurb = "A glitching, static-filled cyan slash.", IconItem = "VortexBeater",
                DustName = "Vortex|Electric|GreenTorch", Swing = 5, Trail = 4, Hit = 10, Scale = 1.1f, Tint = true, R = 60, G = 255, B = 200, Strength = 110,
                Arc = true, C1 = new[] { 210, 255, 245 }, C2 = new[] { 0, 170, 150 }, ArcLen = 14, ArcThick = 55, ArcStyle = S_Glitch,
                Flash = F_Sparkle, FlashSize = 100 },
            new VfxPreset { Name = "Moonlit Razor", Blurb = "A thin, razor-sharp crescent of pale moonlight.", IconItem = "Katana",
                DustName = "IceTorch|WhiteTorch", Swing = 3, Trail = 3, Hit = 8, Scale = 1.1f, R = 170, G = 200, B = 255, Strength = 90,
                Arc = true, C1 = new[] { 255, 255, 255 }, C2 = new[] { 110, 140, 255 }, ArcLen = 16, ArcThick = 35, ArcStyle = S_Razor,
                Flash = F_Ring, FlashSize = 90 },
            new VfxPreset { Name = "Solar Flare", Blurb = "A blazing comet-headed slash, like a flare off the sun.", IconItem = "DayBreak",
                DustName = "SolarFlare|OrangeTorch", Swing = 6, Trail = 5, Hit = 14, Scale = 1.3f, R = 255, G = 170, B = 40, Strength = 150,
                Arc = true, C1 = new[] { 255, 250, 200 }, C2 = new[] { 255, 120, 0 }, ArcLen = 16, ArcThick = 55, ArcStyle = S_Flare,
                Flash = F_Burst, FlashSize = 140 },
            new VfxPreset { Name = "Phantom Silk", Blurb = "Long, lingering ghostly threads.", IconItem = "SpectreStaff",
                DustName = "Wraith|PurpleTorch", Swing = 3, Trail = 3, Hit = 8, Scale = 1.2f, R = 200, G = 170, B = 255, Strength = 80,
                Arc = true, C1 = new[] { 245, 230, 255 }, C2 = new[] { 140, 90, 220 }, ArcLen = 24, ArcThick = 70, ArcStyle = S_Silk,
                Flash = F_Glow, FlashSize = 110 },
            new VfxPreset { Name = "Nebula Arcana", Blurb = "Smoky pink magic with a rune circle on hit.", IconItem = "NebulaArcanum",
                DustName = "PinkFairy|PinkTorch", Swing = 5, Trail = 4, Hit = 10, Scale = 1.2f, R = 255, G = 90, B = 220, Strength = 110,
                Arc = true, C1 = new[] { 255, 190, 250 }, C2 = new[] { 150, 30, 200 }, ArcLen = 18, ArcThick = 60, ArcStyle = S_Smoke,
                Flash = F_Runes, FlashSize = 110 },
            new VfxPreset { Name = "Cursed Pyre", Blurb = "Licking green cursed flames.", IconItem = "CursedFlames",
                DustName = "CursedTorch|GreenTorch", Swing = 6, Trail = 4, Hit = 10, Scale = 1.4f, R = 160, G = 255, B = 60, Strength = 100,
                Arc = true, C1 = new[] { 230, 255, 150 }, C2 = new[] { 40, 170, 0 }, ArcLen = 18, ArcThick = 65, ArcStyle = S_Ember,
                Flash = F_Glow, FlashSize = 100 },
            new VfxPreset { Name = "Holy Judgement", Blurb = "A golden streaked slash that seals each hit with a rune circle.", IconItem = "TrueExcalibur",
                DustName = "GoldFlame|Enchanted_Gold", Swing = 5, Trail = 4, Hit = 12, Scale = 1.2f, R = 255, G = 220, B = 110, Strength = 130,
                Arc = true, C1 = new[] { 255, 255, 220 }, C2 = new[] { 255, 180, 50 }, ArcLen = 18, ArcThick = 55, ArcStyle = S_TailB,
                Flash = F_Runes, FlashSize = 130 },
            new VfxPreset { Name = "Abyssal Tide", Blurb = "Rolling deep-blue energy waves.", IconItem = "Tsunami",
                DustName = "BlueTorch", Swing = 5, Trail = 4, Hit = 10, Scale = 1.3f, R = 40, G = 120, B = 255, Strength = 110,
                Arc = true, C1 = new[] { 150, 230, 255 }, C2 = new[] { 10, 60, 200 }, ArcLen = 20, ArcThick = 65, ArcStyle = S_Energy,
                Flash = F_Ring, FlashSize = 120 },
            new VfxPreset { Name = "Blood Moon", Blurb = "A crimson razor crescent that splatters on hit.", IconItem = "DeathSickle",
                DustName = "Blood", Swing = 4, Trail = 3, Hit = 14, Scale = 1.3f, NoGravity = false, R = 230, G = 30, B = 40, Strength = 70,
                Arc = true, C1 = new[] { 255, 130, 130 }, C2 = new[] { 150, 0, 20 }, ArcLen = 16, ArcThick = 40, ArcStyle = S_Razor,
                Flash = F_Ring, FlashSize = 100 },
            new VfxPreset { Name = "Shattered Glass", Blurb = "Jagged shards of light, using the Tail C streaks.", IconItem = "CrystalVileShard",
                DustName = "PurpleCrystalShard|BlueCrystalShard|PinkTorch", Swing = 5, Trail = 4, Hit = 12, Scale = 1.1f, R = 220, G = 160, B = 255, Strength = 100,
                Arc = true, C1 = new[] { 255, 240, 255 }, C2 = new[] { 170, 90, 255 }, ArcLen = 14, ArcThick = 60, ArcStyle = S_TailC,
                Flash = F_Sparkle, FlashSize = 110 },
            new VfxPreset { Name = "True Excalibur", Blurb = "The True Excalibur's huge golden-pink swing.", IconItem = "TrueExcalibur",
                DustName = "GoldFlame|Enchanted_Gold", Swing = 3, Trail = 3, Hit = 10, Scale = 1.3f, R = 255, G = 200, B = 160, Strength = 110,
                SwingFx = 3, Sparkle = 2 },
            new VfxPreset { Name = "True Night's Edge", Blurb = "The Night's Edge swing with the True Night's Edge sparkle.", IconItem = "TrueNightsEdge",
                DustName = "Shadowflame|PurpleTorch", Swing = 5, Trail = 4, Hit = 12, Scale = 1.4f, R = 150, G = 255, B = 120, Strength = 100,
                SwingFx = 1, Sparkle = 4 },
            new VfxPreset { Name = "Horseman's Blade", Blurb = "The Horseman's Blade's fiery orange swing.", IconItem = "TheHorsemansBlade",
                DustName = "Torch|OrangeTorch", Swing = 5, Trail = 3, Hit = 10, Scale = 1.4f, R = 255, G = 140, B = 40, Strength = 100,
                SwingFx = 5 },
        };
    }

    /// <summary>Searchable list of dust names for the dust dropdown.</summary>
    public static class DustCatalog
    {
        static List<KeyValuePair<int, string>> rows;

        static void Build()
        {
            rows = new List<KeyValuePair<int, string>>();
            for (int id = 0; id < DustID.Count; id++)
                if (DustID.Search.TryGetName(id, out string name) && !string.IsNullOrWhiteSpace(name))
                    rows.Add(new KeyValuePair<int, string>(id, name));
        }

        public static List<BossEntry> Search(string query, int max)
        {
            var result = new List<BossEntry>();
            query = (query ?? "").Trim().ToLowerInvariant();
            if (query.Length == 0) return result;
            if (rows == null) Build();

            var starts = new List<KeyValuePair<int, string>>();
            var contains = new List<KeyValuePair<int, string>>();
            foreach (var r in rows)
            {
                string lower = r.Value.ToLowerInvariant();
                if (lower.StartsWith(query)) starts.Add(r);
                else if (lower.Contains(query)) contains.Add(r);
            }

            starts.Sort((a, b) => a.Value.Length.CompareTo(b.Value.Length));
            contains.Sort((a, b) => a.Value.Length.CompareTo(b.Value.Length));

            foreach (var r in starts)
            {
                if (result.Count >= max) break;
                result.Add(new BossEntry { Type = r.Key, Name = r.Value });
            }
            foreach (var r in contains)
            {
                if (result.Count >= max) break;
                result.Add(new BossEntry { Type = r.Key, Name = r.Value });
            }
            return result;
        }

        public static int FindExact(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return -1;
            if (int.TryParse(text, out int id))
                return id >= 0 && id < DustID.Count ? id : -1;
            return DustID.Search.TryGetId(text, out int found) ? found : -1;
        }

        public static string NameOf(int id) => DustID.Search.TryGetName(id, out string n) ? n : id.ToString();
    }

    /// <summary>Spawns the dust and light for a weapon's effects.</summary>
    public static class VfxHelper
    {
        /// <summary>The effects for an item slot, or null when there are none or the item's pack is off.</summary>
        public static VfxDef Get(int slot)
        {
            if (slot < 0 || slot >= ItemStore.MaxSlots) return null;
            VfxDef v = ItemStore.Slots[slot]?.Vfx;
            return v != null && v.Enabled && PackStore.IsSlotActive(slot) ? v : null;
        }

        static Color Tint(VfxDef v) => new Color(Math.Clamp(v.LightR, 0, 255), Math.Clamp(v.LightG, 0, 255), Math.Clamp(v.LightB, 0, 255));

        public static void Light(VfxDef v, Vector2 worldPos)
        {
            if (Main.dedServ) return;
            float s = Math.Clamp(v.LightStrength, 0, 300) / 100f;
            if (s <= 0f) return;
            Color c = Tint(v);
            Lighting.AddLight(worldPos, c.R / 255f * s, c.G / 255f * s, c.B / 255f * s);
        }

        /// <summary>Density 0-10: roughly how many dust per frame (fractions are chance-based).</summary>
        public static void Spray(VfxDef v, Rectangle area, int density, Vector2 velocity)
        {
            if (Main.dedServ || density <= 0) return;

            int count = density / 4 + (Main.rand.Next(4) < density % 4 ? 1 : 0);
            for (int i = 0; i < count; i++)
            {
                int d = Dust.NewDust(area.TopLeft(), Math.Max(1, area.Width), Math.Max(1, area.Height),
                    Math.Clamp(v.DustId, 0, DustID.Count - 1), velocity.X * 0.2f, velocity.Y * 0.2f, 100,
                    v.TintDust ? Tint(v) : default, Math.Clamp(v.DustScale, 0.3f, 3f));
                Main.dust[d].noGravity = v.NoGravity;
            }
        }

        public static void Burst(VfxDef v, Vector2 center, int count)
        {
            if (Main.dedServ || count <= 0) return;

            for (int i = 0; i < Math.Min(count, 30); i++)
            {
                Vector2 vel = Main.rand.NextVector2Circular(4f, 4f);
                int d = Dust.NewDust(center - new Vector2(4), 8, 8, Math.Clamp(v.DustId, 0, DustID.Count - 1),
                    vel.X, vel.Y, 100, v.TintDust ? Tint(v) : default, Math.Clamp(v.DustScale, 0.3f, 3f));
                Main.dust[d].noGravity = v.NoGravity;
            }
        }
    }
}
