using Terraria.ID;

namespace ItemCreatorMod
{
    /// <summary>A ready-made attack style based on a vanilla weapon. Applying one fills in the attack form.</summary>
    public class AttackPreset
    {
        public string Name;
        public string Blurb;

        /// <summary>Internal name of the vanilla item whose icon represents this preset.</summary>
        public string IconItem;

        /// <summary>Internal name of the vanilla projectile whose sprite the preset uses (if it shoots).</summary>
        public string ProjectileName;

        public float Reach = 1f;
        public int UseTime = 25;

        /// <summary>Null means a plain melee swing with no projectile.</summary>
        public ProjectileDef Projectile;
    }

    public static class AttackPresets
    {
        // Items and projectiles are looked up by name at runtime, so a name that doesn't exist falls back safely
        // instead of breaking the build.
        public static int ItemIdByName(string name) =>
            name != null && ItemID.Search.TryGetId(name, out int id) ? id : ItemID.IronBroadsword;

        /// <summary>A projectile by name; if it doesn't exist, the Enchanted Sword beam (so a wrong name still shows something sensible).</summary>
        public static int ProjectileIdByName(string name)
        {
            if (name != null && ProjectileID.Search.TryGetId(name, out int id))
                return id;
            return ProjectileID.Search.TryGetId("EnchantedBeam", out int beam) ? beam : 1;
        }

        // Flash styles (VfxFlashLayer.FlashNames) and slash styles (VfxArcLayer.StyleNames) used below.
        const int F_None = 0, F_Star = 1, F_Burst = 2, F_Ring = 3, F_Glow = 4, F_Sparkle = 5, F_Runes = 6;
        const int S_TailA = 3, S_Smoke = 6, S_Lightning = 12;
        const int Sprite = 0, Custom = 1, Rainbow = 2;   // ProjectileLook.ColorMode

