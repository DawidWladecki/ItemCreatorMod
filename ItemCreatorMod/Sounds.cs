using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace ItemCreatorMod
{
    /// <summary>
    /// Every vanilla sound (SoundID.Item1, SoundID.NPCHit1, SoundID.Roar, ...) with search tags, so weapons can pick a
    /// sound by what it's used for. Each sound is tagged with the vanilla items and NPCs that use it ("Zenith",
    /// "Zombie hit"), what kind of weapon those items are ("gun", "magic", "swing"...), and for well-known sounds a
    /// few plain words ("explosion", "glass"). Typing any of those finds it.
    /// </summary>
    public static class SoundCatalog
    {
        public const string DefaultName = "Item1";

        class Row
        {
            public string Name;
            public string Key;                                   // name, lower case without spaces or underscores
            public SoundStyle Style;
            public readonly List<string> Users = new List<string>();     // items / NPCs that use it, for display
            public readonly HashSet<string> Words = new HashSet<string>(); // lower-case search words
            public int IconItem;                                  // first vanilla item that uses it, 0 if none
            public int IconNpc;                                   // first vanilla NPC that uses it, 0 if none
        }

        static List<Row> rows;
        static Dictionary<string, Row> byName;
        static bool tagged;

        static string Normalise(string s) => (s ?? "").Replace(" ", "").Replace("_", "").Replace("'", "").ToLowerInvariant();

        // Plain words for well-known sounds that no item or NPC points to. Names missing from this game version are skipped.
        static readonly Dictionary<string, string> Descriptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Dig"] = "dig mining pickaxe break block",
            ["Tink"] = "tink metal stone clink",
            ["Roar"] = "roar boss scream monster",
            ["ForceRoar"] = "roar boss scream monster",
            ["ScaryScream"] = "scream scary roar",
            ["Splash"] = "water splash",
            ["SplashWeak"] = "water splash small",
            ["Shatter"] = "glass shatter break",
            ["Grab"] = "grab pickup collect",
            ["Coins"] = "coins money gold",
            ["MenuTick"] = "click ui menu tick",
            ["MenuOpen"] = "menu open ui",
            ["MenuClose"] = "menu close ui",
            ["Unlock"] = "unlock door key",
            ["Thunder"] = "thunder storm lightning",
            ["Meowmere"] = "cat meow",
            ["PlayerHit"] = "player hurt ouch",
            ["FemaleHit"] = "player hurt ouch female",
            ["PlayerKilled"] = "player death die",
            ["Drown"] = "drown water bubbles",
            ["Camera"] = "camera photo click",
            ["Mech"] = "mechanical switch lever",
            ["DoorOpen"] = "door open",
            ["DoorClosed"] = "door close",
            ["Chat"] = "chat message pop",
            ["Duck"] = "duck quack",
            ["Frog"] = "frog croak",
            ["Bird"] = "bird chirp",
            ["Critter"] = "critter squeak",
            ["Pixie"] = "pixie fairy",
            ["Owl"] = "owl hoot",
            ["Run"] = "run footstep",
            ["Double Jump"] = "jump",
            ["DoubleJump"] = "double jump",
            ["Item1"] = "swing sword whoosh melee default",
        };

        // Rough meanings for the numbered sound families.
        static readonly (string Prefix, string Words)[] Families =
        {
            ("NPCHit", "hit hurt enemy"),
            ("NPCDeath", "death die kill enemy"),
            ("Zombie", "creature monster growl"),
            ("DD2_", "old one's army event"),
        };

        static void Build()
        {
            rows = new List<Row>();
            byName = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);

            foreach (FieldInfo f in typeof(SoundID).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (f.FieldType != typeof(SoundStyle))
                    continue;

                try
                {
                    var row = new Row { Name = f.Name, Key = Normalise(f.Name), Style = (SoundStyle)f.GetValue(null) };
                    rows.Add(row);
                    byName[row.Name] = row;

                    if (Descriptions.TryGetValue(f.Name, out string words))
                        AddWords(row, words);
                    foreach (var fam in Families)
                        if (f.Name.StartsWith(fam.Prefix, StringComparison.OrdinalIgnoreCase))
                            AddWords(row, fam.Words);
                }
                catch
                {
                    // A field that can't be read is just left out.
                }
            }

            rows.Sort((a, b) => NaturalCompare(a.Name, b.Name));
        }

        static void AddWords(Row row, string words)
        {
            foreach (string w in words.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                row.Words.Add(w.ToLowerInvariant());
        }

        /// <summary>
        /// Tag each sound with the vanilla items and NPCs that use it. Needs the game's content to be set up,
        /// so it runs the first time the search is used rather than at load.
        /// </summary>
        static void Tag()
        {
            if (tagged) return;
            if (rows == null) Build();
            if (ContentSamples.ItemsByType == null || ContentSamples.ItemsByType.Count == 0) return;
            tagged = true;

            // Sounds are matched by file path; several SoundID names can share one file.
            var byPath = new Dictionary<string, List<Row>>(StringComparer.OrdinalIgnoreCase);
            foreach (Row r in rows)
            {
                string path = r.Style.SoundPath ?? "";
                if (path.Length == 0) continue;
                if (!byPath.TryGetValue(path, out var list)) byPath[path] = list = new List<Row>();
                list.Add(r);
            }

            try
            {
                for (int id = 1; id < ItemID.Count; id++)
                {
                    if (!ContentSamples.ItemsByType.TryGetValue(id, out Item item) || item?.UseSound == null) continue;
                    if (!byPath.TryGetValue(item.UseSound.Value.SoundPath ?? "", out var matches)) continue;

                    string name = Lang.GetItemNameValue(id);
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    string kind = ItemKindWords(item);

                    foreach (Row r in matches)
                    {
                        if (r.IconItem == 0) r.IconItem = id;
                        if (r.Users.Count < 40) r.Users.Add(name);
                        AddWords(r, name + " " + kind);
                    }
                }
            }
            catch (Exception e)
            {
                ItemCreatorMod.Instance?.Logger.Warn("Could not tag sounds with items: " + e.Message);
            }

            try
            {
                if (ContentSamples.NpcsByNetId != null)
                {
                    foreach (var pair in ContentSamples.NpcsByNetId)
                    {
                        NPC npc = pair.Value;
                        if (npc == null || npc.ModNPC != null || pair.Key <= 0) continue;
                        string name = Lang.GetNPCNameValue(npc.netID);
                        if (string.IsNullOrWhiteSpace(name)) continue;

                        TagNpc(byPath, npc.HitSound, name, " hit", pair.Key);
                        TagNpc(byPath, npc.DeathSound, name, " death", pair.Key);
                    }
                }
            }
            catch (Exception e)
            {
                ItemCreatorMod.Instance?.Logger.Warn("Could not tag sounds with NPCs: " + e.Message);
            }
        }

        static void TagNpc(Dictionary<string, List<Row>> byPath, SoundStyle? sound, string npcName, string what, int npcId)
        {
            if (sound == null || !byPath.TryGetValue(sound.Value.SoundPath ?? "", out var matches)) return;
            foreach (Row r in matches)
            {
                if (r.IconItem == 0 && r.IconNpc == 0) r.IconNpc = npcId;
                string label = npcName + what;
                if (r.Users.Count < 40 && !r.Users.Contains(label)) r.Users.Add(label);
                AddWords(r, npcName + what + " enemy monster");
            }
        }

        /// <summary>Words describing what kind of item uses a sound, so "gun" or "magic" finds the right ones.</summary>
        static string ItemKindWords(Item item)
        {
            var w = new List<string>();
            if (item.pick > 0) w.Add("pickaxe mining dig tool");
            if (item.axe > 0) w.Add("axe chop tool");
            if (item.hammer > 0) w.Add("hammer tool");
            if (item.damage > 0)
            {
                if (item.CountsAsClass(DamageClass.Melee)) w.Add("melee weapon");
                if (item.CountsAsClass(DamageClass.Ranged)) w.Add("ranged shoot weapon");
                if (item.CountsAsClass(DamageClass.Magic)) w.Add("magic spell weapon");
                if (item.CountsAsClass(DamageClass.Summon)) w.Add("summon minion weapon");
                if (item.useAmmo == AmmoID.Bullet) w.Add("gun gunshot bullet");
                if (item.useAmmo == AmmoID.Arrow) w.Add("bow arrow");
                if (item.useAmmo == AmmoID.Rocket) w.Add("rocket launcher explosion");
                if (item.useStyle == ItemUseStyleID.Swing) w.Add("swing");
                if (item.useStyle == ItemUseStyleID.Rapier) w.Add("stab thrust");
            }
            if (item.healLife > 0 || item.healMana > 0) w.Add("potion drink heal");
            if (item.buffType == BuffID.WellFed || item.buffType == BuffID.WellFed2 || item.buffType == BuffID.WellFed3) w.Add("food eat");
            if (item.mountType >= 0) w.Add("mount");
            if (item.createTile >= 0) w.Add("place block");
            return string.Join(" ", w);
        }

        /// <summary>Item2 before Item10.</summary>
        static int NaturalCompare(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int si = i, sj = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    long na = long.TryParse(a.Substring(si, i - si), out long x) ? x : 0;
                    long nb = long.TryParse(b.Substring(sj, j - sj), out long y) ? y : 0;
                    if (na != nb) return na.CompareTo(nb);
                }
                else
                {
                    int c = char.ToLowerInvariant(a[i]).CompareTo(char.ToLowerInvariant(b[j]));
                    if (c != 0) return c;
                    i++; j++;
                }
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }

        public static int Count
        {
            get
            {
                if (rows == null) Build();
                return rows.Count;
            }
        }

        public static bool TryGet(string name, out SoundStyle style)
        {
            if (rows == null) Build();
            if (!string.IsNullOrWhiteSpace(name) && byName.TryGetValue(name.Trim(), out Row r))
            {
                style = r.Style;
                return true;
            }
            style = default;
            return false;
        }

        /// <summary>The canonical sound name for typed text (ignoring case, spaces and underscores), or null.</summary>
        public static string FindExact(string text)
        {
            if (rows == null) Build();
            string key = Normalise(text);
            if (key.Length == 0) return null;
            foreach (Row r in rows)
                if (r.Key == key)
                    return r.Name;
            return null;
        }

        /// <summary>Who uses a sound, for showing next to it ("Zenith, Terra Blade +4"). Empty when nothing does.</summary>
        public static string UsedBy(string soundName, int maxNames = 2)
        {
            if (rows == null) Build();
            Tag();
            if (string.IsNullOrWhiteSpace(soundName) || !byName.TryGetValue(soundName.Trim(), out Row r) || r.Users.Count == 0)
                return "";
            string s = string.Join(", ", r.Users.Take(maxNames));
            if (r.Users.Count > maxNames) s += $" +{r.Users.Count - maxNames}";
            return s;
        }

        /// <summary>Draws the icon for a dropdown row (Type is the row number): the item or NPC that uses the sound.</summary>
        public static void DrawIcon(Microsoft.Xna.Framework.Graphics.SpriteBatch sb, BossEntry e, Microsoft.Xna.Framework.Vector2 center, float size)
        {
            if (rows == null || e.Type < 0 || e.Type >= rows.Count)
                return;
            Row r = rows[e.Type];
            if (r.IconItem > 0) IconDraw.Item(sb, r.IconItem, center, size);
            else if (r.IconNpc > 0) IconDraw.Npc(sb, r.IconNpc, center, size);
            else Utils.DrawBorderString(sb, "~", center, Microsoft.Xna.Framework.Color.White, 0.9f, 0.5f, 0.5f);
        }

        /// <summary>
        /// Dropdown entries for typed text. Each word must match the sound's name, or an item/NPC that uses it, or
        /// one of its keywords. Name matches come first, then sounds whose users match. Type is the row number,
        /// Name the sound's name, Detail who uses it.
        /// </summary>
        public static List<BossEntry> Search(string query, int max)
        {
            var result = new List<BossEntry>();
            if (rows == null) Build();
            Tag();

            string key = Normalise(query);
            if (key.Length == 0) return result;
            string[] words = (query ?? "").ToLowerInvariant().Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);

            var scored = new List<(int Score, int Index)>();
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                int score;
                if (r.Key == key) score = 0;
                else if (r.Key.StartsWith(key)) score = 1;
                else if (r.Key.Contains(key)) score = 2;
                else if (words.Length > 0 && words.All(w => r.Words.Any(t => t.StartsWith(w)))) score = 3;
                else if (words.Length > 0 && words.All(w => r.Words.Any(t => t.Contains(w)))) score = 4;
                else continue;
                scored.Add((score, i));
            }

            // Best match first; among equals, sounds used by more things (more recognisable) first, then by name.
            scored.Sort((a, b) =>
            {
                int c = a.Score.CompareTo(b.Score);
                if (c != 0) return c;
                if (a.Score >= 3)
                {
                    c = rows[b.Index].Users.Count.CompareTo(rows[a.Index].Users.Count);
                    if (c != 0) return c;
                }
                return a.Index.CompareTo(b.Index);
            });

            foreach (var s in scored)
            {
                if (result.Count >= max) break;
                Row r = rows[s.Index];
                result.Add(new BossEntry { Type = s.Index, Name = r.Name, Detail = UsedBy(r.Name) });
            }
            return result;
        }
    }
}
