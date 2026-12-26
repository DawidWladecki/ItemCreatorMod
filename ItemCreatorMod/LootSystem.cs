using System;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace ItemCreatorMod
{
    /// <summary>
    /// Crafting recipes for created items.
    /// Terraria normally only reads recipes when the game loads, so one recipe is pre-registered for
    /// every slot. It stays hidden until the slot has ingredients, and SyncRecipe rewrites its
    /// ingredients and station on the fly. That is what makes new recipes work without a reload.
    /// </summary>
    public class LootSystem : ModSystem
    {
        public static Recipe[] Recipes = new Recipe[ItemStore.MaxSlots];

        public override void AddRecipes()
        {
            for (int i = 0; i < ItemStore.MaxSlots; i++)
            {
                int itemType = ItemStore.Types[i];
                if (itemType <= 0)
                    continue;

                int slot = i;
                Recipe recipe = Recipe.Create(itemType);
                recipe.AddIngredient(ItemID.DirtBlock); // placeholder, replaced by SyncRecipe
                recipe.AddCondition(new Condition(
                    Language.GetOrRegister("Mods.ItemCreatorMod.Conditions.CustomRecipe", () => "Item Creator recipe"),
                    () => HasRecipe(slot)));
                recipe.Register();
                Recipes[i] = recipe;
            }
        }

        public override void PostAddRecipes()
        {
            for (int i = 0; i < ItemStore.MaxSlots; i++)
                SyncRecipe(i, false);
        }

        public override void Unload()
        {
            Recipes = new Recipe[ItemStore.MaxSlots];
        }

        static bool HasRecipe(int slot)
        {
            var def = ItemStore.Slots[slot];
            return def != null && PackStore.IsSlotActive(slot) && def.RecipeIngredients != null && def.RecipeIngredients.Count > 0;
        }

        /// <summary>Copies a slot's saved ingredients and station onto its live recipe.</summary>
        public static void SyncRecipe(int slot, bool refreshCraftingList = true)
        {
            if (slot < 0 || slot >= Recipes.Length || Recipes[slot] == null)
                return;

            Recipe recipe = Recipes[slot];
            var def = ItemStore.Slots[slot];

            recipe.requiredItem.Clear();
            recipe.requiredTile.Clear();

            if (def != null)
            {
                foreach (var ing in def.RecipeIngredients)
                {
                    if (ing.ItemId <= 0 || ing.ItemId >= ItemID.Count)
                        continue;

                    Item material = new Item();
                    material.SetDefaults(ing.ItemId);
                    material.stack = Math.Max(1, ing.Stack);
                    recipe.requiredItem.Add(material);
                }

                if (def.RecipeTileId > 0)
                    recipe.requiredTile.Add(def.RecipeTileId);
            }

            // Never leave a recipe with no ingredients at all: the game (and mods that watch recipes, like Recipe Browser)
            // can throw when they meet one. The placeholder stays hidden because HasRecipe() is false without real ingredients.
            if (recipe.requiredItem.Count == 0)
            {
                var placeholder = new Item();
                placeholder.SetDefaults(ItemID.DirtBlock);
                recipe.requiredItem.Add(placeholder);
            }

            if (refreshCraftingList && !Main.dedServ)
                Recipe.FindRecipes();
        }
    }

    /// <summary>
    /// Puts created items into the shops of the NPCs chosen for them. This runs every time a shop is opened,
    /// so items added (or removed) in the creator show up straight away, no reload needed.
    /// </summary>
    public class CustomShopNPC : GlobalNPC
    {
        public override void ModifyActiveShop(NPC npc, string shopName, Item[] items)
        {
            for (int i = 0; i < ItemStore.MaxSlots; i++)
            {
                var def = ItemStore.Slots[i];
                int itemType = ItemStore.Types[i];
                if (def == null || itemType <= 0 || !PackStore.IsSlotActive(i) || def.ShopEntries == null || def.ShopEntries.Count == 0)
                    continue;

                foreach (ShopEntry entry in def.ShopEntries)
                {
                    if (!entry.Matches(npc) || !ShopConditions.Met(entry.Condition))
                        continue;

                    int free = FirstEmpty(items);
                    if (free < 0)
                        return;   // shop is full

                    var item = new Item(itemType);
                    if (entry.Price > 0)
                        item.shopCustomPrice = entry.Price;
                    items[free] = item;
                    break;   // once per shop, even if listed twice
                }
            }
        }

        static int FirstEmpty(Item[] items)
        {
            for (int i = 0; i < items.Length; i++)
                if (items[i] == null || items[i].IsAir)
                    return i;
            return -1;
        }
    }

    public class CustomLootNPC : GlobalNPC
    {
        // Multi-part bosses fire OnKill once per segment. Only the last segment should roll drops.
        static readonly int[][] MultiPartBosses =
        {
            new[] { 13, 14, 15 },   // Eater of Worlds
            new[] { 125, 126 },     // The Twins
        };

        static bool IsFinalPart(NPC npc)
        {
            foreach (int[] group in MultiPartBosses)
            {
                if (Array.IndexOf(group, npc.type) < 0)
                    continue;

                for (int j = 0; j < Main.maxNPCs; j++)
                {
                    NPC other = Main.npc[j];
                    if (other.active && other.whoAmI != npc.whoAmI && Array.IndexOf(group, other.type) >= 0)
                        return false;
                }
                return true;
            }
            return true;
        }

        public override void OnKill(NPC npc)
        {
            // Drops are decided by the server (or single player), never by a multiplayer client.
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            for (int i = 0; i < ItemStore.MaxSlots; i++)
            {
                var def = ItemStore.Slots[i];
                int itemType = ItemStore.Types[i];
                if (def == null || itemType <= 0 || !PackStore.IsSlotActive(i) || def.NpcDrops == null || def.NpcDrops.Count == 0)
                    continue;

                foreach (var drop in def.NpcDrops)
                {
                    bool match = drop.Matches(npc);
                    if (!match || !IsFinalPart(npc))
                        continue;

                    if (Main.rand.NextFloat() < drop.Chance)
                        Item.NewItem(npc.GetSource_Loot(), npc.getRect(), itemType);
                }
            }
        }
    }
}
