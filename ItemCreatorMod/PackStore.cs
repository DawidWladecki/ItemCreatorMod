using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ItemCreatorMod
{
    /// <summary>A named group of created items that can be switched on or off together.</summary>
    public class PackInfo
    {
        public string Name { get; set; } = "Default";
        public bool Active { get; set; } = true;

        /// <summary>For a pack installed from a published preset mod: "ModName/file.json", otherwise empty.</summary>
        public string Source { get; set; } = "";
    }

    /// <summary>One item inside an exported pack file. The sprite is embedded so the file works on any computer.</summary>
    public class PackItem
    {
        public ItemDefinition Item { get; set; }
        public string SpriteBase64 { get; set; } = "";
        public string ProjectileSpriteBase64 { get; set; } = "";

        /// <summary>Custom swarm sword sprites, one per entry in Projectile.SwarmBlades ("" where the blade has none).</summary>
        public List<string> SwarmSpritesBase64 { get; set; } = new List<string>();
    }

    /// <summary>The shareable pack file written by Export and read by Import.</summary>
    public class PackFile
    {
        public int FormatVersion { get; set; } = 1;
        public string PackName { get; set; } = "";
        public string Author { get; set; } = "";
        public string Description { get; set; } = "";
        public List<PackItem> Items { get; set; } = new List<PackItem>();
    }

    /// <summary>
    /// Pack bookkeeping: which packs exist, which are switched on, and importing/exporting pack files.
    /// An item in a pack that is switched off stays reserved in its slot but is inert (no use, no recipe,
    /// no boss drops), so nothing is lost and switching the pack back on restores it exactly.
    /// </summary>
    public static class PackStore
    {
        public const string DefaultPack = "Default";
        public const int MaxNameLength = 24;
        const int MaxEmbeddedSpriteBytes = 8 * 1024 * 1024;

        public static List<PackInfo> Packs = new List<PackInfo> { new PackInfo() };

        /// <summary>The pack shown in the creator window. New and edited items are saved into it.</summary>
        public static string Viewing = DefaultPack;

        static string PacksFile => Path.Combine(ItemStore.Folder, "packs.json");
        public static string ExportFolder => Path.Combine(ItemStore.Folder, "Packs");

        // ---------- loading and saving ----------

        /// <summary>Call after ItemStore has loaded its items.</summary>
        public static void Load()
        {
            Packs = new List<PackInfo>();
            try
            {
                if (File.Exists(PacksFile))
                {
                    var loaded = JsonConvert.DeserializeObject<List<PackInfo>>(File.ReadAllText(PacksFile));
                    if (loaded != null)
                        Packs = loaded.Where(p => p != null).ToList();
                }
            }
            catch (Exception e)
            {
                ItemCreatorMod.Instance?.Logger.Error("Could not read packs.json: " + e.Message);
            }

            EnsureConsistent();
            Viewing = DefaultPack;
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(ItemStore.Folder);
                File.WriteAllText(PacksFile, JsonConvert.SerializeObject(Packs, Formatting.Indented));
            }
            catch (Exception e)
            {
                ItemCreatorMod.Instance?.Logger.Error("Could not save packs.json: " + e.Message);
            }
        }

        /// <summary>Makes sure "Default" exists, names are unique, and every item belongs to a known pack.</summary>
        static void EnsureConsistent()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var clean = new List<PackInfo>();
            foreach (PackInfo p in Packs)
            {
                string n = Sanitize(p.Name);
                if (n.Length == 0 || !seen.Add(n))
                    continue;
                clean.Add(new PackInfo { Name = n, Active = p.Active, Source = p.Source ?? "" });
            }

            if (!seen.Contains(DefaultPack))
                clean.Insert(0, new PackInfo { Name = DefaultPack, Active = true });
            Packs = clean;

            foreach (ItemDefinition def in ItemStore.Slots)
            {
                if (def == null)
                    continue;

                string n = Sanitize(def.Pack);
                if (n.Length == 0)
                    n = DefaultPack;

                PackInfo pack = Find(n);
                if (pack == null)
                {
                    pack = new PackInfo { Name = n, Active = true };
                    Packs.Add(pack);
                }
                def.Pack = pack.Name;
            }
        }

        // ---------- queries ----------

        public static PackInfo Find(string name)
        {
            return Packs.Find(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsActive(string packName)
        {
            PackInfo p = Find(string.IsNullOrWhiteSpace(packName) ? DefaultPack : packName);
            return p == null || p.Active;
        }

        public static bool IsSlotActive(int slot)
        {
            ItemDefinition def = ItemStore.Slots[slot];
            return def != null && IsActive(def.Pack);
        }

        public static bool InPack(ItemDefinition def, string packName)
        {
            return def != null && string.Equals(def.Pack ?? DefaultPack, packName, StringComparison.OrdinalIgnoreCase);
        }

        public static List<int> SlotsIn(string packName)
        {
            var list = new List<int>();
            for (int i = 0; i < ItemStore.MaxSlots; i++)
                if (InPack(ItemStore.Slots[i], packName))
                    list.Add(i);
            return list;
        }

        public static int CountItems(string packName) => SlotsIn(packName).Count;

        // ---------- changing packs ----------

        /// <summary>Letters, digits, spaces, dashes and underscores only (the name becomes a file name).</summary>
        public static string Sanitize(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "";

            var chars = raw.Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_').ToArray();
            string s = new string(chars).Trim();
            while (s.Contains("  "))
                s = s.Replace("  ", " ");
            return s.Length > MaxNameLength ? s.Substring(0, MaxNameLength).Trim() : s;
        }

        /// <summary>Creates a pack. Returns its name, or null with an explanation in error.</summary>
        public static string Create(string raw, out string error)
        {
            error = null;
            string name = Sanitize(raw);
            if (name.Length == 0)
            {
                error = "Type a name for the new pack first (letters, numbers, spaces).";
                return null;
            }
            if (Find(name) != null)
            {
                error = $"A pack called \"{name}\" already exists.";
                return null;
            }

            Packs.Add(new PackInfo { Name = name, Active = true });
            Save();
            return name;
        }

        /// <summary>
        /// Deletes a pack. With deleteItems its items are deleted too; otherwise they move to Default.
        /// Returns how many items were deleted or moved, or -1 if refused.
        /// </summary>
        public static int Delete(string name, bool deleteItems = false)
        {
            PackInfo pack = Find(name);
            if (pack == null || string.Equals(pack.Name, DefaultPack, StringComparison.OrdinalIgnoreCase))
                return -1;

            List<int> slots = SlotsIn(pack.Name);
            foreach (int slot in slots)
            {
                if (deleteItems)
                    ItemStore.Slots[slot] = null;
                else
                    ItemStore.Slots[slot].Pack = DefaultPack;
            }
            if (deleteItems)
                foreach (int slot in slots)
                    LootSystem.SyncRecipe(slot, false);

            Packs.Remove(pack);
            if (string.Equals(Viewing, pack.Name, StringComparison.OrdinalIgnoreCase))
                Viewing = DefaultPack;

            ItemStore.Save();
            Save();
            RefreshAfterChange(slots);
            return slots.Count;
        }

        /// <summary>
        /// Deletes items that are exact copies of an earlier item (same settings and same pictures), for example
        /// after importing the same pack twice. Only items in the given pack are removed; null means any pack.
        /// Returns how many were removed.
        /// </summary>
        public static int RemoveDuplicates(string packName = null)
        {
            var seen = new HashSet<string>();
            var removed = new List<int>();
            for (int slot = 0; slot < ItemStore.MaxSlots; slot++)
            {
                ItemDefinition def = ItemStore.Slots[slot];
                if (def == null) continue;
                string key = DuplicateKey(def);
                if (seen.Add(key)) continue;
                if (packName != null && !InPack(def, packName)) continue;
                ItemStore.Slots[slot] = null;
                removed.Add(slot);
            }
            if (removed.Count == 0) return 0;

            ItemStore.Save();
            foreach (int slot in removed)
                LootSystem.SyncRecipe(slot, false);
            RefreshAfterChange(removed);
            return removed.Count;
        }

        /// <summary>An item's settings with pack and file names left out and each picture replaced by a fingerprint of its contents.</summary>
        static string DuplicateKey(ItemDefinition def)
        {
            var copy = JsonConvert.DeserializeObject<ItemDefinition>(JsonConvert.SerializeObject(def));
            copy.Pack = "";
            copy.CustomSpritePath = Fingerprint(def.CustomSpritePath);
            if (copy.Projectile != null)
            {
                copy.Projectile.CustomSpritePath = Fingerprint(def.Projectile?.CustomSpritePath);
                if (copy.Projectile.SwarmBlades != null)
                    foreach (SwarmBlade blade in copy.Projectile.SwarmBlades)
                        if (blade != null)
                            blade.CustomSpritePath = Fingerprint(blade.CustomSpritePath);
            }
            return JsonConvert.SerializeObject(copy);
        }

        static string Fingerprint(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return "";
                using var sha = System.Security.Cryptography.SHA256.Create();
                return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));
            }
            catch
            {
                return path;
            }
        }

        public static void SetActive(string name, bool active)
        {
            PackInfo pack = Find(name);
            if (pack == null || pack.Active == active)
                return;

            pack.Active = active;
            Save();
            RefreshAfterChange(SlotsIn(pack.Name));
        }

        /// <summary>Makes existing item copies, sprites and the crafting list notice a pack change.</summary>
        static void RefreshAfterChange(IEnumerable<int> slots)
        {
            if (Main.dedServ)
                return;

            foreach (int slot in slots)
                DataItem.RefreshSprite(slot);   // also bumps ItemStore.Version

            ItemStore.Version++;
            Recipe.FindRecipes();
        }

        // ---------- pack files ----------

        /// <summary>Writes a pack to a file in the Packs folder. Returns a message for the player.</summary>
        public static string Export(string packName)
        {
            PackFile file = BuildFile(packName);
            if (file == null)
                return $"\"{packName}\" has no items to export.";

            try
            {
                Directory.CreateDirectory(ExportFolder);
                string fileName = FileNameFor(packName);
                File.WriteAllText(Path.Combine(ExportFolder, fileName), JsonConvert.SerializeObject(file, Formatting.Indented));
                return $"Exported {file.Items.Count} item(s) to Packs/{fileName}. Use \"Open packs folder\" to find it.";
            }
            catch (Exception e)
            {
                return "Could not save the pack file: " + e.Message;
            }
        }

        public static string FileNameFor(string packName) => Sanitize(packName).Replace(' ', '_') + ".json";

        /// <summary>A pack with its sprites embedded, ready to share, or null if it has no items.</summary>
        public static PackFile BuildFile(string packName)
        {
            List<int> slots = SlotsIn(packName);
            if (slots.Count == 0)
                return null;

            var file = new PackFile { PackName = packName };
            foreach (int slot in slots)
            {
                ItemDefinition def = ItemStore.Slots[slot];

                // Copy the definition so the exported version can drop the local file path.
                var copy = JsonConvert.DeserializeObject<ItemDefinition>(JsonConvert.SerializeObject(def));
                var entry = new PackItem { Item = copy };

                string sprite = def.CustomSpritePath;
                if (!string.IsNullOrWhiteSpace(sprite) && File.Exists(sprite))
                {
                    try
                    {
                        byte[] bytes = File.ReadAllBytes(sprite);
                        if (bytes.Length <= MaxEmbeddedSpriteBytes)
                            entry.SpriteBase64 = Convert.ToBase64String(bytes);
                    }
                    catch (Exception e)
                    {
                        ItemCreatorMod.Instance?.Logger.Warn("Could not embed sprite for " + def.Name + ": " + e.Message);
                    }
                }
                copy.CustomSpritePath = "";

                string projSprite = def.Projectile?.CustomSpritePath;
                if (!string.IsNullOrWhiteSpace(projSprite) && File.Exists(projSprite))
                {
                    try
                    {
                        byte[] bytes = File.ReadAllBytes(projSprite);
                        if (bytes.Length <= MaxEmbeddedSpriteBytes)
                            entry.ProjectileSpriteBase64 = Convert.ToBase64String(bytes);
                    }
                    catch (Exception e)
                    {
                        ItemCreatorMod.Instance?.Logger.Warn("Could not embed projectile sprite for " + def.Name + ": " + e.Message);
                    }
                }
                if (copy.Projectile != null)
                    copy.Projectile.CustomSpritePath = "";

                // Swarm swords with custom sprites: embed each picture, drop the local path.
                if (copy.Projectile?.SwarmBlades != null)
                {
                    foreach (SwarmBlade blade in copy.Projectile.SwarmBlades)
                    {
                        string data = "";
                        string bladePath = blade?.CustomSpritePath;
                        if (!string.IsNullOrWhiteSpace(bladePath) && File.Exists(bladePath))
                        {
                            try
                            {
                                byte[] bytes = File.ReadAllBytes(bladePath);
                                if (bytes.Length <= MaxEmbeddedSpriteBytes)
                                    data = Convert.ToBase64String(bytes);
                            }
                            catch (Exception e)
                            {
                                ItemCreatorMod.Instance?.Logger.Warn("Could not embed a swarm sword sprite for " + def.Name + ": " + e.Message);
                            }
                        }
                        entry.SwarmSpritesBase64.Add(data);
                        if (blade != null)
                            blade.CustomSpritePath = "";
                    }
                }
                file.Items.Add(entry);
            }
            return file;
        }

        /// <summary>Reads a pack file into a new pack. Returns the new pack's name, or null (see message).</summary>
        public static string Import(string path, out string message)
        {
            PackFile file;
            try
            {
                var token = Newtonsoft.Json.Linq.JToken.Parse(File.ReadAllText(path));
                if (token is Newtonsoft.Json.Linq.JArray)
                {
                    // Item Creator's own save files (items.json, packs.json) are lists, not packs.
                    message = "That's one of Item Creator's save files, not a pack. Press Export on a pack first, then import the file it makes (in the \"Packs\" folder).";
                    return null;
                }
                else
                {
                    file = token.ToObject<PackFile>();
                }
            }
            catch (Exception)
            {
                message = "That file isn't an item pack. Pick a .json file made with Export (they're in the \"Packs\" folder).";
                return null;
            }
            return ImportFile(file, Path.GetFileNameWithoutExtension(path), out message);
        }

        /// <summary>
        /// Adds a pack's items as a new pack (or, with replaceName, into that existing pack). quiet skips the sprite
        /// and crafting refresh, for use while the game is still loading. Returns the pack's name, or null.
        /// </summary>
        public static string ImportFile(PackFile file, string fallbackName, out string message, string source = "", string replaceName = null, bool quiet = false)
        {
            if (file?.Items == null || file.Items.Count == 0)
            {
                message = "That pack file has no items in it.";
                return null;
            }

            string baseName = Sanitize(file.PackName);
            if (baseName.Length == 0)
                baseName = Sanitize(fallbackName ?? "");
            if (baseName.Length == 0)
                baseName = "Imported";

            PackInfo replacing = replaceName != null ? Find(replaceName) : null;
            string name = replacing?.Name ?? baseName;
            for (int n = 2; replacing == null && Find(name) != null; n++)
            {
                string suffix = " " + n;
                string trimmed = baseName.Length + suffix.Length > MaxNameLength
                    ? baseName.Substring(0, MaxNameLength - suffix.Length).Trim()
                    : baseName;
                name = trimmed + suffix;
            }

            // Updating a pack: its old items make way for the new ones (usually landing in the same slots).
            var freed = new List<int>();
            if (replacing != null)
            {
                foreach (int old in SlotsIn(replacing.Name))
                {
                    ItemStore.Slots[old] = null;
                    freed.Add(old);
                }
            }

            string spriteFolder = Path.Combine(ItemStore.Folder, "Sprites");
            var slots = new List<int>();
            int skipped = 0;

            foreach (PackItem entry in file.Items)
            {
                if (entry?.Item == null)
                    continue;

                int slot = ItemStore.FirstFreeSlot();
                if (slot < 0)
                {
                    skipped++;
                    continue;
                }

                ItemDefinition def = entry.Item;
                ClampImported(def);
                def.Pack = name;

                // Only the embedded sprite is trusted. A file path from someone else's computer is meaningless here.
                def.CustomSpritePath = "";
                if (!string.IsNullOrEmpty(entry.SpriteBase64) && entry.SpriteBase64.Length < MaxEmbeddedSpriteBytes * 2)
                {
                    try
                    {
                        Directory.CreateDirectory(spriteFolder);
                        string spritePath = Path.Combine(spriteFolder, $"imported_{Guid.NewGuid():N}.png");
                        File.WriteAllBytes(spritePath, Convert.FromBase64String(entry.SpriteBase64));
                        def.CustomSpritePath = spritePath;
                    }
                    catch
                    {
                        def.CustomSpritePath = "";
                    }
                }

                if (def.Projectile != null && !string.IsNullOrEmpty(entry.ProjectileSpriteBase64)
                    && entry.ProjectileSpriteBase64.Length < MaxEmbeddedSpriteBytes * 2)
                {
                    try
                    {
                        Directory.CreateDirectory(spriteFolder);
                        string projPath = Path.Combine(spriteFolder, $"imported_{Guid.NewGuid():N}.png");
                        File.WriteAllBytes(projPath, Convert.FromBase64String(entry.ProjectileSpriteBase64));
                        def.Projectile.CustomSpritePath = projPath;
                    }
                    catch
                    {
                        def.Projectile.CustomSpritePath = "";
                    }
                }

                // Swarm swords: only embedded pictures are trusted, never paths from another computer.
                if (def.Projectile?.SwarmBlades != null)
                {
                    for (int b = 0; b < def.Projectile.SwarmBlades.Count; b++)
                    {
                        SwarmBlade blade = def.Projectile.SwarmBlades[b];
                        if (blade == null) continue;
                        blade.CustomSpritePath = "";
                        string data = entry.SwarmSpritesBase64 != null && b < entry.SwarmSpritesBase64.Count ? entry.SwarmSpritesBase64[b] : "";
                        if (string.IsNullOrEmpty(data) || data.Length >= MaxEmbeddedSpriteBytes * 2) continue;
                        try
                        {
                            Directory.CreateDirectory(spriteFolder);
                            string bladePath = Path.Combine(spriteFolder, $"imported_{Guid.NewGuid():N}.png");
                            File.WriteAllBytes(bladePath, Convert.FromBase64String(data));
                            blade.CustomSpritePath = bladePath;
                        }
                        catch
                        {
                            blade.CustomSpritePath = "";
                        }
                    }
                }

                ItemStore.Slots[slot] = def;
                slots.Add(slot);
            }

            if (slots.Count == 0 && replacing == null)
            {
                message = "No free item slots, so nothing was imported.";
                return null;
            }

            if (replacing == null)
                Packs.Add(new PackInfo { Name = name, Active = true, Source = source ?? "" });
            ItemStore.Save();
            Save();

            if (!quiet)
            {
                foreach (int slot in slots.Union(freed))
                    LootSystem.SyncRecipe(slot, false);
                RefreshAfterChange(slots.Union(freed));
            }

            message = $"Imported {slots.Count} item(s) into \"{name}\"." + (skipped > 0 ? $" {skipped} skipped: out of free slots." : "");
            return name;
        }

        /// <summary>Pack files can come from anyone, so keep every value inside the ranges the creator itself allows.</summary>
        static void ClampImported(ItemDefinition d)
        {
            d.Name = string.IsNullOrWhiteSpace(d.Name) ? "Imported Item" : Trunc(d.Name.Trim(), 30);
            d.Tooltip = Trunc(d.Tooltip ?? "", 200);
            d.Kind = ItemKinds.Normalise(d.Kind);

            ArmorDef ar = d.Armor ?? (d.Armor = new ArmorDef());
            ar.Defense = Math.Clamp(ar.Defense, 0, 999);
            if (ar.LookItemId < 0 || ar.LookItemId >= ItemID.Count) ar.LookItemId = 0;
            ar.SetName = Trunc(ar.SetName ?? "", 40);
            ar.SetBonusText = Trunc(ar.SetBonusText ?? "", 200);
            ar.Bonuses = CleanBonuses(ar.Bonuses);
            ar.SetBonuses = CleanBonuses(ar.SetBonuses);
            if (ar.CopyItemId < 0 || ar.CopyItemId >= ItemID.Count) ar.CopyItemId = 0;
            ar.CopyItemKey = Trunc(ar.CopyItemKey ?? "", 100);
            d.Damage = Math.Clamp(d.Damage, 0, 9999);
            d.UseTime = Math.Clamp(d.UseTime, 1, 200);
            d.Knockback = Math.Clamp(d.Knockback, 0f, 100f);
            d.CritChance = Math.Clamp(d.CritChance, 0, 100);
            d.Rarity = Math.Clamp(d.Rarity, 0, 11);
            d.Value = Math.Clamp(d.Value, 0, 100000000);
            d.TextureItemId = Math.Clamp(d.TextureItemId, 1, ItemID.Count - 1);
            d.Scale = Math.Clamp(d.Scale, 0.01f, 10f);
            d.SoundName = SoundCatalog.TryGet(d.SoundName, out _) ? d.SoundName.Trim() : SoundCatalog.DefaultName;
            d.Reach = Math.Clamp(d.Reach, 0.25f, 4f);

            ProjectileDef p = d.Projectile ?? (d.Projectile = new ProjectileDef());
            p.DamagePercent = Math.Clamp(p.DamagePercent, 1, 1000);
            p.Speed = Math.Clamp(p.Speed, 1f, 40f);
            p.Lifetime = Math.Clamp(p.Lifetime, 5, 1200);
            p.Hits = Math.Clamp(p.Hits, 0, 100);
            p.Gravity = Math.Clamp(p.Gravity, 0f, 1f);
            p.Bounces = Math.Clamp(p.Bounces, 0, 20);
            p.Count = Math.Clamp(p.Count, 1, 8);
            p.Spread = Math.Clamp(p.Spread, 0f, 120f);
            p.Size = Math.Clamp(p.Size, 0.25f, 4f);
            p.SpriteAngle = Math.Clamp(p.SpriteAngle, 0f, 360f);
            p.SlashR1 = Math.Clamp(p.SlashR1, 0, 255);
            p.SlashG1 = Math.Clamp(p.SlashG1, 0, 255);
            p.SlashB1 = Math.Clamp(p.SlashB1, 0, 255);
            p.SlashR2 = Math.Clamp(p.SlashR2, 0, 255);
            p.SlashG2 = Math.Clamp(p.SlashG2, 0, 255);
            p.SlashB2 = Math.Clamp(p.SlashB2, 0, 255);
            p.SlashStyle = Math.Clamp(p.SlashStyle, 0, VfxArcLayer.StyleCount - 1);
            p.SpriteId = Math.Clamp(p.SpriteId, 1, ProjectileID.Count - 1);
            p.CustomSpriteMax = Math.Clamp(p.CustomSpriteMax, 8, 512);
            ProjectileLook lk = p.Look ?? (p.Look = new ProjectileLook());
            lk.TrailLength = Math.Clamp(lk.TrailLength, 2, 30);
            lk.ColorMode = Math.Clamp(lk.ColorMode, 0, 2);
            lk.R = Math.Clamp(lk.R, 0, 255);
            lk.G = Math.Clamp(lk.G, 0, 255);
            lk.B = Math.Clamp(lk.B, 0, 255);
            lk.LaunchFlash = Math.Clamp(lk.LaunchFlash, 0, VfxFlashLayer.FlashCount - 1);
            lk.EndFlash = Math.Clamp(lk.EndFlash, 0, VfxFlashLayer.FlashCount - 1);
            lk.ExplodeRadius = Math.Clamp(lk.ExplodeRadius, 0, 400);
            p.SwarmBlades = (p.SwarmBlades ?? new List<SwarmBlade>())
                .Where(b => b != null)
                .Take(SwarmBladesState.MaxBlades)
                .ToList();
            foreach (SwarmBlade b in p.SwarmBlades)
            {
                b.ItemId = Math.Clamp(b.ItemId, 1, ItemID.Count - 1);
                b.Angle = float.IsFinite(b.Angle) ? ((b.Angle % 360f) + 360f) % 360f : 45f;
                b.Label ??= "";
                b.CustomSpritePath ??= "";
            }
            p.CustomSpritePath = "";

            VfxDef fx = d.Vfx ?? (d.Vfx = new VfxDef());
            fx.DustId = Math.Clamp(fx.DustId, 0, DustID.Count - 1);
            fx.SwingDensity = Math.Clamp(fx.SwingDensity, 0, 10);
            fx.TrailDensity = Math.Clamp(fx.TrailDensity, 0, 10);
            fx.HitBurst = Math.Clamp(fx.HitBurst, 0, 30);
            fx.DustScale = Math.Clamp(fx.DustScale, 0.3f, 3f);
            fx.LightR = Math.Clamp(fx.LightR, 0, 255);
            fx.LightG = Math.Clamp(fx.LightG, 0, 255);
            fx.LightB = Math.Clamp(fx.LightB, 0, 255);
            fx.LightStrength = Math.Clamp(fx.LightStrength, 0, 300);
            fx.ArcR1 = Math.Clamp(fx.ArcR1, 0, 255);
            fx.ArcG1 = Math.Clamp(fx.ArcG1, 0, 255);
            fx.ArcB1 = Math.Clamp(fx.ArcB1, 0, 255);
            fx.ArcR2 = Math.Clamp(fx.ArcR2, 0, 255);
            fx.ArcG2 = Math.Clamp(fx.ArcG2, 0, 255);
            fx.ArcB2 = Math.Clamp(fx.ArcB2, 0, 255);
            fx.ArcLength = Math.Clamp(fx.ArcLength, 4, 30);
            fx.ArcThickness = Math.Clamp(fx.ArcThickness, 10, 100);
            fx.ArcStyle = Math.Clamp(fx.ArcStyle, 0, VfxArcLayer.StyleCount - 1);
            fx.HitFlash = Math.Clamp(fx.HitFlash, 0, VfxFlashLayer.FlashCount - 1);
            fx.HitFlashSize = Math.Clamp(fx.HitFlashSize, 25, 300);
            fx.SwingEffect = Math.Clamp(fx.SwingEffect, 0, VanillaFx.SwingNames.Length - 1);
            fx.HitSparkle = Math.Clamp(fx.HitSparkle, 0, VanillaFx.Sparkles.Length - 1);

            d.RecipeIngredients = (d.RecipeIngredients ?? new List<RecipeIngredient>())
                .Where(i => i != null && i.ItemId > 0 && i.ItemId < ItemID.Count)
                .Take(10)
                .ToList();
            foreach (RecipeIngredient i in d.RecipeIngredients)
                i.Stack = Math.Clamp(i.Stack, 1, 9999);

            if (d.RecipeTileId < -1 || d.RecipeTileId >= TileLoader.TileCount)
                d.RecipeTileId = TileID.WorkBenches;

            d.NpcDrops = (d.NpcDrops ?? new List<NpcDrop>())
                .Where(n => n != null)
                .Take(10)
                .ToList();
            foreach (NpcDrop n in d.NpcDrops)
            {
                n.Chance = Math.Clamp(n.Chance, 0f, 1f);
                n.NpcKey = Trunc(n.NpcKey ?? "", 100);
                if (n.NpcId < -1)
                    n.NpcId = 0;
            }

            d.ShopEntries = (d.ShopEntries ?? new List<ShopEntry>())
                .Where(n => n != null)
                .Take(10)
                .ToList();
            foreach (ShopEntry n in d.ShopEntries)
            {
                n.NpcKey = Trunc(n.NpcKey ?? "", 100);
                if (n.NpcId < 0)
                    n.NpcId = 0;   // "any boss" makes no sense for a shop
                n.Price = Math.Clamp(n.Price, 0, 999_999_999);
                n.Condition = Math.Clamp(n.Condition, 0, ShopConditions.Names.Length - 1);
            }
        }

        static string Trunc(string s, int max) => s.Length <= max ? s : s.Substring(0, max);

        static List<StatBonus> CleanBonuses(List<StatBonus> list)
        {
            var clean = (list ?? new List<StatBonus>()).Where(b => b != null).Take(ArmorStats.MaxPerList).ToList();
            foreach (StatBonus b in clean)
            {
                b.Stat = Math.Clamp(b.Stat, 0, ArmorStats.Count - 1);
                b.Amount = float.IsFinite(b.Amount) ? Math.Clamp(b.Amount, -1000f, 1000f) : 0f;
            }
            return clean;
        }
    }
}