        public static readonly AttackPreset[] All =
        {
            // ---- Page 1: sword attacks: swings, sword energy and waves ----
            new AttackPreset
            {
                Name = "Plain Swing", Blurb = "A normal sword swing, no projectile.",
                IconItem = "IronBroadsword", Reach = 1f, UseTime = 25,
            },
            new AttackPreset
            {
                Name = "Zenith Swarm", Blurb = "Swords loop out through the cursor and back, like the Zenith.",
                IconItem = "Zenith", ProjectileName = "EnchantedBeam", Reach = 1.2f, UseTime = 15,
                Projectile = new ProjectileDef { Enabled = true, DamagePercent = 90, Speed = 22f, Lifetime = 34, Hits = 0, Count = 3, Size = 1.1f, Swarm = true },
            },
            new AttackPreset
            {
                Name = "Terra Swing", Blurb = "The Terra Blade's swing arc, dealing damage.",
                IconItem = "TerraBlade", ProjectileName = "TerraBlade2", Reach = 1f, UseTime = 22,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 1f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Night's Edge Swing", Blurb = "The Night's Edge swing arc, dealing damage.",
                IconItem = "NightsEdge", ProjectileName = "NightsEdge", Reach = 1f, UseTime = 24,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 1f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Excalibur Swing", Blurb = "Excalibur's swing arc, dealing damage.",
                IconItem = "Excalibur", ProjectileName = "Excalibur", Reach = 1f, UseTime = 22,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 1f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "True Excalibur Swing", Blurb = "True Excalibur's big swing arc, dealing damage.",
                IconItem = "TrueExcalibur", ProjectileName = "TrueExcalibur", Reach = 1f, UseTime = 22,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 1f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Horseman's Swing", Blurb = "The Horseman's Blade swing arc, dealing damage.",
                IconItem = "TheHorsemansBlade", ProjectileName = "TheHorsemansBlade", Reach = 1f, UseTime = 22,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 1f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Terra Crescent", Blurb = "The 1.4.4 Terra Blade's big spinning crescent shot.",
                IconItem = "TerraBlade", ProjectileName = "TerraBlade2Shot", Reach = 1f, UseTime = 22,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 12f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "True Night Crescent", Blurb = "The True Night's Edge's crescent shot.",
                IconItem = "TrueNightsEdge", ProjectileName = "TrueNightsEdge", Reach = 1f, UseTime = 24,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 11f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Terra Wave", Blurb = "A huge streaked green wave that cuts through everything.",
                IconItem = "TerraBlade", ProjectileName = "TerraBeam", Reach = 1.3f, UseTime = 22,
                Projectile = new ProjectileDef { Enabled = true, DamagePercent = 110, Speed = 15f, Lifetime = 60, Hits = 0, Size = 1.8f,
                    Slash = true, SlashStyle = S_TailA, SlashR1 = 220, SlashG1 = 255, SlashB1 = 170, SlashR2 = 30, SlashG2 = 210, SlashB2 = 170,
                    Look = new ProjectileLook { Trail = true, TrailLength = 10, LaunchFlash = F_Glow, EndFlash = F_Burst } },
            },
            new AttackPreset
            {
                Name = "Night Crescents", Blurb = "A fan of three smoky violet crescents.",
                IconItem = "NightsEdge", ProjectileName = "NightBeam", Reach = 1.2f, UseTime = 24,
                Projectile = new ProjectileDef { Enabled = true, DamagePercent = 70, Speed = 13f, Lifetime = 70, Hits = 3, Count = 3, Spread = 28f, Size = 1.2f,
                    Slash = true, SlashStyle = S_Smoke, SlashR1 = 240, SlashG1 = 200, SlashB1 = 255, SlashR2 = 110, SlashG2 = 30, SlashB2 = 190,
                    Look = new ProjectileLook { Trail = true, TrailLength = 8, EndFlash = F_Sparkle } },
            },
            new AttackPreset
            {
                Name = "Storm Edge", Blurb = "A crackling lightning wave with a star flash on launch.",
                IconItem = "MonkStaffT3", ProjectileName = "EnchantedBeam", Reach = 1.2f, UseTime = 20,
                Projectile = new ProjectileDef { Enabled = true, DamagePercent = 95, Speed = 19f, Lifetime = 45, Hits = 0, Size = 1.4f,
                    Slash = true, SlashStyle = S_Lightning, SlashR1 = 235, SlashG1 = 245, SlashB1 = 255, SlashR2 = 60, SlashG2 = 130, SlashB2 = 255,
                    Look = new ProjectileLook { Trail = true, TrailLength = 6, LaunchFlash = F_Star, EndFlash = F_Glow } },
            },
            new AttackPreset
            {
                Name = "Comet Strike", Blurb = "A pink comet crashes down and explodes.",
                IconItem = "StarWrath", ProjectileName = "StarWrath", Reach = 1.1f, UseTime = 30,
                Projectile = new ProjectileDef { Enabled = true, DamagePercent = 120, Speed = 18f, Lifetime = 120, Hits = 1, Size = 1.3f, FromSky = true, Spin = true,
                    Look = new ProjectileLook { Trail = true, TrailLength = 20, ColorMode = Custom, R = 255, G = 120, B = 220, Glow = true, ExplodeRadius = 90 } },
            },
            new AttackPreset
            {
                Name = "Spirit Bolt", Blurb = "Ghostly wisps that pass through walls and seek enemies.",
                IconItem = "SpectreStaff", ProjectileName = "SpectreWrath", Reach = 1f, UseTime = 22,
                Projectile = new ProjectileDef { Enabled = true, DamagePercent = 75, Speed = 10f, Lifetime = 150, Hits = 2, Count = 2, Spread = 20f, Homing = true, PassWalls = true, Spin = true,
                    Look = new ProjectileLook { Trail = true, TrailLength = 18, ColorMode = Custom, R = 130, G = 230, B = 255, Glow = true, EndFlash = F_Glow } },
            },
            new AttackPreset
            {
                Name = "Fireball", Blurb = "An arcing fireball that explodes on impact.",
                IconItem = "FlowerofFire", ProjectileName = "BallofFire", Reach = 1f, UseTime = 26,
                Projectile = new ProjectileDef { Enabled = true, DamagePercent = 100, Speed = 11f, Lifetime = 90, Hits = 1, Gravity = 0.08f, Spin = true,
                    Look = new ProjectileLook { Trail = true, TrailLength = 14, ColorMode = Custom, R = 255, G = 140, B = 40, Glow = true, ExplodeRadius = 64 } },
            },

            // ---- Page 2: things the sword fires or throws. Most use Real AI: the actual vanilla projectile. ----
            new AttackPreset
            {
                Name = "Boomerang Blade", Blurb = "A spinning blade that flies out and comes back to you.",
                IconItem = "EnchantedBoomerang", ProjectileName = "EnchantedBoomerang", Reach = 1f, UseTime = 26,
                Projectile = new ProjectileDef { Enabled = true, DamagePercent = 90, Speed = 13f, Lifetime = 50, Hits = 0, Size = 1.1f, Spin = true, Returns = true,
                    Look = new ProjectileLook { Trail = true, TrailLength = 10, Glow = true } },
            },
            new AttackPreset
            {
                Name = "Light Disc", Blurb = "A real Light Disc that bounces and returns.",
                IconItem = "LightDisc", ProjectileName = "LightDisc", Reach = 1f, UseTime = 15,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 13f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Flamarang", Blurb = "A real flaming boomerang.",
                IconItem = "Flamarang", ProjectileName = "Flamarang", Reach = 1f, UseTime = 15,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 11f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Paladin's Hammer", Blurb = "The real Paladin's Hammer.",
                IconItem = "PaladinsHammer", ProjectileName = "PaladinsHammerFriendly", Reach = 1f, UseTime = 15,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 14f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Light Beam", Blurb = "True Excalibur's real Light Beam.",
                IconItem = "TrueExcalibur", ProjectileName = "LightBeam", Reach = 1f, UseTime = 22,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 11f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Enchanted Beam", Blurb = "The real Enchanted Sword beam.",
                IconItem = "EnchantedSword", ProjectileName = "EnchantedBeam", Reach = 1f, UseTime = 22,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 9.5f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Influx Waver", Blurb = "The real Influx Waver blade.",
                IconItem = "InfluxWaver", ProjectileName = "InfluxWaver", Reach = 1f, UseTime = 20,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 11f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Star Wrath", Blurb = "Real Star Wrath stars rain on the cursor.",
                IconItem = "StarWrath", ProjectileName = "StarWrath", Reach = 1f, UseTime = 20,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 60, Speed = 12f, Count = 3, FromSky = true },
            },
            new AttackPreset
            {
                Name = "Starfury", Blurb = "A real Starfury star falls on the cursor.",
                IconItem = "Starfury", ProjectileName = "Starfury", Reach = 1f, UseTime = 20,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 12f, Count = 1, FromSky = true },
            },
            new AttackPreset
            {
                Name = "Meowmere", Blurb = "Real bouncing Meowmere cats.",
                IconItem = "Meowmere", ProjectileName = "Meowmere", Reach = 1f, UseTime = 16,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 12f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Death Sickle", Blurb = "The real Death Sickle.",
                IconItem = "DeathSickle", ProjectileName = "DeathSickle", Reach = 1f, UseTime = 25,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 9f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Ice Sickle", Blurb = "The real Ice Sickle.",
                IconItem = "IceSickle", ProjectileName = "IceSickle", Reach = 1f, UseTime = 25,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 9f, Count = 1 },
            },
            new AttackPreset
            {
                Name = "Vampire Knives", Blurb = "A fan of real life-stealing knives.",
                IconItem = "VampireKnives", ProjectileName = "VampireKnife", Reach = 1f, UseTime = 16,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 50, Speed = 12f, Count = 4, Spread = 20f },
            },
            new AttackPreset
            {
                Name = "Frostbrand", Blurb = "Real Frostbrand ice bolts.",
                IconItem = "Frostbrand", ProjectileName = "FrostBoltSword", Reach = 1f, UseTime = 22,
                Projectile = new ProjectileDef { Enabled = true, UseVanillaAI = true, DamagePercent = 100, Speed = 9f, Count = 1 },
            },
        };
    }
}
