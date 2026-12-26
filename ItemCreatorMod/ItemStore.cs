using System;
using System.IO;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Terraria;

namespace ItemCreatorMod
{
    /// <summary>
    /// Holds every player-made item definition and saves them to disk.
    /// The mod pre-registers MaxSlots generic items; each slot is filled by a definition,
    /// which is how items can be created at runtime without reloading mods.
    /// </summary>
    public static class ItemStore
    {
        /// <summary>
        /// How many items can be created. Terraria needs every item registered while the game loads, so
        /// this is a fixed pool rather than truly unlimited. Raising it is safe for existing saves
        /// (items are saved by slot number); each extra slot costs only a little load time and memory.
        /// </summary>
        public const int MaxSlots = 1000;

        public static ItemDefinition[] Slots = new ItemDefinition[MaxSlots];

        /// <summary>The real item type ID of each slot, filled in as items register.</summary>
        public static int[] Types = new int[MaxSlots];

        /// <summary>
        /// Pixel size of each slot's custom sprite (after trimming), or Point.Zero if the slot
        /// uses a vanilla sprite. The item hitbox must match this or swings look detached.
        /// </summary>
        public static Point[] SpriteSizes = new Point[MaxSlots];

        /// <summary>True once a slot's custom PNG has actually been loaded this session.</summary>
        public static bool[] SpriteLoaded = new bool[MaxSlots];

        /// <summary>How many automatic retries a slot's custom sprite has had.</summary>
        public static int[] SpriteAttempts = new int[MaxSlots];

        /// <summary>Whether the player has already been told in chat that this slot's sprite failed to load.</summary>
        public static bool[] SpriteErrorShown = new bool[MaxSlots];

        /// <summary>Bumped on every save so existing items in inventories know to refresh.</summary>
        public static int Version;

        public static string Folder => Path.Combine(Main.SavePath, "ItemCreator");
        static string FilePath => Path.Combine(Folder, "items.json");

        public static void Load()
        {
            Slots = new ItemDefinition[MaxSlots];
            try
            {
                if (File.Exists(FilePath))
                {
                    var loaded = JsonConvert.DeserializeObject<ItemDefinition[]>(File.ReadAllText(FilePath));
                    if (loaded != null)
                        for (int i = 0; i < Math.Min(loaded.Length, MaxSlots); i++)
                            Slots[i] = loaded[i];
                }
            }
            catch (Exception e)
            {
                ItemCreatorMod.Instance?.Logger.Error("Could not read items.json: " + e.Message);
            }

            PackStore.Load();   // needs the items loaded first
            MigrateSprites();
            Version++;
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(Slots, Formatting.Indented));
            }
            catch (Exception e)
            {
                ItemCreatorMod.Instance?.Logger.Error("Could not save items.json: " + e.Message);
            }
            Version++;
        }

        public static string SpritesFolder => Path.Combine(Folder, "Sprites");

        /// <summary>
        /// Copies a sprite file into the mod's own Sprites folder and returns the new path, so an item keeps its
        /// sprite even if the original file is later moved or deleted. Files already in that folder are left alone.
        /// If anything goes wrong the original path is returned unchanged.
        /// </summary>
        public static string StoreSpriteCopy(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return path;

            try
            {
                string full = Path.GetFullPath(path);
                string folder = Path.GetFullPath(SpritesFolder);
                if (full.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    return path;

                Directory.CreateDirectory(folder);
                string target = Path.Combine(folder, $"upload_{Guid.NewGuid():N}{Path.GetExtension(full)}");
                File.Copy(full, target);
                return target;
            }
            catch (Exception e)
            {
                ItemCreatorMod.Instance?.Logger.Error("Could not copy sprite into the mod folder: " + e.Message);
                return path;
            }
        }

        /// <summary>Gives items made before this existed their own copy of their sprite file.</summary>
        static void MigrateSprites()
        {
            bool changed = false;
            foreach (ItemDefinition def in Slots)
            {
                if (def?.Projectile != null && !string.IsNullOrWhiteSpace(def.Projectile.CustomSpritePath))
                {
                    string storedProj = StoreSpriteCopy(def.Projectile.CustomSpritePath);
                    if (storedProj != def.Projectile.CustomSpritePath)
                    {
                        def.Projectile.CustomSpritePath = storedProj;
                        changed = true;
                    }
                }

                if (def == null || string.IsNullOrWhiteSpace(def.CustomSpritePath))
                    continue;

                string stored = StoreSpriteCopy(def.CustomSpritePath);
                if (stored != def.CustomSpritePath)
                {
                    def.CustomSpritePath = stored;
                    changed = true;
                }
            }

            if (changed)
                Save();
        }

        public static int FirstFreeSlot()
        {
            for (int i = 0; i < MaxSlots; i++)
                if (Slots[i] == null)
                    return i;
            return -1;
        }
    }
}
