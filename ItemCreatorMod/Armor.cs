using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ItemCreatorMod
{
    /// <summary>The kinds of item the creator can make, and helpers for telling them apart.</summary>
    public static class ItemKinds
    {
        public const string Sword = "Sword", Material = "Material", Helmet = "Helmet", Chestplate = "Chestplate", Leggings = "Leggings",
            Accessory = "Accessory";

        /// <summary>The order the Type button cycles through.</summary>
        public static readonly string[] All = { Sword, Material, Helmet, Chestplate, Leggings, Accessory };

        public static string Normalise(string kind)
        {
            foreach (string k in All)
                if (string.Equals(k, kind, StringComparison.OrdinalIgnoreCase))
                    return k;
            return Sword;
        }

        public static bool IsArmor(string kind) => IsHelmet(kind) || IsChest(kind) || IsLegs(kind);
        public static bool IsHelmet(string kind) => string.Equals(kind, Helmet, StringComparison.OrdinalIgnoreCase);
        public static bool IsChest(string kind) => string.Equals(kind, Chestplate, StringComparison.OrdinalIgnoreCase);
        public static bool IsLegs(string kind) => string.Equals(kind, Leggings, StringComparison.OrdinalIgnoreCase);
        public static bool IsMaterial(string kind) => string.Equals(kind, Material, StringComparison.OrdinalIgnoreCase);
        public static bool IsAccessory(string kind) => string.Equals(kind, Accessory, StringComparison.OrdinalIgnoreCase);

        /// <summary>Swords: everything that swings and has an attack.</summary>
        public static bool IsWeapon(string kind) => !IsMaterial(kind) && !IsArmor(kind) && !IsAccessory(kind);

        /// <summary>Things you wear and that have stat bonuses: armour pieces and accessories.</summary>
        public static bool IsWearable(string kind) => IsArmor(kind) || IsAccessory(kind);

        /// <summary>The vanilla piece whose worn look a new armour item starts with.</summary>
        public static int DefaultLook(string kind) =>
            IsHelmet(kind) ? ItemID.IronHelmet : IsChest(kind) ? ItemID.IronChainmail : ItemID.IronGreaves;
    }

    /// <summary>One stat change, e.g. +5% melee damage. Stat is an index into ArmorStats.</summary>
    public class StatBonus
    {
        public int Stat { get; set; }
        public float Amount { get; set; }

        public StatBonus Clone() => (StatBonus)MemberwiseClone();
    }

    /// <summary>Everything about an armour piece, plus the set it belongs to.</summary>
    public class ArmorDef
    {
        public int Defense { get; set; } = 5;

        /// <summary>
        /// The vanilla armour item whose worn look this piece borrows (0 = a default Iron piece).
        /// tModLoader only accepts worn armour sprites while the game loads, so created armour borrows one.
        /// </summary>
        public int LookItemId { get; set; }

        /// <summary>Bonuses while this piece is worn.</summary>
        public List<StatBonus> Bonuses { get; set; } = new List<StatBonus>();

        /// <summary>Pieces (one helmet, one chestplate, one pair of leggings) with the same set name form a set.</summary>
        public string SetName { get; set; } = "";

        /// <summary>Shown after "Set bonus:" in the tooltip. Empty = written from the bonuses.</summary>
        public string SetBonusText { get; set; } = "";

        /// <summary>Bonuses while the whole set is worn. Kept the same on every piece of the set.</summary>
        public List<StatBonus> SetBonuses { get; set; } = new List<StatBonus>();

        /// <summary>The afterimage shadow some vanilla sets give the player (like Shadow or Molten armour).</summary>
        public bool SetShadows { get; set; }

        /// <summary>Accessories: a real accessory this one works like (see AccessoryCopy). Vanilla by ID, modded by "Mod/Item".</summary>
        public int CopyItemId { get; set; }
        public string CopyItemKey { get; set; } = "";
    }

    /// <summary>The stats armour can change: names for the editor, tooltip text, and how each one is applied.</summary>
    public static class ArmorStats
    {
        public static readonly string[] Names =
        {
            "Damage %", "Melee damage %", "Ranged damage %", "Magic damage %", "Summon damage %",
            "Crit chance %", "Melee speed %", "Move speed %", "Max life", "Max mana",
            "Life regen", "Mana cost %", "Minion slots", "Defense", "Damage taken %",
            "No knockback", "No fall damage", "Night vision",
            // 18+: vanilla set-bonus effects (see Special below)
            "Holy Protection", "Leaf crystal", "Spectre healing", "Spectre bolts", "Shroomite stealth",
            "Frostburn hits", "Fire hits", "Crimson regen", "Free Space Gun", "Thorns %",
            "Titanium shards", "Lava immunity", "Spelunker", "Danger sense", "Hunter", "Dodge chance",
            // 34+: accessory abilities (applied directly in Apply)
            "Running boots", "Rocket flight", "Cloud double jump", "Blizzard double jump", "Sandstorm double jump",
            "Dash (Tabi)", "Dash (Shield of Cthulhu)", "Walk on liquids", "Feather fall", "Wall climbing",
            "Swimming", "Breathe underwater", "Higher jumps", "Longer invincibility", "Faster potions",
            "Auto mana potions", "Debuff immunity",
        };

        /// <summary>The most bonuses one list (a piece, a set or an accessory) can have.</summary>
        public const int MaxPerList = 6;

        /// <summary>
        /// Vanilla set-bonus effects: the player flag each one switches on. The game's own code reads these flags,
        /// so turning one on gives the real vanilla effect. They're set by name (see SetFlag), so a flag missing from
        /// a game version is skipped instead of breaking the mod.
        /// </summary>
        static readonly string[][] Special =
        {
            new[] { "onHitDodge" }, new[] { "crystalLeaf" }, new[] { "ghostHeal" }, new[] { "ghostHurt" }, new[] { "shroomiteStealth" },
            new[] { "frostBurn" }, new[] { "magmaStone" }, new[] { "crimsonRegen" }, new[] { "spaceGun" }, new[] { "thorns" },
            new[] { "onHitTitaniumStorm" }, new[] { "lavaImmune", "fireWalk" }, new[] { "findTreasure" }, new[] { "dangerSense" },
            new[] { "detectCreature" }, new[] { "blackBelt" },
        };
        const int FirstSpecial = 18;

        // The Ankh Charm's list of debuffs.
        static readonly int[] DebuffsBlocked =
        {
            BuffID.Bleeding, BuffID.BrokenArmor, BuffID.Confused, BuffID.Cursed, BuffID.Darkness, BuffID.Poisoned,
            BuffID.Silenced, BuffID.Slow, BuffID.Weak, BuffID.Chilled,
        };
        const int ThornsStat = 27;

        static readonly System.Collections.Generic.Dictionary<string, System.Reflection.FieldInfo> flagFields =
            new System.Collections.Generic.Dictionary<string, System.Reflection.FieldInfo>();

        /// <summary>Sets a public Player field by name: bools to true, floats raised to at least the value.</summary>
        static void SetFlag(Player player, string name, float value)
        {
            if (!flagFields.TryGetValue(name, out var field))
                flagFields[name] = field = typeof(Player).GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            if (field == null) return;
            if (field.FieldType == typeof(bool))
                field.SetValue(player, true);
            else if (field.FieldType == typeof(float))
                field.SetValue(player, Math.Max((float)field.GetValue(player), value));
        }

        public static int Count => Names.Length;

        /// <summary>Stats that are simply on or off; their amount is ignored.</summary>
        public static bool IsSwitch(int stat) => stat >= 15 && stat != ThornsStat;

        /// <summary>Tooltip text for a bonus, e.g. "+5% melee damage".</summary>
        public static string Describe(StatBonus b)
        {
            int stat = Math.Clamp(b.Stat, 0, Count - 1);
            float a = b.Amount;
            string n = Math.Abs(a).ToString("0.##", CultureInfo.InvariantCulture);
            string sign = a < 0 ? "-" : "+";
            switch (stat)
            {
                case 0: return $"{sign}{n}% damage";
                case 1: return $"{sign}{n}% melee damage";
                case 2: return $"{sign}{n}% ranged damage";
                case 3: return $"{sign}{n}% magic damage";
                case 4: return $"{sign}{n}% summon damage";
                case 5: return $"{sign}{n}% critical strike chance";
                case 6: return $"{sign}{n}% melee speed";
                case 7: return $"{sign}{n}% movement speed";
                case 8: return $"{sign}{n} max life";
                case 9: return $"{sign}{n} max mana";
                case 10: return $"{sign}{n} life regeneration";
                case 11: return a >= 0 ? $"{n}% reduced mana cost" : $"{n}% increased mana cost";
                case 12: return $"{sign}{n} max minions";
                case 13: return $"{sign}{n} defense";
                case 14: return a >= 0 ? $"{n}% reduced damage taken" : $"{n}% increased damage taken";
                case 15: return "Immune to knockback";
                case 16: return "Immune to fall damage";
                case 17: return "Grants night vision";
                case 18: return "Holy Protection: a chance to dodge attacks";
                case 19: return "Summons a leaf crystal that shoots at nearby enemies";
                case 20: return "Magic damage heals the player with the lowest health";
                case 21: return "Magic damage releases spirits that hurt nearby enemies";
                case 22: return "Standing still grants stealth: more ranged damage, less attention";
                case 23: return "Melee and ranged attacks inflict Frostburn";
                case 24: return "Melee attacks set enemies on fire";
                case 25: return "Greatly increased life regeneration";
                case 26: return "The Space Gun costs no mana";
                case 27: return $"Attackers also take {n}% of the damage they deal";
                case 28: return "Hitting enemies creates protective titanium shards";
                case 29: return "Immune to lava and fire blocks";
                case 30: return "Shows nearby treasure and ore";
                case 31: return "Shows nearby dangers";
                case 32: return "Shows the location of enemies";
                case 33: return "A chance to dodge attacks";
                case 34: return "Lets you run super fast, like Hermes Boots";
                case 35: return "Lets you fly with rocket boots";
                case 36: return "Lets you double jump (Cloud in a Bottle)";
                case 37: return "Lets you double jump (Blizzard in a Bottle)";
                case 38: return "Lets you double jump (Sandstorm in a Bottle)";
                case 39: return "Double tap a direction to dash";
                case 40: return "Double tap a direction to dash into enemies";
                case 41: return "Lets you walk on water, honey and lava";
                case 42: return "You fall slowly and safely";
                case 43: return "Lets you slide down and climb walls";
                case 44: return "Lets you swim";
                case 45: return "Lets you breathe underwater";
                case 46: return "Higher jumps and automatic jumping";
                case 47: return "Longer invincibility after taking damage";
                case 48: return "Shorter cooldown on healing potions";
                case 49: return "Uses mana potions automatically when needed";
                default: return "Immune to most debuffs, like the Ankh Charm";
            }
        }

        public static void Apply(Player player, StatBonus b)
        {
            int stat = Math.Clamp(b.Stat, 0, Count - 1);
            float a = Math.Clamp(b.Amount, -1000f, 1000f);
            switch (stat)
            {
                case 0: player.GetDamage(DamageClass.Generic) += a / 100f; break;
                case 1: player.GetDamage(DamageClass.Melee) += a / 100f; break;
                case 2: player.GetDamage(DamageClass.Ranged) += a / 100f; break;
                case 3: player.GetDamage(DamageClass.Magic) += a / 100f; break;
                case 4: player.GetDamage(DamageClass.Summon) += a / 100f; break;
                case 5: player.GetCritChance(DamageClass.Generic) += a; break;
                case 6: player.GetAttackSpeed(DamageClass.Melee) += a / 100f; break;
                case 7: player.moveSpeed += a / 100f; break;
                case 8: player.statLifeMax2 += (int)a; break;
                case 9: player.statManaMax2 += (int)a; break;
                case 10: player.lifeRegen += (int)a; break;
                case 11: player.manaCost -= a / 100f; break;
                case 12: player.maxMinions += (int)a; break;
                case 13: player.statDefense += (int)a; break;
                case 14: player.endurance += a / 100f; break;
                case 15: player.noKnockback = true; break;
                case 16: player.noFallDmg = true; break;
                case 17: player.nightVision = true; break;
                case 34: player.accRunSpeed = Math.Max(player.accRunSpeed, 6f); break;
                case 35:
                    // Rocket boots need both: the flying itself and which flame to draw (2 = Spectre/Lightning style).
                    if (player.rocketBoots == 0) player.rocketBoots = 2;
                    if (player.vanityRocketBoots == 0) player.vanityRocketBoots = 2;
                    break;
                case 36: player.GetJumpState(ExtraJump.CloudInABottle).Enable(); break;
                case 37: player.GetJumpState(ExtraJump.BlizzardInABottle).Enable(); break;
                case 38: player.GetJumpState(ExtraJump.SandstormInABottle).Enable(); break;
                case 39: if (player.dashType == DashID.None) player.dashType = DashID.TabiAndMasterNinjaGear; break;
                case 40: if (player.dashType == DashID.None) player.dashType = DashID.ShieldOfCthulhu; break;
                case 41: player.waterWalk = true; player.waterWalk2 = true; break;
                case 42: player.slowFall = true; break;
                case 43: player.spikedBoots = Math.Max(player.spikedBoots, 2); break;
                case 44: player.accFlipper = true; break;
                case 45: player.gills = true; break;
                case 46: player.autoJump = true; player.jumpSpeedBoost += 2.4f; break;
                case 47: player.longInvince = true; break;
                case 48: player.pStone = true; break;
                case 49: player.manaFlower = true; break;
                case 50:
                    foreach (int buff in DebuffsBlocked)
                        player.buffImmune[buff] = true;
                    break;
                default:
                    foreach (string flag in Special[Math.Clamp(stat - FirstSpecial, 0, Special.Length - 1)])
                        SetFlag(player, flag, stat == ThornsStat ? a / 100f : 1f);
                    break;
            }
        }

        /// <summary>
        /// Adds up bonuses to the same stat (two "+5% damage" lines become "+10% damage"), keeping the order they
        /// were added in. This matches what's applied, since the amounts simply add.
        /// </summary>
        public static List<StatBonus> Merge(IEnumerable<StatBonus> bonuses)
        {
            var merged = new List<StatBonus>();
            foreach (StatBonus b in bonuses ?? Enumerable.Empty<StatBonus>())
            {
                if (b == null) continue;
                int stat = Math.Clamp(b.Stat, 0, Count - 1);
                StatBonus same = merged.Find(m => m.Stat == stat);
                if (same == null)
                    merged.Add(new StatBonus { Stat = stat, Amount = b.Amount });
                else if (!IsSwitch(stat))
                    same.Amount += b.Amount;
            }
            // A stat that adds up to nothing isn't worth a line.
            merged.RemoveAll(m => !IsSwitch(m.Stat) && Math.Abs(m.Amount) < 0.001f);
            return merged;
        }

        /// <summary>One tooltip line per stat, with repeated stats added together (as in Merge).</summary>
        public static List<string> Lines(IEnumerable<StatBonus> bonuses) => Merge(bonuses).Select(Describe).ToList();

        public static string DescribeAll(IEnumerable<StatBonus> bonuses) =>
            string.Join("\n", Merge(bonuses).Select(Describe));

        /// <summary>
        /// The text after "Set bonus:": the custom text if there is one, then every bonus, so the tooltip always
        /// shows what the set actually does.
        /// </summary>
        public static string SetBonusLines(ArmorDef a)
        {
            if (a == null) return "";
            string bonuses = DescribeAll(a.SetBonuses);
            string custom = (a.SetBonusText ?? "").Trim();
            if (custom.Length == 0) return bonuses;
            return bonuses.Length == 0 ? custom : custom + "\n" + bonuses;
        }
    }

    /// <summary>
    /// The "Shadow effect" of a created set. tModLoader only asks an item's own ArmorSetShadows when the item
    /// registered its worn sprites at load time, which created armour can't do (it borrows vanilla ones). The
    /// GlobalItem version is asked for every player, so the check happens here instead.
    /// </summary>
    public class ArmorShadowGlobal : GlobalItem
    {
        const string SetKey = "ItemCreatorSet";

        // Returning a name makes the game call ArmorSetShadows below; the real check uses the worn items.
        public override string IsVanitySet(int head, int body, int legs) => SetKey;

        public override void ArmorSetShadows(Player player, string set)
        {
            if (set != SetKey) return;
            var h = ArmorSets.DefOf(player.armor[0], ItemKinds.Helmet);
            var b = ArmorSets.DefOf(player.armor[1], ItemKinds.Chestplate);
            var l = ArmorSets.DefOf(player.armor[2], ItemKinds.Leggings);
            if (h != null && b != null && l != null && h.Armor.SetShadows
                && ArmorSets.SameSet(h.Armor.SetName, b.Armor.SetName) && ArmorSets.SameSet(h.Armor.SetName, l.Armor.SetName))
                player.armorEffectDrawShadow = true;
        }
    }

    /// <summary>Finding the pieces of a set among the created items.</summary>
    public static class ArmorSets
    {
        public static bool SameSet(string a, string b) =>
            !string.IsNullOrWhiteSpace(a) && string.Equals(a.Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

        /// <summary>Slots of every created armour piece in a set (any pack).</summary>
        public static List<int> Pieces(string setName)
        {
            var list = new List<int>();
            if (string.IsNullOrWhiteSpace(setName)) return list;
            for (int i = 0; i < ItemStore.MaxSlots; i++)
            {
                var d = ItemStore.Slots[i];
                if (d != null && ItemKinds.IsArmor(d.Kind) && d.Armor != null && SameSet(d.Armor.SetName, setName))
                    list.Add(i);
            }
            return list;
        }

        /// <summary>The created item definition behind an equipped item, or null if it isn't an active created armour piece.</summary>
        public static ItemDefinition DefOf(Item item, string kind)
        {
            if (item?.ModItem is not DataItem data) return null;
            var d = ItemStore.Slots[data.Slot];
            if (d == null || d.Armor == null || !PackStore.IsSlotActive(data.Slot)) return null;
            return string.Equals(d.Kind, kind, StringComparison.OrdinalIgnoreCase) ? d : null;
        }
    }
}

namespace ItemCreatorMod
{
    /// <summary>
    /// "Works like": an accessory can copy any real accessory, vanilla or from an active mod. The game's own
    /// Player.ApplyEquipFunctional (made public by tModLoader for exactly this) runs that accessory's effects,
    /// including wings and modded code, so the copy behaves just like the original.
    /// </summary>
    public static class AccessoryCopy
    {
        static readonly System.Collections.Generic.Dictionary<int, Item> items = new System.Collections.Generic.Dictionary<int, Item>();

        /// <summary>The copied accessory's type right now (modded ones by name), or 0 for none / not loaded.</summary>
        public static int ResolveType(ArmorDef a)
        {
            if (a == null) return 0;
            if (!string.IsNullOrWhiteSpace(a.CopyItemKey))
            {
                // Never another created item (one could copy the other, round and round).
                if (!a.CopyItemKey.Contains('/') || a.CopyItemKey.StartsWith("ItemCreatorMod/")) return 0;
                return ModContent.TryFind(a.CopyItemKey, out ModItem modItem) && modItem is not DataItem ? modItem.Type : 0;
            }
            return a.CopyItemId > 0 && a.CopyItemId < ItemID.Count ? a.CopyItemId : 0;
        }

        /// <summary>A sample of the accessory, or null. Created items are refused, so a copy can never copy itself.</summary>
        public static Item Sample(ArmorDef a)
        {
            int type = ResolveType(a);
            if (type <= 0) return null;
            if (!items.TryGetValue(type, out Item item))
            {
                // Taken from the game's ready-made samples, so nothing is built while the game is still loading.
                if (ContentSamples.ItemsByType == null || !ContentSamples.ItemsByType.TryGetValue(type, out Item sample) || sample == null)
                    return null;
                item = sample.Clone();
                items[type] = item;
            }
            return item.accessory && item.ModItem is not DataItem ? item : null;
        }

        public static void Apply(Player player, ArmorDef a, bool hideVisual)
        {
            Item item = Sample(a);
            if (item == null) return;
            try
            {
                player.ApplyEquipFunctional(item, hideVisual);
                if (!hideVisual)
                    player.ApplyEquipVanity(item);
            }
            catch (Exception)
            {
                // A modded accessory that misbehaves when copied just does nothing, rather than crashing the game.
            }
        }

        public static string NameOf(ArmorDef a)
        {
            int type = ResolveType(a);
            if (type > 0) return Lang.GetItemNameValue(type);
            if (!string.IsNullOrWhiteSpace(a?.CopyItemKey)) return "Missing: " + a.CopyItemKey;
            return "";
        }

        /// <summary>The copied accessory's own tooltip lines.</summary>
        public static System.Collections.Generic.List<string> TooltipOf(Item item)
        {
            var lines = new System.Collections.Generic.List<string>();
            if (item?.ToolTip == null) return lines;
            for (int i = 0; i < item.ToolTip.Lines; i++)
            {
                string line = item.ToolTip.GetLine(i);
                if (!string.IsNullOrWhiteSpace(line)) lines.Add(line);
            }
            return lines;
        }

        public static void ClearCache() => items.Clear();
    }
}
