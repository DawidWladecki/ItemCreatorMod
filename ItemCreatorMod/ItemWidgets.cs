using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace ItemCreatorMod
{
    /// <summary>Drawing helpers for item and NPC icons.</summary>
    public static class IconDraw
    {
        /// <summary>Draws a vanilla item's sprite centred on a point, shrunk to fit maxSize.</summary>
        public static void Item(SpriteBatch sb, int id, Vector2 center, float maxSize)
        {
            if (id <= 0 || id >= ItemLoader.ItemCount || id >= TextureAssets.Item.Length)
                return;

            Main.instance.LoadItem(id);
            Texture2D tex = TextureAssets.Item[id].Value;
            Rectangle frame = Main.itemAnimations[id] != null ? Main.itemAnimations[id].GetFrame(tex) : tex.Frame();
            float scale = Math.Min(1f, maxSize / Math.Max(frame.Width, frame.Height));
            sb.Draw(tex, center, frame, Color.White, 0f, new Vector2(frame.Width, frame.Height) / 2f, scale, SpriteEffects.None, 0f);
        }

        /// <summary>
        /// Draws a boss/NPC icon: the boss map-head icon when the game has one, otherwise the NPC's
        /// first animation frame. npcId -1 draws the "Any boss" marker.
        /// </summary>
        public static void Npc(SpriteBatch sb, int npcId, Vector2 center, float maxSize)
        {
            if (npcId < 0)
            {
                Utils.DrawBorderString(sb, "Any", center, Color.Gold, 1f, 0.5f, 0.5f);
                return;
            }

            if (npcId == 0 || npcId >= NPCLoader.NPCCount)
                return;

            Texture2D tex = null;
            Rectangle frame = Rectangle.Empty;

            int[] heads = NPCID.Sets.BossHeadTextures;
            if (npcId < heads.Length && heads[npcId] >= 0 && heads[npcId] < TextureAssets.NpcHeadBoss.Length)
            {
                var asset = TextureAssets.NpcHeadBoss[heads[npcId]];
                if (asset != null)
                {
                    tex = asset.Value;
                    frame = new Rectangle(0, 0, tex.Width, tex.Height);
                }
            }

            if (tex == null)
            {
                Main.instance.LoadNPC(npcId);
                tex = TextureAssets.Npc[npcId].Value;
                int frames = Math.Max(1, Main.npcFrameCount[npcId]);
                frame = new Rectangle(0, 0, tex.Width, tex.Height / frames);
            }

            float scale = Math.Min(2f, maxSize / Math.Max(frame.Width, frame.Height));
            sb.Draw(tex, center, frame, Color.White, 0f, new Vector2(frame.Width, frame.Height) / 2f, scale, SpriteEffects.None, 0f);
        }

        public static void Outline(SpriteBatch sb, Rectangle r, Color c, int t = 2)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            sb.Draw(px, new Rectangle(r.X, r.Y, r.Width, t), c);
            sb.Draw(px, new Rectangle(r.X, r.Bottom - t, r.Width, t), c);
            sb.Draw(px, new Rectangle(r.X, r.Y, t, r.Height), c);
            sb.Draw(px, new Rectangle(r.Right - t, r.Y, t, r.Height), c);
        }
    }

    /// <summary>Searchable list of vanilla items.</summary>
    public static class ItemCatalog
    {
        static List<int> ids;
        static readonly string[] lowerNames = new string[ItemID.Count];

        static void Build()
        {
            if (ids != null)
                return;

            ids = new List<int>();
            for (int id = 1; id < ItemID.Count; id++)
            {
                string name = Terraria.Lang.GetItemNameValue(id);
                if (string.IsNullOrWhiteSpace(name))
                    continue;
                if (ItemID.Sets.Deprecated[id])
                    continue;

                ids.Add(id);
                lowerNames[id] = name.ToLowerInvariant();
            }
        }

        /// <summary>Items whose name starts with the query come first, then names containing it. A number matches that item ID.</summary>
        public static List<int> Search(string query)
        {
            Build();
            query = (query ?? "").Trim().ToLowerInvariant();
            if (query.Length == 0)
                return new List<int>(ids);

            bool numeric = int.TryParse(query, out int queryId);
            var starts = new List<int>();
            var contains = new List<int>();

            foreach (int id in ids)
            {
                string n = lowerNames[id];
                if (n.StartsWith(query))
                    starts.Add(id);
                else if (n.Contains(query) || (numeric && id == queryId))
                    contains.Add(id);
            }

            starts.AddRange(contains);
            return starts;
        }
    }

    /// <summary>A paged grid of item icons. Click one to select it; hover for its name.</summary>
    public class ItemPickerGrid : UIElement
    {
        public const int Cols = 8;
        public const int Rows = 5;
        public const int Cell = 52;
        const int PerPage = Cols * Rows;

        public List<int> Items = new List<int>();
        public int Page;
        public int Selected;
        public Action<int> OnSelect;

        public int PageCount => Math.Max(1, (Items.Count + PerPage - 1) / PerPage);

        public ItemPickerGrid()
        {
            Width.Set(Cols * Cell, 0);
            Height.Set(Rows * Cell, 0);
        }

        public void SetItems(List<int> items)
        {
            Items = items;
            Page = 0;
        }

        public void ChangePage(int delta) => Page = Math.Clamp(Page + delta, 0, PageCount - 1);

        int IndexAt(Vector2 mouse)
        {
            CalculatedStyle d = GetDimensions();
            if (mouse.X < d.X || mouse.Y < d.Y)
                return -1;

            int cx = (int)((mouse.X - d.X) / Cell);
            int cy = (int)((mouse.Y - d.Y) / Cell);
            if (cx >= Cols || cy >= Rows)
                return -1;

            int idx = Page * PerPage + cy * Cols + cx;
            return idx < Items.Count ? idx : -1;
        }

        public override void LeftClick(UIMouseEvent evt)
        {
            base.LeftClick(evt);

            int i = IndexAt(Main.MouseScreen);
            if (i < 0)
                return;

            SoundEngine.PlaySound(SoundID.MenuTick);
            Selected = Items[i];
            OnSelect?.Invoke(Selected);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            CalculatedStyle d = GetDimensions();
            int hover = IndexAt(Main.MouseScreen);

            for (int slot = 0; slot < PerPage; slot++)
            {
                int idx = Page * PerPage + slot;
                if (idx >= Items.Count)
                    break;

                int id = Items[idx];
                var r = new Rectangle((int)d.X + (slot % Cols) * Cell + 2, (int)d.Y + (slot / Cols) * Cell + 2, Cell - 4, Cell - 4);

                Color bg = id == Selected ? new Color(120, 100, 40) : idx == hover ? new Color(70, 90, 160) : new Color(35, 48, 100);
                spriteBatch.Draw(px, r, bg * 0.95f);
                if (id == Selected)
                    IconDraw.Outline(spriteBatch, r, Color.Gold);

                IconDraw.Item(spriteBatch, id, r.Center.ToVector2(), 38f);
            }

            if (hover >= 0)
                Main.hoverItemName = Terraria.Lang.GetItemNameValue(Items[hover]);
        }
    }

    /// <summary>Small fixed icon for an item (used in lists).</summary>
    public class ItemIconElement : UIElement
    {
        public int Id;
        readonly float size;

        public ItemIconElement(int id, float size)
        {
            Id = id;
            this.size = size;
            Width.Set(size, 0);
            Height.Set(size, 0);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            IconDraw.Item(spriteBatch, Id, GetDimensions().Center(), size);
        }
    }

    /// <summary>Small fixed icon for a boss/NPC (used in lists).</summary>
    public class NpcIconElement : UIElement
    {
        readonly int npcId;
        readonly float size;

        public NpcIconElement(int npcId, float size)
        {
            this.npcId = npcId;
            this.size = size;
            Width.Set(size, 0);
            Height.Set(size, 0);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            IconDraw.Npc(spriteBatch, npcId, GetDimensions().Center(), size);
        }
    }

    /// <summary>One pickable target in the boss grid.</summary>
    public class BossEntry
    {
        /// <summary>NPC type this session, or -1 for "any boss". Modded types change between mod setups.</summary>
        public int Type;

        /// <summary>"ModName/NpcName" for a modded NPC, otherwise empty. This is what gets saved.</summary>
        public string Key = "";

        /// <summary>"Vanilla" or the internal name of the mod that adds the NPC.</summary>
        public string Source = "Vanilla";

        public string Name = "";

        /// <summary>Optional extra text drawn dimmer after the name in dropdowns (e.g. which items use a sound).</summary>
        public string Detail = "";
    }

    /// <summary>Every boss you can pick: the vanilla ones, plus any boss added by an enabled mod.</summary>
    public static class BossCatalog
    {
        static readonly int[] VanillaBosses =
        {
            50,   // King Slime
            4,    // Eye of Cthulhu
            13,   // Eater of Worlds
            266,  // Brain of Cthulhu
            222,  // Queen Bee
            35,   // Skeletron
            668,  // Deerclops
            113,  // Wall of Flesh
            657,  // Queen Slime
            125,  // Retinazer
            126,  // Spazmatism
            134,  // The Destroyer
            127,  // Skeletron Prime
            262,  // Plantera
            245,  // Golem
            370,  // Duke Fishron
            636,  // Empress of Light
            439,  // Lunatic Cultist
            398,  // Moon Lord
        };

        public static readonly BossEntry Any = new BossEntry { Type = -1, Name = "Any Boss", Source = "Vanilla" };

        static List<BossEntry> all;

        public static List<BossEntry> All
        {
            get
            {
                if (all == null)
                    Build();
                return all;
            }
        }

        /// <summary>Forget the cached list so bosses from newly enabled mods show up.</summary>
        public static void Invalidate() => all = null;

        static void Build()
        {
            all = new List<BossEntry> { Any };
            foreach (int id in VanillaBosses)
                all.Add(FromType(id));

            // Modded bosses: every modded NPC type that marks itself as a boss.
            var modded = new List<BossEntry>();
            for (int type = NPCID.Count; type < NPCLoader.NPCCount; type++)
            {
                if (!ContentSamples.NpcsByNetId.TryGetValue(type, out NPC sample))
                    continue;
                if (!sample.boss || sample.ModNPC == null)
                    continue;

                modded.Add(FromType(type));
            }

            modded.Sort((a, b) =>
            {
                int c = string.Compare(a.Source, b.Source, StringComparison.OrdinalIgnoreCase);
                return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            all.AddRange(modded);
        }

        /// <summary>"All", "Vanilla", then one entry per mod that has bosses.</summary>
        public static List<string> Sources()
        {
            var list = new List<string> { "All", "Vanilla" };
            foreach (BossEntry e in All)
                if (e.Source != "Vanilla" && !list.Contains(e.Source))
                    list.Add(e.Source);
            return list;
        }

        public static List<BossEntry> Filter(string source)
        {
            if (source == "All")
                return new List<BossEntry>(All);
            return All.FindAll(e => e.Source == source);
        }

        public static BossEntry FromType(int type)
        {
            ModNPC mod = type >= NPCID.Count ? NPCLoader.GetNPC(type) : null;
            return new BossEntry
            {
                Type = type,
                Key = mod != null ? mod.FullName : "",
                Source = mod != null ? mod.Mod.Name : "Vanilla",
                Name = NameOf(type),
            };
        }

        public static string NameOf(int type)
        {
            if (type == -1)
                return "Any Boss";
            if (type <= 0 || type >= NPCLoader.NPCCount)
                return "Unknown NPC";

            string name = Terraria.Lang.GetNPCNameValue(type);
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("Mods."))
                name = NPCLoader.GetNPC(type)?.Name ?? name;
            return name;
        }

        /// <summary>Name for a saved drop, and the NPC type to draw an icon for (0 if its mod is not loaded).</summary>
        public static string DescribeDrop(NpcTarget drop, out int type)
        {
            type = drop.ResolveType();
            if (drop.IsAnyBoss)
                return "Any Boss";

            if (type <= 0)
            {
                int slash = drop.NpcKey.IndexOf('/');
                string shortName = slash >= 0 ? drop.NpcKey.Substring(slash + 1) : drop.NpcKey;
                return "Missing: " + shortName;
            }
            return NameOf(type);
        }

        public static bool SameTarget(NpcTarget drop, BossEntry entry)
        {
            if (entry.Key.Length > 0)
                return drop.NpcKey == entry.Key;
            return !drop.IsModded && drop.NpcId == entry.Type;
        }

        /// <summary>
        /// Finds any NPC (boss or not) from what the player typed: "ModName/NpcName", an NPC ID,
        /// an internal name, or a display name. Returns null if nothing matches.
        /// </summary>
        public static BossEntry Find(string input)
        {
            input = (input ?? "").Trim();
            if (input.Length == 0)
                return null;

            if (input.Contains('/') && ModContent.TryFind(input, out ModNPC modNpc))
                return FromType(modNpc.Type);

            if (int.TryParse(input, out int id))
                return id > 0 && id < NPCLoader.NPCCount ? FromType(id) : null;

            if (NPCID.Search.TryGetId(input, out int searchId))
                return FromType(searchId);

            for (int i = 1; i < NPCLoader.NPCCount; i++)
            {
                if (string.Equals(NameOf(i), input, StringComparison.OrdinalIgnoreCase))
                    return FromType(i);

                ModNPC mod = i >= NPCID.Count ? NPCLoader.GetNPC(i) : null;
                if (mod != null && string.Equals(mod.Name, input, StringComparison.OrdinalIgnoreCase))
                    return FromType(i);
            }

            return null;
        }
    }

    /// <summary>NPCs that run a shop: the vanilla shopkeepers, then every modded town NPC.</summary>
    public static class TownCatalog
    {
        static readonly int[] VanillaShopkeepers =
        {
            NPCID.Merchant, NPCID.ArmsDealer, NPCID.Demolitionist, NPCID.Dryad, NPCID.Clothier, NPCID.GoblinTinkerer,
            NPCID.Mechanic, NPCID.Wizard, NPCID.Painter, NPCID.DyeTrader, NPCID.PartyGirl, NPCID.Stylist,
            NPCID.Steampunker, NPCID.WitchDoctor, NPCID.Pirate, NPCID.Truffle, NPCID.Cyborg, NPCID.SantaClaus,
            NPCID.DD2Bartender, NPCID.Golfer, NPCID.BestiaryGirl, NPCID.Princess,
            NPCID.TravellingMerchant, NPCID.SkeletonMerchant,
        };

        public static List<BossEntry> All()
        {
            var list = new List<BossEntry>();
            foreach (int id in VanillaShopkeepers)
                list.Add(BossCatalog.FromType(id));

            var modded = new List<BossEntry>();
            for (int type = NPCID.Count; type < NPCLoader.NPCCount; type++)
            {
                if (ContentSamples.NpcsByNetId != null && ContentSamples.NpcsByNetId.TryGetValue(type, out NPC npc) && npc != null && npc.townNPC)
                    modded.Add(BossCatalog.FromType(type));
            }
            modded.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            list.AddRange(modded);
            return list;
        }
    }

    /// <summary>Searchable list of every NPC (vanilla and modded) for the drop-source autocomplete.</summary>
    public static class NpcCatalog
    {
        class Row
        {
            public int Type;
            public string Name;
            public string Lower;
            public string KeyLower;
        }

        static List<Row> rows;

        public static void Invalidate() => rows = null;

        static void Build()
        {
            rows = new List<Row>();
            for (int type = 1; type < NPCLoader.NPCCount; type++)
            {
                string name = BossCatalog.NameOf(type);
                if (string.IsNullOrWhiteSpace(name) || name == "Unknown NPC")
                    continue;

                ModNPC mod = type >= NPCID.Count ? NPCLoader.GetNPC(type) : null;
                rows.Add(new Row
                {
                    Type = type,
                    Name = name,
                    Lower = name.ToLowerInvariant(),
                    KeyLower = mod != null ? mod.FullName.ToLowerInvariant() : "",
                });
            }
        }

        /// <summary>Best matches for typed text: names starting with it first, then names containing it, shorter first.</summary>
        public static List<BossEntry> Search(string query, int max)
        {
            var result = new List<BossEntry>();
            query = (query ?? "").Trim().ToLowerInvariant();
            if (query.Length == 0)
                return result;

            if (rows == null)
                Build();

            var starts = new List<Row>();
            var contains = new List<Row>();
            foreach (Row r in rows)
            {
                if (r.Lower.StartsWith(query) || (r.KeyLower.Length > 0 && r.KeyLower.StartsWith(query)))
                    starts.Add(r);
                else if (r.Lower.Contains(query) || (r.KeyLower.Length > 0 && r.KeyLower.Contains(query)))
                    contains.Add(r);
            }

            starts.Sort((a, b) => a.Name.Length.CompareTo(b.Name.Length));
            contains.Sort((a, b) => a.Name.Length.CompareTo(b.Name.Length));

            foreach (Row r in starts)
            {
                if (result.Count >= max) break;
                result.Add(BossCatalog.FromType(r.Type));
            }
            foreach (Row r in contains)
            {
                if (result.Count >= max) break;
                result.Add(BossCatalog.FromType(r.Type));
            }
            return result;
        }
    }

    /// <summary>
    /// Searchable list of vanilla projectile sprites by name: every item that shoots something
    /// (type "Starfury" to get the Starfury's star) plus the projectiles' own internal names.
    /// </summary>
    public static class ProjectileCatalog
    {
        class Row
        {
            public int ProjectileId;
            public string Label;
            public string Lower;
        }

        static List<Row> rows;

        static void Build()
        {
            rows = new List<Row>();
            var seenIds = new HashSet<string>();

            if (ContentSamples.ItemsByType != null)
            {
                for (int i = 1; i < ItemID.Count; i++)
                {
                    if (!ContentSamples.ItemsByType.TryGetValue(i, out Item item))
                        continue;
                    if (item.shoot <= 0 || item.shoot >= ProjectileID.Count)
                        continue;

                    string name = Terraria.Lang.GetItemNameValue(i);
                    if (string.IsNullOrWhiteSpace(name) || !seenIds.Add(name + "|" + item.shoot))
                        continue;

                    rows.Add(new Row { ProjectileId = item.shoot, Label = name, Lower = name.ToLowerInvariant() });
                }
            }

            for (int id = 1; id < ProjectileID.Count; id++)
            {
                if (!ProjectileID.Search.TryGetName(id, out string name) || string.IsNullOrWhiteSpace(name))
                    continue;
                rows.Add(new Row { ProjectileId = id, Label = name + " (projectile)", Lower = name.ToLowerInvariant() });
            }
        }

        public static List<BossEntry> Search(string query, int max)
        {
            var result = new List<BossEntry>();
            query = (query ?? "").Trim().ToLowerInvariant();
            if (query.Length == 0)
                return result;

            if (rows == null)
                Build();

            var starts = new List<Row>();
            var contains = new List<Row>();
            foreach (Row r in rows)
            {
                if (r.Lower.StartsWith(query)) starts.Add(r);
                else if (r.Lower.Contains(query)) contains.Add(r);
            }

            starts.Sort((a, b) => a.Label.Length.CompareTo(b.Label.Length));
            contains.Sort((a, b) => a.Label.Length.CompareTo(b.Label.Length));

            foreach (Row r in starts)
            {
                if (result.Count >= max) break;
                result.Add(new BossEntry { Type = r.ProjectileId, Name = r.Label });
            }
            foreach (Row r in contains)
            {
                if (result.Count >= max) break;
                result.Add(new BossEntry { Type = r.ProjectileId, Name = r.Label });
            }
            return result;
        }

        /// <summary>Exact name match (item or projectile), or -1.</summary>
        public static int FindExact(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return -1;
            if (int.TryParse(text, out int id))
                return id >= 1 && id < ProjectileID.Count ? id : -1;

            if (rows == null)
                Build();
            string lower = text.ToLowerInvariant();
            foreach (Row r in rows)
                if (r.Lower == lower)
                    return r.ProjectileId;
            return -1;
        }
    }

    /// <summary>A small dropdown of NPC suggestions. Click a row to pick it.</summary>
    public class SuggestionList : UIElement
    {
        public const int RowH = 28;
        public List<BossEntry> Entries = new List<BossEntry>();
        public Action<BossEntry> OnPick;

        /// <summary>Custom icon drawing (centre, max size). Defaults to the NPC icon.</summary>
        public Action<SpriteBatch, BossEntry, Vector2, float> DrawIcon;

        /// <summary>Rows shown at once; longer lists scroll with the mouse wheel.</summary>
        public int MaxRows = int.MaxValue;
        int scroll;

        int Visible => Math.Min(Entries.Count, MaxRows);

        int RowAt(Vector2 mouse)
        {
            CalculatedStyle d = GetDimensions();
            if (mouse.X < d.X || mouse.X > d.X + d.Width || mouse.Y < d.Y)
                return -1;
            int i = (int)((mouse.Y - d.Y) / RowH);
            return i < Visible && i + scroll < Entries.Count ? i + scroll : -1;
        }

        public void SetEntries(List<BossEntry> entries, float width, float bottomY)
        {
            Entries = entries;
            scroll = 0;
            Width.Set(width, 0);
            Height.Set(Visible * RowH, 0);
            Top.Set(bottomY - Visible * RowH, 0);
            Recalculate();
        }

        /// <summary>Like SetEntries, but the list hangs down from topY instead of growing upward.</summary>
        public void SetEntriesBelow(List<BossEntry> entries, float width, float topY)
        {
            Entries = entries;
            scroll = 0;
            Width.Set(width, 0);
            Height.Set(Visible * RowH, 0);
            Top.Set(topY, 0);
            Recalculate();
        }

        public override void ScrollWheel(UIScrollWheelEvent evt)
        {
            base.ScrollWheel(evt);
            if (Entries.Count <= MaxRows) return;
            scroll = Math.Clamp(scroll - Math.Sign(evt.ScrollWheelValue) * 3, 0, Entries.Count - MaxRows);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            // Scrolling the list shouldn't also scroll the hotbar.
            if (Entries.Count > MaxRows && IsMouseHovering)
                Terraria.GameInput.PlayerInput.LockVanillaMouseScroll("ItemCreatorMod/SuggestionList");
        }

        public override void LeftClick(UIMouseEvent evt)
        {
            base.LeftClick(evt);
            int i = RowAt(Main.MouseScreen);
            if (i < 0) return;
            SoundEngine.PlaySound(SoundID.MenuTick);
            OnPick?.Invoke(Entries[i]);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            if (Entries.Count == 0) return;

            Texture2D px = TextureAssets.MagicPixel.Value;
            CalculatedStyle d = GetDimensions();
            int hover = RowAt(Main.MouseScreen);

            // Same-named NPCs (e.g. several "Slime"s) get their ID so they can be told apart.
            var seen = new Dictionary<string, int>();
            foreach (BossEntry e in Entries)
                seen[e.Name] = seen.TryGetValue(e.Name, out int n) ? n + 1 : 1;

            for (int row = 0; row < Visible; row++)
            {
                int i = row + scroll;
                if (i >= Entries.Count) break;
                BossEntry e = Entries[i];
                var r = new Rectangle((int)d.X, (int)d.Y + row * RowH, (int)d.Width, RowH);
                spriteBatch.Draw(px, r, (i == hover ? new Color(70, 90, 160) : new Color(18, 26, 60)) * 0.98f);
                IconDraw.Outline(spriteBatch, r, new Color(63, 82, 151), 1);

                if (DrawIcon != null)
                    DrawIcon(spriteBatch, e, new Vector2(r.X + 16, r.Center.Y), 22f);
                else
                    IconDraw.Npc(spriteBatch, e.Type, new Vector2(r.X + 16, r.Center.Y), 22f);

                string label = e.Name;
                if (seen[e.Name] > 1 && DrawIcon == null)
                    label += " #" + e.Type;
                if (e.Source != "Vanilla")
                    label += " (" + e.Source + ")";
                if (label.Length > 24)
                    label = label.Substring(0, 23) + "..";
                Utils.DrawBorderString(spriteBatch, label, new Vector2(r.X + 34, r.Y + 5), Color.White, 0.75f);

                if (!string.IsNullOrEmpty(e.Detail))
                {
                    // Fit the detail into whatever width is left after the name.
                    var font = Terraria.GameContent.FontAssets.MouseText.Value;
                    float x = r.X + 34 + font.MeasureString(label).X * 0.75f + 10f;
                    float room = r.Right - 6 - x;
                    string detail = e.Detail;
                    while (detail.Length > 3 && font.MeasureString(detail).X * 0.7f > room)
                        detail = detail.Substring(0, detail.Length - 4) + "..";
                    if (room > 20f)
                        Utils.DrawBorderString(spriteBatch, detail, new Vector2(x, r.Y + 6), new Color(170, 180, 210), 0.7f);
                }
            }

            // A thin scrollbar when there's more than fits.
            if (Entries.Count > MaxRows)
            {
                float h = d.Height * MaxRows / Entries.Count;
                float y = d.Y + (d.Height - h) * scroll / Math.Max(1, Entries.Count - MaxRows);
                spriteBatch.Draw(px, new Rectangle((int)(d.X + d.Width - 5), (int)y, 4, Math.Max(8, (int)h)), new Color(150, 170, 230));
            }
        }
    }

    /// <summary>Paged tiles showing each boss with its icon and name. Click one to pick it.</summary>
    public class BossGrid : UIElement
    {
        public const int Cols = 5;
        public const int Rows = 4;
        const int TileW = 92;
        const int TileH = 80;
        const int PerPage = Cols * Rows;

        public List<BossEntry> Entries = new List<BossEntry>();
        public int Page;
        public BossEntry Selected;
        public Action<BossEntry> OnSelect;

        public int PageCount => Math.Max(1, (Entries.Count + PerPage - 1) / PerPage);

        public BossGrid()
        {
            Width.Set(Cols * TileW, 0);
            Height.Set(Rows * TileH, 0);
        }

        public void SetEntries(List<BossEntry> entries)
        {
            Entries = entries;
            Page = 0;
        }

        public void ChangePage(int delta) => Page = Math.Clamp(Page + delta, 0, PageCount - 1);

        int IndexAt(Vector2 mouse)
        {
            CalculatedStyle d = GetDimensions();
            if (mouse.X < d.X || mouse.Y < d.Y)
                return -1;

            int cx = (int)((mouse.X - d.X) / TileW);
            int cy = (int)((mouse.Y - d.Y) / TileH);
            if (cx >= Cols || cy >= Rows)
                return -1;

            int idx = Page * PerPage + cy * Cols + cx;
            return idx < Entries.Count ? idx : -1;
        }

        public override void LeftClick(UIMouseEvent evt)
        {
            base.LeftClick(evt);

            int i = IndexAt(Main.MouseScreen);
            if (i < 0)
                return;

            SoundEngine.PlaySound(SoundID.MenuTick);
            Selected = Entries[i];
            OnSelect?.Invoke(Selected);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            CalculatedStyle d = GetDimensions();
            int hover = IndexAt(Main.MouseScreen);

            for (int slot = 0; slot < PerPage; slot++)
            {
                int idx = Page * PerPage + slot;
                if (idx >= Entries.Count)
                    break;

                BossEntry entry = Entries[idx];
                int x = (int)d.X + (slot % Cols) * TileW;
                int y = (int)d.Y + (slot / Cols) * TileH;
                var r = new Rectangle(x + 2, y + 2, TileW - 4, TileH - 4);

                bool selected = ReferenceEquals(entry, Selected);
                Color bg = selected ? new Color(120, 100, 40) : idx == hover ? new Color(70, 90, 160) : new Color(35, 48, 100);
                spriteBatch.Draw(px, r, bg * 0.95f);
                if (selected)
                    IconDraw.Outline(spriteBatch, r, Color.Gold);

                IconDraw.Npc(spriteBatch, entry.Type, new Vector2(r.Center.X, r.Y + 30), 44f);

                string name = entry.Name;
                Vector2 size = Terraria.GameContent.FontAssets.MouseText.Value.MeasureString(name);
                float scale = Math.Min(0.75f, (TileW - 10f) / Math.Max(1f, size.X));
                Utils.DrawBorderString(spriteBatch, name, new Vector2(r.Center.X, r.Bottom - 12), Color.White, scale, 0.5f, 0.5f);
            }

            if (hover >= 0)
            {
                BossEntry h = Entries[hover];
                Main.hoverItemName = h.Source == "Vanilla" ? h.Name : $"{h.Name} ({h.Source})";
            }
        }

    }
}
